"""Random typing, fingers, mice, unplugging and rude clients against the service. After every round nothing may stay pressed,
every ordinary key has to come through, and the service has to be alive.   storm.py <paddeckd> [seconds] [seed]"""
import os, random, select, signal, socket, subprocess, sys, threading, time
from evdev import AbsInfo, InputDevice, UInput, ecodes as e, list_devices
bin_, secs, seed = sys.argv[1], float(sys.argv[2]) if len(sys.argv) > 2 else 40, int(sys.argv[3]) if len(sys.argv) > 3 else int(time.time())
R = random.Random(seed); SOCK = f"/tmp/storm-{os.getpid()}.sock"; err = open(f"/tmp/storm-{os.getpid()}.log", "w+"); fails = []; TAG = f"Storm {os.getpid()} "
def bad(m): fails.append(m); print("  FAIL", m, flush=True)
A = lambda lo, hi, res=30: AbsInfo(0, lo, hi, 0, 0, res)
def kb(n="keyboard", bus=0x11): return UInput({e.EV_KEY: list(range(1, 240)), e.EV_LED: [0, 1, 2]}, name=TAG + n, bustype=bus)
def pad(x=(0, 3250), y=(0, 2000), slots=4, props=(e.INPUT_PROP_POINTER,), res=30, keys=(e.BTN_LEFT, e.BTN_TOUCH, e.BTN_TOOL_FINGER)):
    return UInput({e.EV_KEY: list(keys), e.EV_ABS: [(e.ABS_X, A(*x, res)), (e.ABS_Y, A(*y, res)), (e.ABS_MT_SLOT, A(0, slots)), (e.ABS_MT_TRACKING_ID, A(0, 65535)), (e.ABS_MT_POSITION_X, A(*x, res)), (e.ABS_MT_POSITION_Y, A(*y, res))]}, name=TAG + "Touchpad", input_props=list(props))
def mouse(): return UInput({e.EV_KEY: [e.BTN_LEFT, e.BTN_RIGHT, e.BTN_MIDDLE], e.EV_REL: [e.REL_X, e.REL_Y, e.REL_WHEEL]}, name=TAG + "mouse")
def start(): return subprocess.Popen([bin_, "--any-user", "--socket", SOCK], stderr=err)
class App:
    def __init__(s): s.s = socket.socket(socket.AF_UNIX); s.s.connect(SOCK); s.s.settimeout(.5); s.log = b""
    def say(s, t):
        try: s.s.sendall(t if isinstance(t, bytes) else t.encode()); return True
        except OSError: return False
    def read(s, t=.05):
        end = time.time() + t
        while (l := end - time.time()) > 0 and select.select([s.s], [], [], l)[0]:
            try: b = s.s.recv(65536)
            except OSError: break
            if not b: break
            s.log += b
        r, s.log = s.log, b""; return r.decode(errors="replace").split("\n")
def virtual(name="PadDeck virtual keyboard"):
    end = time.time() + 3
    while time.time() < end:
        for p in list_devices():
            try:
                d = InputDevice(p)
                if d.name == name: return d
            except OSError: pass
        time.sleep(.05)
class Desktop(threading.Thread):
    """Reads the virtual keyboard all the time, as a desktop does: its queue in the kernel is short."""
    def __init__(s, d, got): super().__init__(daemon=True); s.d = d; s.got = got; s.drops = 0; s.start()
    def run(s):
        try:
            while select.select([s.d], [], [])[0]:
                q = list(s.d.read()); s.got += [x.code for x in q if x.type == e.EV_KEY and x.value == 1]; s.drops += sum(x.type == e.EV_SYN and x.code == e.SYN_DROPPED for x in q)
        except (OSError, ValueError): pass
def key(d, c, v): d.write(e.EV_KEY, c, v); d.syn()

