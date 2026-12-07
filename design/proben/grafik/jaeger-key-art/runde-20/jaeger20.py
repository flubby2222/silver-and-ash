"""Jaeger Runde 20 (Issue #938): Runde 19 (angenommen) mit straffer Gurtflanke, ruhigerem Haarglanz und neuen Haenden.

Laedt jaeger19.py ohne dessen Hauptaufruf und ersetzt nur:
1. bandelier20: Mittellinie wie Runde 19, dann ausruestung_bausteine.band_anlegen (Strahlen von aussen, Unterseite auf
   den hoechsten Treffer + Luft). Zwei Fassungen ueber JAEGER_GURT: "ueber" (Gurt ueber der Pelerine, Rampe an der
   Kante) und "unter" (Gurt auf Mantel und Koerper, die Pelerine liegt darueber und wird an der Kreuzung angehoben).
2. haar20: ein einziges Glanzband, weich und je Straehne in der Hoehe versetzt und unterbrochen.
3. haende20: beide Haende aus tools/models/hand_bausteine.py; rechts am Pistolengriff angelegt (Daumen und Zeigefinger
   per Zielsuche, Zeigefinger lang neben dem Abzugbuegel), links "haengend". Stulpe eigen entlang des Unterarms.
Alles andere wie Runde 19.

Aufruf:  blender --background --python jaeger20.py
Umgebung: JAEGER_HUT=an|aus (Vorgabe an), JAEGER_GURT=ueber|unter, JAEGER_AUS=<glb> (Vorgabe
jaeger_final_gurt_<g>_<mit|ohne>_hut.glb; dazu _keyart.glb mit 1024er Atlas und je eine .kontakt.json).
"""
import math
import os
import types

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
GURT = os.environ.get("JAEGER_GURT", "ueber")                     # ueber | unter (der Pelerine)
SUFFIX = "_gurt_" + GURT + ("_ohne_hut" if os.environ.get("JAEGER_HUT", "an") == "aus" else "_mit_hut")
os.environ.setdefault("JAEGER_AUS", os.path.join(HERE, "jaeger_final%s.glb" % SUFFIX))
os.environ.setdefault("JAEGER_ATLAS", os.path.join(HERE, "texturatlas%s" % SUFFIX))
os.environ.setdefault("JAEGER_UV", os.path.join(HERE, "uv_layout%s.png" % SUFFIX))


def load_r19():
    path = os.path.abspath(os.path.join(HERE, "..", "runde-19", "jaeger19.py"))
    src = open(path, encoding="utf-8").read()
    src = src[:src.rfind("\nJ9.export = export19")]
    # Formbaum und Freiliste der Pelerine als Modulwerte, damit der Gurt in Version 2 darunter liegen kann; Hueftpunkt
    # des Gurts ueber den Guertel (Oberkante y 1.096) gehoben, sonst liegt eine Kante auf dem Guertel und der Gurt steht ab
    alt = ['form = baum_aus(fig, ["body", "collar", "arm_l", "jabot_*"])',
           'for n in ("body", "collar", "arm_l", "jabot_*", "hair_*", "head")]',
           "\nBAND_HUEFTE = np.array([0.180, 1.065, 0.0])"]
    neu_ = ["form = baum_aus(fig, PEL_FORM)", "for n in PEL_FREI]",
            "\nBAND_HUEFTE = np.array([0.180, %s, 0.0])" % os.environ.get("JAEGER_HY", "1.160")]
    for a, b in zip(alt, neu_):
        assert src.count(a) == 1, a
        src = src.replace(a, b)
    mod = types.ModuleType("jaeger19")
    mod.__file__ = path
    mod.PEL_FORM = ["body", "collar", "arm_l", "jabot_*"]
    mod.PEL_FREI = ["body", "collar", "arm_l", "jabot_*", "hair_*", "head"]
    exec(compile(src, path, "exec"), mod.__dict__)
    return mod


J19 = load_r19()
J18, J16, TB, J9, J14, AB, FB = J19.J18, J19.J16, J19.TB, J19.J9, J19.J14, J19.AB, J19.FB
R, breite, gross = J19.R, J19.breite, J19.gross
neu, baum_aus, _n, GLOBAL = J19.neu, J19.baum_aus, J19._n, J19.GLOBAL
treffer, luft_pruefen, ring_neu_teilen = J19.treffer, J19.luft_pruefen, J19.ring_neu_teilen
DEBUG = os.environ.get("JAEGER_DEBUG") == "1"


