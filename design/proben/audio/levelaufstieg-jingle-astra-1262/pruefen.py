"""Unabhängige Prüfung der fertigen Mono-WAVs. Kein Import des Bauplans."""
import cmath
import math
import statistics
import subprocess
import sys
import wave
from functools import cache
from pathlib import Path
from tempfile import TemporaryDirectory

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[3]
sys.dont_write_bytecode = True
sys.path.insert(0, str(ROOT / "tools/audio"))
import messen_ordner as meter
from musik_erzeugen import SCALE

SR = 44100
BANDS = ("hz", "tief", "mitte", "hoch")
NAMES = "C Cis D Dis E F Fis G Gis A Ais H".split()


@cache
def factors(n):
    return [cmath.exp(-2j*math.pi*k/n) for k in range(n//2)]


def fft(x):
    if len(x) == 1:
        return x
    a = fft(x[::2])
    b = [v*w for v, w in zip(fft(x[1::2]), factors(len(x)))]
    return [u+v for u, v in zip(a, b)] + [u-v for u, v in zip(a, b)]


def power(x, n):
    win = [v*(1-math.cos(2*math.pi*i/len(x))) for i, v in enumerate(x)]
    return [abs(z)**2 for z in fft(win + [0.]*(n-len(win)))[:n//2]]


def measure(path):
    r = meter.messe(path)
    x, sr = meter.lesen(path)
    assert sr == SR
    total = moment = 0
    for i in range(0, len(x), 1024):
        p = power(x[i:i+1024], 1024)
        total += sum(p)
        moment += sum(j*v for j, v in enumerate(p))
    r["hz"] = moment * SR / 1024 / (total or 1)
    return r


def references():
    assets = ROOT / "assets/audio"
    refs = []
    with TemporaryDirectory(dir=HERE) as tmp:
        for path in sorted(assets.glob("*.ogg")):
            wav = Path(tmp)/(path.stem+".wav")
            subprocess.run(["ffmpeg", "-v", "error", "-i", path, "-t", "4", "-ac", "1",
                            "-ar", str(SR), str(wav)], check=True)
            refs.append(dict(measure(wav), datei=path.name))
    for pattern in ("brunnen-*.wav", "p1-aufheben-*.wav", "p1-menue-klick.wav",
                    "p1-kiste-oeffnen.wav", "skillpunkt.wav"):
        refs.extend(measure(p) for p in sorted(assets.glob(pattern)))
    return refs


def pitch(x):
    # Stärkster Spektralpeak mit parabolischer Interpolation auf logarithmischer Skala.
    p = power(x, 8192)
    k = max(range(2, len(p)-1), key=p.__getitem__)
    a, b, c = [math.log(v+1e-20) for v in p[k-1:k+2]]
    hz = (k + .5*(a-c)/(a-2*b+c or 1))*SR/8192
    return 69 + 12*math.log2(hz/440)


def events(x):
    # 5-ms-Raster, kurze Einbrüche innerhalb einer Schwingung überbrücken.
    spans = []
    for i in range(0, len(x), 220):
        if meter.dbfs(meter.rms(x[i:i+220])) > -40:
            if not spans or i-spans[-1][1] >= 440:
                spans.append([i, i+220])
            else:
                spans[-1][1] = i+220
    result = []
    for start, end in spans:
        if end-start < .035*SR:
            raise ValueError(f"Unklarer Impuls bei {start/SR}")
        windows = [pitch(x[j:j+2205]) for j in range(start, end-2204, 882)]
        result.append((start/SR, windows or [pitch(x[start:end])]))
    return result


def intervals(notes):
    return {b-a for a, b in zip(notes, notes[1:]) if b != a}


def read(path):
    with wave.open(str(path)) as w:
        return w.getparams()[:3], w.readframes(w.getnframes())


def main():
    refs = references()
    limits = {k: (min(r[k] for r in refs), max(r[k] for r in refs)) for k in BANDS}
    lines = ["# Rückmessung der Jingles", "",
             "## Vergleich aus assets/audio", "",
             "OGG jeweils erste vier Sekunden mono, WAV vollständig. messen_ordner.py liefert "
             "Pegel und Bandanteile. Ergänzt ist der energiegewichtete Schwerpunkt "
             "(Hann, 1024 Samples). Grenzen sind die ungerundeten Minima und Maxima je Spalte "
             "der vier Spektralwerte.", "",
             "| Referenz | RMS dBFS | Hz | unter 300 % | 300–3000 % | über 3000 % |",
             "|---|---:|---:|---:|---:|---:|"]
    for r in refs:
        lines.append(f"| {r['datei']} | {r['rms']:.1f} | " +
                     " | ".join(f"{r[k]:.3f}" for k in BANDS)+" |")
    lines += ["", "## Einzelprüfungen", "",
              "Einsatz ab −40 dBFS in 5-ms-Blöcken nach mindestens zwei leisen Blöcken "
              "oder am Anfang. Tonhöhen aus 50-ms-Hann-Fenstern alle 20 ms, FFT mit "
              "8192 Punkten, interpoliertes Maximum. Angegeben sind Einsatz in ms und "
              "Median in Hz. Jedes Fenster muss binnen 40 Cent desselben Skalentons liegen. "
              "Intervalle zählen mit Richtung in Halbtönen. Abklingzeit ab gemessenem Einsatz "
              "bis dauerhaft unter −40 dBFS im 10-ms-Raster.", ""]
    failures = []
    rows = []
    for key in "ghi":
        clips = []
        motif = set()
        for index, suffix in enumerate(["levelaufstieg", "boon-gewaehlt",
                                        "skillpunkt-vergeben", "folge"], 1):
            seq = index == 4
            name = f"satz-{key}-folge.wav" if seq else f"{key}{index}-{suffix}.wav"
            path = HERE/name
            fmt, pcm = read(path)
            x, sr = meter.lesen(path)
            r = measure(path)
            rows.append(meter.zeile(r))
            lines.extend([f"### {name}", "", "| Kriterium | Messung | Ergebnis |", "|---|---|---|"])

            def check(label, value, ok):
                status = "bestanden" if ok else "nicht bestanden"
                lines.append(f"| {label} | {value} | {status} |")
                if not ok:
                    failures.append(name+" "+label+" "+str(value))

            check("Mono, 16 Bit, 44100 Hz", fmt, fmt == (1, 2, SR))
            if seq:
                expected = bytes(2*SR).join(clips)
                check("Drei geprüfte PCM-Teile identisch, zweimal 1 s Pause",
                      f"{len(pcm)//2} Samples, {r['laenge']:.3f} s", pcm == expected)
            else:
                clips.append(pcm)
                low, high, target = (1, 1.8, -23) if index == 1 else (.3, .7, -25)
                check(f"Dauer {low}–{high} s", f"{r['laenge']:.3f}", low <= r["laenge"] <= high)
                check(f"RMS {target} ±0,3 dBFS", f"{r['rms']:.2f}", abs(r["rms"]-target) <= .3)
                ev = events(x)
                notes = [round(statistics.median(w)) for _, w in ev]
                detail = ", ".join(f"{t*1000:.0f} ms {NAMES[m%12]}{m//12-1} "
                                   f"{440*2**((statistics.median(w)-69)/12):.1f} Hz"
                                   for (t, w), m in zip(ev, notes))
                error = max((abs(v-m)*100 for (_, w), m in zip(ev, notes) for v in w), default=999)
                minimum = 4 if index == 1 else 2
                check(f"Anschläge ≥ {minimum}", f"{len(ev)} · {detail}", len(ev) >= minimum)
                check("E Fis G A H C D", f"max. {error:.1f} Cent",
                      error <= 40 and all(m%12 in SCALE for m in notes))
                check("Schluss E oder H", NAMES[notes[-1]%12] if notes else "–",
                      notes and notes[-1]%12 in (4, 11))
                if index == 1:
                    motif = intervals(notes)
                else:
                    common = motif & intervals(notes)
                    check("Gemeinsames Intervall", sorted(common), common)
                tail = r["bis40"]-ev[-1][0] if ev else math.inf
                check("Abklingen ≤ 300 ms", f"{tail*1000:.0f} ms", 0 <= tail <= .3)
            for k, label in zip(BANDS, ["Schwerpunkt Hz", "Tief %", "Mitte %", "Hoch %"]):
                lo, hi = limits[k]
                check(label, f"{r[k]:.3f} ({lo:.3f}–{hi:.3f})", lo <= r[k] <= hi)
            check("Spitze ≤ −6 dBFS", f"{r['spitze']:.2f}", r["spitze"] <= -6)
            full = sum(abs(v) >= 32767/32768 for v in x)
            check("Kein Clipping", f"{full} Vollaussteuerungen", full == 0)
            end = max(map(abs, x[-2205:]))
            check("Stille letzte 50 ms", f"Spitze {meter.dbfs(end):.1f} dBFS", end == 0)
            jump = max(abs(a-b) for a, b in zip(x, x[1:]))
            check("Randwerte null, größter Samplesprung < 0,08 FS",
                  f"{x[0]}, {x[-1]}, Δ {jump:.5f}", x[0] == x[-1] == 0 and jump < .08)
            lines.append("")
    lines += ["## Grenzen", "", "Die Messung erfasst die dominante Melodie einstimmiger Dateien. "
              "Sie erkennt keine verdeckten Nebenstimmen zuverlässig. Der Sprungtest sucht "
              "auffällige Diskontinuitäten, garantiert aber keine subjektive Knackfreiheit. "
              "Die Vergleichsspanne beschreibt getrennte Merkmale und keine klangliche Übereinstimmung. "
              "Eingängigkeit, metallischer Eindruck, Stimmung und Wirkung über laufender Musik "
              "bleiben der Hörprobe vorbehalten. Es wurde nichts abgespielt."]
    (HERE/"messwerte.md").write_text(meter.KOPF+"".join(rows), encoding="utf-8")
    (HERE/"pruefung.md").write_text("\n".join(lines)+"\n", encoding="utf-8")
    if failures:
        raise SystemExit("\n".join(failures))
    print("Alle Prüfungen bestanden.")


if __name__ == "__main__":
    main()