# Shapes of touchpads that exist, and things that are not touchpads
import atexit; atexit.register(lambda: srv.kill())
print(f"seed {seed}"); srv = start(); time.sleep(.3)
for what, make, want in [("minimum above zero (Synaptics)", lambda: pad((1472, 5472), (1408, 4448), 1), 1), ("negative range (Apple)", lambda: pad((-3678, 3934), (-2478, 2587), 15), 1), ("no resolution given", lambda: pad(res=0), 1),
        ("forty slots", lambda: pad(slots=39), 1), ("touchscreen", lambda: pad(props=(e.INPUT_PROP_DIRECT,)), 0), ("pen tablet without fingers", lambda: pad(keys=(e.BTN_TOUCH, e.BTN_TOOL_PEN)), 0), ("two touchpads", lambda: (pad(), pad()), 2)]:
    d = make(); time.sleep(.35); a = App(); a.say("watch 1\n"); r = [l for l in a.read(.2) if l.startswith("pad")]
    n = int(r[0].split()[1]) if r else -1; asp = int(r[0].split()[2]) if r else 0
    ok = n == want and (not want or 1000 < asp < 2300)
    if want == 1:
        x, y = (dict(d.capabilities()[e.EV_ABS])[q] for q in (e.ABS_MT_POSITION_X, e.ABS_MT_POSITION_Y))
        d.write(e.EV_ABS, e.ABS_MT_TRACKING_ID, 5); d.write(e.EV_ABS, e.ABS_MT_POSITION_X, x.max); d.write(e.EV_ABS, e.ABS_MT_POSITION_Y, (y.min + y.max) // 2); d.syn()
        t = [l for l in a.read(.15) if l.startswith("t ")]; f = t[-1].split() if t else []; ok &= len(f) == 5 and float(f[3]) > .99 and .49 < float(f[4]) < .51
        for s in range(dict(d.capabilities()[e.EV_ABS])[e.ABS_MT_SLOT].max + 1): d.write(e.EV_ABS, e.ABS_MT_SLOT, s); d.write(e.EV_ABS, e.ABS_MT_TRACKING_ID, 100 + s); d.write(e.EV_ABS, e.ABS_MT_POSITION_X, x.min + s)
        d.syn(); end_ = [l for l in a.read(.15) if l.startswith("t ")]; ok &= bool(end_)
        if not ok: print("      ", what, x, y, t, end_)
    print("  ok  " if ok else "  FAIL", what, r, flush=True); ok or fails.append(what); a.s.close()
    for q in d if isinstance(d, tuple) else (d,): q.close()
    time.sleep(.15)

end = time.time() + secs; rounds = sent = 0
while time.time() < end and len(fails) < 6:
    rounds += 1; ks = [kb("keyboard a"), kb("keyboard b", 3)]; p = pad(); m = mouse(); time.sleep(.3); a = App()
    trig = R.choice([97, 29, 100, 54, 58]); a.say(f"on {trig}\n"); v = virtual()
    if not v: bad("no virtual keyboard"); break
    v2 = virtual("PadDeck external keyboard"); v.grab(); v2.grab(); desk = Desktop(v, []); Desktop(v2, desk.got); time.sleep(1.5); held = {}; order = []; tid = 0; plain = [30, 31, 32, 48, 57, 105, 106, 140, 183]; gone = False
    for _ in range(R.randint(30, 160)):
        x = R.random(); k = R.randrange(len(ks))
        if x < .40:
            c = R.choice(plain); 
            if (k, c) in held: key(ks[k], c, 0); del held[k, c]
            elif not any(c == q for _, q in held): key(ks[k], c, 1); held[k, c] = 1; order.append(c)
        elif x < .62:
            c = trig
            if (k, c) in held: key(ks[k], c, 0); del held[k, c]
            elif not any(c == q for _, q in held): key(ks[k], c, 1); held[k, c] = 1
        elif x < .66: key(ks[0], 1, 1); key(ks[0], 1, 0)
        elif x < .85:
            tid += 1; p.write(e.EV_ABS, e.ABS_MT_SLOT, R.randrange(5)); p.write(e.EV_ABS, e.ABS_MT_TRACKING_ID, R.choice([-1, tid])); p.write(e.EV_ABS, e.ABS_MT_POSITION_X, R.randrange(3250)); p.syn()
        elif x < .90: m.write(e.EV_REL, e.REL_X, R.randint(-9, 9)); m.syn()
        elif x < .92: key(m, e.BTN_LEFT, 1); key(m, e.BTN_LEFT, 0)
        elif x < .95: a.say(R.choice(["press left\n", "press nonsense\n", "bright 99999999999999\n", "watch 1\n", "watch 0\n", "on 30\n", "\n\n\n", "on", " 97\n", b"\xff\x00\xfe\n", "press " + "a" * 200 + "\n"]))
        else: time.sleep(R.choice([.01, .05, .16]))
        if R.random() < .3: time.sleep(R.random() * .01)
    how = R.choice(["release", "release", "release", "app dies", "unplug", "service killed", "off", "rude"])
    if how == "unplug": ks[1].close(); ks = ks[:1]; held = {q: 1 for q in held if q[0] == 0}; time.sleep(.2)
    if how == "app dies": a.s.close(); time.sleep(.1)
    if how == "off": a.say("\noff\n"); time.sleep(.1)
    if how == "rude": a.say(b"x" * 5000); time.sleep(.1)
    if how == "service killed": srv.send_signal(signal.SIGKILL); srv.wait(); time.sleep(.1)
    for (k, c) in list(held): key(ks[k], c, 0)
    time.sleep(.12)
    if how in ("release", "unplug"):
        try: left = v.active_keys() + v2.active_keys()
        except OSError as x: left = []; bad(f"virtual keyboard vanished after {how}: {x}")
        if left: bad(f"round {rounds} ({how}, trigger {trig}): still pressed {left}")
        if how == "release":
            # Two keyboards used in the same instant may swap places, but nothing may be missing and one keyboard keeps its order.
            left = list(desk.got); lost = []
            for c in order:
                if c in left: left.remove(c)
                else: lost.append(c)
            if lost: bad(f"round {rounds}: lost {lost} of {order}: {desk.got}")
        # the keyboard still types
        n0 = len(desk.got); key(ks[0], 30, 1); key(ks[0], 30, 0); time.sleep(.05)
        again = desk.got[n0:]
        if 30 not in again: bad(f"round {rounds}: dead keyboard after {how}")
    else:
        try: ks[0].device.grab(); ks[0].device.ungrab()   # free again: nobody else holds it
        except OSError as x: bad(f"round {rounds}: keyboard still held after {how}: {x}")
    try: a.s.close()
    except OSError: pass
    if srv.poll() is not None:
        if how != "service killed": bad(f"the service ended with {srv.returncode} after {how}")
        srv = start(); time.sleep(.3)
    try: v.close(); v2.close()
    except OSError: pass
    for d in (*ks, p, m): d.close()
    time.sleep(.15)
srv.terminate(); rc = srv.wait(timeout=5); err.seek(0); t = err.read()
if "Sanitizer" in t or "runtime error" in t: bad("memory error"); print(t[:3000])
if rc != 0: bad(f"exit code {rc}"); print(t[-1500:])
print(f"{rounds} rounds", "ALL PASSED" if not fails else f"{len(fails)} FAILED", flush=True); atexit._run_exitfuncs(); os._exit(bool(fails))