# =================================================================================================================================
# BANDELIER
# =================================================================================================================================
TRAEGER = ["body", "collar", "arm_l", "belt", "buckle", "jabot_*", "pelerine"]


def da(alle, n):
    return any(o.name == n or (n.endswith("*") and o.name.startswith(n[:-1])) for o in alle)


def profil(alle, gruppen, c, u, w, nb, TH):
    """Je Winkel und Gruppe der aeusserste Treffer (Abstand zur Achse) ueber die Riemenbreite."""
    R = np.full((len(gruppen), len(TH)), np.nan)
    for gi, g in enumerate(gruppen):
        baum = baum_aus(alle, g)
        for o in np.linspace(-0.55, 0.55, 5) * J19.BAND_BREITE:
            co = c + nb * o
            for k, th in enumerate(TH):
                D = math.cos(th) * u + math.sin(th) * w
                h = treffer(baum, co + 0.9 * D, co)
                if h is None or h[1] < J19.BAND_YMIN:
                    continue
                r = float(np.hypot((h - c) @ u, (h - c) @ w))
                R[gi, k] = r if np.isnan(R[gi, k]) else max(R[gi, k], r)
    return R


NEIGUNG = math.radians(float(os.environ.get("JAEGER_NEIG", "25")))   # Ebene gekippt: vorn tiefer (unter dem Jabot), hinten hoeher


def gurt_ebene():
    c = 0.5 * (J19.BAND_SCH + J19.BAND_HUEFTE)
    u = _n(J19.BAND_HUEFTE - J19.BAND_SCH)
    z = np.array([0.0, 0.0, 1.0])
    hoch = _n(np.cross(z, u))
    w = math.cos(NEIGUNG) * z - math.sin(NEIGUNG) * hoch
    return c, u, w, _n(np.cross(u, w))


NEIGUNG = math.radians(float(os.environ.get("JAEGER_NEIG", "25")))   # Ebene gekippt: vorn tiefer (unter dem Jabot)


def gurt_ebene():
    c = 0.5 * (J19.BAND_SCH + J19.BAND_HUEFTE)
    u = _n(J19.BAND_HUEFTE - J19.BAND_SCH)
    z = np.array([0.0, 0.0, 1.0])
    hoch = _n(np.cross(z, u))
    w = math.cos(NEIGUNG) * z - math.sin(NEIGUNG) * hoch
    return c, u, w, _n(np.cross(u, w))


