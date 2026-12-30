"""Hoerprobe #1567, Runde 4: "Der chor sollte auf dem A enden", Nachtrag: "nicht auf O".

    python -B bauen.py     schreibt r4-d1-ruf.wav, r4-d2-ruf.wav, wav.sha256

Wie Runde 3 (C1 kurz, C2 lang), mit denselben Loslass-Zeiten, aber ab 2,0 s aendert sich nur die Lautstaerke:
  - jede Kehle bleibt bis zur Stille auf dem offenen "a" (kein Weg ueber "o" und "u");
  - die Tonhoehe gibt hoechstens 15 Cent nach (vorher bis 170);
  - der Saengerformant bleibt, C2s Dumpfung entfaellt, beide Raeume sind nach 2,0 s hell (Daempfung 9000 Hz).
Nur D2 weicht im Pegel ab: ab 2,45 s bis zu 7 dB leiser als C2, weil die Dumpfung als Schutz der Ghule entfaellt.
D1 und D2 haben nichts mit der Fassung D aus Runde 2 zu tun; die Namen hat die Leitung vergeben.
"""
import hashlib
import importlib.util
from pathlib import Path

HIER = Path(__file__).resolve().parent
_spec = importlib.util.spec_from_file_location("ruf_runde3", HIER.parent / "runde-3" / "bauen.py")
r3 = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(r3)
r1, s, SR, T = r3.r1, r3.s, r3.SR, r3.T

CENT = (5, 15)                        # "kaum merkliches Nachgeben"
AUF_A = {"mund": (), "glanz_faellt": False, "hall_daempf": 9000.0, "raum_hell": 9000.0}


def fassung(vorlage, **mehr):
    alt = r3.FASSUNGEN[vorlage]
    register = {k: (ab, dauer, CENT) for k, (ab, dauer, _) in alt["register"].items()}
    neu = {k: v for k, v in alt.items() if k != "dumpf_ab"}
    return {**neu, "register": register, **AUF_A, **mehr}


FASSUNGEN = {
    "r4-d1-ruf": fassung("r3-c1-ruf"),
    # ohne C2s Dumpfung laege der helle Rest ueber dem ersten Ghul-Angriff: D2 wird stattdessen ab 2,45 s leiser
    "r4-d2-ruf": fassung("r3-c2-ruf", nach_2s=((2.03, -3.0), (2.10, -8.0), (2.45, -9.0), (3.0, -15.0), (9.0, -15.0))),
}


def main():
    vorfaktor, faktoren = r3.alt_wie_runde2()
    alt = r3.proben(HIER.parent / "runde-2" / "r2-c-ruf.wav")
    for name, f in FASSUNGEN.items():
        y, enden = r3.ruf(f, vorfaktor)
        for g in faktoren:
            y = s.scale(y, g)
        pfad = HIER / f"{name}.wav"
        s.write_wav(pfad, [y])
        neu = r3.proben(pfad)
        erste = next((i for i, (a, b) in enumerate(zip(alt, neu)) if a != b), len(alt))
        print(f"{name}: {len(neu) / SR:.2f} s, Spitze {s.db(max(map(abs, y))):.1f} dBFS, "
              f"erste abweichende Probe bei {erste / SR:.4f} s", flush=True)
        assert erste >= s.n_of(T)
    summen = [f"{hashlib.sha256(p.read_bytes()).hexdigest()}  {p.name}" for p in sorted(HIER.glob("r4-*.wav"))]
    (HIER / "wav.sha256").write_text("\n".join(summen) + "\n", encoding="ascii", newline="\n")


if __name__ == "__main__":
    main()
