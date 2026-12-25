// PadDeck input service.
//
// The only part of PadDeck that runs as root. It holds the keyboards back while the app is connected, passes every
// key on through a virtual keyboard, and tells the app two things only: that the panel key is held, and where the
// fingers are on the touchpad. What is typed never leaves this process.
//
// App -> service, one per line:  on <key code> | off | watch <0|1> | press <name> | bright <0..1000>
// Service -> app:                pad <count> <aspect*1000> | kbd <count> <taken, -1 without uinput> | open | close | t <device> [<id> <x> <y>]...
#define _GNU_SOURCE
#include <features.h>
#undef __GLIBC_USE_C2X_STRTOL // keeps the program usable on Ubuntu 22.04 when it is built on a newer one
#define __GLIBC_USE_C2X_STRTOL 0
#include <ctype.h>
#include <dirent.h>
#include <errno.h>
#include <fcntl.h>
#include <limits.h>
#include <linux/input.h>
#include <linux/uinput.h>
#include <poll.h>
#include <pthread.h>
#include <signal.h>
#include <stdarg.h>
#include <stdbool.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <sys/inotify.h>
#include <sys/ioctl.h>
#include <sys/socket.h>
#include <sys/stat.h>
#include <sys/un.h>
#include <time.h>
#include <unistd.h>
#ifndef NO_LOGIND
#include <systemd/sd-daemon.h>
#include <systemd/sd-login.h>
#endif

#define SOCKET_PATH "/run/paddeck/input.sock"
#define HOLD_MS 140
#define SETTLE_MS 700 // a new virtual keyboard needs a moment before the desktop listens to it
#define LEAVE_MS 4000
#define KEYD_VENDOR 0x0fac
#define MAX_DEV 48
#define MAX_SLOT 16
#define BITS(n) (((n) + 8 * sizeof(long) - 1) / (8 * sizeof(long)))
#define HAS(a, b) ((a)[(b) / (8 * sizeof(long))] >> ((b) % (8 * sizeof(long))) & 1)

enum kind { KEYBOARD, PAD, MOUSE };
struct slot { int id, x, y, ignore; };
struct dev {
    int fd, id, side; char node[32]; enum kind kind; bool grabbed, touched, dropped; long long leaving;
    unsigned long held[BITS(KEY_CNT)]; // keyboards: what is pressed on this one
    int x0, x1, y0, y1, aspect, cur, slots; struct slot slot[MAX_SLOT];
};
static struct dev devs[MAX_DEV];
// Built-in and separate keyboards come out of different virtual ones: the desktop treats them differently, for example
// while a lid is closed, in tablet mode, or to ignore the touchpad while typing.
enum { INNER, OUTER };
static const char *const names[] = { "PadDeck virtual keyboard", "PadDeck external keyboard" };
static int ndev, serial, client = -1, vkbd[2] = { -1, -1 }, light = -1, told = -2;
static bool any_user, enabled, watching, down[2][KEY_CNT];
static long long ready_at, pressed_at, moved_at;
static int trigger = KEY_LEFTCTRL, trigger_side, moved;
static enum { IDLE, PENDING, ACTIVE, CANCELLED, PASSING } state;
static bool escape_eaten;
static char inbuf[512]; static size_t inlen;
static volatile sig_atomic_t stop;

static long long now_ms(void) { struct timespec t; clock_gettime(CLOCK_MONOTONIC, &t); return t.tv_sec * 1000LL + t.tv_nsec / 1000000; }
static void on_signal(int s) { (void)s; stop = 1; }
static void drop_client(void);

// ── Talking to the app ──────────────────────────────────

static void say(bool must, const char *f, ...)
{
    if (client < 0) return;
    char b[1024]; va_list a; va_start(a, f); int n = vsnprintf(b, sizeof b, f, a); va_end(a);
    if (n <= 0 || n >= (int)sizeof b) return;
    // A stuck app may miss finger positions but never an open or a close: then it is disconnected instead.
    ssize_t w = send(client, b, n, MSG_NOSIGNAL | MSG_DONTWAIT);
    if (w != n && (must || w > 0)) shutdown(client, SHUT_RDWR);
}

// ── The virtual keyboard ────────────────────────────────

