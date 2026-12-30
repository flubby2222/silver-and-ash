"""Hoerprobe #1567, Runde 5: "Actually kann der ruf etwas dumpfer" (nach dem Einbau von D1).

    python -B bauen.py     schreibt r5-l-ruf.wav, r5-m-ruf.wav, wav.sha256

Ausgangspunkt ist die Datei im Spiel, assets/audio/waechter-ruf.wav = runde-4/r4-d1-ruf.wav (erzeugt von
runde-4/bauen.py). Geaendert wird nur die Klangfarbe: ein Hoehen-Regal (Biquad) senkt die Hoehen ab, F1 und F2 des
"a" (rund 700 und 1150 Hz) bleiben weitgehend. Danach wird auf dieselbe Lautheit wie heute gebracht. Huellkurve,
Laenge und Zeitpunkte sind damit die von D1.
  L  leicht dumpfer:    ab 2200 Hz um 7 dB
  M  deutlich dumpfer:  ab 1800 Hz um 15 dB
"""
import hashlib
import importlib.util
import math
import wave
from array import array
from pathlib import Path

HIER = Path(__file__).resolve().parent
STAMM = HIER.parents[4]
_spec = importlib.util.spec_from_file_location("ruf_runde1", HIER.parent / "bauen.py")
r1 = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(r1)
s, SR = r1.s, r1.s.SR

SPIEL = STAMM / "assets" / "audio" / "waechter-ruf.wav"
BASIS = HIER.parent / "runde-4" / "r4-d1-ruf.wav"
FASSUNGEN = {"r5-l-ruf": (2200.0, -7.0), "r5-m-ruf": (1800.0, -15.0)}      # (Eckfrequenz Hz, Regal dB)


def regal(x, ecke, db, steil=0.8):
    """Hoehen-Regal (RBJ-Biquad): ueber `ecke` um db leiser oder lauter, darunter unveraendert."""
    a_ = 10.0 ** (db / 40.0)
    w = 2.0 * math.pi * ecke / SR
    c, al = math.cos(w), math.sin(w) / 2.0 * math.sqrt((a_ + 1.0 / a_) * (1.0 / steil - 1.0) + 2.0)
    r = 2.0 * math.sqrt(a_) * al
    b0 = a_ * ((a_ + 1) + (a_ - 1) * c + r)
    b1 = -2.0 * a_ * ((a_ - 1) + (a_ + 1) * c)
    b2 = a_ * ((a_ + 1) + (a_ - 1) * c - r)
    a0 = (a_ + 1) - (a_ - 1) * c + r
    a1 = 2.0 * ((a_ - 1) - (a_ + 1) * c)
    a2 = (a_ + 1) - (a_ - 1) * c - r
    out = s.zeros(len(x))
    x1 = x2 = y1 = y2 = 0.0
    for i, v in enumerate(x):
        y = (b0 * v + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2) / a0
        out[i] = y
        x2, x1, y2, y1 = x1, v, y1, y
    return out


def lies(pfad):
    with wave.open(str(pfad), "rb") as w:
        assert (w.getnchannels(), w.getsampwidth(), w.getframerate()) == (1, 2, SR)
        return [v / 32767.0 for v in array("h", w.readframes(w.getnframes()))]


def main():
    assert SPIEL.read_bytes() == BASIS.read_bytes(), "assets/audio/waechter-ruf.wav ist nicht mehr D1"
    x = lies(BASIS)
    ziel = r1.momentan_neu(BASIS)                        # lauteste 400 ms von heute
    for name, (ecke, db) in FASSUNGEN.items():
        y = s.fade_edges(regal(x, ecke, db), 0.1, 5.0)
        pfad = HIER / f"{name}.wav"
        for _ in range(6):
            s.write_wav(pfad, [y])
            fehlt = ziel - r1.momentan_neu(pfad)
            if abs(fehlt) < 0.05:
                break
            y = s.scale(y, s.lin(fehlt))
        spitze = max(map(abs, y))
        assert len(y) == len(x) and spitze <= s.lin(-1.5)
        print(f"{name}: {len(y) / SR:.2f} s, {r1.momentan_neu(pfad):.1f} LUFS (heute {ziel:.1f}), "
              f"Spitze {s.db(spitze):.1f} dBFS")
    summen = [f"{hashlib.sha256(p.read_bytes()).hexdigest()}  {p.name}" for p in sorted(HIER.glob("r5-*.wav"))]
    (HIER / "wav.sha256").write_text("\n".join(summen) + "\n", encoding="ascii", newline="\n")


if __name__ == "__main__":
    main()
