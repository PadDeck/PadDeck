"""Speaks a sentence into paddeck-voice and looks for words in what comes back.
try.py <paddeck-voice> <folder for models> <model file> <language> <recording.wav, 16 kHz mono 16 bit> <word> [<word>...]
Several languages of this model (en,ru): it has to find out by itself that the first one is spoken."""
import gzip, hashlib, json, os, re, struct, subprocess, sys, time, urllib.request, wave
helper, folder, model, lang, wav, *words = sys.argv[1:]
here = os.path.dirname(os.path.abspath(__file__)); os.makedirs(folder, exist_ok=True)
source = "".join(open(os.path.join(here, "../windows/src/PadDraw", f), encoding="utf-8").read() for f in ("VoiceModels.cs", "Speech.cs"))  # the same lists the app uses
base = re.search(r'Base = "(https://[^"]+)"', source)[1]
def get(name):
    path = os.path.join(folder, name)
    if not os.path.exists(path):
        gz = urllib.request.urlopen(base + name + ".gz", timeout=120).read(); want = re.search('"' + re.escape(name.removesuffix(".tzf")) + r'", "([0-9a-f]{64})"', source)[1]
        assert hashlib.sha256(gz).hexdigest() == want, name + " is not the file we know"
        open(path, "wb").write(gzip.decompress(gz))
    return path
many = lang.split(","); files = [get(model), get("silero_vad.onnx"), lang]
if len(many) > 1: files = ["--auto", files[1], get("tinylid.bin"), *(f"{x}={files[0]}" for x in many)]
w = wave.open(wav); assert (w.getframerate(), w.getnchannels(), w.getsampwidth()) == (16000, 1, 2), w.getparams()
pcm = struct.unpack(f"<{w.getnframes()}h", w.readframes(w.getnframes())); data = struct.pack(f"<{len(pcm)}f", *(x / 32768 for x in pcm))
t = time.time(); p = subprocess.run([helper, *files], input=data, capture_output=True, timeout=300); took = time.time() - t
events = [ev for l in p.stdout.decode("utf-8").splitlines() for ev in json.loads(l)]; heard = [ev["lang"] for ev in events if ev["type"] == "lang"]
said = " ".join(x["text"] for ev in events if ev["type"] == "commit" for x in ev["words"])
missing = [x for x in words if x.lower() not in said.lower()]
print(f"{lang}: {len(pcm) / 16000:.1f} s of speech in {took:.1f} s: {said}")
if p.returncode or missing or heard != many[:1] * (len(many) > 1): print(f"FAIL code {p.returncode}, missing {missing}, heard {heard}", p.stderr.decode(errors="replace")[:500]); sys.exit(1)