def bandelier20(fig, pel):
    """Startring aus dem Querschnitt-Profil (ohne Ueberbruecken), dann mit AB.band_anlegen auf ganzer Laenge auf Mantel,
    Pelerine und Guertel gelegt (3 mm Luft). Danach Abstand zu Arm rechts und Haar wie Runde 19."""
    alle = fig + pel
    c, u, w, nb = gurt_ebene()
    TH = np.linspace(0, 2 * math.pi, 360, endpoint=False)
    tr = [t for t in TRAEGER if da(alle, t)]
    Rt = np.nanmax(profil(alle, [[t] for t in tr], c, u, w, nb, TH), axis=0)
    ok = ~np.isnan(Rt)
    Rt = np.interp(TH, TH[ok], Rt[ok], period=2 * math.pi)
    for _ in range(2):
        Rt = 0.25 * np.roll(Rt, 1) + 0.5 * Rt + 0.25 * np.roll(Rt, -1)
    H = J19.ring_neu_teilen(np.stack([Rt * np.cos(TH), Rt * np.sin(TH)], 1), 140)
    T = np.roll(H, -1, 0) - np.roll(H, 1, 0)
    n2 = _n(np.stack([T[:, 1], -T[:, 0]], 1))
    N = n2[:, :1] * u + n2[:, 1:] * w
    P = c + H[:, :1] * u + H[:, 1:] * w + N * 0.02
    traeger = [baum_aus(alle, [t]) for t in tr + ["coat_*"]]
    P, N, luecke = AB.band_anlegen(traeger, P, N, J19.BAND_BREITE, luft=0.003, geschlossen=True)
    P, N = ausreisser_glaetten(P, N)
    frei = [baum_aus(alle, [t]) for t in ("body", "collar", "arm_l", "arm_r", "belt", "coat_*", "jabot_*", "pelerine",
                                          "hair_*") if da(alle, t)]
    T3 = _n(np.roll(P, -1, 0) - np.roll(P, 1, 0))
    Sk = _n(np.cross(N, T3))
    sch = np.zeros(len(P))
    for k in (-0.5, 0.0, 0.5):
        _, dm = luft_pruefen(frei, P + Sk * k * J19.BAND_BREITE, N, 0.0)
        sch = np.maximum(sch, 0.002 - dm)
    P = P + N * sch[:, None]
    luecke = luecke + sch
    # Pelerinenkante: Punkte, deren Mitte ueber der Pelerine oder bis 4 cm daneben liegt, gelten als Sprungstelle
    from mathutils import Vector
    kante = np.zeros(len(P), bool)
    if pel:
        pb, rest = baum_aus(alle, ["pelerine"]), baum_aus(alle, [t for t in TRAEGER if t != "pelerine"] + ["coat_*"])
        auf = np.zeros(len(P), bool)
        for i in range(len(P)):
            o, d = Vector(FB.spiel_zu_blender(P[i] + N[i] * 0.01)), Vector(FB.spiel_zu_blender(-N[i]))
            hp, hr = pb.ray_cast(o, d, 0.2), rest.ray_cast(o, d, 0.2)
            auf[i] = hp[0] is not None and (hr[0] is None or hp[3] <= hr[3])
        wechsel = np.nonzero(auf != np.roll(auf, 1))[0]
        idx = np.arange(len(P))
        for wi in wechsel:
            kante |= np.minimum(np.abs(idx - wi), len(P) - np.abs(idx - wi)) <= 6
    ok = ~np.isnan(luecke)
    print("BANDELIER20 Schub Arm/Haar max %.4f; Luecke Mitte: median %.4f, max %.4f (ohne Pelerinenkante %.4f), "
          "Punkte ohne Treffer %d" % (sch.max(), np.nanmedian(luecke), np.nanmax(luecke),
                                      np.nanmax(np.where(kante | ~ok, np.nan, luecke)), (~ok).sum()))
    if DEBUG:
        for i in np.argsort(-np.nan_to_num(luecke))[:8]:
            print("  LUECKE %.4f bei %s kante %s" % (luecke[i], np.round(P[i], 3), kante[i]))
            Sx = _n(np.cross(N[i], T3[i]))
            for k in np.linspace(-0.5, 0.5, 5):
                o = P[i] + Sx * k * J19.BAND_BREITE + N[i] * 0.08
                ob, db = Vector(FB.spiel_zu_blender(o)), Vector(FB.spiel_zu_blender(-N[i]))
                hs = []
                for t in tr + ["coat_*"]:
                    h = baum_aus(alle, [t]).ray_cast(ob, db, 0.3)
                    if h[0] is not None:
                        hs.append("%s %.3f" % (t, 0.08 - h[3]))
                print("     k %+.2f: %s" % (k, ", ".join(hs)))
    P, schub = band_frei(alle, P, N)
    luecke = luecke + schub
    GLOBAL["bandelier_luecke"] = luecke
    n = FB.Netz()
    AB.riemen(n, P, N, breite=J19.BAND_BREITE, dicke=J19.BAND_DICKE, geschlossen=True)
    obs = [neu("bandolier", n, "riemen")]
    GLOBAL["bandelier"] = (P, N)
    obs += J19.buechsen(alle + obs, P, N)
    return obs


def ausreisser_glaetten(P, N, grenze=0.010, runden=4):
    """An der Pelerinenkante treffen einzelne Strahlen den Jabot oder die Kante seitlich; der Punkt springt dann um
    Zentimeter aus der Linie (Runde 20: ein Punkt 8 cm zur Brustmitte). Punkte, die weiter als `grenze` von der Mitte
    ihrer Nachbarn liegen, kommen auf diese Mitte, ihre Normale auf das Mittel der Nachbarn."""
    P, N = P.copy(), N.copy()
    for _ in range(runden):
        M = 0.5 * (np.roll(P, 1, 0) + np.roll(P, -1, 0))
        weg = np.linalg.norm(P - M, axis=1) > grenze
        if not weg.any():
            break
        P[weg] = M[weg]
        N[weg] = _n(np.roll(N, 1, 0) + np.roll(N, -1, 0))[weg]
    print("BANDAUSREISSER %d Punkte geglaettet" % weg.sum())
    return P, N


