"""The input service against a pretend keyboard and touchpad made with uinput. Run as root: service.py <paddeckd>"""
import os, select, socket, subprocess, sys, time
from evdev import AbsInfo, InputDevice, UInput, ecodes as e, list_devices

fails = 0
def ok(c, what):
    global fails
    fails += not c
    print("  ok  " if c else "  FAIL", what)

SOCK = "/tmp/paddeck-test.sock"
kbd = UInput({e.EV_KEY: list(range(1, 200)), e.EV_LED: [0, 1, 2]}, name="Test keyboard")
A = lambda mx, res=0: AbsInfo(0, 0, mx, 0, 0, res)
pad = UInput({e.EV_KEY: [e.BTN_LEFT, e.BTN_TOUCH, e.BTN_TOOL_FINGER, e.BTN_TOOL_DOUBLETAP],
              e.EV_ABS: [(e.ABS_X, A(3000, 30)), (e.ABS_Y, A(2000, 30)), (e.ABS_MT_SLOT, A(4)), (e.ABS_MT_TRACKING_ID, A(65535)),
                         (e.ABS_MT_POSITION_X, A(3000, 30)), (e.ABS_MT_POSITION_Y, A(2000, 30))]}, name="Test Touchpad", input_props=[e.INPUT_PROP_POINTER])
mouse = UInput({e.EV_KEY: [e.BTN_LEFT, e.BTN_RIGHT], e.EV_REL: [e.REL_X, e.REL_Y, e.REL_WHEEL]}, name="Test Mouse")
time.sleep(.3)
srv = subprocess.Popen([sys.argv[1], "--any-user", "--socket", SOCK])
time.sleep(.3)

class App:
    def __init__(s): s.s = socket.socket(socket.AF_UNIX); s.s.connect(SOCK); s.b = ""
    def send(s, t): s.s.sendall((t + "\n").encode())
    def read(s, t=.25):
        end = time.time() + t
        while (left := end - time.time()) > 0:
            if select.select([s.s], [], [], left)[0]:
                d = s.s.recv(65536)
                if not d: break
                s.b += d.decode()
        l = s.b.split("\n"); s.b = l.pop(); return l
def find(name): return next((InputDevice(p) for p in list_devices() if InputDevice(p).name == name), None)
def drain(d, t=.15):
    o, end = [], time.time() + t
    while (left := end - time.time()) > 0:
        if select.select([d], [], [], left)[0]:
            try: o += [(x.type, x.code, x.value) for x in d.read()]
            except BlockingIOError: pass
    return o
keys = lambda d, t=.15: [(e.KEY[c] if isinstance(e.KEY[c], str) else e.KEY[c][0], v) for ty, c, v in drain(d, t) if ty == e.EV_KEY and v != 2]
def key(c, v): kbd.write(e.EV_KEY, c, v); kbd.syn()
nid = 100
def finger(x=None, y=None, new=False, up=False, slot=0):
    global nid
    pad.write(e.EV_ABS, e.ABS_MT_SLOT, slot)
    if new: nid += 1; pad.write(e.EV_ABS, e.ABS_MT_TRACKING_ID, nid)
    if up: pad.write(e.EV_ABS, e.ABS_MT_TRACKING_ID, -1)
    else: pad.write(e.EV_ABS, e.ABS_MT_POSITION_X, x); pad.write(e.EV_ABS, e.ABS_MT_POSITION_Y, y)
    if slot == 0: pad.write(e.EV_KEY, e.BTN_TOUCH, 0 if up else 1); pad.write(e.EV_KEY, e.BTN_TOOL_FINGER, 0 if up else 1)
    pad.syn(); time.sleep(.012)
RC, C = e.KEY_RIGHTCTRL, e.KEY_C

desk_k, desk_p = InputDevice(kbd.device.path), InputDevice(pad.device.path)
key(C, 1); key(C, 0)
ok(len(keys(desk_k)) == 2, "without the app the keyboard is left alone")
a = App()
hello = a.read()
ok("pad 1 1500" in hello and "kbd 1" in hello, f"devices are found {hello}")
b = App(); ok(b.read(.2) == [] , "a second program gets nothing"); b.s.close()
a.send(f"on {RC}")
key(e.KEY_LEFTSHIFT, 1); time.sleep(1); key(C, 1); key(C, 0)
ok(len(keys(desk_k)) >= 3, "a keyboard with a key held is not taken")
key(e.KEY_LEFTSHIFT, 0); time.sleep(.6); drain(desk_k)
v = find("PadDeck virtual keyboard"); ok(v is not None, "virtual keyboard exists")
v.grab()  # nothing typed here reaches a real desktop

