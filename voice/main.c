/* paddeck-voice: offline speech to text for PadDeck. A separate program under GPL-3.0-or-later (it links tinyasr).
 * Usage: paddeck-voice <model.tzf> <silero_vad.onnx> <language>
 *        paddeck-voice --auto <silero_vad.onnx> <tinylid.bin> <language>=<model.tzf> ...   (the first is used when unsure)
 * stdin: mono 16 kHz float32; stdout: one JSON array of tinyasr events per line. Closing stdin ends the session. */
#include <signal.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#ifdef _WIN32
#include <fcntl.h>
#include <io.h>
#include <windows.h>
#else
#include <arpa/inet.h>
#include <errno.h>
#include <fcntl.h>
#include <pthread.h>
#include <sys/socket.h>
#include <unistd.h>
#endif
#include "tinyasr.h"
#include "tinylid.h"
#ifdef __APPLE__
#include <sys/sysctl.h>
/* Speech must never leave the computer. Before the model or any audio is read, macOS is told to refuse this process
 * every network connection, file write, new process and system service. It cannot be undone from inside. */
extern int sandbox_init(const char *profile, uint64_t flags, char **error);
static int lock_down(void) {
    char *e = NULL;
    return sandbox_init("(version 1)(allow default)(deny network*)(deny file-write*)(deny process-fork)(deny process-exec*)(deny mach-lookup)", 0, &e);
}
#endif
#ifdef __linux__
#include <linux/audit.h>
#include <linux/filter.h>
#include <linux/sched.h>
#include <linux/seccomp.h>
#include <stddef.h>
#include <sys/prctl.h>
#include <sys/syscall.h>
/* The same promise on Linux: from here on the kernel refuses this process sockets, new programs and files opened for writing.
 * Threads stay possible. clone3 and openat2 hide their flags from the filter, so they "do not exist" and glibc uses the older calls. */
#if defined(__x86_64__)
#define ARCH AUDIT_ARCH_X86_64
#else
#define ARCH AUDIT_ARCH_AARCH64
#endif
#define FIELD(f) BPF_STMT(BPF_LD | BPF_W | BPF_ABS, offsetof(struct seccomp_data, f))
#define GIVE(v) BPF_STMT(BPF_RET | BPF_K, (v))
#define NO GIVE(SECCOMP_RET_ERRNO | EPERM)
#define ON(n, r) BPF_JUMP(BPF_JMP | BPF_JEQ | BPF_K, __NR_##n, 0, 1), r
static int lock_down(void) {
    struct sock_filter f[] = {
        FIELD(arch), BPF_JUMP(BPF_JMP | BPF_JEQ | BPF_K, ARCH, 1, 0), GIVE(SECCOMP_RET_KILL_PROCESS),
        FIELD(nr), BPF_JUMP(BPF_JMP | BPF_JGE | BPF_K, 0x40000000, 0, 1), GIVE(SECCOMP_RET_KILL_PROCESS), /* the x32 numbers */
        ON(socket, NO), ON(socketpair, NO), ON(connect, NO), ON(sendto, NO), ON(sendmsg, NO), ON(sendmmsg, NO), ON(io_uring_setup, NO),
        ON(execve, NO), ON(execveat, NO), ON(ptrace, NO), ON(process_vm_writev, NO),
        ON(unlinkat, NO), ON(renameat2, NO), ON(mkdirat, NO), ON(truncate, NO), ON(linkat, NO), ON(symlinkat, NO),
        ON(clone3, GIVE(SECCOMP_RET_ERRNO | ENOSYS)), ON(openat2, GIVE(SECCOMP_RET_ERRNO | ENOSYS)),
#ifdef __x86_64__
        ON(fork, NO), ON(vfork, NO), ON(creat, NO), ON(unlink, NO), ON(rename, NO),
        BPF_JUMP(BPF_JMP | BPF_JEQ | BPF_K, __NR_open, 0, 4), FIELD(args[1]), BPF_JUMP(BPF_JMP | BPF_JSET | BPF_K, O_WRONLY | O_RDWR | O_CREAT | O_TRUNC, 0, 1), NO, GIVE(SECCOMP_RET_ALLOW),
#endif
        BPF_JUMP(BPF_JMP | BPF_JEQ | BPF_K, __NR_openat, 0, 4), FIELD(args[2]), BPF_JUMP(BPF_JMP | BPF_JSET | BPF_K, O_WRONLY | O_RDWR | O_CREAT | O_TRUNC, 0, 1), NO, GIVE(SECCOMP_RET_ALLOW),
        BPF_JUMP(BPF_JMP | BPF_JEQ | BPF_K, __NR_clone, 0, 4), FIELD(args[0]), BPF_JUMP(BPF_JMP | BPF_JSET | BPF_K, CLONE_THREAD, 1, 0), NO, GIVE(SECCOMP_RET_ALLOW),
        GIVE(SECCOMP_RET_ALLOW),
    };
    struct sock_fprog p = { sizeof f / sizeof *f, f };
    return prctl(PR_SET_NO_NEW_PRIVS, 1, 0, 0, 0) || prctl(PR_SET_SECCOMP, SECCOMP_MODE_FILTER, &p);
}
#endif
#ifndef _WIN32
/* --check-lock: succeeds only if the system really refuses all of it. 192.0.2.1 is a reserved address that belongs to nobody. */
static int check_lock(const char *path) {
    struct sockaddr_in a = { .sin_family = AF_INET, .sin_port = htons(443) }; inet_pton(AF_INET, "192.0.2.1", &a.sin_addr);
    int s = socket(AF_INET, SOCK_DGRAM, 0), net = s < 0 || (connect(s, (struct sockaddr *)&a, sizeof a) != 0 && errno == EPERM);
    int f = open(path, O_WRONLY | O_CREAT, 0600), file = f < 0 && errno == EPERM;
    pid_t c = fork(); if (c == 0) _exit(0);
    printf("network %s, files %s, processes %s\n", net ? "refused" : "OPEN", file ? "refused" : "OPEN", c < 0 ? "refused" : "OPEN");
    return net && file && c < 0 ? 0 : 1;
}
#endif

