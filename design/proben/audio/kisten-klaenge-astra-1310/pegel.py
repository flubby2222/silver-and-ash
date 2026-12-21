"""Spitzen und gleitendes 50-ms-RMS ohne Ganzzahlbegrenzung des AAC-Decoders."""
from array import array
from concurrent.futures import ThreadPoolExecutor
import sys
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
    limits = {"r3": -6, "r4": -9, "r5": -12, "r6": -12}
    if path.name[:2] in limits:
        assert true <= limits[path.name[:2]] and rail == 0, path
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
    old = report.read_text(encoding="utf8").partition("## Runde 4")
    if old[1]:
        rows.extend(["", old[1]+old[2].rstrip()])
    report.write_bytes(("\n".join(rows)+"\n").encode())
    check_output(["ffmpeg", "-v", "error", "-y", "-i", OUT/"r3-ablauf-5-fund-vampiric.wav",
                  "-lavfi", "showspectrumpic=s=960x430:legend=1:fscale=log:scale=log:color=intensity",
                  "-frames:v", "1", OUT/"r3-spektrum.png"])


def fourth():
    report = OUT/"messwerte.md"
    rows = [report.read_text(encoding="utf8").partition("## Runde 4")[0].rstrip(),
            "", "## Runde 4", "",
            "Viertel-BPM und neue Stimmen je Abschnitt bis zum jeweiligen Schlag", "",
            "| Stufe | Takt | BPM | Neue Stimme |", "|---|---|---:|---|",
            "| Common | 15/16 | 182,43 | gezupfter Bass |",
            "| Rare | 12/16 | 200 | tiefe Trommel auf den Zwischenzeiten |",
            "| Epic | 13/16 | 216,67 | aufsteigende Gegenstimme |",
            "| Legendary | 14/16 | 233,33 | versetzte Eisenplatte |",
            "| Vampiric | 15/16 | 250 | Wirbel auf den letzten sechs Sechzehnteln |", "",
            "True Peak wie in Runde 3 mit vierfacher Überabtastung. Dort erreichten "
            "Abläufe und Clips maximal −12,30 dBTP. Tempoeindruck, Balance und Wirkung "
            "der drei Fundklänge sind ohne Hörprobe offen.", "",
            "| Datei | Spitze dBFS | True Peak dBTP | Anschlag | Beginn s | RMS 50 ms dBFS |",
            "|---|---:|---:|---:|---:|---:|"]
    paths = files(4)
    paths += sorted(set(OUT.glob("r4-*.wav"))-set(paths))
    assert len(paths) == 31
    with ThreadPoolExecutor(4) as pool:
        rows.extend(row for row, _ in pool.map(measure, paths))
    tail = report.read_text(encoding="utf8").partition("## Runde 6")
    if tail[1]:
        rows.extend(["", tail[1]+tail[2].rstrip()])
    report.write_bytes(("\n".join(rows)+"\n").encode())
    check_output(["ffmpeg", "-v", "error", "-y", "-i", OUT/"r4-ablauf-5-fund-vampiric.wav",
                  "-lavfi", "showspectrumpic=s=960x430:legend=1:fscale=log:scale=log:color=intensity",
                  "-frames:v", "1", OUT/"r4-spektrum.png"])


def fifth():
    report = OUT/"messwerte.md"
    previous = report.read_text(encoding="utf8").split("<!-- Ende Runde 5 -->")[-1]
    previous = previous.removeprefix("# Messwerte").lstrip()
    rows = ["# Messwerte", "", "## Runde 5", "",
            "B hatte kein Delay. Die wiederkehrende Oktavstimme und sechs Funkelimpulse "
            "könnten wie Tropfen wirken. Alle Fassungen verzichten auf die Oktavstimme. "
            "B1 behält das Funkeln, B2 lässt es weg, B3 ersetzt es durch durchgehendes "
            "gefiltertes Rauschen. Die Ursache bleibt ohne Hörprobe offen.", "",
            "True Peak bei vierfacher Überabtastung einschließlich dekodierter AAC-Spuren. "
            "Beginn bezeichnet den Start des lautesten 50-ms-Fensters.", "",
            "| Datei | Spitze dBFS | True Peak dBTP | Anschlag | Beginn s | RMS 50 ms dBFS |",
            "|---|---:|---:|---:|---:|---:|"]
    paths = sorted(OUT.glob("r5-*.wav")) + sorted((OUT/"clips").glob("r5_*_b?.mp4"))
    assert len(paths) == 10
    with ThreadPoolExecutor(4) as pool:
        rows.extend(row for row, _ in pool.map(measure, paths))
    rows.extend(["", "<!-- Ende Runde 5 -->", "", previous])
    report.write_bytes("\n".join(rows).encode())


def sixth():
    import wave
    report = OUT/"messwerte.md"
    cut = 366*735

    def prefix(path):
        with wave.open(str(path)) as w:
            assert w.getparams()[:4] == (1, 2, 44100, 518*735)
            return array("h", w.readframes(cut))

    ref = prefix(OUT/"r5-ablauf-5-fund-vampiric-b2.wav")
    rows = [report.read_text(encoding="utf8").partition("## Runde 6")[0].rstrip(),
            "", "## Runde 6", "",
            "PCM-Vergleich mit `r5-ablauf-5-fund-vampiric-b2.wav` vor Tick 366 "
            "(6,100 s, 44,1 kHz, mono, 16 Bit).", "",
            "| WAV | Samples verglichen | Abweichungen | Maximale Differenz |",
            "|---|---:|---:|---:|"]
    paths = []
    for key in ("f1", "f2", "f3"):
        wav = OUT/f"r6-ablauf-5-fund-vampiric-{key}.wav"
        actual = prefix(wav)
        delta = [abs(a-b) for a,b in zip(actual, ref)]
        assert len(delta) == cut and max(delta) == 0
        rows.append(f"| {wav.name} | {len(delta)} | {sum(d != 0 for d in delta)} | {max(delta)} |")
        clip = OUT/"clips"/f"r6_front_stufe5_vampiric_{key}.mp4"
        assert decode(clip) == decode(wav), clip
        paths.extend([OUT/f"r6-frei-{key}.wav", wav, clip])
    rows.extend(["", "Die drei dekodierten ALAC-Spuren stimmen jeweils über die gesamte "
                 "Länge mit der zugehörigen Ablauf-WAV überein. True Peak vierfach überabgetastet. "
                 "Beginn bezeichnet das lauteste 50-ms-Fenster. B2 dient als Pegelreferenz.", "",
                 "| Datei | Spitze dBFS | True Peak dBTP | Anschlag | Beginn s | RMS 50 ms dBFS |",
                 "|---|---:|---:|---:|---:|---:|"])
    with ThreadPoolExecutor(4) as pool:
        rows.extend(row for row, _ in pool.map(measure, [OUT/"r5-fund-b2.wav"]+paths))
    report.write_bytes(("\n".join(rows)+"\n").encode())


if __name__ == "__main__":
    {"4": fourth, "5": fifth, "6": sixth}.get(sys.argv[1] if len(sys.argv)>1 else "", main)()
