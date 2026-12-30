/* paddeck-voice: offline speech to text for PadDeck. A separate program under GPL-3.0-or-later (it links tinyasr).
 * Usage: paddeck-voice <model.tzf> <silero_vad.onnx> <language>
 * stdin: mono 16 kHz float32; stdout: one JSON array of tinyasr events per line. Closing stdin ends the session. */
#include <signal.h>
#include <stdio.h>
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

int main(int argc, char **argv) {
    char err[512] = "";
#ifndef _WIN32
    if (argc == 3 && strcmp(argv[1], "--check-open") == 0) return check_lock(argv[2]); /* the same test without the lock, to prove that the test works */
    if (lock_down() != 0) { fprintf(stderr, "could not lock down\n"); return 3; }
    if (argc == 3 && strcmp(argv[1], "--check-lock") == 0) return check_lock(argv[2]);
#endif
    if (argc < 4) { fprintf(stderr, "usage: paddeck-voice model.tzf vad.onnx lang\n"); return 2; }
    uint32_t threads = 4;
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
    tinyasr_models *m = tinyasr_load_file(argv[1], argv[2], err, sizeof err);
    if (!m) { fprintf(stderr, "%s\n", err); return 1; }
    tinyasr_set_threads(m, threads);
    tinyasr_session *s = tinyasr_session_new(m, argv[3], NULL, 0, 0, err, sizeof err);
    if (!s) { fprintf(stderr, "%s\n", err); return 1; }
    puts("[{\"type\":\"ready\"}]"); fflush(stdout);
    static float pcm[1600]; size_t got;
    while ((got = fread(pcm, sizeof(float), 1600, stdin)) > 0) say(tinyasr_session_push(s, pcm, got));
    say(tinyasr_session_finish(s));
    tinyasr_session_free(s); tinyasr_free(m);
    return 0;
}