key(C, 1); key(C, 0)
ok(keys(v) == [("KEY_C", 1), ("KEY_C", 0)], "typing passes through"); ok(keys(desk_k) == [], "and only once")
t0 = time.perf_counter(); lat = []
for _ in range(200):
    t = time.perf_counter(); key(C, 1); select.select([v], [], [], 1); lat.append(time.perf_counter() - t); drain(v, .001); key(C, 0); select.select([v], [], [], 1); drain(v, .001)
lat.sort(); ok(lat[197] < .005, f"delay added to typing: median {lat[100]*1e3:.2f} ms, 99% {lat[197]*1e3:.2f} ms")

key(RC, 1); time.sleep(.05); key(RC, 0)
ok(keys(v) == [("KEY_RIGHTCTRL", 1), ("KEY_RIGHTCTRL", 0)], "a quick tap is still Ctrl"); ok("open" not in a.read(.1), "and opens nothing")
key(RC, 1); time.sleep(.03); key(C, 1); key(C, 0); key(RC, 0)
ok(keys(v) == [("KEY_RIGHTCTRL", 1), ("KEY_C", 1), ("KEY_C", 0), ("KEY_RIGHTCTRL", 0)], "Ctrl+C keeps its order")
key(e.KEY_LEFTSHIFT, 1); key(RC, 1); time.sleep(.3); key(RC, 0); key(e.KEY_LEFTSHIFT, 0)
ok("open" not in a.read(.1), "Shift+Ctrl does not open"); drain(v)

key(RC, 1); m = a.read(.3); ok(m == ["open"], f"holding opens {m}"); ok(keys(v) == [], "the desktop does not see the held key")
drain(desk_p); finger(1500, 1000, new=True); finger(1500, 500)
m = a.read(.1); ok(len(m) == 2 and m[0].endswith("0.5000 0.5000") and m[1].endswith("0.5000 0.2500"), f"finger positions arrive {m}")
ok(drain(desk_p) == [], "the pointer stands still")
finger(600, 700, new=True, slot=1); m = a.read(.1); ok(len(m) == 1 and len(m[0].split()) == 8, f"two fingers {m}")
finger(up=True, slot=1); finger(up=True); m = a.read(.1); ok(m and m[-1].split()[0] == "t" and len(m[-1].split()) == 2, f"lifting arrives {m}")
a.send("press left"); ok(keys(v) == [("KEY_LEFT", 1), ("KEY_LEFT", 0)], "an arrow is sent without Ctrl")
a.send("press desktop"); ok(keys(v) == [("KEY_LEFTMETA", 1), ("KEY_D", 1), ("KEY_D", 0), ("KEY_LEFTMETA", 0)], "Super+D")
a.send("press rm -rf"); a.send("press a"); ok(keys(v) == [], "anything else is refused")
key(RC, 0); ok(a.read(.15) == ["close"], "letting go closes"); ok(keys(v) == [], "without a stray Ctrl")
drain(desk_p); finger(1000, 1000, new=True); finger(up=True); ok(len(drain(desk_p)) > 4, "the pointer works again")

finger(1500, 1000, new=True); drain(desk_p); key(RC, 1); m = a.read(.3)
seen = drain(desk_p); ok((e.EV_ABS, e.ABS_MT_TRACKING_ID, -1) in seen and (e.EV_KEY, e.BTN_TOUCH, 0) in seen, "the desktop sees a resting finger lift")
finger(1500, 900, new=True); finger(1500, 300); m = a.read(.1); ok(all(len(x.split()) == 2 for x in m), f"a finger that was already there starts nothing {m}")
finger(up=True); a.read(.1); finger(300, 300, new=True); m = a.read(.1); ok(m and len(m[-1].split()) == 5, "after lifting it counts")
drain(desk_p); key(RC, 0); a.read(.1); finger(up=True); drain(desk_p); finger(900, 900, new=True); ok((e.EV_KEY, e.BTN_TOUCH, 1) in drain(desk_p), "a finger held across the close is not stuck"); finger(up=True)