static void put(int fd, int type, int code, int value)
{
    struct input_event e = { .type = type, .code = code, .value = value };
    if (write(fd, &e, sizeof e) != sizeof e && errno == ENODEV) return;
}
static void emit(int side, int code, int value)
{
    if (vkbd[side] < 0 || code >= KEY_CNT || down[side][code] == value) return;
    down[side][code] = value; put(vkbd[side], EV_KEY, code, value); put(vkbd[side], EV_SYN, SYN_REPORT, 0);
}
static void close_virtual(void)
{
    for (int i = 0; i < 2; i++) if (vkbd[i] >= 0) { ioctl(vkbd[i], UI_DEV_DESTROY); close(vkbd[i]); vkbd[i] = -1; } // the kernel lets go of its keys
    memset(down, 0, sizeof down);
}
// Codes that would make this look like a game controller. That matters: udev lets every program of the user read those.
static bool gamepad(int code) { return (code >= BTN_MISC && code < KEY_OK) || (code >= BTN_DPAD_UP && code <= BTN_DPAD_RIGHT) || code >= BTN_TRIGGER_HAPPY; }
static void open_virtual(void)
{
    if (vkbd[INNER] >= 0) return;
    for (int side = 0; side < 2; side++)
    {
        int fd = vkbd[side] = open("/dev/uinput", O_RDWR | O_NONBLOCK | O_CLOEXEC);
        if (fd < 0) { if (told != -1) fprintf(stderr, "cannot open /dev/uinput: %s\n", strerror(errno)); close_virtual(); return; }
        ioctl(fd, UI_SET_EVBIT, EV_KEY); ioctl(fd, UI_SET_EVBIT, EV_REP); ioctl(fd, UI_SET_EVBIT, EV_LED);
        for (int i = 1; i < KEY_CNT; i++) if (!gamepad(i)) ioctl(fd, UI_SET_KEYBIT, i);
        for (int i = 0; i <= LED_SCROLLL; i++) ioctl(fd, UI_SET_LEDBIT, i);
        struct uinput_setup s = { .id = { .bustype = BUS_VIRTUAL, .vendor = 0x5044, .product = 1 + side, .version = 1 } };
        strcpy(s.name, names[side]);
        if (ioctl(fd, UI_DEV_SETUP, &s) < 0 || ioctl(fd, UI_DEV_CREATE) < 0) { if (told != -1) perror("virtual keyboard"); close_virtual(); return; }
    }
    ready_at = now_ms() + SETTLE_MS;
}

// ── The touchpad ────────────────────────────────────────

