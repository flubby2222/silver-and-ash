"""Prüft die Bahn Tick für Tick wie AxeSwingProbe.Step: weg.py haltungen.json [Rasterstufe]"""
import sys
import json
import numpy as np

sys.dont_write_bytecode = True
from bahn import *  # noqa: E402,F401,F403

keys = {k: tuple(v) + ((0,) if len(v) < 8 else ()) for k, v in json.load(open(sys.argv[1])).items()}
stufe = int(sys.argv[2]) if len(sys.argv) > 2 else 6
_u = fore[0] - PIV
ENDE = fore[0][np.argsort(np.linalg.norm(_u, axis=1))[-12:]].mean(0)


def lerp(a, b, t):
    return tuple(x + (y - x) * t for x, y in zip(a, b))


def smooth(t):
    t = min(max(t, 0), 1)
    return t * t * (3 - 2 * t)


def eout(t):
    t = min(max(t, 0), 1)
    return 1 - (1 - t) ** 2


def mit(k, pitch=0, roll=0, y=0):
    l = list(k)
    l[0] += pitch
    l[1] += roll
    l[4] += y
    return tuple(l)


def step(s, latch, start, windup=0.0):
    rest = lerp(keys["rest"], keys["wind"], windup)
    if s >= 1:
        return rest
    c = smooth((latch - 0.3) / 0.6)
    cocked = lerp(keys["cock"], lerp(keys["rest"], keys["wind"], 1.1), c)
    hit = lerp(keys["hit"], keys["chit"], c)
    bite = mit(hit, pitch=7 - 2 * c, roll=-(12 + 3 * c), y=-(0.008 - 0.005 * c))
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


def zeile(name, key):
    S = pose(key)
    w = werte(S, stufe=stufe)
    n = netze_fuer(S)
    teile = [(n[0], ax[1]), (n[1], cuff[1]), (n[2], fore[1])]
    stoss = durchstiche(teile, pm)
    e = wende(wende(ENDE[None], S), M)
    p = projiziere(e)[0]
    ende = bool(e[0, 2] > NAHEBENE and 0 <= p[0] < 854 and 0 <= p[1] < 480)
    print(f"{name:>8} kopf {w['mitte']} {w['winkel']:6.1f}°  {w['kopf']:6d} px  tief {w['tief']:3d}  "
          f"stulpe {w['stulpe']:6d}  arm {w['arm']:6d}  knick {w['knick']:4.1f}  reich {w['reich']:.3f}  "
          f"stoss {stoss}{'  ÄRMELENDE' if ende else ''}")


for name, windup in (("quick", 0.0), ("charged", 1.0)):
    print("==", name)
    start = lerp(keys["rest"], keys["wind"], windup)
    zeile("halten" if windup else "ruhe", start)
    for n in range(0, 35):
        zeile(f"t{n}", step(n / 33.6, windup, start))
