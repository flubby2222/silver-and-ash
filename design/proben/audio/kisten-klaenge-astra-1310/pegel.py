"""Spitzen und gleitendes 50-ms-RMS ohne Ganzzahlbegrenzung des AAC-Decoders."""
from array import array
from math import log10
from pathlib import Path
from subprocess import check_output

OUT = Path(__file__).resolve().parent


def decode(path, rate=44100, effect="anull"):
    return array("f", check_output(["ffmpeg", "-v", "error", "-i", path, "-map", "0:a:0",
        "-af", effect, "-ar", str(rate), "-f", "f32le", "-"]))


def db(x):
    return 20*log10(max(x, 1e-7))


def measure(path):
    x = decode(path)
    peak = db(max(map(abs, x)))
    true = db(max(map(abs, decode(path, 176400, "aresample=176400:filter_size=64:osf=flt"))))
    rail = sum(v >= 32767/32768 or v <= -1 for v in x)
    window = 2205
    energy = best = sum(v*v for v in x[:window])
    start = 0
    for i in range(window, len(x)):
        energy += x[i]**2-x[i-window]**2
        if energy > best:
            start, best = i-window+1, energy
    row = (f"| {path.name} | {peak:.2f} | {true:.2f} | {rail} | "
           f"{start/44100:.4f} | {db((best/window)**.5):.2f} |")
    print(row, flush=True)
    if path.name.startswith("r3"):
        assert true <= -6 and rail == 0
        assert db(max(map(abs, x[-2205:]))) <= -50
        assert db(abs(sum(x)/len(x))) < -85
    return row, peak


def files(r):
    return (sorted(OUT.glob(f"r{r}-ablauf*.wav")) + [OUT/f"r{r}-tonfolge.wav"]
            + sorted((OUT/"clips").glob(f"r{r}_*.mp4")))


def main():
    report = OUT/"messwerte.md"
    rows = [report.read_text(encoding="utf8").partition("## Runde 3")[0].rstrip(),
            "", "## Runde 3", "",
            "Kein digitales Clipping in Runde 2. Verdacht auf Klanghärte durch steigende "
            "tanh-Sättigung, schnelle Attacke und hohe Teiltonpegel. Runde 3 verzichtet auf "
            "Sättigung und nutzt 23 ms Einschwingzeit, leisere Höhen und 166⅔ BPM im 5/8-Takt. "
            "Der Höreindruck bleibt offen.", "",
            "Float-Dekodierung ohne 16-Bit-Zwischenschritt. True Peak mit vierfacher "
            "Überabtastung auf 176400 Hz. Anschlag zählt Werte ≤ −1 oder ≥ 32767/32768. "
            "Das lauteste Fenster wird sampleweise über 2205 Werte verschoben.", "",
            "| Datei | Spitze dBFS | True Peak dBTP | Anschlag | Beginn s | RMS 50 ms dBFS |",
            "|---|---:|---:|---:|---:|---:|"]
    peaks = []
    extra = sorted(p for p in OUT.glob("r3-*.wav") if p not in files(3))
    assert len(files(2)) == len(files(3)) == 9 and len(extra) == 14
    for path in files(2)+files(3)+extra:
        row, peak = measure(path)
        rows.append(row)
        if path.name.startswith("r3-schlag"):
            peaks.append(peak)
    assert len(peaks) == 5 and max(peaks)-min(peaks) <= 2
    report.write_bytes(("\n".join(rows)+"\n").encode())
    check_output(["ffmpeg", "-v", "error", "-y", "-i", OUT/"r3-ablauf-5-fund-vampiric.wav",
                  "-lavfi", "showspectrumpic=s=960x430:legend=1:fscale=log:scale=log:color=intensity",
                  "-frames:v", "1", OUT/"r3-spektrum.png"])


if __name__ == "__main__":
    main()
