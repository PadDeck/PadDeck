"""Speaks a sentence into paddeck-voice and looks for words in what comes back.
try.py <paddeck-voice> <folder for models> <model file> <language> <recording.wav, 16 kHz mono 16 bit> <word> [<word>...]"""
import gzip, hashlib, json, os, re, struct, subprocess, sys, time, urllib.request, wave
helper, folder, model, lang, wav, *words = sys.argv[1:]
here = os.path.dirname(os.path.abspath(__file__)); os.makedirs(folder, exist_ok=True)
source = open(os.path.join(here, "../windows/src/PadDraw/VoiceModels.cs"), encoding="utf-8").read()  # the same list the app uses
base = re.search(r'Base = "(https://[^"]+)"', source)[1]
def get(name):
    path = os.path.join(folder, name)
    if not os.path.exists(path):
        gz = urllib.request.urlopen(base + name + ".gz", timeout=120).read(); want = re.search(re.escape(name) + r'", "([0-9a-f]{64})"', source)[1]
        assert hashlib.sha256(gz).hexdigest() == want, name + " is not the file we know"
        open(path, "wb").write(gzip.decompress(gz))
    return path
files = [get(model), get("silero_vad.onnx")]
w = wave.open(wav); assert (w.getframerate(), w.getnchannels(), w.getsampwidth()) == (16000, 1, 2), w.getparams()
pcm = struct.unpack(f"<{w.getnframes()}h", w.readframes(w.getnframes())); data = struct.pack(f"<{len(pcm)}f", *(x / 32768 for x in pcm))
t = time.time(); p = subprocess.run([helper, *files, lang], input=data, capture_output=True, timeout=300); took = time.time() - t
said = " ".join(x["text"] for l in p.stdout.decode("utf-8").splitlines() for ev in json.loads(l) if ev["type"] == "commit" for x in ev["words"])
missing = [x for x in words if x.lower() not in said.lower()]
print(f"{lang}: {len(pcm) / 16000:.1f} s of speech in {took:.1f} s: {said}")
if p.returncode or missing: print(f"FAIL code {p.returncode}, missing {missing}", p.stderr.decode(errors="replace")[:500]); sys.exit(1)
