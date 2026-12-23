"""Filme und Blaetter aus Spielersicht (Ghul auch von der Seite), Tick fuer Tick aus dem echten Ablauf.

Aufruf (Blender-Python):
  python film.py <auftrag> <lauf.json> <ordner mit ghoul*.glb> <ordner fuer Einzelbilder> [<ergebnis-ordner>]
Auftraege: ghul_spieler, ghul_seite, fledermaus (Einzelbilder), blatt_ghul, blatt_fledermaus (PNG ins Ergebnis).
Die mp4 baut filme.sh (ruft dieses Skript auf; 60 Bilder = 60 Ticks, Zeitlupe ein Viertel).
"""
import math
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bild          # noqa: E402
import rig           # noqa: E402
import ghul as G     # noqa: E402
import fledermaus as F   # noqa: E402

MITTE_X = 7.0          # der Gang im Ablauf liegt um x = 7; fuers Bild wird er auf x = 0 geschoben
_gaenge = {}


def gang(auge, ziel, vfov, **kw):
    key = (tuple(np.round(auge, 2)), tuple(np.round(ziel, 2)), vfov, tuple(sorted(kw.items())))
    if key not in _gaenge:
        kam = bild.Kamera(auge, ziel, vfov)
        _gaenge[key] = (kam, bild.gang(kam, **kw))
    return _gaenge[key]


def augen(m, puffer, kam, rahmen, progress):
    """GhoulViews: zwei leuchtende Kaestchen in den Hoehlen, drei Stufen Rot."""
    if progress <= 0:
        return
    farbe = [(150, 20, 30), (200, 30, 40), (225, 58, 48)][min(2, int(progress * 3 + 1e-4))]
    tilt, roll = math.radians(14), math.radians(10)
    up = np.array([math.sin(roll), math.cos(roll) * math.cos(tilt), -math.sin(tilt) * math.cos(roll)])
    vorn = np.array([0.0, math.sin(tilt), math.cos(tilt)])
    vorn -= up * vorn.dot(up)
    vorn /= np.linalg.norm(vorn)
    seite = np.cross(up, vorn)
    halb = np.array([0.012, 0.009, 0.006])
    ecken = np.array([[x, y, z] for x in (-1, 1) for y in (-1, 1) for z in (-1, 1)], float) * halb
    tri = np.array([[0, 1, 3], [0, 3, 2], [4, 6, 7], [4, 7, 5], [0, 4, 5], [0, 5, 1],
                    [2, 3, 7], [2, 7, 6], [0, 2, 6], [0, 6, 4], [1, 5, 7], [1, 7, 3]])
    for vz in (-1, 1):
        mitte = G.KOPFMITTE - 0.005 * up + seite * 0.032 * vz + vorn * 0.052
        lokal = mitte + ecken @ np.stack([seite, up, vorn]) - m.piv["head"]
        welt = lokal @ rahmen["head"][:3, :3].T + rahmen["head"][:3, 3]
        puffer.dreiecke(kam, welt, np.ones(8), np.zeros((8, 2)), tri, farbe=farbe, glut=1.0)


def ghul_bild(m, x, pose_figur, ansicht):
    """Ein Bild des Ghuls am Tick x. ansicht: 'spieler' (Auge des Spielers) oder 'seite'."""
    pose, figur = pose_figur
    gx, gz = x["gx"] - MITTE_X, x["gz"]
    lage = rig.T([gx, 0.0, gz]) @ rig.Ry(math.degrees(math.atan2(x["fx"], x["fz"])))
    rahmen = G.rahmen(m, pose, lage @ figur)
    if ansicht == "spieler":
        auge = (x["px"] - MITTE_X, 1.6, x["pz"])
        kam, hinten = gang(auge, (gx, 0.45, gz), bild.VFOV, breite=10.0, von=0, bis=18)
    else:
        kam, hinten = gang((gx + 3.1, 1.05, gz - 0.2), (gx, 0.66, gz - 0.2), 45.0, breite=10.0, von=0, bis=18)
    p = hinten.kopie()
    m.zeichnen(p, kam, rahmen)
    augen(m, p, kam, rahmen, x["windUp"])
    return p.bild()


def ghul_reihe(lauf):
    """Der erste Angriff je Lauf: 20 Ticks vor dem Ausholen bis 45 Ticks nach der Erholung."""
    for name, titel in (("ghul_bleibt", "SPIELER BLEIBT"), ("ghul_weicht", "SPIELER WEICHT AUS")):
        reihe = lauf[name]
        von = next(x["t"] for x in reihe if x["state"] == "WindingUp") - 20
        for x in reihe[von:von + 20 + 30 + 36 + 45]:
            yield titel, x


def phase_text(x):
    if x["state"] == "WindingUp":
        return f"AUSHOLEN {round(x['windUp'] * 30):2d}/30"
    if x["state"] == "Recovering":
        return f"ERHOLUNG {x['r']:2d}/36"
    return "KRIECHT" if x["crawl"] > 0.3 else "STEHT"


def ghul_filme(lauf, m, ansicht, ordner):
    tab = G.erholung_tabelle(m)
    os.makedirs(ordner, exist_ok=True)
    for i, (titel, x) in enumerate(ghul_reihe(lauf)):
        halb = []
        for art in ("heute", "neu"):
            pose_figur = G.heute(x) if art == "heute" else G.neu(tab, x)
            img = ghul_bild(m, x, pose_figur, ansicht)[:, 187:667].copy()
            bild.text(img, art, 8, 8, 3)
            bild.text(img, phase_text(x), 8, 456, 2)
            halb.append(img)
        ganz = np.concatenate([halb[0], np.zeros((480, 4, 3), np.uint8), halb[1]], 1)
        bild.text(ganz, titel, 8, 40, 2)
        bild.png_schreiben(os.path.join(ordner, f"{i:04d}.png"), ganz)


