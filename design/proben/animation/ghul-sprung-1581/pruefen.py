"""Misst jede Phase: Auflagen (Rest der Rechnung, Rutschen), Schleifen zwischen zwei Auflagen, Boden, Teile ineinander, Gelenktempo, Beugerichtung, Hoehe.
Dazu bei Treffer: Wie tief steckt ein Teil im Jaeger (Zylinder, Halbmesser 0,35 m, 0,95 m vor dem Landepunkt)?
Runde 4 (X, Y, Z = Armhaltungen A, B, C; X und Z nur Treffer): Vor dem Zuschlagen ragt kein Unterarm vor das Gesicht, am Boden traegt keine Klaue vor der Schulter.
Aufruf: pruefen.py [A|B|N|D|X|Y|Z] [--gegenprobe] [--drehung 40,-80,...]. Die Gegenprobe verdirbt die Bewegung absichtlich; dann muessen Befunde kommen."""
import sys

import numpy as np

from figur import ARME, BEINE, ELTERN, GROESSE, TEILE, AT, beuge, ellbogen
from runde2 import bewegung

# Grenzen: Rutschen und Boden in Metern im Spiel, Gelenktempo in Grad je Tick, Ecken im fremden Teil (Ruhehaltung gemessen, dazu Spielraum)
GRENZE = dict(rutsch=.012, boden=-.03, rest=.006, tempo=38, jaeger=.0, streift=.06, nah=.03)
JAEGER = dict(vor=.95, halb=.35, hoch=1.8)
PAARE = [(a, b) for a in range(11) for b in range(11) if a != b and not (a in (1, 2) and b in (1, 2))]


def drinnen(punkte, ecken, dreiecke):
    """Windungszahl: Anteil des vollen Raumwinkels, unter dem ein Punkt die Flaeche sieht; ueber 0,5 liegt er drin."""
    a, b, c = (ecken[dreiecke[:, i]][None] - punkte[:, None] for i in range(3))
    la, lb, lc = (np.linalg.norm(x, axis=2) for x in (a, b, c))
    zaehler = np.einsum("ijk,ijk->ij", a, np.cross(b, c))
    nenner = la * lb * lc + (a * b).sum(2) * lc + (b * c).sum(2) * la + (c * a).sum(2) * lb
    return np.abs(2 * np.arctan2(zaehler, nenner).sum(1)) / (4 * np.pi) > .5

RAMMT = .02


def durchdringung(mod, w):
    """Ecken je Teilpaar, die im anderen Teil stecken, ohne die Umgebung des gemeinsamen Gelenks."""
    e, f = mod.ecken(w), mod.rahmen(w)
    aus = {}
    for a, b in PAARE:
        lo, hi = e[b].min(0), e[b].max(0)
        p = e[a]
        if ELTERN[a] == b or ELTERN[b] == a:
            p = p[np.linalg.norm(p - f[a if ELTERN[a] == b else b][3, :3], axis=1) > .14]
        p = p[((p > lo) & (p < hi)).all(1)]
        if len(p):
            n = int(drinnen(p, e[b], mod.dreiecke[b]).sum())
            if n:
                aus[(TEILE[a], TEILE[b])] = n
    return aus


def streift(bew, ecken, g):
    """Schleift ein Glied zwischen zwei Auflagen? Weg des tiefsten Punkts je Tick, wenn er davor und danach unter 3 cm liegt.
    Der letzte Tick vor dem Aufsetzen zaehlt mit (Runde 2: da wischten die Fuesse 15 und 22 cm)."""
    teil = ARME[g][1] if g in ARME else BEINE[g][1]
    traegt = [(a[0], a[1]) for a in bew.auflagen[g]]
    aus = []
    for t in range(bew.dauer):
        if any(a <= t and t + 1 <= b for a, b in traegt):
            continue
        a, c = ecken[t][teil] * GROESSE, ecken[t + 1][teil] * GROESSE
        i = int(np.argmin(a[:, 1] + c[:, 1]))
        if max(a[i, 1], c[i, 1]) < GRENZE["nah"]:
            s = float(np.hypot(*(c[i, [0, 2]] - a[i, [0, 2]])))
            if s > GRENZE["streift"]:
                aus.append((t + 1, s))
    return aus


