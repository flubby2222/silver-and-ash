#!/usr/bin/env python3
"""#1565, Runde 3: Gewehr A4 - A2 mit mehr Hoehen im Knall.

    python design/proben/audio/schuss-1565/runde-3/bauen.py

Urteil Runde 2: "A2 ist besser aber ein wenig dumpf fuer einen schuss". Gemessen (tools/audio/klanganalyse.py): A2 hat
fast seine ganze Energie unter 300 Hz und ueber 3 kHz nur -23 dB (Pistole -9, Donnerbuechse A -21).
A4 = derselbe Knall (gleicher Zufall), aber Druckwelle und Koerper leiser, das Band um 2,3 kHz lauter, dazu ein kurzes
helles Rauschen; Laenge, Lautheit und der eine Einsatz bleiben.
"""
import importlib.util
import random
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.dont_write_bytecode = True
_spec = importlib.util.spec_from_file_location("gewehr_runde2", HERE.parent / "runde-2" / "bauen.py")
r2 = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(r2)
r1, s = r2.r1, r2.s


def knall_hell():
    """Der Knall aus Runde 1/2 mit verschobenem Gewicht; die neue helle Schicht zieht ihren Zufall erst danach."""
    rng = random.Random(156501)
    trocken = s.zeros(s.n_of(0.30))
    n = len(trocken)
    r1.schicht(trocken, s.mul(s.hp1(r1.rausch(0.30, rng), 1400.0), s.env_ad(n, 0.0002, 0.007)), 0.0)
    r1.schicht(trocken, s.mul(s.svf(r1.rausch(0.30, rng), 2300.0, 1.1, "bp"), s.env_ad(n, 0.0005, 0.022)), -1.0)
    r1.schicht(trocken, r1.stoss(n, 210.0, 58.0, 0.018, 0.075), -9.0)
    koerper = s.mul(s.lp1(s.lp1(r1.rausch(0.30, rng), 900.0), 900.0), s.env_ad(n, 0.001, 0.045))
    r1.schicht(trocken, koerper, -9.0)
    hell = s.mul(s.hp1(s.hp1(r1.rausch(0.30, rng), 3200.0), 3200.0), s.env_ad(n, 0.0003, 0.030))
    r1.schicht(trocken, hell, -9.0)
    return r1.saettigung(trocken, 1.8)


def gewehr_a4():
    """Kurzer, trockener Ausklang wie A2, der Tiefpass faehrt aber von weiter oben zu."""
    rng = random.Random(156521)
    laenge = 0.48
    x = s.zeros(s.n_of(laenge))
    s.add_into(x, knall_hell(), 0, 1.0)
    n = len(x)
    raum = s.svf(r1.rausch(laenge, rng), s.curve(n, [(0.0, 5200.0), (laenge, 1500.0)]), 0.6, "lp")
    r1.schicht(x, s.mul(raum, s.env_ad(n, 0.002, 0.070)), -17.0)
    return r1.fertig(x, laenge, 0.16)


if __name__ == "__main__":
    pfad = HERE / "gewehr-a4.wav"
    r1.schreibe(pfad, gewehr_a4())
    summe = f"{r1.hashlib.sha256(pfad.read_bytes()).hexdigest()}  {pfad.name}"
    print(summe)
    (HERE / "wav.sha256").write_text(summe + "\n", encoding="ascii", newline="\n")