// The desktop has to see the fingers lift before the pad is taken from it, and again before it gets the pad back:
// otherwise it would keep a finger that is no longer there. Events written to a device reach everybody who reads it.
static void lift(struct dev *d)
{
    for (int i = 0; i < d->slots; i++)
        if (d->slot[i].id >= 0) { put(d->fd, EV_ABS, ABS_MT_SLOT, i); put(d->fd, EV_ABS, ABS_MT_TRACKING_ID, -1); }
    static const int up[] = { BTN_LEFT, BTN_TOUCH, BTN_TOOL_FINGER, BTN_TOOL_DOUBLETAP, BTN_TOOL_TRIPLETAP, BTN_TOOL_QUADTAP, BTN_TOOL_QUINTTAP };
    for (size_t i = 0; i < sizeof up / sizeof *up; i++) put(d->fd, EV_KEY, up[i], 0);
    put(d->fd, EV_SYN, SYN_REPORT, 0);
}
static void take_pads(void)
{
    for (int i = 0; i < ndev; i++)
    {
        struct dev *d = &devs[i];
        if (d->kind != PAD) continue;
        // A finger that was already resting there must not start anything: skip our own lift, wait for the real one.
        for (int k = 0; k < d->slots; k++) d->slot[k].ignore = d->slot[k].id < 0 ? 0 : d->grabbed ? 1 : 2;
        d->leaving = 0;
        if (d->grabbed) continue;
        lift(d);
        if (ioctl(d->fd, EVIOCGRAB, 1) == 0) d->grabbed = true; else for (int k = 0; k < d->slots; k++) d->slot[k].ignore = 0;
    }
}
// The pad goes back once nothing touches it. A finger still resting there would look like a new touch to the desktop,
// and lifting it a moment later like a tap: a click nobody made.
static bool return_pads(void)
{
    bool waiting = false;
    for (int i = 0; i < ndev; i++)
    {
        struct dev *d = &devs[i];
        if (d->kind != PAD || !d->grabbed || !d->leaving) continue;
        unsigned long k[BITS(KEY_CNT)] = { 0 }; bool busy = false;
        for (int q = 0; q < d->slots; q++) busy |= d->slot[q].id >= 0;
        if (ioctl(d->fd, EVIOCGKEY(sizeof k), k) >= 0) busy |= HAS(k, BTN_LEFT) || HAS(k, BTN_RIGHT) || HAS(k, BTN_MIDDLE);
        if (busy && now_ms() < d->leaving) { waiting = true; continue; }
        if (busy) lift(d);
        ioctl(d->fd, EVIOCGRAB, 0); d->grabbed = false; d->leaving = 0;
        for (int q = 0; q < d->slots; q++) d->slot[q].ignore = 0;
    }
    return waiting;
}
static void send_touches(struct dev *d)
{
    if (state != ACTIVE && !watching) return;
    char b[600]; int n = snprintf(b, sizeof b, "t %d", d->id);
    for (int i = 0; i < d->slots; i++)
    {
        struct slot *s = &d->slot[i];
        if (s->id < 0 || s->ignore) continue;
        n += snprintf(b + n, sizeof b - n, " %d %.4f %.4f", s->id, (s->x - d->x0) / (double)(d->x1 - d->x0), (s->y - d->y0) / (double)(d->y1 - d->y0));
    }
    say(false, "%s\n", b);
}
static void resync(struct dev *d)
{
    struct { __u32 code; __s32 v[MAX_SLOT]; } q;
    int codes[] = { ABS_MT_TRACKING_ID, ABS_MT_POSITION_X, ABS_MT_POSITION_Y };
    for (int c = 0; c < 3; c++)
    {
        memset(&q, 0, sizeof q); q.code = codes[c];
        if (ioctl(d->fd, EVIOCGMTSLOTS(sizeof q), &q) < 0) return;
        for (int i = 0; i < d->slots; i++) { struct slot *s = &d->slot[i]; if (c == 0) s->id = q.v[i]; else if (c == 1) s->x = q.v[i]; else s->y = q.v[i]; }
    }
    struct input_absinfo a;
    if (ioctl(d->fd, EVIOCGABS(ABS_MT_SLOT), &a) == 0) d->cur = a.value;
    d->touched = true;
}

// ── What holding the key means ──────────────────────────
// The same rules as HoldKey.cs on Windows: a quick tap and shortcuts such as Ctrl+C work as usual.

static void set_state(int s)
{
    bool was = state == ACTIVE;
    state = s;
    if (was && s != ACTIVE) { for (int i = 0; i < ndev; i++) if (devs[i].grabbed && devs[i].kind == PAD) devs[i].leaving = now_ms() + LEAVE_MS; say(true, "close\n"); return_pads(); }
    if (!was && s == ACTIVE) { take_pads(); say(true, "open\n"); }
}
static bool held(int code) { for (int i = 0; i < ndev; i++) if (devs[i].kind == KEYBOARD && HAS(devs[i].held, code)) return true; return false; }
static bool others_held(void)
{
    static const int mods[] = { KEY_LEFTSHIFT, KEY_RIGHTSHIFT, KEY_LEFTCTRL, KEY_RIGHTCTRL, KEY_LEFTALT, KEY_RIGHTALT, KEY_LEFTMETA, KEY_RIGHTMETA };
    for (size_t i = 0; i < sizeof mods / sizeof *mods; i++) if (mods[i] != trigger && (down[INNER][mods[i]] || down[OUTER][mods[i]])) return true;
    for (int i = 0; i < ndev; i++)
    {
        unsigned long k[BITS(KEY_CNT)] = { 0 };
        if (devs[i].kind != KEYBOARD && ioctl(devs[i].fd, EVIOCGKEY(sizeof k), k) >= 0 && (HAS(k, BTN_LEFT) || HAS(k, BTN_RIGHT) || HAS(k, BTN_MIDDLE))) return true;
    }
    return false;
}
static void on_key(struct dev *d, int code, bool dn)
{
    if (code >= KEY_CNT) return;
    if (dn) d->held[code / (8 * sizeof(long))] |= 1UL << code % (8 * sizeof(long)); else d->held[code / (8 * sizeof(long))] &= ~(1UL << code % (8 * sizeof(long)));
    if (held(KEY_BACKSPACE) && held(KEY_ESC) && held(KEY_ENTER)) { fprintf(stderr, "Backspace+Esc+Enter: letting go of the keyboard\n"); stop = 1; return; }
    if (code == trigger)
    {
        if (dn)
        {
            if (state != IDLE) return;
            trigger_side = d->side;
            if (!enabled || others_held()) { state = PASSING; emit(d->side, code, 1); return; }
            state = PENDING; pressed_at = now_ms(); moved = 0;
            return;
        }
        if (held(trigger)) return; // still down on another keyboard
        if (state == PENDING) emit(trigger_side, code, 1);
        emit(INNER, code, 0); emit(OUTER, code, 0);
        set_state(IDLE);
        return;
    }
    if (!dn && code == KEY_ESC && escape_eaten) { escape_eaten = false; return; }
    if (dn && state == ACTIVE && code == KEY_ESC) { escape_eaten = true; set_state(CANCELLED); return; }
    if (dn && state != IDLE && state != PASSING) { emit(trigger_side, trigger, 1); set_state(PASSING); }
    emit(d->side, code, dn);
}
// Ctrl+click, and with a separate mouse also Ctrl+wheel, must stay what they are. A mouse is not held back, so its first
// real movement already hands the key over: the click that follows then finds Ctrl pressed.
static void hand_over(void) { if (state == PENDING || state == ACTIVE) { emit(trigger_side, trigger, 1); set_state(PASSING); } }