def fledermaus_bild(m, art, t, abstand, bg_kam):
    kam, hinten = bg_kam
    p = hinten.kopie()
    m.zeichnen(p, kam, F.rahmen(m, art, t), blitz=(F.TOENUNG, F.glut(t)))
    return p.bild()


def fledermaus_filme(m, ordner):
    """Drei Felder (heute, A, B), zwei Entfernungen; davor und danach laeuft der normale Fluegelschlag."""
    os.makedirs(ordner, exist_ok=True)
    i = 0
    for abstand in (5.0, 8.0):
        bg = gang((0.0, 1.6, abstand), (0.0, 2.3, 0.0), bild.VFOV, breite=6.0, von=-4, bis=int(abstand) + 2)
        for t in range(-30, 64):
            felder = []
            for art in ("heute", "a", "b"):
                F.PHASE = 0.0
                img = fledermaus_bild(m, art, t, abstand, bg)[90:390, 277:577].copy()
                bild.text(img, F.NAMEN[art], 6, 6, 2)
                felder.append(img)
            strich = np.zeros((300, 4, 3), np.uint8)
            ganz = np.concatenate([felder[0], strich, felder[1], strich, felder[2]], 1)
            stand = "" if t < 0 else (f"AUSHOLEN {t:2d}/24" if t < 24 else ("SCHUSS" if t < 30 else "DANACH"))
            bild.text(ganz, f"{abstand:.0f} M  {stand}", 6, 276, 2)
            # nearest-Vergroesserung: die Pixel bleiben die des Spiels
            ganz = np.repeat(np.repeat(ganz, 2, 0), 2, 1)
            bild.png_schreiben(os.path.join(ordner, f"{i:04d}.png"), ganz)
            i += 1


def blatt_ghul(lauf, m, ziel):
    tab = G.erholung_tabelle(m)
    reihe = lauf["ghul_bleibt"]
    schlag = next(x["t"] for x in reihe if "GhoulStruck" in x["events"])
    ticks = [schlag - 30, schlag - 8, schlag - 4, schlag - 2, schlag - 1] + [schlag + r for r in (0, 3, 7, 11, 15, 19, 23, 27, 31, 35, 36)]
    zeilen = []
    for t in ticks:
        x = reihe[t]
        felder = []
        for ansicht in ("spieler", "seite"):
            for art in ("heute", "neu"):
                pose_figur = G.heute(x) if art == "heute" else G.neu(tab, x)
                img = ghul_bild(m, x, pose_figur, ansicht)[30:420, 227:627].copy()
                bild.text(img, f"{art} {phase_text(x)}", 6, 6, 2)
                felder.append(img)
        strich = np.zeros((390, 6, 3), np.uint8)
        zeilen.append(np.concatenate([felder[0], felder[1], strich, felder[2], felder[3]], 1))
        zeilen.append(np.zeros((6, zeilen[-1].shape[1], 3), np.uint8))
    bild.png_schreiben(ziel, np.concatenate(zeilen, 0))


def blatt_fledermaus(m, ziel):
    zeilen = []
    for abstand, zoom in ((5.0, 2), (8.0, 3)):
        bg = gang((0.0, 1.6, abstand), (0.0, 2.3, 0.0), bild.VFOV, breite=6.0, von=-4, bis=int(abstand) + 2)
        b, h = 420 // zoom, 330 // zoom
        for art in ("heute", "a", "b"):
            felder = []
            for t in (0, 3, 6, 11, 18, 23, 25, 27, 31):
                F.PHASE = 0.0
                img = fledermaus_bild(m, art, t, abstand, bg)[240 - h // 2:240 + h // 2, 427 - b // 2:427 + b // 2]
                img = np.repeat(np.repeat(img, zoom, 0), zoom, 1).copy()
                bild.text(img, f"{art} {t} {abstand:.0f}M", 6, 6, 2)
                felder.append(img)
            zeilen.append(np.concatenate(felder, 1))
            zeilen.append(np.zeros((6, zeilen[-1].shape[1], 3), np.uint8))
    bild.png_schreiben(ziel, np.concatenate(zeilen, 0))


def main():
    auftrag, lauf_pfad, modelle, ordner = sys.argv[1:5]
    lauf = G.lade_lauf(lauf_pfad)
    if auftrag.startswith("ghul") or auftrag == "blatt_ghul":
        m = G.modell(os.path.join(modelle, "ghoul.glb"))
    if auftrag == "ghul_spieler":
        ghul_filme(lauf, m, "spieler", ordner)
    elif auftrag == "ghul_seite":
        ghul_filme(lauf, m, "seite", ordner)
    elif auftrag == "fledermaus":
        fledermaus_filme(F.modell(), ordner)
    elif auftrag == "blatt_ghul":
        os.makedirs(sys.argv[5], exist_ok=True)
        blatt_ghul(lauf, m, os.path.join(sys.argv[5], "ghul_blatt.png"))
    elif auftrag == "blatt_fledermaus":
        os.makedirs(sys.argv[5], exist_ok=True)
        blatt_fledermaus(F.modell(), os.path.join(sys.argv[5], "fledermaus_blatt.png"))
    else:
        raise SystemExit("unbekannter Auftrag " + auftrag)


if __name__ == "__main__":
    main()
