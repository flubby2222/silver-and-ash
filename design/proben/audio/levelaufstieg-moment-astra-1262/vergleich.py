"""Vergleichsdatei J, J-a, J-b, J-c (nur Aufstieg, 1 s Pause) und Zusatzmessung Höhenanteil/Anstieg."""
import struct
import sys
import wave
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.dont_write_bytecode = True
sys.path.insert(0, str(HERE.parents[3] / "tools/audio"))
import messen_ordner as meter

SR = 44100
KEYS = ["j", "ja", "jb", "jc"]


def rise_ms(x):
    # Zeit bis die gleitende Hüllkurve (1 ms Maximum) 90 % des Maximums im ersten Ton (0-130 ms) erreicht.
    env = [max(abs(v) for v in x[i:i+44]) for i in range(0, 130*44, 44)]
    peak = max(env)
    return next(i for i, v in enumerate(env) if v >= .9*peak)  # Raster 1 ms


def main():
    data, out = {}, [] 
    lines = ["", "## Dämpfung gegenüber J (Aufstieg, Klang 1)", "",
             "| Datei | Anteil >3000 Hz in % der Energie | >3000 Hz dBFS | Anstieg bis 90 % der ersten Spitze ms | RMS dBFS |",
             "|---|---|---|---|---|"]
    for k in KEYS:
        path = HERE/f"{k}1-levelaufstieg.wav"
        x, _ = meter.lesen(path)
        tot = meter.rms(x)**2
        hi = meter.rms(meter.biquad(x, SR, 3000, True))**2
        lines.append(f"| `{path.name}` | {100*hi/tot:.3f} | {meter.dbfs(hi**.5):.1f} | {rise_ms(x)} | {meter.dbfs(tot**.5):.1f} |")
        with wave.open(str(path)) as w:
            data[k] = w.readframes(w.getnframes())
    pause = bytes(2*SR)
    with wave.open(str(HERE/"vergleich-j-ja-jb-jc.wav"), "wb") as w:
        w.setparams((1, 2, SR, 0, "NONE", "NONE"))
        w.writeframes(pause.join(data[k] for k in KEYS))
    text = "\n".join(lines)+"\n"
    with open(HERE/"pruefung.md", "a", encoding="utf-8") as f:
        f.write(text)
    print(text)
    r = meter.messe(HERE/"vergleich-j-ja-jb-jc.wav")
    print(meter.zeile(r))
    with open(HERE/"messwerte.md", "a", encoding="utf-8") as f:
        f.write(meter.zeile(r))


main()