static void say(const char *s) { if (s && strcmp(s, "[]") != 0) { fputs(s, stdout); fputc('\n', stdout); fflush(stdout); } }

static uint32_t threads = 4;
static tinyasr_models *models(const char *path, const char *vad) {
    char err[512] = ""; tinyasr_models *m = tinyasr_load_file(path, vad, err, sizeof err);
    if (m) tinyasr_set_threads(m, threads); else fprintf(stderr, "%s\n", err);
    return m;
}
static tinyasr_session *session(const tinyasr_models *m, const char *lang) {
    char err[512] = ""; tinyasr_session *s = tinyasr_session_new(m, lang, NULL, 0, 0, err, sizeof err);
    if (!s) fprintf(stderr, "%s\n", err);
    return s;
}
static uint8_t *bytes(const char *path, size_t *n) {
    FILE *f = fopen(path, "rb"); if (!f) return NULL;
    fseek(f, 0, SEEK_END); long l = ftell(f); rewind(f);
    uint8_t *b = l > 0 ? malloc((size_t)l) : NULL; if (b && fread(b, 1, (size_t)l, f) != (size_t)l) { free(b); b = NULL; }
    fclose(f); *n = b ? (size_t)l : 0; return b;
}

/* Which of the given languages is spoken: the first one is recognized at once, and if it turns out
 * to be another, the kept speech is recognized again from its beginning (the "lang" event tells which words hold).
 * The more speech is heard, the less certainty is needed. After a short phrase and a pause, an unsure guess gives way to the first language. */
