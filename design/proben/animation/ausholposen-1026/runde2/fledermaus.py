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
PHASE = 0.0        # Stand des Fluegelschlags beim Beginn (Ticks); im Spiel beliebig, gemessen wird ueber 8 Staende
EIN, AUS_AB = 3, 30        # Entwurf blendet in 0..3 ein und ab 30 bis NACH wieder in den Schlag

FELDER = ["body", "head", "jaw", "iu", "ou", "ib", "ob", "it", "rise", "vor", "kreuz", "kipp"]


def P(**kw):
    return np.array([kw.get(f, 0.0) for f in FELDER], float)


def mischen(mitte, oben, unten, b):
    return mitte + (oben - mitte) * b if b >= 0 else mitte + (mitte - unten) * b


def schweben(t):
    """Der heutige Flatterzyklus (BatViews: phase = Zeit*7*2pi)."""
    phase = (t + PHASE) / 60.0 * 7.0 * 2.0 * math.pi
    return P(body=15, jaw=-10, iu=mischen(8, 40, -35, math.sin(phase)), ou=mischen(4, 20, -15, math.sin(phase - 0.6)),
             rise=math.sin(phase) * 0.04)


def glut(t):
    """Heute: Toenung 0,25 + 0,65 * Fortschritt, nach dem Schuss sofort weg (BatViews; bei t = 0 noch keine)."""
    if 0 < t < AUSHOLEN:
        return 0.25 + 0.65 * t / AUSHOLEN
    return 0.0


# Beide Entwuerfe drehen den Aussenfluegel nie um die Hochachse (ob = 0): das reisst die Flughaut an der Naht auf
# (bis 35 cm, gemessen am ersten Versuch). Alles Schliessen und Oeffnen laeuft ueber Innenfluegel, Haut-Drehung (it)
# und Aussenfluegel hoch/runter.

# --- Entwurf A "Schild": die Fledermaus richtet sich auf und reisst beide Fluegel als helle Flaechen hoch neben den
# Kopf (aus einem flachen Strich wird ein Block), bebt, und schlaegt sie beim Schuss nach unten durch.
_SCHILD = dict(body=40, head=-30, jaw=-62, iu=62, ou=20, ib=-20, it=30)


def _a_punkte():
    hoch = dict(_SCHILD, body=52, head=-42, jaw=-70, iu=66, ou=16, ib=-24)
    return [
        (0, schweben(0), rig.smooth),
        (3, P(body=10, head=-8, jaw=-20, iu=-28, ou=-22, it=12, rise=-0.04), rig.aus),       # Gegenbewegung: ducken
        (8, P(rise=0.13, **dict(_SCHILD, body=44, head=-36, iu=70, ou=14)), rig.aus),        # hochreissen, ueberschwingen
        (11, P(rise=0.09, **_SCHILD), rig.smooth),
        (19, P(rise=0.10, **dict(_SCHILD, iu=54, ou=26, jaw=-52)), rig.smooth),              # Fluegel weiten sich
        (23, P(rise=0.15, vor=-0.08, **hoch), rig.smooth),                                   # letzte Spannung
        (24, P(rise=0.15, vor=-0.08, **hoch), rig.smooth),
        (27, P(body=0, head=10, jaw=-70, iu=-42, ou=-30, ib=-10, it=20, vor=0.12), rig.aus),  # Schlag nach unten
        (31, P(body=10, head=0, jaw=-30, iu=-20, ou=-10, it=8, rise=-0.02, vor=0.05), rig.smooth),
        (NACH, schweben(NACH), rig.smooth),
    ]


# --- Entwurf B "Umhang": die Fledermaus schlaegt sich in ihre Fluegel wie in einen Umhang (breit wird schmal und
# hoch, hell wird dunkel), hebt darin den Kopf und reisst den Umhang beim Schuss weit auf.
_UMHANG = dict(body=-25, head=35, jaw=-65, iu=-55, ou=-20, ib=-66, it=20, kreuz=14)


def _b_punkte():
    eng = dict(_UMHANG, body=-30, head=46, jaw=-70, iu=-60, ou=-14)
    return [
        (0, schweben(0), rig.smooth),
        (3, P(body=20, head=-14, jaw=-25, iu=42, ou=12, it=25, rise=0.06), rig.aus),          # Gegenbewegung: ausholen
        (9, P(rise=-0.02, **dict(_UMHANG, iu=-62, ib=-70)), rig.aus),                         # zuschlagen
        (12, P(**_UMHANG), rig.smooth),
        (19, P(rise=0.02, **dict(_UMHANG, head=42, jaw=-52)), rig.smooth),                    # Kopf hebt sich
        (23, P(rise=0.05, vor=-0.06, **eng), rig.smooth),
        (24, P(rise=0.05, vor=-0.06, **eng), rig.smooth),
        (27, P(body=48, head=-40, jaw=-70, iu=-20, ou=-18, it=40, rise=0.02, vor=0.10), rig.aus),  # aufreissen
        (31, P(body=30, head=-20, jaw=-35, iu=-2, ou=-6, it=20, vor=0.04), rig.smooth),
        (NACH, schweben(NACH), rig.smooth),
    ]


PUNKTE = {"a": _a_punkte(), "b": _b_punkte()}
NAMEN = {"heute": "HEUTE", "a": "ENTWURF A SCHILD", "b": "ENTWURF B UMHANG"}


def werte(art, t):
    """Schlag und Entwurf, mit Gewicht ueberblendet: so gibt es aus jedem Stand des Schlags keinen Sprung."""
    schlag = schweben(t)
    if art == "heute" or t <= 0 or t >= NACH:
        return schlag
    w = rig.smooth(t / EIN) * (1.0 - rig.smooth((t - AUS_AB) / (NACH - AUS_AB)))
    return schlag + (rig.spur(t, PUNKTE[art]) - schlag) * w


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
