"""The whole app on a virtual desktop, driven by a pretend keyboard and touchpad.
Run as root:  desktop.py <paddeckd> <paddeck> <folder for pictures> [language]"""
import json, math, os, select, shutil, subprocess, sys, time
from evdev import AbsInfo, InputDevice, UInput, ecodes as e, list_devices

helper, app, out = sys.argv[1:4]; lang = sys.argv[4] if len(sys.argv) > 4 else "Uz"
os.makedirs(out, exist_ok=True); fails = 0
def ok(c, what):
    global fails
    fails += not c; print("  ok  " if c else "  FAIL", what, flush=True)
def sh(*a): return subprocess.run(a, capture_output=True, text=True).stdout.strip()
# A pretend screen brightness: /sys/class is replaced inside this process's own mount namespace.
if os.environ.get("PADDECK_NS") != "1": os.environ["PADDECK_NS"] = "1"; os.execvp("unshare", ["unshare", "-m", "--propagation", "private", sys.executable, "-u", *sys.argv])
sh("mount", "-t", "tmpfs", "none", "/sys/class"); BL = "/sys/class/backlight/test"; os.makedirs(BL)
for k, v in dict(type="raw", max_brightness=1000, brightness=500).items(): open(f"{BL}/{k}", "w").write(f"{v}\n")

home = "/tmp/paddeck-home"; shutil.rmtree(home, ignore_errors=True); os.makedirs(home + "/run", mode=0o700)
SOCK = home + "/input.sock"
os.environ.update(DISPLAY=":77", HOME=home, XDG_CONFIG_HOME=home + "/.config", XDG_RUNTIME_DIR=home + "/run", PADDECK_SOCKET=SOCK, LANG="uz_UZ.UTF-8", XDG_SESSION_TYPE="x11", DBUS_SESSION_BUS_ADDRESS=f"unix:path={home}/run/bus")
for k in ("WAYLAND_DISPLAY", "LC_ALL", "LC_MESSAGES"): os.environ.pop(k, None)
procs = []; import atexit; atexit.register(lambda: [p.terminate() for p in procs[::-1]])
def run(*a): p = subprocess.Popen(a, stdout=open(home + "/log", "a"), stderr=subprocess.STDOUT); procs.append(p); return p
if os.path.exists("/tmp/.X77-lock") and not sh("pgrep", "Xvfb"): os.remove("/tmp/.X77-lock")  # left by a killed run
run("Xvfb", ":77", "-screen", "0", "1600x1000x24", "-dpi", "96"); time.sleep(1)
run("dbus-daemon", "--session", "--nofork", "--address", os.environ["DBUS_SESSION_BUS_ADDRESS"]); run("openbox"); run("picom", "--backend", "xrender")
run("pulseaudio", "--exit-idle-time=-1", "-n", "-L", "module-null-sink sink_name=test", "-L", f"module-native-protocol-unix"); time.sleep(1)
sh("convert", "-size", "1600x1000", "gradient:#e95420-#4b1b46", home + "/wall.png"); sh("display", "-window", "root", home + "/wall.png")
kbd = UInput({e.EV_KEY: list(range(1, 200))}, name="Test keyboard"); A = lambda mx: AbsInfo(0, 0, mx, 0, 0, 30)
pad = UInput({e.EV_KEY: [e.BTN_LEFT, e.BTN_TOUCH, e.BTN_TOOL_FINGER], e.EV_ABS: [(e.ABS_X, A(3250)), (e.ABS_Y, A(2000)), (e.ABS_MT_SLOT, A(4)), (e.ABS_MT_TRACKING_ID, A(65535)), (e.ABS_MT_POSITION_X, A(3250)), (e.ABS_MT_POSITION_Y, A(2000))]}, name="Test Touchpad", input_props=[e.INPUT_PROP_POINTER])
run(helper, "--any-user", "--socket", SOCK); time.sleep(.4)

def devices():
    # One may go away between being listed and being opened.
    for q in list_devices():
        try: yield InputDevice(q)
        except OSError: pass
