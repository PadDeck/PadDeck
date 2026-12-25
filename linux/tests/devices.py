"""What the system makes of our virtual keyboards: programs without rights must not be able to read what is typed.   devices.py <paddeckd>"""
import atexit, os, socket, stat, subprocess, sys, time
from evdev import AbsInfo, InputDevice, UInput, ecodes as e, list_devices
A = lambda m: AbsInfo(0, 0, m, 0, 0, 30)
kbd = UInput({e.EV_KEY: list(range(1, 200))}, name="Test keyboard", bustype=0x11)
pad = UInput({e.EV_KEY: [e.BTN_LEFT, e.BTN_TOUCH, e.BTN_TOOL_FINGER], e.EV_ABS: [(e.ABS_X, A(3250)), (e.ABS_Y, A(2000)), (e.ABS_MT_SLOT, A(4)), (e.ABS_MT_TRACKING_ID, A(65535)), (e.ABS_MT_POSITION_X, A(3250)), (e.ABS_MT_POSITION_Y, A(2000))]}, name="Test Touchpad")
p = subprocess.Popen([sys.argv[1], "--any-user", "--socket", "/tmp/devices.sock"]); time.sleep(.6); fails = seen = 0
try:
    s = socket.socket(socket.AF_UNIX); s.connect("/tmp/devices.sock"); s.sendall(b"on 29\n"); time.sleep(1)
    subprocess.run(["udevadm", "settle"]); time.sleep(.5)
    for q in list_devices():
        d = InputDevice(q)
        if "keyboard" not in d.name or not d.name.startswith("PadDeck"): continue
        seen += 1; o = subprocess.run(["udevadm", "info", "-q", "property", "-n", q], capture_output=True, text=True).stdout.split("\n"); m = os.stat(q).st_mode
        good = "ID_INPUT_KEYBOARD=1" in o and not any("JOYSTICK" in l or "uaccess" in l for l in o) and not m & stat.S_IROTH
        fails += not good; print("  ok  " if good else "  FAIL", d.name, oct(m & 0o777), [l for l in o if l.startswith(("ID_INPUT", "TAGS"))])
finally: p.terminate()
if seen != 2: print("  FAIL", seen, "virtual keyboards"); fails += 1
print("ALL PASSED" if not fails else f"{fails} FAILED", flush=True); atexit._run_exitfuncs(); os._exit(bool(fails))