// Fixed combinations only, so the app cannot type through this service.
static void press(const char *name)
{
    static const struct { const char *name; int keys[3]; } all[] = {
        { "left", { KEY_LEFT } }, { "right", { KEY_RIGHT } }, { "playpause", { KEY_PLAYPAUSE } }, { "next", { KEY_NEXTSONG } }, { "prev", { KEY_PREVIOUSSONG } },
        { "desktop", { KEY_LEFTMETA, KEY_D } }, { "overview", { KEY_LEFTMETA } }, { "apps", { KEY_LEFTMETA, KEY_A } }, { "quick", { KEY_LEFTMETA, KEY_S } },
        { "snip", { KEY_SYSRQ } }, { "shot", { KEY_LEFTSHIFT, KEY_SYSRQ } },
    };
    for (size_t i = 0; i < sizeof all / sizeof *all; i++)
        if (!strcmp(all[i].name, name))
        {
            for (int k = 0; k < 3 && all[i].keys[k]; k++) emit(OUTER, all[i].keys[k], 1);
            for (int k = 2; k >= 0; k--) if (all[i].keys[k]) emit(OUTER, all[i].keys[k], 0);
        }
}

static void brightness(int permille)
{
    static const char *order[] = { "firmware", "platform", "raw" };
    char best[300] = ""; int rank = 9;
    DIR *d = opendir("/sys/class/backlight");
    if (!d) return;
    for (struct dirent *e; (e = readdir(d));)
    {
        if (e->d_name[0] == '.') continue;
        char p[320], t[32] = ""; snprintf(p, sizeof p, "/sys/class/backlight/%.200s/type", e->d_name);
        FILE *f = fopen(p, "re"); if (!f) continue;
        if (fscanf(f, "%31s", t) != 1) t[0] = 0;
        fclose(f);
        for (int i = 0; i < 3; i++) if (!strcmp(t, order[i]) && i < rank) { rank = i; snprintf(best, sizeof best, "/sys/class/backlight/%.200s", e->d_name); }
    }
    closedir(d);
    if (!best[0]) return;
    char p[340]; long max = 0;
    snprintf(p, sizeof p, "%s/max_brightness", best);
    FILE *f = fopen(p, "re"); if (!f) return;
    if (fscanf(f, "%ld", &max) != 1) max = 0;
    fclose(f);
    if (max <= 0) return;
    long v = (max * permille + 500) / 1000;
    snprintf(p, sizeof p, "%s/brightness", best);
    if ((f = fopen(p, "we"))) { fprintf(f, "%ld\n", v < 1 ? 1 : v); fclose(f); }
}

// Some screens take their time, and typing must not wait for them: a thread of its own writes only the newest value.
static void *lighting(void *p)
{
    int fd = *(int *)p, v[256]; ssize_t n;
    while ((n = read(fd, v, sizeof v)) >= (ssize_t)sizeof *v) brightness(v[n / sizeof *v - 1]);
    return NULL;
}

// ── Devices ─────────────────────────────────────────────