nid = 0
def touch(x, y, new=False):
    global nid
    if new: nid += 1; pad.write(e.EV_ABS, e.ABS_MT_TRACKING_ID, nid); pad.write(e.EV_KEY, e.BTN_TOUCH, 1); pad.write(e.EV_KEY, e.BTN_TOOL_FINGER, 1)
    pad.write(e.EV_ABS, e.ABS_MT_POSITION_X, int(x * 3250)); pad.write(e.EV_ABS, e.ABS_MT_POSITION_Y, int((1 - y) * 2000)); pad.syn(); time.sleep(.012)
def lift(): pad.write(e.EV_ABS, e.ABS_MT_TRACKING_ID, -1); pad.write(e.EV_KEY, e.BTN_TOUCH, 0); pad.write(e.EV_KEY, e.BTN_TOOL_FINGER, 0); pad.syn(); time.sleep(.15)
def swipe(*p):
    for i, (x, y) in enumerate(p): touch(x, y, i == 0)
def hold(on): kbd.write(e.EV_KEY, e.KEY_LEFTCTRL, on); kbd.syn()
def shot(n): sh("import", "-window", "root", f"{out}/{n}.png")
def panel(): return "IsViewable" in sh("xwininfo", "-name", "PadDeck panel")
def volume(): return int(sh("pactl", "get-sink-volume", "@DEFAULT_SINK@").split("%")[0].split()[-1])
def bright(): return int(open(BL + "/brightness").read())
def window(): return sh("xdotool", "search", "--onlyvisible", "--name", "^PadDeck$").split()
def settings(**k):
    p = home + "/.config/PadDeck/settings.json"; os.makedirs(os.path.dirname(p), exist_ok=True)
    s = json.load(open(p)) if os.path.exists(p) else {}
    s.update(k); json.dump(s, open(p, "w"))
def wait(f, t=8):
    end = time.time() + t
    while time.time() < end:
        if f(): return True
        time.sleep(.05)
    return False

# First start: the language, then the settings with the hint about the key.
t = time.time(); a = run(app); ok(wait(window, 30), f"first window after {time.time() - t:.1f} s"); time.sleep(1); shot("1-welcome")
sh("xdotool", "key", "Return"); time.sleep(1.5); ok(json.load(open(home + "/.config/PadDeck/settings.json"))["Language"] == "Uz", "in the language of the system"); shot("2-key-hint"); ok(len(window()) == 1, "then the settings"); sh("xdotool", "key", "Return"); time.sleep(.6); shot("3-settings")
ok(json.load(open(home + "/.config/PadDeck/settings.json"))["KeyTipShown"], "the hint is shown once")
sh(app, "--quit"); ok(wait(lambda: a.poll() is not None, 4) and a.returncode == 0, "it quits when asked")

# An app that keeps talking: it must not be tied to PadDeck in any way.
os.makedirs(home + "/.local/share/applications", exist_ok=True); open(home + "/talker.sh", "w").write(f"while echo hello; do date +%s%N > {home}/talker; sleep .1; done; echo broken > {home}/talker-broken\n")
open(home + "/.local/share/applications/talker.desktop", "w").write(f"[Desktop Entry]\nType=Application\nName=Notes\nExec=/bin/sh {home}/talker.sh\n")
def talking(): f = home + "/talker"; return os.path.exists(f) and time.time() - os.path.getmtime(f) < .6
settings(Language=lang, KeyTipShown=True, Buttons=[dict(Kind="OpenApp", Value="talker.desktop", Name="Notes"), dict(Kind="Snip"), dict(Kind="Desktop"), dict(Kind="PlayPause"), dict(Kind="Mute")])
sh("pactl", "set-sink-volume", "@DEFAULT_SINK@", "50%")
a = run(app, "--background"); ok(wait(lambda: any(d.name == "PadDeck external keyboard" for d in devices())), "in the background it takes the keyboard"); time.sleep(1.2); ok(not window(), "and opens no window")
v = next(d for d in devices() if d.name == "PadDeck external keyboard"); v.grab()
def keys(t=.2):
    o, end = [], time.time() + t
    while (l := end - time.time()) > 0:
        if select.select([v], [], [], l)[0]: o += [e.KEY[x.code] if isinstance(e.KEY[x.code], str) else e.KEY[x.code][0] for x in v.read() if x.type == e.EV_KEY and x.value == 1]
    return o
