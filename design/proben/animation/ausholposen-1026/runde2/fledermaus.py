"""Fledermaus, Speien (#1026 Runde 2): heutige Darstellung und zwei Entwuerfe, je Tick.

t = Ticks seit Beginn des Ausholens (60 je Sekunde). Ausholen 0..24 (balance.json: spitWindUpTime 0.4 s), Schuss bei 24.
Heute (BatViews/BatPose): die Fluegel schlagen mit 7 Hz weiter, nur eine rote Toenung waechst.
Winkel wie BatPose (Koerper, Kopf, Kiefer, Fluegel hoch, Fluegel zurueck), dazu neu: Drehung der Flughaut um die
Spannweite (it, vorn hoch) - beim Einbau braucht BatAngles dafuer ein Feld. "kipp" ist der Teil der Koerperneigung,
den die Fluegel nicht mitmachen (sie werden am Ansatz zurueckgedreht).
"""
import math
import os

import numpy as np

import rig

TEILE = rig.BAT_TEILE
AUSHOLEN = 24
NACH = 36          # ab hier wieder der normale Fluegelschlag
ORT = np.array([0.0, 2.4, 0.0])     # Unterkante 2,2 m (BodySizes.Bat.HoverHeight) + halbe Koerperhoehe
TOENUNG = (255, 60, 50)

FELDER = ["body", "head", "jaw", "iu", "ou", "ib", "ob", "it", "rise", "vor", "kreuz", "kipp"]


def P(**kw):
    return np.array([kw.get(f, 0.0) for f in FELDER], float)


def mischen(mitte, oben, unten, b):
    return mitte + (oben - mitte) * b if b >= 0 else mitte + (mitte - unten) * b


def schweben(t):
    """Der heutige Flatterzyklus (BatViews: phase = Zeit*7*2pi)."""
    phase = t / 60.0 * 7.0 * 2.0 * math.pi
    return P(body=15, jaw=-10, iu=mischen(8, 40, -35, math.sin(phase)), ou=mischen(4, 20, -15, math.sin(phase - 0.6)),
             rise=math.sin(phase) * 0.04)


def glut(t):
    """Heute: Toenung 0,25 + 0,65 * Fortschritt, nach dem Schuss sofort weg (BatViews)."""
    if 0 <= t < AUSHOLEN:
        return 0.25 + 0.65 * t / AUSHOLEN
    return 0.0


# --- Entwurf A "Mantel": die Fluegel schliessen sich vor der Brust zu einer dunklen Glocke, dann springen sie auf.
_MANTEL = dict(body=-30, head=36, jaw=-65, iu=-35, ou=-108, ib=-54, ob=-80, it=64, kreuz=7)


def _a_punkte():
    return [
        (0, schweben(0), rig.smooth),
        (3, P(body=12, head=5, jaw=-30, iu=42, ou=12, ib=-18, ob=-10, it=35, rise=0.04, kreuz=3), rig.aus),
        (8, P(rise=0.06, **dict(_MANTEL, ou=-116, iu=-38)), rig.aus),
        (11, P(rise=0.06, **_MANTEL), rig.smooth),
        (19, P(rise=0.09, **dict(_MANTEL, head=42, jaw=-55)), rig.smooth),
        (23, P(rise=0.13, **dict(_MANTEL, body=-36, head=50, iu=-41, ou=-114, jaw=-70)), rig.smooth),
        (24, P(rise=0.13, **dict(_MANTEL, body=-36, head=50, iu=-41, ou=-114, jaw=-70)), rig.smooth),
        (27, P(body=40, head=-28, jaw=-65, iu=22, ou=14, it=72, rise=0.0, vor=0.10), rig.aus),
        (30, P(body=34, head=-18, jaw=-45, iu=-26, ou=-16, it=45, rise=-0.04, vor=0.06), rig.smooth),
        (NACH, schweben(NACH), rig.smooth),
    ]


# --- Entwurf B "Krallen": die Fluegel reissen hoch zu einem hellen W, dann schlagen sie nach unten durch.
_KRALLE = dict(body=55, head=-34, jaw=-62, iu=45, ou=-90, ib=-10, it=80)


def _b_punkte():
    return [
        (0, schweben(0), rig.smooth),
        (6, P(rise=0.15, **dict(_KRALLE, iu=54, ou=-98, head=-40)), rig.aus),
        (9, P(rise=0.14, **_KRALLE), rig.smooth),
        (18, P(rise=0.15, **dict(_KRALLE, iu=42, ou=-82, head=-28)), rig.smooth),
        (23, P(rise=0.19, vor=-0.07, **dict(_KRALLE, body=66, head=-18, iu=58, ou=-104, jaw=-70)), rig.smooth),
        (24, P(rise=0.19, vor=-0.07, **dict(_KRALLE, body=66, head=-18, iu=58, ou=-104, jaw=-70)), rig.smooth),
        (27, P(body=0, head=8, jaw=-70, iu=-42, ou=-30, ib=-30, ob=-25, it=35, rise=0.02, vor=0.12), rig.aus),
        (31, P(body=10, head=2, jaw=-35, iu=-20, ou=-10, ib=-8, ob=-6, it=10, rise=-0.02, vor=0.05), rig.smooth),
        (NACH, schweben(NACH), rig.smooth),
    ]


PUNKTE = {"a": _a_punkte(), "b": _b_punkte()}
NAMEN = {"heute": "HEUTE", "a": "ENTWURF A MANTEL", "b": "ENTWURF B KRALLEN"}


def werte(art, t):
    if art == "heute" or t <= 0 or t >= NACH:
        return schweben(t)
    return rig.spur(t, PUNKTE[art])


def zittern(art, t):
    """Kleines Beben in der gehaltenen Pose: Versatz in x (m) und Zusatzwinkel der Fluegel (Grad)."""
    if art == "heute" or not 9 <= t < AUSHOLEN:
        return 0.0, 0.0
    s = t / 60.0
    staerke = min(1.0, (t - 9) / 10.0)
    return math.sin(s * 95) * 0.010 * staerke, math.sin(s * 78) * 3.0 * staerke


def drehungen(art, t):
    w = dict(zip(FELDER, werte(art, t)))
    dx, beben = zittern(art, t)
    d = {"body": rig.lift(w["body"]), "head": rig.lift(w["head"]), "jaw": rig.lift(w["jaw"])}
    for s, n in ((-1, "nx"), (1, "px")):
        zurueck = w["ib"] - (w["kreuz"] if s > 0 else 0.0)     # ein Fluegel liegt vor dem anderen
        d["wing_in_" + n] = rig.lift(-w["kipp"]) @ rig.Ry(zurueck * s) @ rig.Rz((w["iu"] + beben) * s) @ rig.lift(w["it"])
        d["wing_out_" + n] = rig.Ry(w["ob"] * s) @ rig.Rz(w["ou"] * s)
    figur = rig.T(ORT + np.array([dx, w["rise"], w["vor"]]))
    return figur, d


def modell():
    return rig.Modell(os.path.join(rig.ROOT, "assets", "models", "bat.glb"), TEILE)


def rahmen(m, art, t):
    figur, d = drehungen(art, t)
    return m.rahmen(figur, d)
