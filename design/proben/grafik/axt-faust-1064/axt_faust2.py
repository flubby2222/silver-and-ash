"""Probestueck Issue #1064: Axt mit geschlossener Faust um den Stiel.

Die Faust (mit Handschuhschaft und Bruecke bis in die Manschette) steckt in der Axt-Datei, weil nur die Axt der Ruhe-
Drehung folgt (Anheben 90 Grad, Vorschieben 0,20 m); Manschette und Unterarm (club_hand.glb) bleiben am Griffpunkt.
Die Lage der Faust wird aus der Pose-Mathematik des Spiels gerechnet (axt_haltung.py neben diesem Skript).

Aufruf (aus dem Repository-Wurzelverzeichnis):
  blender --background --python design/proben/grafik/axt-faust-1064/axt_faust.py -- <variante> <ausgabeordner>
Varianten (je Schritt genau eine Sache anders: A -> B das Handgelenk, A -> C die Stelle am Stiel; alle Faeuste sitzen zum Stielende hin verschoben, damit die Bruecke die Manschette nicht schneidet):
  A  Handgelenk zielt vom Manschettenmund auf den Griffpunkt (die Hand sitzt am Stiel, der Schaft knickt leicht)
  B  Handgelenk liegt gerade in der Manschettenachse (der Stiel steht seitlich davor)
  C  wie A, aber die Faust sitzt 20 mm weiter zum Stielende hin (-40 statt -20 mm vom Stiel-Ursprung)
Ergebnis: axt_faust_<variante>.glb und .png, dazu Messwerte auf der Konsole (Zeilen mit MESS).
"""
import json
import math
import os
import sys

import bpy
import numpy as np

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "..", ".."))
sys.path[:0] = [os.path.dirname(os.path.abspath(__file__)), os.path.join(ROOT, "tools", "models")]
import axt_haltung as AH            # noqa: E402
import hand_bausteine as HB         # noqa: E402
import ausruestung_bausteine as AB  # noqa: E402

# Runde 14: Daumen ohne Endglied (Mittelhandknochen + Grundglied, Kuppe am IP-Gelenk); AXT_DAUMEN_GLIEDER=3 = Runde 13 (mit Endglied).
# Geplant wird weiter die Bahn mit drei Gliedern, nur das Netz kuerzt (hand_bausteine.daumen_netzkette).
HB.DAUMEN_GLIEDER = int(os.environ.get("AXT_DAUMEN_GLIEDER", "2"))
import figur_bausteine as FB        # noqa: E402
import textur_bausteine as TB       # noqa: E402

S = 1.8                              # Dateimassstab: Meter -> Aermel-Datei
SPIEGEL = os.environ.get("AXT_SPIEGEL", "1") == "1"   # Daumenseite: gespiegelte Hand (Pfeil der Stielneigung, siehe Bericht)
K_HAND = float(os.environ.get("AXT_K", "0.60"))   # Handgroesse gegenueber der natuerlichen Handschuhhand (Runde 1 = 1.0)
STULPE = float(os.environ.get("AXT_STULPE", "0.022"))   # Laenge des Handschuhschafts (natuerliche Hand, Meter)
FASSUNG = "key"                      # "spiel" (um 280 Dreiecke) oder "key" (um 450)
RAMP_RECT = (64, 80, 128, 104)       # freies Feld im Atlas der Axt (x0, y0, x1, y1; y von unten)
GLOVE = np.array((74, 66, 66), float)   # Handschuh der Aermel-Familie (arm.py GLOVE2)
STUFEN = (0.34, 0.48, 0.62, 0.78, 0.94, 1.10, 1.28, 1.50)
LICHT = np.array((-0.35, 0.80, 0.50))   # Licht von oben vorn (Aermel-Datei-Achsen)


def args():
    a = sys.argv[sys.argv.index("--") + 1:]
    return a[0], a[1]


def stiel_linie(M):
    """Stiel in Metern im Aermel-Raum: (Punkt, Richtung)."""
    o = AH.punkt(M, (0, 0, 0)) / S
    d = AH.richtung(M, (0, 0, 1))
    return o, d / np.linalg.norm(d)


def _perp(v, d):
    """Anteil von v senkrecht zur Richtung d, normiert."""
    v = np.asarray(v, float)
    return HB._n(v - d * (v @ d))