key(RC, 1); a.read(.25); key(e.KEY_ESC, 1); key(e.KEY_ESC, 0); ok(a.read(.1) == ["close"] and keys(v) == [], "Esc cancels and is not passed on"); key(RC, 0); ok(keys(v) == [], "nothing after that")
key(RC, 1); a.read(.25); key(C, 1); key(C, 0); key(RC, 0); ok(keys(v) == [("KEY_RIGHTCTRL", 1), ("KEY_C", 1), ("KEY_C", 0), ("KEY_RIGHTCTRL", 0)], "a slow Ctrl+C still works"); ok(a.read(.1) == ["close"], "and closes the panel")
def move(c, n): mouse.write(e.EV_REL, c, n); mouse.syn(); time.sleep(.02)
key(RC, 1); a.read(.25); move(e.REL_X, 3); ok(a.read(.1) == [] and keys(v) == [], "a nudge of the mouse changes nothing")
for _ in range(6): move(e.REL_X, 5)
q = (a.read(.1), keys(v)); ok(q == (["close"], [("KEY_RIGHTCTRL", 1)]), f"a mouse in use gets its Ctrl back {q}"); key(RC, 0); ok(keys(v) == [("KEY_RIGHTCTRL", 0)], "until the key is let go")
key(RC, 1); a.read(.25); move(e.REL_WHEEL, 1); q = (a.read(.1), keys(v)); ok(q == (["close"], [("KEY_RIGHTCTRL", 1)]), f"Ctrl+wheel zooms {q}"); key(RC, 0); drain(v)
key(RC, 1); a.read(.25); mouse.write(e.EV_KEY, e.BTN_LEFT, 1); mouse.syn(); ok(a.read(.1) == ["close"] and keys(v) == [("KEY_RIGHTCTRL", 1)], "Ctrl+click"); mouse.write(e.EV_KEY, e.BTN_LEFT, 0); mouse.syn(); key(RC, 0); drain(v)
v.write(e.EV_LED, e.LED_CAPSL, 1); time.sleep(.1); ok(e.LED_CAPSL in InputDevice(kbd.device.path).leds(), "the Caps Lock light works")

a.send(f"on {e.KEY_CAPSLOCK}"); time.sleep(.1); key(RC, 1); time.sleep(.25); key(RC, 0); ok("open" not in a.read(.1), "another key can be chosen"); drain(v)
key(e.KEY_CAPSLOCK, 1); ok(a.read(.3) == ["open"], "and opens"); key(e.KEY_CAPSLOCK, 0); a.read(.1)
a.send(f"on {e.KEY_A}"); time.sleep(.1); key(e.KEY_A, 1); time.sleep(.25); ok("open" not in a.read(.1), "a letter cannot become the key"); key(e.KEY_A, 0)

a.send(f"on {RC}"); time.sleep(.1); key(RC, 1); a.read(.25); drain(desk_k); a.s.close(); time.sleep(.2); key(RC, 0); key(C, 1); key(C, 0)
ok(("KEY_C", 1) in keys(desk_k), "when the app dies the keyboard is free at once"); ok(find("PadDeck virtual keyboard") is None, "the virtual keyboard is gone")
finger(700, 700, new=True); ok(len(drain(desk_p)) > 2, "and so is the touchpad"); finger(up=True)
a = App(); a.read(.1); a.send(f"on {RC}"); time.sleep(1.4); srv.kill(); srv.wait(); time.sleep(.1); drain(desk_k); key(C, 1); key(C, 0); ok(len(keys(desk_k)) == 2, "a killed service frees the keyboard too")
srv = subprocess.Popen([sys.argv[1], "--any-user", "--socket", SOCK]); time.sleep(.3); a = App(); a.read(.1); a.send(f"on {RC}"); time.sleep(1.4)
kbd2 = UInput({e.EV_KEY: list(range(1, 200))}, name="Second keyboard"); m = a.read(.6); ok("kbd 2" in m, f"a plugged-in keyboard is noticed {m}")
kbd2.close(); m = a.read(.4); ok("kbd 1" in m, "and an unplugged one")
for c in (e.KEY_BACKSPACE, e.KEY_ESC, e.KEY_ENTER): key(c, 1)
try: srv.wait(2); ok(srv.returncode == 0, "Backspace+Esc+Enter stops the service")
except subprocess.TimeoutExpired: ok(False, "Backspace+Esc+Enter stops the service"); srv.kill()
for c in (e.KEY_BACKSPACE, e.KEY_ESC, e.KEY_ENTER): key(c, 0)
print("ALL PASSED" if not fails else f"{fails} FAILED"); sys.exit(bool(fails))