def band_frei(alle, P, N, schritt=0.0015, runden=20):
    """Nachkontrolle mit den Dreiecken selbst: Zwischen zwei Punkten kann die Bandkante eine Woelbung (Brust unter der
    Pelerinenkante) schneiden, obwohl jede Ecke Luft hat. Punkte, deren Bandstueck einen Traeger schneidet, wandern je
    Runde um `schritt` entlang N, bis nichts mehr schneidet. Liefert (P, Schub je Punkt)."""
    from mathutils.bvhtree import BVHTree
    namen = [t for t in ("body", "collar", "arm_l", "arm_r", "belt", "buckle", "coat_*", "jabot_*", "pelerine")
             if da(alle, t)]
    baeume = [baum_aus(alle, [t]) for t in namen]
    schub = np.zeros(len(P))
    for r in range(runden):
        n = FB.Netz()
        AB.riemen(n, P, N, breite=J19.BAND_BREITE, dicke=J19.BAND_DICKE, geschlossen=True)
        bt = BVHTree.FromPolygons([tuple(q) for q in FB.spiel_zu_blender(np.array(n.v))], n.f)
        treffer = set()
        wer = {}
        for t, b in zip(namen, baeume):
            for fi, _ in bt.overlap(b):
                for vi in n.f[fi]:
                    treffer.add(vi // 4)
                    wer[vi // 4] = t
        if not treffer:
            break
        if DEBUG and r == 0:
            for i in sorted(treffer):
                print("  BANDFREI0 %d %s P %s N %s" % (i, wer[i], np.round(P[i], 3), np.round(N[i], 2)))
            for i in range(40, 53):
                print("  BANDNACHBAR %d P %s N %s" % (i, np.round(P[i], 3), np.round(N[i], 2)))
        k = np.array(sorted(treffer))
        k = np.unique(np.concatenate([k, (k + 1) % len(P), (k - 1) % len(P)]))
        P = P.copy()
        P[k] += N[k] * schritt
        schub[k] += schritt
    if DEBUG or treffer:
        print("BANDFREI erste/letzte Treffer", sorted(wer.items())[:12], np.round(schub[schub > 0], 4)[:30])
    print("BANDFREI %d Runden, Schub max %.4f, noch %d Punkte" % (r, schub.max(), len(treffer)))
    return P, schub


# =================================================================================================================================
# HAAR
# =================================================================================================================================
def haar20(c):
    """Wie Runde 19 (gleiche Grundtoene, gleiche Laengsbaender), aber nur ein Glanzband. Es liegt je Straehne (ein
    Laengsband des grossen Atlas) auf eigener Hoehe, faellt bei etwa jeder vierten Straehne aus und wird zum Rand hin
    schwaecher (Mitte +1.5 wie Runde 19, Rand +0.7). So liest es sich als Licht auf einzelnen Straehnen, nicht als Streifen."""
    G, N, n = c["G"], c["N"], len(c["G"])
    hc, krone = c["haar_mitte"], c["krone"]
    v = np.full(n, 1.85)
    if c["name"] == "hair_back":
        v -= 0.4
    d = np.linalg.norm(G - krone, axis=1)
    wurzel = TB.verlauf(d, 0.10, 0.045)
    v = v - 0.8 * wurzel - 0.45 * (N[:, 1] < -0.35)
    az = np.arctan2(G[:, 0] - hc[0], G[:, 2] - hc[2])
    per = 0.026
    phase = az * 0.09 / per + 0.20 * np.sin(2 * np.pi * G[:, 1] / 0.26 + az * 0.8)
    if gross(c):
        v = v + 0.42 * np.sin(2 * np.pi * phase) * (1 - 0.5 * wurzel)
    st = np.floor(phase).astype(int)                                  # Straehnen-Nummer
    h1 = np.mod(st * 0.6180339 + 0.31, 1.0)                           # fester Zufall je Straehne
    h2 = np.mod(st * 0.7548777 + 0.57, 1.0)
    y = 1.628 + 0.016 * (h1 - 0.5) + 0.004 * np.sin(az * 3.0)
    w = breite(c, 0.0085, 0.8)
    a = np.abs(G[:, 1] - y)
    kern, rand = a < 0.45 * w, a < w
    an = (h2 > 0.27) & (N[:, 1] > -0.30)
    v = v + np.where(an & kern, 1.5, np.where(an & rand, 0.7, 0.0))
    return np.full(n, R["Haarbraun"]), np.clip(v, 0.0, 4.4)


J18.haar18 = haar20


# =================================================================================================================================
# HAENDE (tools/models/hand_bausteine.py): Pistolenhand an den Griff gelegt, linke Hand haengend
# =================================================================================================================================
import hand_bausteine as HB  # noqa: E402  (tools/models liegt durch jaeger19 im Suchpfad)

J11 = J14.J11
HAND_LUFT20 = 0.0025
GU, GVF = J19.GU, J19.GVF
HAND_MCP20 = (0.022, GU + 0.010, GVF - 0.006)          # Mittelfinger-Grundgelenk in Griffkoordinaten (s, u, v)
HAND_UMGREIFEN20 = 0.70
HAND_STULPE20 = (0.030, 0.043)                         # Stulpe der Pistolenhand: Weite vorn/hinten                                # Handflaeche dreht um die hintere Griffkante (0 = flach rechts)
HAND_ZEIGE20 = ((-0.016, 0.015, 0.036), (-0.026, 0.019, 0.074))   # Zeigefinger: PIP und Kuppe rechts am Buegel
HAND_DAUMEN20 = ((0.000, -GU - 0.006, -0.030),         # Daumen: MCP an der hinteren linken Griffkante, IP und Kuppe links
                 (0.008, -GU - 0.011, -0.004), (0.020, -GU - 0.009, 0.016))


def haende20(objs):
    """Alte Haende entfernen, neue bauen. Rechte Hand (Spiel +x, gespiegelt): Knoechel und Handgelenk wie Runde 19,
    Handflaeche zum Griff geschoben, Mittel-, Ring-, Kleinfinger und Daumen an den Griff gelegt, Zeigefinger gestreckt
    an den Rahmen gelegt (ueber dem Abzugsbuegel, nicht darin). Linke Hand: Haltung "haengend" im Rahmen von Runde 11."""
    import bpy
    for nm in ("hand_r", "hand_l"):
        ob = bpy.data.objects.get(nm)
        if ob is not None:
            objs.remove(ob)
            bpy.data.objects.remove(ob)
    pm = GLOBAL["pistolen_karte"]
    pist = [o for o in objs if o.type == "MESH" and o.name in J16.PISTOLE]
    abstand = HB.abstand_aus_objekten(pist)

    def g(s_, u_, v_):                                   # Griffkoordinaten -> Welt
        return pm(np.array([J11.gp(s_, u_, v_)]))[0]
    o0 = g(0, 0, 0)
    achse_s, achse_u, achse_v = (_n(g(0.1, 0, 0) - o0), _n(g(0, 0.1, 0) - o0), _n(g(0, 0, 0.1) - o0))
    # Mittelhand schraeg um die hintere rechte Griffkante: Finger nach vorn (+v), Handflaeche zum Griff (-u, etwas nach
    # vorn gedreht), Daumenseite nach oben (-s, zum Lauf); Grundgelenke an der vorderen rechten Griffkante
    palmar = _n(-achse_u + HAND_UMGREIFEN20 * achse_v)
    distal = _n(achse_v + HAND_UMGREIFEN20 * achse_u + 0.10 * achse_s)
    welt = HB.rahmen(np.zeros(3), distal, palmar, spiegeln=True)
    oben = (welt(np.array([[0.02, 0, 0]])) - welt(np.zeros((1, 3))))[0] @ achse_s
    assert oben < 0, "Daumenseite zeigt nicht zum Lauf (%.3f)" % oben
    ziel = g(*HAND_MCP20)
    welt = HB.rahmen(ziel - (welt(np.array([HB.FINGER["mittel"][0]]))[0]), distal, palmar, spiegeln=True)
    H = HB.haltung("pistole")
    for f in ("mittel", "ring", "klein"):
        H[f] = (H[f][0], 0.0, 5.0, 5.0)
    for _ in range(4):                                  # Handflaeche bis auf Luft an den Griff
        P = welt(np.vstack(HB.mittelhand(H, "key")))
        e = float(np.min(abstand(P))) - HAND_LUFT20
        welt = HB.rahmen(welt.o + palmar * e, distal, palmar, spiegeln=True)
    log = []
    if DEBUG:                                           # linke Griffseite vermessen: erstes u (von aussen) mit Abstand < 0
        for s_ in (-0.01, 0.0, 0.01, 0.02, 0.03):
            for v_ in (-0.035, -0.02, -0.005, 0.01):
                us = np.linspace(-0.07, 0.0, 71)
                d = abstand(np.array([g(s_, u_, v_) for u_ in us]))
                k = np.nonzero(d < 0)[0]
                print("  GRIFFSEITE s %+.3f v %+.3f: links ab u %s" % (s_, v_, "%.3f" % us[k[0]] if len(k) else "-"))
    # Daumen ueber die linke Griffseite, Kuppe schraeg nach vorn unten
    ds = HAND_MCP20[0] - 0.022                          # Daumenziele wandern mit der Hand am Griff hinab
    zl = welt.zurueck(np.array([g(q[0] + ds, q[1], q[2]) for q in HAND_DAUMEN20]))
    H, rest = HB.daumen_zielen(H, zl, welt, abstand, luft=HAND_LUFT20, gewichte=[0.6, 1.0, 1.0])
    # Offen (Runde 20): Ballen und Grundglied des Daumens stecken 3-6 mm in Schwanzschraube und Beschlag oben am Griff
    # (s um 0, Platte duenner als der Daumen, daher hilft hand_frei nicht). Versucht und verworfen: Ziele weiter aussen
    # mit hoher Strafe (Daumen steht ab), zweiter Lauf mit Ballen in der Strafe (bleibt stecken), Hand tiefer am Griff
    # oder staerker umgreifend (gleich tief drin), Hand vom Griff weg (4.7 cm, Finger erreichen den Griff nicht mehr).
    if DEBUG:
        for gi, G in enumerate(HB._glied_punkte("daumen", H, "key")):
            d = abstand(welt(G))
            print("  DAUMEN Glied %d: min Abstand %.4f, Ecken drin %d von %d" % (gi, d.min(), (d < 0).sum(), len(d)))
            for q, dd in zip(welt(G), d):
                if dd < 0:
                    r = q - o0
                    print("     drin s %+.3f u %+.3f v %+.3f d %.4f" % (r @ achse_s, r @ achse_u, r @ achse_v, dd))
    log.append(("daumen_ziel", tuple(round(x, 1) for x in H["daumen"]), round(rest, 4)))
    if DEBUG:
        for f in ("mittel", "daumen", "zeige"):
            G = HB._glied_punkte(f, H, "key")
            print("HAND20 Start %s: Abstand je Glied %s" % (f, [round(float(np.min(abstand(welt(g_)))), 4) for g_ in G]))
    H = HB.anlegen(H, abstand, welt, finger=("mittel", "ring", "klein"), luft=HAND_LUFT20, protokoll=log)
    zl = welt.zurueck(np.array([g(*q) for q in HAND_ZEIGE20]))   # gestreckt am Abzugsbuegel entlang, nicht darin
    H, rest = HB.finger_zielen(H, "zeige", zl, welt, abstand, luft=HAND_LUFT20, spreizen=(-20, 40))
    if DEBUG:
        print("HAND20 Zeige-Ziele Abstand", [round(float(abstand(g(*q)[None])[0]), 4) for q in HAND_ZEIGE20])
        for ss in (-0.03, -0.02, -0.01):
            print("HAND20 Buegel s=%+.2f" % ss, [(round(vv, 2), round(min([u_ for u_ in np.arange(0.0, 0.05, 0.001)
                  if abstand(g(ss, u_, vv)[None])[0] < 0] or [-1]), 3), round(max([u_ for u_ in np.arange(0.0, 0.05, 0.001)
                  if abstand(g(ss, u_, vv)[None])[0] < 0] or [-1]), 3)) for vv in np.arange(0.0, 0.07, 0.01)])
    log.append(("zeige_ziel", tuple(round(x, 1) for x in H["zeige"]), round(rest, 4)))
    G = HB._glied_punkte("zeige", H, "key")
    log.append(("zeige Abstand", [round(float(np.min(abstand(welt(g_)))), 4) for g_ in G]))
    if DEBUG:
        sk = g(0.1, 0, 0) - o0
        skala = np.linalg.norm(sk) / 0.1

        def griff(P):
            P = np.asarray(P, float) - o0
            return np.round(np.stack([P @ achse_s, P @ achse_u, P @ achse_v], -1) / skala, 3)
        pts, _ = HB.daumen_kette(H)
        print("HAND20 Daumen (s,u,v):", griff(welt(pts)).tolist())
        pts, _ = HB.finger_kette("zeige", H)
        print("HAND20 Daumen Abstand je Glied", [round(float(np.min(abstand(welt(g_)))), 4) for g_ in HB._glied_punkte("daumen", H, "key")])
        print("HAND20 Zeige (s,u,v):", griff(welt(pts)).tolist())
        print("HAND20 Handgelenk (s,u,v):", griff(welt(np.zeros((1, 3)))).tolist(), "R19:", griff(pm(np.array([J11.WJ_P]))).tolist())
    print("HAND20 rechts angelegt:", log)
    m = HB.netz(H, "key", mit_stulpe=False)
    m.v = [tuple(q) for q in welt(np.array(m.v))]
    # Stulpe folgt dem Unterarm: vom neuen Handgelenk bis in den Aermel (Handgelenk und Armrichtung wie Runde 11)
    arm = _n(J11.WJ_P - J11.W0_P)
    hinten, w_neu = pm(np.array([J11.WJ_P + arm * 0.050]))[0], welt(np.zeros((1, 3)))[0]
    st_welt = HB.rahmen(w_neu, w_neu - hinten, palmar, spiegeln=True)
    st = HB.Netz()
    HB._schlauch(st, HB.stulpe("key", laenge=float(np.linalg.norm(w_neu - hinten)), weite=HAND_STULPE20), None,
                 boden=False, deckel=True)
    n0 = len(m.v)
    m.v += [tuple(q) for q in st_welt(np.array(st.v))]
    m.f += [tuple(i + n0 for i in f) for f in st.f]
    J9.finish("hand_r", m, J12.GLOVE, bright=1.45)
    hl = HB.netz(HB.haltung("haengend"), "key")
    R = J11.free_hand_frame()
    hl.v = [tuple(q) for q in np.array(hl.v) @ R.T + J11.WR_L]
    J9.finish("hand_l", hl, J12.GLOVE, bright=1.45)
    neu_ = [bpy.data.objects["hand_r"], bpy.data.objects["hand_l"]]
    objs.extend(neu_)
    print("HAND20 Dreiecke rechts %d, links %d" % (HB.dreiecke(m), HB.dreiecke(hl)))
    return neu_


J12 = J14.J12


# =================================================================================================================================
# HAUPTAUFRUF
# =================================================================================================================================
def export20(objs, path):
    fig = [o for o in objs if o.type == "MESH" and o.name not in J16.PISTOLE]
    J18.saum_verformen(fig)
    haende20(objs)
    fig = [o for o in objs if o.type == "MESH" and o.name not in J16.PISTOLE]
    J19.hand_frei(objs)
    if GURT == "unter":
        J19.PEL_FORM = J19.PEL_FORM + ["bandolier"]
        J19.PEL_FREI = J19.PEL_FREI + ["bandolier", "charge*"]
        gurt = bandelier20(fig, [])
        neue = J19.pelerine19(fig + gurt) + gurt
    else:
        pel = J19.pelerine19(fig)
        neue = pel + bandelier20(fig, pel)
    neue += J18.dolch_bauen(fig + neue)
    alle = list(objs) + neue
    gesamt = 0
    for o in alle:
        if o.type == "MESH":
            o.data.calc_loop_triangles()
            gesamt += len(o.data.loop_triangles)
    teile = {o.name: len(o.data.loop_triangles) for o in neue}
    print("DREIECKE Runde 20%s: gesamt %d, neue Teile %d %s" % (SUFFIX, gesamt, sum(teile.values()), teile))
    J19.kontakt_schreiben(objs, path)
    J16.export16(alle, path)


J9.export = export20
J14.main14()
