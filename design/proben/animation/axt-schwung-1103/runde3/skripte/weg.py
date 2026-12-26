"""Prüft die Bahn Tick für Tick wie AxeSwingProbe.Step: weg.py haltungen.json [Rasterstufe]

Je Tick: Kopfmitte und -größe, Armwinkel, sichtbare Stulpe, verdeckte Pistole, Reichweite, Ärmelende, Durchstiche.
"""
import json
import os
import sys

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from haltung import *  # noqa: E402,F401,F403

keys = {k: voll(v) for k, v in json.load(open(sys.argv[1])).items()}
stufe = int(sys.argv[2]) if len(sys.argv) > 2 else 3


def lerp(a, b, t):
    return a + (b - a) * t


def smooth(t):
    t = min(max(t, 0), 1)
    return t * t * (3 - 2 * t)


def eout(t):
    t = min(max(t, 0), 1)
    return 1 - (1 - t) ** 2


def mit(k, pitch=0, y=0):
    neu = k.copy()
    neu[0] += pitch
    neu[4] += y
    return neu


def step(s, latch, start, windup=0.0):
    rest = lerp(keys["rest"], keys["wind"], windup)
    if s >= 1:
        return rest
    c = smooth((latch - 0.3) / 0.6)
    cocked = lerp(keys["cock"], lerp(keys["rest"], keys["wind"], 1.1), c)
    hit = lerp(keys["hit"], keys["chit"], c)
    bite = lerp(keys["bite"], keys["cbite"], c)
    held = mit(bite, pitch=1.5, y=-0.004)
    past = lerp(keys["rest"], keys["cock"], 0.22 + 0.08 * c)
    if s < 0.09:
        return lerp(start, cocked, eout(s / 0.09))
    if s < 0.25:
        return lerp(cocked, hit, ((s - 0.09) / 0.16) ** 1.7)
    if s < 0.34:
        return lerp(hit, bite, eout((s - 0.25) / 0.09))
    if s < 0.41:
        return lerp(bite, held, smooth((s - 0.34) / 0.07))
    if s < 0.78:
        back = smooth((s - 0.41) / 0.37)
        return mit(lerp(held, past, back), y=-0.006 * np.sin(np.pi * back))
    return lerp(past, rest, smooth((s - 0.78) / 0.22))


def stiche(key):
    axe, cu, fo, _, _ = netze(key)
    return durchstiche([(axe, ax[1]), (cu, cuff[1]), (fo, fore[1])], pm)


def zeile_tick(name, key):
    m = messen(key, stufe)
    print(f"{name:>8} kopf {m['mitte'].round().astype(int).tolist()} {m['kopf']:6d} px  arm {m['arm']:5.0f}  "
          f"faust y {m['faust'][1]:4.0f}  stulpe {m['stulpe_oben']:6d}/{m['stulpe']:6d}  pist {m['ueber_pistole']:4d}  "
          f"knick {m['knick']:3.0f}  reich {m['reich']:.3f}  nah {m['nah']:.3f}  "
          f"stoss {stiche(key)}{'  ÄRMELENDE' if m['ende'] else ''}")


if __name__ == "__main__":
    for name, windup in (("quick", 0.0), ("charged", 1.0)):
        print("==", name)
        start = lerp(keys["rest"], keys["wind"], windup)
        zeile_tick("halten" if windup else "ruhe", start)
        for n in range(0, 35):
            zeile_tick(f"t{n}", step(n / 33.6, windup, start, 0.0))
    # Gegenprobe: derselbe Zähler muss melden, wenn die Axt in die Pistole geschoben wird.
    axe = netze(keys["hit"])[0]
    ziel = np.vstack([v for v, _ in pm[:4]]).mean(0)
    print("Gegenprobe (Axt in die Pistole geschoben):", durchstiche([(axe + (ziel - axe[kopf].mean(0)), ax[1])], pm))
