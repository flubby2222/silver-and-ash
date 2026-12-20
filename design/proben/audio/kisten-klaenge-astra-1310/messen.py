"""Messung der geschriebenen Dateien einschließlich dekodierter AAC-Spuren."""
import re
import subprocess
import sys
from array import array
from math import log10, sqrt
from pathlib import Path

out = Path(__file__).resolve().parent
assets = out.parents[3]/"assets/audio"


def ff(*args):
    return subprocess.check_output(["ffmpeg", "-v", "error", *args])


def db(x):
    return 20*log10(max(x, 1e-6))


rows = ["# Messwerte", "",
        "Schwerpunkt des Betragsspektrums, über Hann-Fenster (2048 Samples, 50 % Überlappung) "
        "nach summiertem Spektralbetrag gewichtet. Ende umfasst die letzten 50 ms. "
        "−120 dBFS ist die Anzeigegrenze. Bei MP4 zählt die Bilddauer, AAC-Füllsamples entfallen.",
        "", "| Datei | s | Spitze dBFS | RMS dBFS | Schwerpunkt Hz | Ende dBFS | DC dBFS |",
        "|---|---:|---:|---:|---:|---:|---:|"]
r2 = sys.argv[1:] == ["2"]
report = out/"messwerte.md"
old = (report.read_text(encoding="utf8") if report.exists() else "").partition("## Runde 2")
if not r2 and "<!-- Ende Runde 5 -->" in old[0]:
    head, marker, _ = old[0].partition("<!-- Ende Runde 5 -->")
    rows[0] = head + marker
refs = [assets/"axt-treffer-hart.wav", assets/"armbrust-treffer-hart.wav"]
if r2:
    rows = [old[0].rstrip(), "", "## Runde 2", "",
            "Harmonisches a-Moll mit C5 (523,25 Hz), E5 (659,26 Hz), F5 (698,46 Hz), "
            "Gis5 (830,61 Hz) und A5 (880 Hz). Die Schlussklänge gewinnen durch "
            "gestimmtes Eisen an Höhen. In Runde 1 fiel der Schwerpunkt. "
            "Die Wirkung der Auflösung wurde nicht abgehört.", ""] + rows[-2:]
    refs = []
paths = [p for p in sorted(out.glob("*.wav")) + sorted((out/"clips").glob("*.mp4"))
         if not p.name.startswith(("r3", "r4", "r5-", "r6")) and not p.match("r5_*_b?.mp4")
         and p.name.startswith("r2") == r2]
centroids = []
for p in paths + refs:
    samples = array("h", ff("-i", p, "-f", "s16le", "-"))
    if p.suffix == ".mp4":
        durations = subprocess.check_output(["ffprobe", "-v", "error", "-show_entries",
            "stream=duration", "-of", "csv=p=0", p]).split()
        v, a = map(float, durations)
        assert abs(v-a)<.002 and len(samples)>=round(v*44100)
        samples = samples[:round(v*44100)]
    n = len(samples)
    stats = ff("-i", p, "-af", "aspectralstats,ametadata=print:file=-", "-f", "null", "-")
    weights = list(map(float, re.findall(rb"\.mean=([^\s]+)", stats)))
    centers = list(map(float, re.findall(rb"\.centroid=([^\s]+)", stats)))
    center = sum(w*c for w,c in zip(weights, centers) if w)/sum(weights)
    peak = db(max(map(abs, samples))/32768)
    rms = db(sqrt(sum(a*a for a in samples)/n)/32768)
    end = db(max(map(abs, samples[-2205:]))/32768)
    dc = db(abs(sum(samples))/n/32768)
    label = ("assets/audio/" if p.parent == assets else "") + p.name
    rows.append(f"| {label} | {n/44100:.3f} | {peak:.1f} | {rms:.1f} | {center:.0f} | {end:.1f} | {dc:.1f} |")
    print(rows[-1], flush=True)
    if p.name.startswith("r2-schlag"):
        centroids.append(center)
    if p in paths:
        assert peak < -7 and end <= -50 and dc < -85, p
        if p.suffix == ".wav":
            assert samples[0] == samples[-1] == 0
if r2:
    assert len(centroids) == 5 and all(a < b for a,b in zip(centroids, centroids[1:]))
    if "## Runde 3" in old[2]:
        rows.extend(["", "## Runde 3"+old[2].split("## Runde 3", 1)[1].rstrip()])
elif old[1]:
    rows.extend(["", old[1]+old[2].rstrip()])
report.write_bytes(("\n".join(rows)+"\n").encode())
ff("-y", "-i", out/("r2-tonfolge.wav" if r2 else "ablauf-5-fund-vampiric.wav"), "-lavfi",
   "showspectrumpic=s=960x430:legend=1:fscale=log:scale=log:color=intensity",
   "-frames:v", "1", out/("r2-spektrum.png" if r2 else "spektrum.png"))