def umriss(bew):
    """Je Tick laengs der Sprungrichtung in cm im Spiel: Unterarm samt Klaue vor dem Gesicht (> 0 = ragt davor), Mitte der Klaue vor der Schulter (L, R)."""
    aus = []
    for w in bew.haltungen:
        e, f = bew.mod.ecken(w), bew.mod.rahmen(w)
        klaue = [bew.mod.hand[g] @ f[ARME[g][1]][:3, :3] + f[ARME[g][1]][3, :3] - f[ARME[g][0]][3, :3] for g in "LR"]
        aus.append([max(e[4][:, 2].max(), e[6][:, 2].max()) - max(e[1][:, 2].max(), e[2][:, 2].max()), klaue[0][2], klaue[1][2]])
    return np.array(aus) * GROESSE * 100


UMRISS = dict(ab=9, frei=20)      # erste Ticks kommen aus dem Kriechen; in den letzten geht er in die Ruhehaltung, die vorn aufstuetzt


def pruefe_umriss(bew, name):
    u, schlag, bis = umriss(bew), bew.ZUSCHLAG, bew.dauer - UMRISS["frei"]
    vor = u[UMRISS["ab"]:schlag + 1, 0]
    traegt = [(u[t, 1 + "LR".index(g)], g, t) for g in "LR" for a in bew.auflagen[g] for t in range(max(a[0], UMRISS["ab"]), min(a[1], bis) + 1)]
    ansage, landung = max(x for x in traegt if x[2] < bew.ab), max(x for x in traegt if x[2] >= bew.an)
    letzte = [t for t in range(schlag) if u[t, 0] > 0]
    print(f"  Umriss {name}: Unterarm/Klaue gegen Gesicht, Tick {UMRISS['ab']}-{schlag}: hoechstens {vor.max():+.0f} cm (Tick {UMRISS['ab'] + int(vor.argmax())}),"
          f" zuletzt davor in Tick {letzte[-1] if letzte else '-'}; im Zuschlagen bis {u[schlag:bew.an + 6, 0].max():+.0f} cm\n  Klaue am Boden gegen Schulter:"
          f" Ansage hoechstens {ansage[0]:+.0f} cm (Tick {ansage[2]}), Landung {landung[0]:+.0f} cm (Tick {landung[2]}); Tick {bis + 1}-{bew.dauer} Rueckkehr in die Ruhehaltung")
    print("  je Tick " + " ".join(f"{t}:{x:+.0f}" for t, x in enumerate(u[:, 0]) if t <= bew.an + 6))
    aus = [f"Tick {t}: Unterarm/Klaue {u[t, 0]:.0f} cm vor dem Gesicht" for t in range(UMRISS["ab"], schlag + 1) if u[t, 0] > 0]
    return aus + [f"{g} Tick {t}: Klaue traegt {x:.0f} cm vor der Schulter" for x, g, t in traegt if x > 0]


