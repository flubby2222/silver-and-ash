#!/usr/bin/env python3
"""Hoerprobe #1565, Runde 2: Gewehr A2 und A3 - ein einziger Knall.

    python design/proben/audio/schuss-1565/runde-2/bauen.py

Urteil Runde 1: "Gewehr auch eher a, klingt aber nicht wie ein schuss, eher wie mehrere". Ursache (gemessen,
tools/audio/klanganalyse.py --nachschlaege): vier Echos nach 95/190/315/455 ms, je dreifach, bis -3 dB unter dem Knall.
Hier bleibt der trockene Knall aus Runde 1 Abtastwert fuer Abtastwert gleich; statt der Echos folgt ein dichtes,
stetig fallendes Rauschen ohne eigenen Einsatz. Die Donnerbuechse A ist abgenommen und wird nicht angefasst.
"""
import random
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent))
import bauen as r1  # noqa: E402

s = r1.s


def knall():
    """Der trockene Teil von gewehr_a aus Runde 1 (gleicher Zufall, gleiche Reihenfolge)."""
    rng = random.Random(156501)
    trocken = s.zeros(s.n_of(0.30))
    n = len(trocken)
    r1.schicht(trocken, s.mul(s.hp1(r1.rausch(0.30, rng), 1400.0), s.env_ad(n, 0.0002, 0.007)), 0.0)
    r1.schicht(trocken, s.mul(s.svf(r1.rausch(0.30, rng), 2300.0, 1.1, "bp"), s.env_ad(n, 0.0005, 0.022)), -4.0)
    r1.schicht(trocken, r1.stoss(n, 210.0, 58.0, 0.018, 0.075), -3.0)
    koerper = s.mul(s.lp1(s.lp1(r1.rausch(0.30, rng), 900.0), 900.0), s.env_ad(n, 0.001, 0.045))
    r1.schicht(trocken, koerper, -5.0)
    return r1.saettigung(trocken, 1.8)


def ausklang(laenge, grenze, tau, pegel_db, saat):
    """Knall plus dichtes Rauschen, dessen Tiefpass zufaehrt: beginnt mit dem Knall und faellt nur noch."""
    rng = random.Random(saat)
    x = s.zeros(s.n_of(laenge))
    s.add_into(x, knall(), 0, 1.0)
    n = len(x)
    raum = s.svf(r1.rausch(laenge, rng), s.curve(n, [(0.0, grenze), (laenge, grenze * 0.3)]), 0.6, "lp")
    r1.schicht(x, s.mul(raum, s.env_ad(n, 0.002, tau)), pegel_db)
    return x


def gewehr_a2():
    """Kurzer, trockener Ausklang."""
    return r1.fertig(ausklang(0.48, 2600.0, 0.070, -17.0, 156521), 0.48, 0.16)


def gewehr_a3():
    """Weicher Raumhall ohne Einzelechos."""
    return r1.fertig(ausklang(0.90, 4200.0, 0.280, -10.5, 156531), 0.90, 0.35)


if __name__ == "__main__":
    summen = []
    for name, bau in (("gewehr-a2", gewehr_a2), ("gewehr-a3", gewehr_a3)):
        pfad = HERE / f"{name}.wav"
        r1.schreibe(pfad, bau())
        summen.append(f"{r1.hashlib.sha256(pfad.read_bytes()).hexdigest()}  {pfad.name}")
        print(summen[-1])
    (HERE / "wav.sha256").write_text("\n".join(summen) + "\n", encoding="ascii", newline="\n")