def skaliert(welt, k):
    """Rahmen einer um k verkleinerten Hand: lokale (natuerliche) Punkte werden mit k multipliziert, dann in die Welt gebracht."""
    def w(P):
        return welt(np.asarray(P, float) * k)
    w.R, w.o, w.spiegeln = welt.R, welt.o, welt.spiegeln
    w.zurueck = lambda P: welt.zurueck(P) / k
    return w


def faust_bauen(variante, M):
    """Netze (Hand, Bruecke) in Metern im Aermel-Raum und Messwerte."""
    # Runde 4 (Urteil 2026-12-09): erst der Handschuh gerade an den Aermel, dann die Axt in die Hand, dann Finger schliessen.
    r = 0.0094
    verschub = float(os.environ.get("AXT_VERSCHUB", "-0.005"))
    Mh = AH.huelle_nach_kamera(0.0)
    z_ = np.array((0.0, 0.0, 1.0))
    ar = math.radians(float(os.environ.get("AXT_ARMROLL", "180")))
    zl = np.array((math.cos(ar), math.sin(ar), 0.0))  # Handflaeche, um die Unterarmachse gerollt
    global SPIEGEL
    SPIEGEL = os.environ.get("AXT_SPIEGEL", "1") == "1"      # Runde 8: echte linke Hand (gespiegeltes Netz), nicht aus der Determinante
    print("MESS spiegeln", SPIEGEL)
    W = np.array((0.0, 0.0, STULPE + float(os.environ.get("AXT_HOCH", "0.012"))))   # Handgelenk in der Aermelachse
    welt = skaliert(HB.rahmen(W, z_, zl, spiegeln=SPIEGEL), K_HAND)
    pgt = tuple(map(float, os.environ.get("AXT_PG", "0,0.065,0.05").split(",")))
    nei = math.radians(float(os.environ.get("AXT_NEIGUNG", "15")))
    xw, yw = HB._n(welt.R[:, 0]), HB._n(welt.R[:, 1])
    d2 = xw * math.cos(nei) * (1 if math.cos(ar) >= 0 else -1) + yw * math.sin(nei)      # Stiel (bei Rollung 180: Daumen kommt von der Klingenseite)  quer durch die Handflaeche, Klinge auf der Daumenseite
    o2 = welt(np.array(pgt))
    kd = math.radians(float(os.environ.get("AXT_KLINGE_DREH", "0")) + float(os.environ.get("AXT_AXT_DREH", "180")))
    b2 = HB._n(z_ - d2 * (z_ @ d2))                   # Schneide in Schlagrichtung (vom Unterarm weg)
    b2 = b2 * math.cos(kd) + np.cross(d2, b2) * math.sin(kd)
    o0, d0 = stiel_linie(M)
    b0 = AH.richtung(M, (float(os.environ.get("AXT_KLINGE", "1")), 0, 0))
    b0 = HB._n(b0 - d0 * (b0 @ d0))
    A, B = np.array((d0, b0, np.cross(d0, b0))), np.array((d2, b2, np.cross(d2, b2)))
    Rm = A.T @ B
    R4 = np.eye(4)
    R4[:3, :3], R4[3, :3] = Rm, (o2 - (o0 + d0 * verschub) @ Rm) * S
    M = M @ R4                                        # Axt-Datei -> Aermel-Datei, Axt liegt in der Hand
    o, d = stiel_linie(M)
    print("MESS stiel_in_aermelraum o", np.round(o, 4), "d", np.round(d, 3), "soll", np.round(d2, 3))
    abst = lambda P: np.linalg.norm(np.cross(np.atleast_2d(P) - o, d), axis=1) - r
    prot = []
    H = HB.anlegen(HB.haltung("faust"), abst, welt, finger=("zeige", "mittel", "ring", "klein"), luft=0.0015, fassung=FASSUNG, protokoll=prot)
    ol, dl = welt.zurueck(o), HB._n(welt.zurueck(o + d) - welt.zurueck(o))
    def aussen(name):
        pts, _ = HB.finger_kette(name, H)
        m = 0.5 * (pts[1] + pts[2])
        q = (m - ol) - dl * ((m - ol) @ dl)
        return m + HB._n(q) * float(os.environ.get("AXT_DAUMEN_AUF", "0.017"))
    # Auge der Ich-Sicht in lokalen Handachsen (Runde 9: ueber die Axt-Lage D @ axt_nach_kamera, wie ansicht.py sie platziert;
    # vorher fehlte die Drehung der Axt um den Stiel, das Auge lag um 180 Grad um den Stiel falsch)
    gd = math.radians(float(os.environ.get("AXT_AXT_DREH", "180")))
    Dd = np.eye(4)
    Dd[0, 0], Dd[0, 1], Dd[1, 0], Dd[1, 1] = math.cos(gd), math.sin(gd), -math.sin(gd), math.cos(gd)
    Ma0 = Dd @ AH.axt_nach_kamera(0.0)
    cam_axt = (-Ma0[3, :3]) @ np.linalg.inv(Ma0[:3, :3])
    cam = welt.zurueck((np.append(cam_axt, 1.0) @ M)[:3] / S)
    # Runde 10: Der Daumen greift auf der Aussenseite des Griffs (+z, Handflaechenseite, dort liegen auch die Fingerkuppen) um den Stiel,
    # nicht auf der Kameraseite. AXT_DAUMEN_SEITE=kamera stellt Runde 9 wieder her.
    if os.environ.get("AXT_DAUMEN_SEITE", "plus_z") == "plus_z":
        cam = np.asarray(ol, float) + np.array((0.0, 0.0, 1.0))
    if os.environ.get("AXT_DAUMEN", "stiel") == "stiel":
        # Runde 9: Daumen als geplante Bahn rund um den Stiel (tools/models/daumen_stiel.py)
        sys.path.insert(0, os.path.join(ROOT, "tools", "models"))
        import daumen_stiel as DS
        pr = []
        H, rep = DS.daumen_um_stiel(H, ol, dl, r / K_HAND, cam=cam, laenge_max=float(os.environ.get("AXT_DAUMEN_LMAX", "1.15")),
                                    kamera_gewicht=float(os.environ.get("AXT_DAUMEN_KAM", "0.01")),
                                    cmc_max=float(os.environ.get("AXT_DAUMEN_CMC", "10")) / 1000,
                                    versuche=int(os.environ.get("AXT_DAUMEN_VERSUCHE", "160")),
                                    seed=int(os.environ.get("AXT_DAUMEN_SEED", "7")),
                                    umfang_ziel=float(os.environ.get("AXT_DAUMEN_UMFANG", "130")), protokoll=pr)
        print("MESS daumen_stiel", rep)
        rest = 0.0
    elif os.environ.get("AXT_DAUMEN", "stiel") == "kuppe":
        # Runde 7: nur die Kuppe zielt, auf die Stieloberflaeche; Raster ueber Ort (s entlang des Stiels, theta um ihn) und Startposen
        rd = float(os.environ.get("AXT_DAUMEN_R", "29")) / 1000
        if os.environ.get("AXT_DAUMEN_BEZUG", "kamera") == "kamera":
            ep = _perp(cam - ol, dl)
        else:
            ep = _perp(np.array((0.0, 0.0, 1.0)), dl)
        ef = HB._n(np.cross(dl, ep))
        bestH, rest, bestk = None, 1e9, None
        for s_mm in range(int(os.environ.get("AXT_S0", "-20")), int(os.environ.get("AXT_S1", "50")) + 1, 10):
            for tdeg in range(-180, 180, 30):
                t = math.radians(tdeg)
                ziel = ol + dl * s_mm / 1000 + (ep * math.cos(t) + ef * math.sin(t)) * rd
                for ab, geg, dr in ((10, 10, 20), (50, 40, 60), (-10, -20, 0), (70, 60, 80)):
                    Hs = dict(H)
                    Hs["daumen"] = (ab, geg, dr, 30, 25)
                    Hs, k = HB.daumen_zielen(Hs, [ziel], nach_welt=welt, abstand=abst, mit_ballen=True, ruhe=0.02, grob=False, luft=0.0005, strafe=8.0)
                    tip = HB.daumen_kette(Hs)[0][-1]
                    sc = float(abst(welt(tip))) * 1000
                    # Daumen darf nicht nur an der Spitze, sondern muss mit IP und Kuppe nahe am Stiel liegen
                    ip = float(abst(welt(HB.daumen_kette(Hs)[0][-2]))) * 1000
                    sc = sc + 0.5 * ip
                    if sc < rest:
                        bestH, rest, bestk = Hs, sc, (s_mm, tdeg, round(float(k), 4))
        print("MESS kuppe_beste", bestk, "score", round(rest, 2))
        H = bestH
        rest = rest / 1000
    elif os.environ.get("AXT_DAUMEN", "stiel") == "bogen":
        # Runde 6: der Daumen legt sich als Bogen um den Stiel (Gegenseite der Finger): Grundgelenk auf der Handgelenkseite,
        # Mitte oben, Kuppe zur Fingerseite; Winkel theta um die Stielachse (0 = oben/Handflaechenseite, 90 = Richtung Finger).
        if os.environ.get("AXT_DAUMEN_BEZUG", "kamera") == "kamera":     # theta 0 = Seite des Stiels, die zum Auge zeigt
            ep = _perp(cam - ol, dl)
            ef = HB._n(np.cross(dl, ep))
        else:
            ep = _perp(np.array((0.0, 0.0, 1.0)), dl)
            ef = _perp(np.array((0.0, 1.0, 0.0)), dl)
        th = [math.radians(float(t)) for t in os.environ.get("AXT_DAUMEN_THETA", "-120,-60,0").split(",")]
        ss = [float(t) / 1000 for t in os.environ.get("AXT_DAUMEN_S", "-36,-34,-32").split(",")]
        rd = float(os.environ.get("AXT_DAUMEN_R", "29")) / 1000
        ziele = [ol + dl * q + (ep * math.cos(t) + ef * math.sin(t)) * rd for q, t in zip(ss, th)]
        print("MESS daumen_ziele_mm", [np.round(q * 1000, 1).tolist() for q in ziele], "ep", np.round(ep, 2).tolist(), "ef", np.round(ef, 2).tolist())
        if os.environ.get("AXT_DAUMEN_N", "2") == "2":       # nur IP und Kuppe zielen, das Grundgelenk sucht sich seinen Platz
            ziele = ziele[1:]
        bestH, rest = None, 1e9
        for ab in (-10, 25, 55, 85):                  # Mehrfachstart: die Koordinatensuche bleibt sonst in einer Mulde haengen
            for geg in (-30, 10, 50, 80):
                for dr in (-20, 30, 80):
                    Hs = dict(H)
                    Hs["daumen"] = (ab, geg, dr, 30, 25)
                    Hs, k = HB.daumen_zielen(Hs, ziele, nach_welt=welt, abstand=abst, mit_ballen=True, ruhe=0.02, grob=False,
                                             luft=float(os.environ.get("AXT_DAUMEN_LUFT", "0.002")),
                                             strafe=float(os.environ.get("AXT_DAUMEN_STRAFE", "4")))
                    if k < rest:
                        bestH, rest = Hs, k
        H = bestH
    else:
        H, rest = HB.daumen_zielen(H, [aussen("zeige"), aussen("mittel")], nach_welt=welt, abstand=abst, mit_ballen=True, ruhe=0.02)
    if os.environ.get("AXT_DEBUG") == "1":
        r_l = r / K_HAND
        f = lambda v: np.round(np.asarray(v) * 1000, 1).tolist()
        print("MESS lokal stiel o_mm", f(ol), "d", np.round(dl, 3).tolist(), "radius_mm", round(r_l * 1000, 1))
        for nm in ("zeige", "mittel", "ring", "klein"):
            print("MESS lokal", nm, [f(q) for q in HB.finger_kette(nm, H)[0]])
        for nm in ("zeige", "mittel", "ring", "klein"):
            print("MESS abst_mm", nm, [round(float(abst(welt(q))) * 1000, 1) for q in HB.finger_kette(nm, H)[0]])
        print("MESS abst_mm daumen", [round(float(abst(welt(q))) * 1000, 1) for q in HB.daumen_kette(H)[0]])
        print("MESS lokal kamera_mm", f(cam), "richtung_zum_stiel", np.round(HB._n(ol - cam), 2).tolist())
        print("MESS lokal daumen", [f(q) for q in HB.daumen_kette(H)[0]], "ziele", [f(q) for q in (aussen("zeige"), aussen("mittel"))])
    if os.environ.get("AXT_LOKAL_JSON"):                 # Diagnose: Geometrie in lokalen Handachsen (mm), fuer tmp-r9/plot.py
        json.dump({"o": (ol * 1000).tolist(), "d": dl.tolist(), "r": r / K_HAND * 1000, "cam": (cam * 1000).tolist(),
                   "finger": {nm: [(q * 1000).tolist() for q in HB.finger_kette(nm, H)[0]] for nm in ("zeige", "mittel", "ring", "klein")},
                   "daumen": [(q * 1000).tolist() for q in HB.daumen_kette(H)[0]]}, open(os.environ["AXT_LOKAL_JSON"], "w"))
    prot.append(("daumen", tuple(round(float(x), 1) for x in H["daumen"]), "rest", round(float(rest), 4)))
    teile = []
    orig = HB._schlauch
    def spur(m, *a, **k):
        v0 = len(m.v)
        orig(m, *a, **k)
        teile.append((v0, len(m.v)))
    HB._schlauch = spur
    n = HB.netz(H, FASSUNG, stulpe_laenge=STULPE)
    HB._schlauch = orig
    n.daumen_bereich = teile[5]                       # Mittelhand, vier Finger, Daumen
    Vh = welt(np.array(n.v))
    roll = 0.0
    print("MESS gewaehlt pg", pgt, "roll_grad", round(math.degrees(roll)), "haltung", prot)
    # Finger, die am Anschlag noch im Stiel stecken, werden auf die Stieloberflaeche gedrueckt (flach am Griff, wie im Griff)
    frei = float(os.environ.get("AXT_FREI", "0.0004"))
    rel = Vh - o
    q = rel - np.outer(rel @ d, d)
    rr = np.linalg.norm(q, axis=1)
    zu = rr < 0.0094 + frei
    print("MESS hochgedrueckt_punkte", int(zu.sum()), "max_mm", round(float(np.max(0.0094 + frei - rr[zu])) * 1000, 2) if zu.any() else 0.0)
    Vh = Vh + np.where(zu[:, None], q / np.maximum(rr, 1e-9)[:, None] * (0.0094 + frei - rr)[:, None], 0.0)
    if SPIEGEL:                                       # Spiegeln dreht den Umlaufsinn der Flaechen
        n.f = [tuple(reversed(f)) for f in n.f]
    y0 = welt(np.array((0.0, -STULPE, 0.0)))        # Ende des Handschuhschafts (Handgelenkraum -> Aermel-Raum)
    return n, Vh, welt, W, o, d, abst, y0, H, M, R4


