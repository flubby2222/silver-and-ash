#!/usr/bin/env python3
"""Streuungen der angenommenen Fassungen aus Runde 1 (#1523): Stein A, Sargstapel A, Stroh B, Eisen A, Kette A.

Wie bei #1458: Fassung 1 ist der angenommene Klang (bytegleich, per Pruefsumme geprueft), 2 bis 4 sind Streuungen.
Was streut: Seed (Splitter, Koerner), Einsaetze nach dem Treffer (bis 22 ms), ihre Staerke (0,75 bis 1,3),
Tonhoehe (0,94 / 1,06 / 0,97). Was bleibt: Treffer bei Sample 0, Aufbau, lautestes 100-ms-Fenster.
    python design/proben/audio/prop-klang2-1523/runde-2/streuen.py
"""
import hashlib
import importlib.util
import random
import sys
import types
from pathlib import Path

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
R1 = HERE.parent

spec = importlib.util.spec_from_file_location("prop_r1", R1 / "bauen.py")
B = importlib.util.module_from_spec(spec)
spec.loader.exec_module(B)

# Kurzname -> Datei aus Runde 1
GEWAEHLT = {"stein": "stein-a", "sargstapel": "sargstapel-a", "stroh": "stroh-b", "eisen": "eisen-a",
            "kette": "kette-a"}
TONHOEHE = {2: 0.94, 3: 1.06, 4: 0.97}
NAMEN = ("lege", "korn", "moden", "wumms", "random")


def baue(klang, fassung):
    bau, ziel_db, fade, lang = B.KLAENGE[klang]
    if fassung == 1:
        return B.abschluss(bau(), ziel_db, fade, lang)
    alt = {n: getattr(B, n) for n in NAMEN}
    p = TONHOEHE[fassung]
    v = random.Random(f"{klang}-{fassung}")     # eigener Zufall der Streuung

    def lege(ziel, stueck, t, gain):
        if t > 0.02:     # der Treffer und sein Anschlag bleiben liegen
            t = max(0.02, t + v.uniform(-0.022, 0.022))
            gain *= v.uniform(0.75, 1.3)
        alt["lege"](ziel, stueck, t, gain)

    B.lege = lege
    B.korn = lambda rng, hz, *a, **k: alt["korn"](rng, hz * p, *a, **k)
    B.moden = lambda rng, teile, *a, **k: alt["moden"](rng, [(f * p, t, g) for f, t, g in teile], *a, **k)
    B.wumms = lambda f0, f1, *a, **k: alt["wumms"](f0 * p, f1 * p, *a, **k)
    B.random = types.SimpleNamespace(Random=lambda seed: alt["random"].Random(seed * 100 + fassung))
    try:
        roh = bau()
    finally:
        for n, f in alt.items():
            setattr(B, n, f)
    return B.abschluss(roh, ziel_db, fade, lang)


def main():
    summen = []
    for kurz, klang in GEWAEHLT.items():
        for fassung in range(1, 5):
            x = baue(klang, fassung)
            pfad = HERE / f"{kurz}-{fassung}.wav"
            B.schreibe(pfad, x)
            summe = hashlib.sha256(pfad.read_bytes()).hexdigest()
            if fassung == 1:
                soll = hashlib.sha256((R1 / f"{klang}.wav").read_bytes()).hexdigest()
                assert summe == soll, f"{pfad.name} weicht vom angenommenen {klang} ab"
            summen.append(f"{summe}  {pfad.name}")
            print(f"{pfad.name}: {len(x) / B.SR:.2f} s, Spitze {B.s.db(max(map(abs, x))):.1f} dBFS, "
                  f"Fenster {B.s.db(B.lautestes(x)):.1f} dBFS")
    (HERE / "streuungen.sha256").write_text("\n".join(summen) + "\n", encoding="ascii", newline="\n")


if __name__ == "__main__":
    main()