def pruefe(fassung, ende, verderben=False, **mehr):
    bew = bewegung(fassung, ende, **mehr)
    if verderben:
        for t, w in enumerate(bew.haltungen):
            w[AT["RootLift"]] -= .06
            w[AT["Forward"]] += .05 * np.sin(t)
            w[AT["UpperArmLeft"]] *= -1
    mod, befunde = bew.mod, []
    ecken = [bew.ecken(t) for t in range(bew.dauer + 1)]
    rutsch, rest = 0, 0
    for g in "LRlr":
        teil, kontakt = (ARME[g][1], mod.hand[g]) if g in ARME else (BEINE[g][1], mod.zeh[g])
        rest = max([rest] + [r for r in bew.fehler[g].values()])
        zu = {t: r for t, r in bew.fehler[g].items() if r > GRENZE["rest"]}
        if zu:
            befunde.append(f"{g}: Auflage nicht erreichbar, Ticks {', '.join(f'{t}:{r * 1000:.0f}mm' for t, r in zu.items())}")
        for a in bew.auflagen[g] if fassung in "NDXYZ" else bew._glied(g)[0]:
            if fassung in "NDXYZ" and len(a) > 4:   # scharrt mit Absicht
                a = (a[5], a[1])
            orte = []
            for t in range(a[0], min(a[1], bew.dauer) + 1):
                f = mod.rahmen(bew.haltungen[t])[teil]
                p = kontakt @ f[:3, :3] + f[3, :3]
                p = bew._welt(p[[0, 2]], t) if fassung in "NDXYZ" else p[[0, 2]] + [0, bew.weg(t)]
                orte.append(p[[0, 1] if g in ARME or fassung in "NDXYZ" else [1]] * GROESSE)
            s = max(np.linalg.norm(o - orte[0]) for o in orte)
            rutsch = max(rutsch, s)
            if s > GRENZE["rutsch"]:
                befunde.append(f"{g} Tick {a[0]}-{a[1]}: rutscht {s * 100:.1f} cm")
        for t, s in streift(bew, ecken, g) if fassung in "NDXYZ" else []:
            befunde.append(f"{g} Tick {t}: streift in der Luft ueber den Boden, {s * 100:.0f} cm in einem Tick")
    if ende == "treffer":
        # Punkte auf jeder Flaeche: Ecken, Kantenmitten und Schwerpunkt
        z0, tiefst = (bew.null if fassung in "NDXYZ" else bew.vor + bew.weit) * GROESSE + JAEGER["vor"], []
        for t, e in enumerate(ecken):
            for i, (x, d) in enumerate(zip(e, mod.dreiecke)):
                q = x[d] * GROESSE
                q = np.concatenate([q[:, 0], (q[:, 0] + q[:, 1]) / 2, (q[:, 1] + q[:, 2]) / 2, (q[:, 0] + q[:, 2]) / 2, q.mean(1)])
                q = q[q[:, 1] < JAEGER["hoch"]]
                if len(q):
                    tiefst.append((JAEGER["halb"] - np.hypot(q[:, 0], q[:, 2] - z0).min(), t, TEILE[i]))
        # Fassung B rammt ihn: Kopf und Rumpf duerfen anstossen, mehr nicht
        drin = [x for x in tiefst if x[0] > (RAMMT if fassung == "Y" and x[2] in ("head", "torso") else GRENZE["jaeger"])]
        naechst = max(tiefst)
        print(f"\n{fassung}: Abstand zum Jaeger mindestens {-naechst[0] * 100:.1f} cm ({naechst[2]}, Tick {naechst[1]})")
        for teil in dict.fromkeys(x[2] for x in drin):
            l = [x for x in drin if x[2] == teil]
            befunde.append(f"{teil} im Jaeger, Ticks {min(x[1] for x in l)}-{max(x[1] for x in l)}, bis {max(l)[0] * 100:.0f} cm tief (Tick {max(l)[1]})")
    tief = [min(x[:, 1].min() for x in e) * GROESSE for e in ecken]
    boden = {}
    for t, y in enumerate(tief):
        if y < GRENZE["boden"]:
            boden.setdefault(TEILE[int(np.argmin([x[:, 1].min() for x in ecken[t]]))], []).append((t, y))
    for wer, l in boden.items():
        befunde.append(f"{wer} im Boden, Ticks {l[0][0]}-{l[-1][0]} ({len(l)}), hoechstens {-min(y for _, y in l) * 100:.1f} cm")
    h = np.array(bew.haltungen)
    v = np.abs(np.diff(h, axis=0))
    v[:, [13, 19]] = 0
    v = np.minimum(v, np.abs(360 - v))    # eine volle Drehung weiter ist dieselbe Haltung
    for t, i in zip(*np.where(v > GRENZE["tempo"])):
        befunde.append(f"Tick {t}->{t + 1}: Wert {i} springt {v[t, i]:.0f} Grad")
    for g in "LRlr":
        falsch = [t for t in range(bew.dauer + 1) if beuge(bew.haltungen[t], g) < 0]
        if falsch:
            befunde.append(f"{g}: Gelenk knickt falsch herum, Ticks {falsch[0]}-{falsch[-1]} ({len(falsch)})")
    kopf = [max(e[1][:, 1].max(), e[0][:, 1].max()) * GROESSE for e in ecken]
    alles = [max(x[:, 1].max() for x in e) * GROESSE for e in ecken]
    null = durchdringung(mod, np.zeros(20))
    schlimm = {}
    for t in range(bew.dauer + 1):
        for p, n in durchdringung(mod, bew.haltungen[t]).items():
            if n > null.get(p, 0) + 4:
                schlimm.setdefault(p, []).append((t, n))
    print(f"\n{fassung} {ende}: Dauer {bew.dauer} Ticks, Flug {bew.an - bew.ab}, Rest der Auflagen hoechstens {rest * 1300:.1f} mm, Rutschen {rutsch * 1000:.1f} mm,"
          f" tiefster Punkt {min(tief) * 100:.1f} cm,\n  Kopf/Kamm hoechstens {max(kopf):.2f} m (Tick {int(np.argmax(kopf))}), Klauen {max(alles):.2f} m,"
          f" schnellstes Gelenk {v.max():.0f} Grad/Tick (Tick {int(np.argmax(v.max(1)))}, Wert {int(np.argmax(v.max(0)))}), Fuesse im Flug hoechstens"
          f" {max(min(x[:, 1].min() for x in ecken[t][7:]) for t in range(bew.ab, bew.an + 1)) * GROESSE:.2f} m")
    phasen = [("aus dem Kriechen", 0, 7), ("Ansage", 8, bew.ab), ("Flug", bew.ab + 1, bew.an - 1), ("Landung", bew.an, bew.an + 20),
              ("Aufstehen", bew.an + 21, bew.dauer - 12), ("in Ruhe/Kriechen", bew.dauer - 11, bew.dauer)]
    e = np.array([[ellbogen(mod, w, s) for s in "LR"] for w in bew.haltungen]).max(1)
    print("  groesster Ellbogenwinkel (180 = gestreckt): " + ", ".join(f"{n} {e[a:b + 1].max():.0f} (Tick {a + int(e[a:b + 1].argmax())})" for n, a, b in phasen))
    if fassung in "XYZ":
        befunde += pruefe_umriss(bew, bew.f["titel"])
    for p, l in schlimm.items():
        befunde.append(f"{p[0]} in {p[1]}: Ticks {l[0][0]}-{l[-1][0]} ({len(l)}), hoechstens {max(n for _, n in l)} Ecken")
    for b in befunde[:40]:
        print("  !", b)
    return befunde


if __name__ == "__main__":
    welche = [a for a in sys.argv[1:] if a in "ABNDXYZ"] or ["A", "B", "N", "D"]
    alle = [b for f in welche for e in (("treffer",) if f in "XZ" else ("treffer", "daneben")) for b in pruefe(f, e, "--gegenprobe" in sys.argv)]
    if "--drehung" in sys.argv:   # so weit steht der Spieler nach dem Danebenspringen zur Seite
        for winkel in map(float, sys.argv[sys.argv.index("--drehung") + 1].split(",")):
            print(f"\n--- Drehung um {winkel:.0f} Grad")
            for f in [x for x in welche if x in "NDXYZ"]:
                alle += pruefe(f, "daneben", winkel=winkel)
    print(f"\n{len(alle)} Befunde")