static void report_devices(void)
{
    int pads = 0, kbds = 0, aspect = 0, taken = 0; bool inner = false;
    for (int i = 0; i < ndev; i++)
    {
        if (devs[i].kind == PAD) { pads++; if (!inner) aspect = devs[i].aspect; inner |= devs[i].side == INNER; }
        if (devs[i].kind == KEYBOARD) { kbds++; taken += devs[i].grabbed; }
    }
    told = enabled && vkbd[INNER] < 0 ? -1 : taken;
    say(true, "pad %d %d\nkbd %d %d\n", pads, aspect, kbds, told);
}
static void remove_dev(int i)
{
    if (devs[i].kind == KEYBOARD)
    {
        // Its keys can no longer be released by hand.
        for (int k = 1; k < KEY_CNT; k++)
            if (HAS(devs[i].held, k))
            {
                if (k == trigger && state == PENDING) state = CANCELLED; // not a tap
                on_key(&devs[i], k, false);
            }
    }
    close(devs[i].fd);
    devs[i] = devs[--ndev];
}
// Keyboards made by other programs (keyd, input-remapper) are never taken: keyd takes ours in turn, and two programs
// holding each other's keyboard would leave the user with none.
static bool made_by_program(const char *node, struct input_id id)
{
    if (id.vendor == KEYD_VENDOR) return true;
    if (any_user) return id.bustype == BUS_VIRTUAL; // the tests' own keyboards are made by a program too
    char p[64], real[PATH_MAX]; snprintf(p, sizeof p, "/sys/class/input/%.31s", node);
    return realpath(p, real) && strstr(real, "/devices/virtual/input/");
}
static int side_of(const char *node, int bus)
{
    if (bus == BUS_BLUETOOTH) return OUTER;
    if (bus != BUS_USB) return INNER;
    // Many laptops connect their own keyboard over USB inside; the firmware marks that port as fixed.
    char p[64], real[PATH_MAX]; snprintf(p, sizeof p, "/sys/class/input/%.31s", node);
    if (!realpath(p, real)) return OUTER;
    for (char *e; (e = strrchr(real, '/')) && e != real;)
    {
        *e = 0;
        char q[PATH_MAX + 16], t[16] = ""; snprintf(q, sizeof q, "%s/removable", real);
        FILE *f = fopen(q, "re"); if (!f) continue;
        bool got = fscanf(f, "%15s", t) == 1; fclose(f);
        if (got) return strcmp(t, "fixed") ? OUTER : INNER;
    }
    return OUTER;
}
static void add_dev(const char *node)
{
    if (strncmp(node, "event", 5) || ndev == MAX_DEV) return;
    for (int i = 0; i < ndev; i++) if (!strcmp(devs[i].node, node)) return;
    char path[64], name[128] = ""; snprintf(path, sizeof path, "/dev/input/%.31s", node);
    int fd = open(path, O_RDWR | O_NONBLOCK | O_CLOEXEC);
    if (fd < 0) return;
    unsigned long ev[BITS(EV_CNT)] = { 0 }, key[BITS(KEY_CNT)] = { 0 }, abs[BITS(ABS_CNT)] = { 0 }, rel[BITS(REL_CNT)] = { 0 }, prop[BITS(INPUT_PROP_CNT)] = { 0 };
    ioctl(fd, EVIOCGNAME(sizeof name - 1), name); ioctl(fd, EVIOCGBIT(0, sizeof ev), ev); ioctl(fd, EVIOCGBIT(EV_KEY, sizeof key), key);
    ioctl(fd, EVIOCGBIT(EV_ABS, sizeof abs), abs); ioctl(fd, EVIOCGBIT(EV_REL, sizeof rel), rel); ioctl(fd, EVIOCGPROP(sizeof prop), prop);
    struct input_id id = { 0 }; ioctl(fd, EVIOCGID, &id);
    struct dev d = { .fd = fd, .id = serial++, .side = side_of(node, id.bustype) }; snprintf(d.node, sizeof d.node, "%.31s", node);
    bool letters = HAS(key, KEY_A) && HAS(key, KEY_Z) && HAS(key, KEY_ENTER), pointer = HAS(rel, REL_X) || HAS(abs, ABS_X) || HAS(key, BTN_LEFT);
    if (!strcmp(name, names[INNER]) || !strcmp(name, names[OUTER]) || (letters && made_by_program(node, id))) { close(fd); return; }
    if (HAS(abs, ABS_MT_SLOT) && HAS(abs, ABS_MT_POSITION_X) && HAS(key, BTN_TOOL_FINGER) && !HAS(prop, INPUT_PROP_DIRECT))
    {
        struct input_absinfo x, y, s;
        if (ioctl(fd, EVIOCGABS(ABS_MT_POSITION_X), &x) < 0 || ioctl(fd, EVIOCGABS(ABS_MT_POSITION_Y), &y) < 0 || ioctl(fd, EVIOCGABS(ABS_MT_SLOT), &s) < 0 || x.maximum <= x.minimum || y.maximum <= y.minimum) { close(fd); return; }
        d.kind = PAD; d.x0 = x.minimum; d.x1 = x.maximum; d.y0 = y.minimum; d.y1 = y.maximum;
        d.slots = s.maximum + 1 > MAX_SLOT ? MAX_SLOT : s.maximum + 1;
        double w = (x.maximum - x.minimum) / (double)(x.resolution > 0 ? x.resolution : 1), h = (y.maximum - y.minimum) / (double)(y.resolution > 0 ? y.resolution : 1);
        d.aspect = (int)(1000 * w / h); if (d.aspect < 700 || d.aspect > 4000) d.aspect = 1625;
        resync(&d);
    }
    else if (letters && !pointer) d.kind = KEYBOARD;
    else if (HAS(key, BTN_LEFT) && HAS(rel, REL_X)) d.kind = MOUSE;
    else { close(fd); return; }
    devs[ndev++] = d;
}
static void scan(void)
{
    DIR *d = opendir("/dev/input");
    if (!d) return;
    for (struct dirent *e; (e = readdir(d));) add_dev(e->d_name);
    closedir(d);
}
static bool all_up(int fd)
{
    unsigned long k[BITS(KEY_CNT)] = { 0 };
    if (ioctl(fd, EVIOCGKEY(sizeof k), k) < 0) return false;
    for (size_t b = 0; b < BITS(KEY_CNT); b++) if (k[b]) return false;
    return true;
}
// A keyboard is taken only while none of its keys is down, so nothing stays pressed on the desktop.
static void take_keyboards(void)
{
    if (client < 0 || !enabled || vkbd[INNER] < 0 || now_ms() < ready_at) return;
    for (int i = 0; i < ndev; i++)
    {
        struct dev *d = &devs[i];
        if (d->kind != KEYBOARD || d->grabbed || !all_up(d->fd) || ioctl(d->fd, EVIOCGRAB, 1) < 0) continue;
        struct input_event e; while (read(d->fd, &e, sizeof e) == sizeof e) { }
        // Pressed in that very instant: the desktop has seen it go down and has to see it come up.
        if (!all_up(d->fd)) { ioctl(d->fd, EVIOCGRAB, 0); continue; }
        d->grabbed = true; memset(d->held, 0, sizeof d->held);
    }
}
static void release_keyboards(void)
{
    set_state(IDLE);
    escape_eaten = false;
    for (int i = 0; i < ndev; i++) if (devs[i].kind == KEYBOARD) { if (devs[i].grabbed) ioctl(devs[i].fd, EVIOCGRAB, 0); devs[i].grabbed = false; memset(devs[i].held, 0, sizeof devs[i].held); }
    close_virtual();
}
static bool read_dev(int i)
{
    struct dev *d = &devs[i];
    struct input_event e[64];
    ssize_t n;
    while ((n = read(d->fd, e, sizeof e)) > 0)
        for (size_t k = 0; k < n / sizeof *e; k++)
        {
            int t = e[k].type, c = e[k].code, v = e[k].value;
            if (t == EV_SYN && c == SYN_DROPPED) { d->dropped = true; continue; }
            if (d->dropped)
            {
                if (t != EV_SYN || c != SYN_REPORT) continue;
                d->dropped = false;
                if (d->kind == PAD) { resync(d); send_touches(d); d->touched = false; }
                else if (d->kind == KEYBOARD && d->grabbed)
                {
                    unsigned long now[BITS(KEY_CNT)] = { 0 }; ioctl(d->fd, EVIOCGKEY(sizeof now), now);
                    for (int q = 1; q < KEY_CNT; q++) if (HAS(d->held, q) && !HAS(now, q)) on_key(d, q, false);
                    for (int q = 1; q < KEY_CNT; q++) if (!HAS(d->held, q) && HAS(now, q)) on_key(d, q, true);
                }
                continue;
            }
            if (d->kind == KEYBOARD) { if (d->grabbed && t == EV_KEY && v != 2 && !stop) on_key(d, c, v); continue; }
            bool click = t == EV_KEY && v == 1 && (c == BTN_LEFT || c == BTN_RIGHT || c == BTN_MIDDLE);
            if (d->kind == MOUSE && t == EV_REL) { if (now_ms() - moved_at > 300) moved = 0; moved_at = now_ms(); moved += abs(v) * (c == REL_X || c == REL_Y ? 1 : 100); if (moved > 12) hand_over(); }
            if (click && (d->kind == MOUSE || state == PENDING)) hand_over();
            if (d->kind != PAD) continue;
            if (t == EV_ABS && c == ABS_MT_SLOT) d->cur = v;
            else if (t == EV_ABS && d->cur >= 0 && d->cur < d->slots)
            {
                struct slot *s = &d->slot[d->cur];
                if (c == ABS_MT_TRACKING_ID) { if (v < 0 && s->ignore) s->ignore--; s->id = v; d->touched = true; }
                else if (c == ABS_MT_POSITION_X) { s->x = v; d->touched = true; }
                else if (c == ABS_MT_POSITION_Y) { s->y = v; d->touched = true; }
            }
            else if (t == EV_SYN && c == SYN_REPORT && d->touched) { d->touched = false; send_touches(d); }
        }
    return n < 0 && (errno == EAGAIN || errno == EINTR);
}