enum { RATE = 16000, MOST = 20 * RATE };
static int choose(const TinylidModel *l, const float *pcm, size_t n, float *speech, const char *list, int over, long *heard, int *still, char *out, size_t len) {
    long s = (long)tinylid_speech(l, pcm, n, speech); float p = 0;
    *still = s > *heard ? 0 : *still + 1; *heard = s;
    int pause = over || *still >= 2; /* looked at every 0.4 s */
    if (s < RATE / 2 || (s < RATE * 3 / 2 && !pause)) return 0;
    if (tinylid_detect(l, speech, (size_t)s, list, out, len, &p) != 1) return 0;
    if (pause) return s >= RATE || p >= .7f ? 1 : -1; /* a word or two: only a sure guess beats the first language */
    return s >= 3 * RATE || p >= (s >= RATE * 11 / 5 ? .6f : .8f);
}
static int automatic(int n, char **v) {
    char list[1024] = "", lang[32] = ""; const char *path[32]; char *code[32]; int count = 0; size_t size = 0;
    for (int i = 4; i < n && count < 32; i++) {
        char *e = strchr(v[i], '='); if (!e || strlen(list) + (size_t)(e - v[i]) + 2 > sizeof list) return 2;
        *e = 0; code[count] = v[i]; path[count++] = e + 1; if (*list) strcat(list, ","); strcat(list, v[i]);
    }
    uint8_t *b = bytes(v[3], &size); TinylidModel *l = b ? tinylid_load(b, size) : NULL; free(b);
    b = bytes(v[2], &size); if (!count || !l || !b || tinylid_set_vad(l, b, size) != 0) { fprintf(stderr, "language model\n"); return 1; } free(b);
    tinylid_set_threads(l, threads);
    tinyasr_models *m = models(path[0], v[2]); tinyasr_session *s = m ? session(m, code[0]) : NULL; if (!s) return 1;
    float *pcm = malloc(sizeof(float) * (MOST + 1600)), *speech = malloc(sizeof(float) * (MOST + 1600)); if (!pcm || !speech) return 1;
    puts("[{\"type\":\"ready\"}]"); fflush(stdout);
    size_t have = 0, got; long heard = 0; int still = 0, step = 0, over = 0;
    while (!over) {
        got = fread(pcm + have, sizeof(float), 1600, stdin); over = got == 0; have += got;
        if (got) say(tinyasr_session_push(s, pcm + have - got, got));
        if (!l) { have = 0; continue; }
        if (!over && ++step % 4) continue;
        int r = choose(l, pcm, have, speech, list, over, &heard, &still, lang, sizeof lang);
        if (r == 0 && !over) {
            if (heard == 0 && have > 3 * RATE) { memmove(pcm, pcm + have - RATE, sizeof(float) * RATE); have = RATE; } /* only silence so far */
            if (have < MOST) continue;
        }
        int k = 0; if (r == 1) for (int i = 0; i < count; i++) if (strcmp(code[i], lang) == 0) k = i;
        printf("[{\"type\":\"lang\",\"lang\":\"%s\"}]\n", code[k]); fflush(stdout);
        if (k) {
            tinyasr_session_free(s);
            if (strcmp(path[k], path[0]) != 0) { tinyasr_free(m); if (!(m = models(path[k], v[2]))) return 1; }
            if (!(s = session(m, code[k]))) return 1;
            for (size_t i = 0; i < have; i += 1600) say(tinyasr_session_push(s, pcm + i, have - i < 1600 ? have - i : 1600));
        }
        have = 0; tinylid_free(l); l = NULL;
    }
    say(tinyasr_session_finish(s));
    tinyasr_session_free(s); tinyasr_free(m);
    return 0;
}

int main(int argc, char **argv) {
#ifndef _WIN32
    if (argc == 3 && strcmp(argv[1], "--check-open") == 0) return check_lock(argv[2]); /* the same test without the lock, to prove that the test works */
    if (lock_down() != 0) { fprintf(stderr, "could not lock down\n"); return 3; }
    if (argc == 3 && strcmp(argv[1], "--check-lock") == 0) return check_lock(argv[2]);
#endif
    if (argc < 4) { fprintf(stderr, "usage: paddeck-voice model.tzf vad.onnx lang\n"); return 2; }
#ifdef _WIN32
    _setmode(_fileno(stdin), _O_BINARY);
    SYSTEM_INFO si; GetSystemInfo(&si);
    if (si.dwNumberOfProcessors < 8) threads = si.dwNumberOfProcessors < 4 ? 1 : si.dwNumberOfProcessors / 2; /* two of them usually share a core */
#else
    signal(SIGPIPE, SIG_DFL);
#ifdef __APPLE__
    pthread_set_qos_class_self_np(QOS_CLASS_USER_INITIATED, 0);
    int p = 0; size_t n = sizeof p;
    if (sysctlbyname("hw.perflevel0.physicalcpu", &p, &n, NULL, 0) == 0 && p > 0 && p < 4) threads = (uint32_t)p;
#else
    long n = sysconf(_SC_NPROCESSORS_ONLN);
    if (n < 8) threads = n < 4 ? 1 : (uint32_t)n / 2;
#endif
#endif
    if (strcmp(argv[1], "--auto") == 0) return argc < 5 ? 2 : automatic(argc, argv);
    tinyasr_models *m = models(argv[1], argv[2]); if (!m) return 1;
    tinyasr_session *s = session(m, argv[3]); if (!s) return 1;
    puts("[{\"type\":\"ready\"}]"); fflush(stdout);
    static float pcm[1600]; size_t got;
    while ((got = fread(pcm, sizeof(float), 1600, stdin)) > 0) say(tinyasr_session_push(s, pcm, got));
    say(tinyasr_session_finish(s));
    tinyasr_session_free(s); tinyasr_free(m);
    return 0;
}
