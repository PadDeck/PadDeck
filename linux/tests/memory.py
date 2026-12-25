"""Opens the panel hundreds of times and leaves the settings open: memory must level off.   memory.py <paddeckd> <paddeck> <folder>"""
import atexit, os, sys
src = open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "desktop.py")).read()
exec(src[:src.index("# First start")])
# Collect garbage often, on every processor alike: what still grows then is a real leak.
os.environ["DOTNET_GCgen0size"] = "0x400000"
def files(): return len(os.listdir(f"/proc/{a.pid}/fd"))
def rss(): return int(next(l for l in open(f"/proc/{a.pid}/status") if l.startswith("VmRSS")).split()[1]) // 1024
def many(n):
    for i in range(n):
        hold(1); time.sleep(.17); swipe(*[(.95, .3 + (i % 5) * .02 + q * .02) for q in range(8)]); lift_fast(); hold(0); time.sleep(.02)
def lift_fast(): pad.write(e.EV_ABS, e.ABS_MT_TRACKING_ID, -1); pad.write(e.EV_KEY, e.BTN_TOUCH, 0); pad.write(e.EV_KEY, e.BTN_TOOL_FINGER, 0); pad.syn(); time.sleep(.01)
settings(Language="Uz", KeyTipShown=True, Style="Tomchi"); a = run(app, "--background"); time.sleep(3.5); s0 = rss(); f0 = files(); m = []; f = []
for _ in range(6): many(int(os.environ.get('N', 60))); m.append(rss()); f.append(files())
print(f"panel: {s0} MB at the start, then after every group of openings {m}")
# The first openings only warm the program up.
ok(m[-1] - m[2] < 25, f"{6 * int(os.environ.get('N', 60))} openings")
print(f"open files: {f0}, then {f}"); ok(max(f) - f0 < 15, "nothing is left open")
sh(app); time.sleep(1.5); n = []
for _ in range(5):
    for i in range(25): swipe(*[(.2 + q * .05, .5) for q in range(10)]); lift_fast()
    n.append(rss())
print(f"settings with a finger on the touchpad: {n}"); ok(n[-1] - n[1] < 40, "the live picture in the settings")
sh(app, "--quit")
for p in procs[::-1]: p.terminate()
print("ALL PASSED" if not fails else f"{fails} FAILED", flush=True); atexit._run_exitfuncs(); os._exit(bool(fails))