// ── The app's side ──────────────────────────────────────

static bool allowed(uid_t uid)
{
    if (any_user) return true;
#ifndef NO_LOGIND
    uid_t active; return sd_seat_get_active("seat0", NULL, &active) >= 0 && active == uid;
#else
    (void)uid; return false;
#endif
}
static uid_t client_uid;
static void drop_client(void)
{
    if (client < 0) return;
    release_keyboards();
    close(client); client = -1; enabled = watching = false; inlen = 0;
}
static void command(char *l)
{
    int v;
    if (sscanf(l, "on %d", &v) == 1)
    {
        if (v != KEY_RIGHTCTRL && v != KEY_RIGHTALT && v != KEY_RIGHTSHIFT && v != KEY_CAPSLOCK && v != KEY_LEFTCTRL) return;
        if (v != trigger) { if (!held(trigger)) { emit(INNER, trigger, 0); emit(OUTER, trigger, 0); } set_state(held(v) ? PASSING : IDLE); trigger = v; }
        enabled = true; open_virtual();
    }
    else if (!strcmp(l, "off")) { enabled = false; release_keyboards(); }
    else if (sscanf(l, "watch %d", &v) == 1) watching = v == 1;
    else if (!strncmp(l, "press ", 6)) press(l + 6);
    else if (sscanf(l, "bright %d", &v) == 1 && v >= 0 && v <= 1000 && light >= 0) { ssize_t w = write(light, &v, sizeof v); (void)w; }
}
static bool read_client(void)
{
    ssize_t n = recv(client, inbuf + inlen, sizeof inbuf - inlen - 1, MSG_DONTWAIT);
    if (n < 0) return errno == EAGAIN || errno == EINTR;
    if (n == 0) return false;
    inlen += n; inbuf[inlen] = 0;
    char *s = inbuf, *e;
    while ((e = strchr(s, '\n'))) { *e = 0; command(s); s = e + 1; }
    inlen = strlen(s); memmove(inbuf, s, inlen + 1);
    return inlen < sizeof inbuf - 1;
}
static void accept_client(int listener)
{
    int fd = accept4(listener, NULL, NULL, SOCK_CLOEXEC | SOCK_NONBLOCK);
    if (fd < 0) return;
    struct ucred u; socklen_t l = sizeof u;
    if (getsockopt(fd, SOL_SOCKET, SO_PEERCRED, &u, &l) < 0 || !allowed(u.uid) || client >= 0) { close(fd); return; }
    client = fd; client_uid = u.uid;
    report_devices();
}