def main():
    variante, out = args()
    os.makedirs(out, exist_ok=True)
    M = AH.axt_im_huellenraum(0.0)
    Minv = np.linalg.inv(M)
    M0 = M
    n, Vh, welt, W, o, d, abst, y0, H, M, R4 = faust_bauen(variante, M)
    Minv = np.linalg.inv(M)
    # AXT_AXT_DREH dreht die Axt um die Stielachse (Datei-z), der Aermel bleibt, wo er ohne diese Drehung stuende.
    g = math.radians(float(os.environ.get("AXT_AXT_DREH", "180")))
    D = np.eye(4)
    D[0, 0], D[0, 1], D[1, 0], D[1, 1] = math.cos(g), math.sin(g), -math.sin(g), math.cos(g)
    versatz = np.linalg.inv(M0) @ np.linalg.inv(D) @ M0 @ R4
    # Runde 11: Der Aermel liegt wie auf main (Manschettenachse = Stielachse in Ruhe); die Faust-Axt-Einheit bleibt starr, kippt aber als
    # Ganzes um einen Drehpunkt im Schaft, sodass der Handschuhschaft hoechstens AXT_KNICK Grad von der Manschettenachse abweicht.
    # AXT_KNICK=0 (Standard) = Runde 10. AXT_KIPP_SEITE = +1: der Stiel neigt sich zur Seite des Unterarms, -1: davon weg.
    T = np.eye(4)
    knick = math.radians(float(os.environ.get("AXT_KNICK", "0")))
    alt = os.environ.get("AXT_HALTUNG", "") == "alt"     # Runde 12: Aermel wie vor dem Issue (Stand 0c9440f1), Einheit starr in der Manschette
    if knick > 0.0 or alt:
        c_ = np.array((0.0, 0.0, 1.0))
        o_, d_ = stiel_linie(M)
        gam = math.acos(float(np.clip(c_ @ d_, -1, 1)))      # Winkel Handachse - Stiel (Hand starr)
        e_ = HB._n(np.array((0.03, 0.911, 0.0)))               # Unterarm-Richtung quer zur Manschettenachse (Aermel-Datei)
        sg = float(os.environ.get("AXT_KIPP_SEITE", "1"))
        h_ = math.cos(knick) * c_ - sg * math.sin(knick) * e_
        s_ = math.cos(gam - knick) * c_ + sg * math.sin(gam - knick) * e_
        if alt:      # Handachse = Manschettenachse, Einheit um sie gedreht, bis der Stiel moeglichst senkrecht im Bild steht
            Ga = AH.griff(0.0, 0.0)
            up_s = np.array((0.0, 1.0, 0.0)) @ np.linalg.inv(Ga[:3, :3])
            u_ = HB._n(up_s - c_ * (up_s @ c_))
            h_, s_ = c_, math.cos(gam) * c_ + math.sin(gam) * u_
            print("MESS alt manschettenachse_kamera", np.round(HB._n(AH.richtung(Ga, tuple(c_))), 3), "stiel_kamera",
                  np.round(HB._n(AH.richtung(Ga, tuple(s_))), 3))
        Rt = np.linalg.solve(np.array((c_, d_, np.cross(c_, d_))), np.array((h_, s_, np.cross(h_, s_))))   # A @ Rt = B (gleiche Gram-Matrix: eine Drehung)
        pv = np.array((0.0, 0.0, 0.012 + 0.008)) * S
        T[:3, :3], T[3, :3] = Rt, pv - pv @ Rt
        print("MESS knick_grad", round(math.degrees(knick), 1), "stiel_zur_manschettenachse_grad",
              round(math.degrees(math.acos(float(np.clip(s_ @ c_, -1, 1)))), 1), "handachse", np.round(h_, 3), "stiel", np.round(s_, 3))
        versatz = versatz @ T
    Mneu = M @ T                                          # Axt in Aermel-Datei, Aermel starr
    hd = {"aermel_versatz": versatz.tolist(), "axt_dreh": D.tolist(), "halte": "aermel" if knick > 0.0 else "axt"}
    if alt:
        hd["halte"] = "huelle_starr"         # Aermel = MeleeGrip(swing) (ohne Biegung, ohne Ruhedrehung); Axt = axt_im_aermel @ Aermel
        hd["axt_im_aermel"] = Mneu.tolist()
    json.dump(hd, open(os.path.join(out, "haltung.json"), "w"))
    print("MESS handgelenk_m", np.round(W, 4), "abstand_manschette_m", round(float(np.linalg.norm(W)), 4))
    # Bruecke: Ringe vom Manschettenmund (innen) zum Ende des Schafts
    # Der Schaft taucht in den Manschettenmund: die Bruecke ist so schmal wie das Handgelenk und endet in der Manschette.
    z_ = np.array((0.0, 0.0, 1.0))
    ende = y0
    start = np.array((0.0, 0.0, -float(os.environ.get("AXT_TIEF", "-0.001"))))   # Schaft laeuft gerade in den Aermelmund
    hw, ht = 0.034 * K_HAND, 0.026 * K_HAND
    pfad = ((start, z_, hw * 1.05, ht * 1.05), ((start + ende) / 2, z_, hw * 1.03, ht * 1.03), (ende, z_, hw, ht))
    ringe = []
    for c, tk, hw, ht in pfad:
        uk = np.cross(tk, welt.R[:, 2])
        uk /= np.linalg.norm(uk)
        vk = np.cross(tk, uk)
        ringe.append(np.array([c + uk * hw * np.cos(2 * np.pi * (i + 0.5) / 8) + vk * ht * np.sin(2 * np.pi * (i + 0.5) / 8)
                               for i in range(8)]))
    br = HB.Netz()
    HB._schlauch(br, ringe, None, boden=True, deckel=True)
    # in Axt-Datei-Achsen
    def zur_axt(P):
        P = np.asarray(P, float) * S
        return (np.c_[P, np.ones(len(P))] @ Minv)[:, :3]
    dh = abst(Vh)
    Pn = np.array(n.v) * K_HAND                       # lokale Handachsen, Meter (Mittelhand + Finger + Daumen, ohne Schaft: y > 0)
    hand = Pn[Pn[:, 1] > 0.0]
    breite = float(hand[:, 0].max() - hand[:, 0].min())
    knoechel = Pn[(Pn[:, 1] > 0.05 * K_HAND) & (Pn[:, 1] < 0.095 * K_HAND)]
    entlang = (Vh - o) @ d
    quer = np.linalg.norm(np.cross(Vh - o, d), axis=1)
    print("MESS k_hand", K_HAND, "handbreite_mm", round(breite * 1000, 1), "fausthoehe_entlang_stiel_mm",
          round(float(entlang[Pn[:, 1] > 0.0].max() - entlang[Pn[:, 1] > 0.0].min()) * 1000, 1), "faust_quer_max_mm",
          round(float(quer[Pn[:, 1] > 0.0].max()) * 1000, 1), "stiel_durchmesser_mm", round(2 * 0.0094 * 1000, 1),
          "manschette_breite_mm", 70, "gesamt_entlang_mm", round(float(entlang.max() - entlang.min()) * 1000, 1))
    for i in np.argsort(dh)[:4]:
        print("MESS  tiefster_punkt_lokal_nat_mm", np.round(np.array(n.v)[i] * 1000, 1), "abstand_mm", round(float(dh[i]) * 1000, 2))
    print("MESS faust_stiel_abstand_min_mm", round(float(dh.min()) * 1000, 2), "(<0 = Eckpunkt im Stiel)")
    hand_v = zur_axt(Vh)
    br_v = (np.c_[np.array(br.v) * S, np.ones(len(br.v))] @ np.linalg.inv(Mneu))[:, :3]     # Bruecke haengt am Aermel
    # Blender: Axt importieren
    bpy.ops.wm.read_factory_settings(use_empty=True)
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=os.path.join(ROOT, "assets", "models", "hunters_axe.glb"))
    axt = (set(bpy.data.objects) - before).pop()
    uv_name = axt.data.uv_layers[0].name
    rot = float(os.environ.get("AXT_STIEL_DREH", "0"))     # Runde 13: nur das Axtmodell um die Stielachse (Datei-z = Blender -Y) drehen; Hand, Bruecke, Lage bleiben
    if rot:
        from mathutils import Matrix
        axt.data.transform(Matrix.Rotation(math.radians(rot), 4, "Y"))
        print("MESS stiel_dreh_grad", rot)
    n_hand = type("N", (), {})()
    n_hand.v, n_hand.f = [tuple(p) for p in hand_v], n.f
    n_br = type("N", (), {})()
    n_br.v, n_br.f = [tuple(p) for p in br_v], br.f
    ob_h = AB.objekt_aus_netz("hand", n_hand)
    ob_b = AB.objekt_aus_netz("bruecke", n_br)
    bpy.context.view_layer.update()
    # Knoechel-Lichtkanten (Regel 33): je Ecke der Hand, Normalen in lokalen Handachsen
    Pl = np.array(n.v)
    Nl = np.zeros_like(Pl)
    for f in n.f:
        q = Pl[list(f)]
        fn = np.cross(q[1] - q[0], q[2] - q[0])
        for i in f:
            Nl[i] += fn
    vol = sum(np.dot(Pl[f[0]], np.cross(Pl[f[i]], Pl[f[i + 1]])) for f in n.f for i in range(1, len(f) - 1))
    Nl *= 1.0 if vol > 0 else -1.0                       # Wicklung nach aussen
    Nl /= np.maximum(np.linalg.norm(Nl, axis=1, keepdims=True), 1e-12)
    KP = HB.knoechel_punkte(H)
    KNOE = HB.knoechel_licht(Pl, Nl, KP, (0.0, 0.0, -1.0))
    # Schattierung je Ecke
    ao = TB.ao_ecken([axt, ob_h, ob_b], strahlen=48, weite=0.03, nur=["hand", "bruecke"])
    for ob, zeile in ((ob_h, 0), (ob_b, 1)):
        me = ob.data
        nv = TB.ecken_normalen(ob)                       # Blender-Achsen
        ns = np.stack([nv[:, 0], nv[:, 2], -nv[:, 1]], 1)     # Axt-Datei-Achsen
        # in Aermel-Achsen drehen, dort steht das Licht
        nc = ns @ M[:3, :3] / S * (1 / 0.835) if False else ns @ (M[:3, :3] / np.linalg.norm(M[:3, :3], axis=1, keepdims=True))
        lam = np.clip(nc @ (LICHT / np.linalg.norm(LICHT)), -1, 1)
        kn = KNOE if zeile == 0 else np.zeros(len(nv))
        s = 0.66 + 0.34 * lam - 1.6 * ao[ob.name] ** 0.9 + 0.55 * kn
        if zeile == 1:                                   # Bruecke: weicher, sonst steht sie als schwarzer Klotz im Ausschnitt
            s = 0.60 + 0.34 * lam - 0.55 * ao[ob.name]
        k = np.clip(np.round(s * 8 - 0.5), 0, len(STUFEN) - 1)
        if zeile == 0 and os.environ.get("AXT_DEBUG_DAUMEN") == "1":   # nur zur Pruefung: Daumen hell
            k[n.daumen_bereich[0]:n.daumen_bereich[1]] = len(STUFEN) - 1
        x0, y0_, x1, y1 = RAMP_RECT
        layer = me.uv_layers.new(name=uv_name) if uv_name not in me.uv_layers else me.uv_layers[uv_name]
        v_c = (y0_ + 3 + 5 * zeile + 0.5) / 128.0
        for poly in me.polygons:
            for li in poly.loop_indices:
                vi = me.loops[li].vertex_index
                u = (x0 + (k[vi] + 0.5) * (x1 - x0) / len(STUFEN)) / 128.0
                layer.data[li].uv = (u, v_c)
    # Bild: Axt-Atlas mit Rampen im freien Feld
    quelle = bpy.data.images.load(os.path.join(ROOT, "assets", "models", "hunters_axe.png"))
    w, h = quelle.size
    arr = np.array(quelle.pixels[:]).reshape(h, w, 4)[..., :3] * 255
    x0, y0_, x1, y1 = RAMP_RECT
    print("MESS freies_feld_farben", len({tuple(p) for p in np.round(arr[y0_:y1, x0:x1].reshape(-1, 3))}))
    for zeile, faktor in ((0, 1.0), (1, 0.92)):
        for k, f in enumerate(STUFEN):
            c = np.clip(GLOVE * f * faktor, 0, 255).round()
            xa, xb = x0 + k * (x1 - x0) // len(STUFEN), x0 + (k + 1) * (x1 - x0) // len(STUFEN)
            arr[y0_ + 3 + 5 * zeile - 2: y0_ + 3 + 5 * zeile + 3, xa:xb] = c
    farben = len({tuple(p) for p in np.round(arr.reshape(-1, 3))})
    print("MESS farben_gesamt", farben)
    png = os.path.join(out, "axt_faust_%s.png" % variante)
    img = bpy.data.images.new("axt_faust", w, h)
    img.pixels = np.concatenate([arr / 255.0, np.ones((h, w, 1))], axis=2).ravel()
    img.filepath_raw = png
    img.file_format = "PNG"
    img.save()
    img.reload()
    mat = bpy.data.materials.new("axt_faust")
    mat.use_nodes = True
    tex = mat.node_tree.nodes.new("ShaderNodeTexImage")
    tex.image = img
    tex.interpolation = "Closest"
    mat.node_tree.links.new(tex.outputs["Color"], mat.node_tree.nodes["Principled BSDF"].inputs["Base Color"])
    for ob in (axt, ob_h, ob_b):
        ob.data.materials.clear()
        ob.data.materials.append(mat)
    # zusammenfuegen
    bpy.ops.object.select_all(action="DESELECT")
    for ob in (axt, ob_h, ob_b):
        ob.select_set(True)
    bpy.context.view_layer.objects.active = axt
    bpy.ops.object.join()
    axt.name = "axe"
    for p in axt.data.polygons:
        p.use_smooth = False
    glb = os.path.join(out, "axt_faust_%s.glb" % variante)
    bpy.ops.object.select_all(action="DESELECT")
    axt.select_set(True)
    bpy.ops.export_scene.gltf(filepath=glb, export_format="GLB", use_selection=True, export_yup=True, export_normals=True,
                              export_vertex_color="NONE", export_materials="EXPORT", export_texcoords=True)
    print("MESS dreiecke_hand", sum(len(f) - 2 for f in n.f), "bruecke", sum(len(f) - 2 for f in br.f))
    print("MESS fertig", glb)


main()