time.sleep(.6)
t = time.time(); hold(1); ok(wait(panel, 2), f"the panel is there {1000 * (time.time() - t):.0f} ms after the key went down (140 is the hold)"); time.sleep(.3); shot("4-panel")
swipe(*[(.95, .4 + i * .01) for i in range(21)]); time.sleep(.2); shot("5-volume"); lift(); time.sleep(.3); ok(60 <= volume() <= 78, f"volume follows the finger: 50 -> {volume()}")
swipe(*[(.05, .6 - i * .01) for i in range(21)]); time.sleep(.2); lift(); ok(200 < bright() < 420, f"brightness follows the finger: 500 -> {bright()}")
keys(.05); swipe(*[(.3 + i * .02, .1) for i in range(16)]); lift(); k = keys(); ok(k.count("KEY_RIGHT") >= 3 and set(k) == {"KEY_RIGHT"}, f"video strip sends {len(k)} arrows")
swipe((.5, .9), (.5, .91)); time.sleep(.15); shot("6-buttons"); lift(); ok(keys() == ["KEY_LEFTMETA", "KEY_D"], "the middle button shows the desktop")
swipe(*[(.5 + .11 * math.cos(math.pi / 2 - i / 38 * 2 * math.pi), .49 + .18 * math.sin(math.pi / 2 - i / 38 * 2 * math.pi)) for i in range(40)]); time.sleep(.1); shot("7-circle"); lift(); ok(keys() == ["KEY_LEFTMETA"], "a circle shows all windows"); shot("8-result")
swipe((.8, .9), (.8, .91)); lift(); time.sleep(.6); ok(sh("pactl", "get-sink-mute", "@DEFAULT_SINK@").endswith("yes"), "mute"); swipe((.8, .9), (.8, .91)); lift(); time.sleep(.6); ok(sh("pactl", "get-sink-mute", "@DEFAULT_SINK@").endswith("no"), "and unmute")
swipe((.2, .9), (.2, .91)); lift(); ok(wait(talking, 4), "a button opens an app"); time.sleep(.5); shot("8b-opened")
hold(0); ok(wait(lambda: not panel(), 2), "letting go closes it")
for _ in range(20): hold(1); time.sleep(.01 + _ % 5 * .045); hold(0); time.sleep(_ % 3 * .03)
time.sleep(.8); ok(not panel() and a.poll() is None, "20 fast presses leave nothing behind")
time.sleep(3)
rss = int(next(l for l in open(f"/proc/{a.pid}/status") if l.startswith("VmRSS")).split()[1]) // 1024
c0 = sum(map(int, open(f"/proc/{a.pid}/stat").read().rsplit(")", 1)[1].split()[11:13])); time.sleep(3); c1 = sum(map(int, open(f"/proc/{a.pid}/stat").read().rsplit(")", 1)[1].split()[11:13]))
print(f"       memory {rss} MB, idle processor {(c1 - c0) / 3:.1f} %"); ok((c1 - c0) / 3 < 3, "idle costs nothing")
sh(app); ok(wait(window, 4), "starting it again shows the settings"); time.sleep(1); shot("9-settings")
w = window()[0]; sh("xdotool", "windowmove", w, "20", "20"); time.sleep(.3); g = dict(l.split("=") for l in sh("xdotool", "getwindowgeometry", "--shell", w).split("\n")); X, Y = int(g["X"]), int(g["Y"])
for i, n in enumerate(["design", "zones", "buttons", "shapes", "support"]):
    sh("xdotool", "mousemove", str(X + 90), str(Y + 98 + i * 39), "click", "1"); time.sleep(1.2); sh("import", "-window", w, f"{out}/page-{n}.png")
sh(app, "--quit"); ok(wait(lambda: a.poll() is not None, 4), "and quits")
time.sleep(.5); ok(talking() and not os.path.exists(home + "/talker-broken"), "the opened app lives on"); sh("pkill", "-f", home + "/talker.sh")
log = home + "/.config/PadDeck/errors.log"; ok(not os.path.exists(log), "no errors were logged" + (": " + open(log).read()[:1500] if os.path.exists(log) else ""))
if fails: print(open(home + "/log").read()[-1500:])
for p in procs[::-1]: p.terminate()
print("ALL PASSED" if not fails else f"{fails} FAILED", flush=True); atexit._run_exitfuncs(); os._exit(bool(fails))