int main(int argc, char **argv)
{
    const char *path = SOCKET_PATH;
    for (int i = 1; i < argc; i++)
        if (!strcmp(argv[i], "--any-user")) any_user = true; // for the tests: a container has no login sessions
        else if (!strcmp(argv[i], "--socket") && i + 1 < argc) path = argv[++i];
    struct sigaction sa = { .sa_handler = on_signal }; sigaction(SIGTERM, &sa, NULL); sigaction(SIGINT, &sa, NULL);

    int in = inotify_init1(IN_NONBLOCK | IN_CLOEXEC), listener = socket(AF_UNIX, SOCK_STREAM | SOCK_CLOEXEC | SOCK_NONBLOCK, 0);
    inotify_add_watch(in, "/dev/input", IN_CREATE | IN_ATTRIB);
    struct sockaddr_un a = { .sun_family = AF_UNIX };
    if (strlen(path) >= sizeof a.sun_path) return 1;
    strcpy(a.sun_path, path); unlink(path);
    if (bind(listener, (struct sockaddr *)&a, sizeof a) < 0 || chmod(path, 0666) < 0 || listen(listener, 4) < 0) { perror(path); return 1; }
    scan();
    int tube[2]; pthread_t th;
    if (pipe2(tube, O_CLOEXEC) == 0 && fcntl(tube[1], F_SETFL, O_NONBLOCK) == 0 && pthread_create(&th, NULL, lighting, &tube[0]) == 0) light = tube[1];

    long long checked = 0; bool leaving = false;
    while (!stop)
    {
        struct pollfd p[MAX_DEV + 5]; int n = ndev;
        for (int i = 0; i < n; i++) p[i] = (struct pollfd){ devs[i].fd, POLLIN, 0 };
        p[n] = (struct pollfd){ in, POLLIN, 0 }; p[n + 1] = (struct pollfd){ listener, POLLIN, 0 };
        p[n + 2] = (struct pollfd){ client, POLLIN, 0 }; p[n + 3] = (struct pollfd){ vkbd[INNER], POLLIN, 0 }; p[n + 4] = (struct pollfd){ vkbd[OUTER], POLLIN, 0 };
        int wait = leaving ? 100 : client < 0 ? 5000 : 500;
        if (state == PENDING) { long long left = pressed_at + HOLD_MS - now_ms(); wait = left < 0 ? 0 : (int)left; }
        if (poll(p, n + 5, wait) < 0) { if (errno == EINTR) continue; break; }
#ifndef NO_LOGIND
        sd_notify(0, "WATCHDOG=1"); // systemd starts a stuck service again
#endif

        for (int side = 0; side < 2; side++)
        {
            struct input_event e; // Caps Lock light: the desktop sets it on the virtual keyboard
            if (p[n + 3 + side].revents & POLLIN)
                while (vkbd[side] >= 0 && read(vkbd[side], &e, sizeof e) == sizeof e)
                    if (e.type == EV_LED) for (int i = 0; i < ndev; i++) if (devs[i].kind == KEYBOARD && devs[i].side == side) { put(devs[i].fd, EV_LED, e.code, e.value); put(devs[i].fd, EV_SYN, SYN_REPORT, 0); }
        }
        bool changed = false;
        for (int i = n - 1; i >= 0; i--) if (p[i].revents && !read_dev(i)) { remove_dev(i); changed = true; }
        if (p[n].revents)
        {
            char b[4096] __attribute__((aligned(8))); ssize_t r; int before = ndev;
            while ((r = read(in, b, sizeof b)) > 0)
                for (char *q = b; q < b + r;) { struct inotify_event *e = (void *)q; if (e->len) add_dev(e->name); q += sizeof *e + e->len; }
            changed |= ndev != before;
        }
        if (changed) report_devices();
        if (state == PENDING && now_ms() - pressed_at >= HOLD_MS) set_state(ACTIVE);
        if (client >= 0 && p[n + 2].fd == client && p[n + 2].revents && !read_client()) drop_client();
        if (p[n + 1].revents) accept_client(listener);
        if (client >= 0 && now_ms() - checked > 1000) { checked = now_ms(); if (!allowed(client_uid)) drop_client(); else if (enabled) open_virtual(); }
        take_keyboards();
        leaving = return_pads();
        int taken = 0; for (int i = 0; i < ndev; i++) taken += devs[i].kind == KEYBOARD && devs[i].grabbed;
        if (client >= 0 && enabled && (vkbd[INNER] < 0 ? -1 : taken) != told) report_devices();
    }
    drop_client();
    unlink(path);
    return 0;
}
