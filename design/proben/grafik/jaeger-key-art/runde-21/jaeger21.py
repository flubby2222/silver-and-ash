"""Jaeger Runde 21 (Issue #938): nur die rechte Hand am Pistolengriff. Gurt ab jetzt nur noch "unter" der Pelerine.

Laedt jaeger20.py ohne dessen Hauptaufruf und ersetzt nur haende20 durch haende21:
1. Daumen zuerst: Bahn im Griffrahmen (s laengs nach unten, u nach rechts, v nach vorn) unterhalb von Schwanzschraube
   und Beschlag geplant (MCP hinten links unter der Oberkante des Griffs, IP und Kuppe an der linken Griffseite, mit der
   gemessenen Griffbreite 1.4-1.9 cm statt J19.GU), dann als ruhige Linie gelegt (HB.daumen_ruhig: Grund- und Endgelenk
   leicht und gleichmaessig gebeugt, Polster zum Griff, Nagel zur Seite, Ballen in der Strafe).
2. Danach Mittel-, Ring- und Kleinfinger wie Runde 20 angelegt (Form der Hand unveraendert).
3. Zeigefinger gestreckt und flach rechts am Abzugsbuegel entlang (HB.finger_flach), hoechstens 5 mm Luft.
4. Schwimmhaut zwischen Daumen und Zeigefinger (Keil im Netz) so weit verschoben, bis ihre Flaeche den Griff nicht mehr
   schneidet (HB.schwimmhaut_frei, Richtung JAEGER_SR, Vorgabe zur Handflaeche hin und vom Ruecken weg); ihre Sehne lief
   sonst durch das Rueckenstueck des Griffs (die Durchdringung aus Runde 20 kam von dort, nicht vom Daumen).
5. Schattierung der Hand nach Regel 33 (Fugen zwischen den Fingern und Anlage am Griff dunkler, Knoechel heller):
   eigene Nah-AO der Hand (Reichweite 3.5 cm, Griff im Strahlenbaum) als Maximum mit der Figuren-AO, dazu helle Kanten
   an den Knoecheln (HB.knoechel_licht); JAEGER_HANDSCHATTEN=aus zum Vergleich.
Alles andere wie Runde 20.

Aufruf:  blender --background --python jaeger21.py
Umgebung: JAEGER_HUT=an|aus (Vorgabe an), JAEGER_DEBUG=1 (Griffkarte und Gliedabstaende),
JAEGER_HAND=20 (Haltung aus Runde 20 fuer die Gegenprobe), JAEGER_HANDSCHATTEN=an|aus, JAEGER_SR="s,u,v"
(Schubrichtung der Schwimmhaut), JAEGER_AUS=<glb> (Vorgabe jaeger_final_gurt_unter_<mit|ohne>_hut.glb).
"""
import os
import types

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
os.environ["JAEGER_GURT"] = "unter"
SUFFIX = "_gurt_unter" + ("_ohne_hut" if os.environ.get("JAEGER_HUT", "an") == "aus" else "_mit_hut")
os.environ.setdefault("JAEGER_AUS", os.path.join(HERE, "jaeger_final%s.glb" % SUFFIX))
os.environ.setdefault("JAEGER_ATLAS", os.path.join(HERE, "texturatlas%s" % SUFFIX))
os.environ.setdefault("JAEGER_UV", os.path.join(HERE, "uv_layout%s.png" % SUFFIX))


def load_r20():
    path = os.path.abspath(os.path.join(HERE, "..", "runde-20", "jaeger20.py"))
    src = open(path, encoding="utf-8").read()
    src = src[:src.rfind("\nJ9.export = export20")]
    mod = types.ModuleType("jaeger20")
    mod.__file__ = path
    exec(compile(src, path, "exec"), mod.__dict__)
    return mod


J20 = load_r20()
HB, J19, J16, J11, J12, J9, J14, GLOBAL, _n = J20.HB, J20.J19, J20.J16, J20.J11, J20.J12, J20.J9, J20.J14, J20.GLOBAL, J20._n
DEBUG = J20.DEBUG
LUFT = J20.HAND_LUFT20
GVF = J20.GVF

# Daumenbahn im Griffrahmen (s, u, v), Gelenkmitten. Linke Griffseite gemessen bei u -0.014 (vorn) bis -0.019 (Mitte),
# Rueckenkante um v -0.025; Schwanzschraube und Beschlag reichen bis s +0.015. MCP darum hinten links unter der Oberkante,
# IP mitten auf der Seite, Kuppe vorn leicht nach unten (in Laufrichtung).
DAUMEN21 = [(0.020, -0.034, -0.028), (0.030, -0.033, -0.012), (0.040, -0.027, 0.010)]
# Schwimmhaut: Daumen links, Zeigefinger rechts - der Keil dazwischen wird schraeg nach hinten (zum Handgelenk) und zum
# Handruecken geschoben, bis er den Griffruecken nicht mehr schneidet (lokal y proximal, z palmar).
SCHWIMM_RICHTUNG21 = tuple(float(x) for x in os.environ.get("JAEGER_SR", "0,-1,-0.7").split(","))
# Versatz der ganzen Hand gegenueber Runde 20 im Griffrahmen (s, u, v); nicht noetig, Vorgabe 0 (nur zum Suchen)
HAND_VERSATZ21 = np.array([float(x) for x in os.environ.get("JAEGER_VERSATZ", "0,0,0").split(",")])
# Zeigefinger: PIP, DIP, Kuppe knapp ueber dem Abzugsbuegel rechts am Schaft (Ziele bewusst in der Oberflaeche, die Strafe
# haelt die Luft; der Grundknochen bleibt durch die Lage des Knoechels weiter weg)
ZEIGE21 = [(-0.026, 0.008, 0.026), (-0.032, 0.008, 0.048), (-0.036, 0.008, 0.066)]


def _ziele_env(name, vorgabe):
    t = os.environ.get(name)
    if not t:
        return vorgabe
    return [tuple(float(x) for x in q.split(",")) for q in t.split(";")]


def haende21(objs):
    """Wie haende20, aber Daumen als ruhige Linie unter der Schwanzschraube und Zeigefinger flach am Buegel."""
    import bpy
    if os.environ.get("JAEGER_HAND") == "20":
        return J20.HAENDE20_ALT(objs)
    for nm in ("hand_r", "hand_l"):
        ob = bpy.data.objects.get(nm)
        if ob is not None:
            objs.remove(ob)
            bpy.data.objects.remove(ob)
    pm = GLOBAL["pistolen_karte"]
    pist = [o for o in objs if o.type == "MESH" and o.name in J16.PISTOLE]
    abstand = HB.abstand_aus_objekten(pist)

    def g(s_, u_, v_):
        return pm(np.array([J11.gp(s_, u_, v_)]))[0]
    o0 = g(0, 0, 0)
    achse_s, achse_u, achse_v = (_n(g(0.1, 0, 0) - o0), _n(g(0, 0.1, 0) - o0), _n(g(0, 0, 0.1) - o0))
    skala = np.linalg.norm(g(0.1, 0, 0) - o0) / 0.1

    def griff(P):
        P = np.asarray(P, float) - o0
        return np.round(np.stack([P @ achse_s, P @ achse_u, P @ achse_v], -1) / skala, 4)
    if DEBUG:                                            # rechte Seite: aeusserstes u im Gegenstand je (s, v)
        for s_ in np.arange(-0.05, 0.001, 0.01):
            row = []
            for v_ in np.arange(-0.03, 0.10, 0.01):
                us = np.arange(0.05, -0.0005, -0.001)
                d = abstand(np.array([g(s_, u_, v_) for u_ in us]))
                k = np.nonzero(d < 0)[0]
                row.append("%5.3f" % us[k[0]] if len(k) else "  -  ")
            print("  RECHTS s %+.2f: %s" % (s_, " ".join(row)))
        for s_ in np.arange(-0.02, 0.051, 0.01):
            row = []
            for v_ in np.arange(-0.04, 0.05, 0.01):
                us = np.arange(-0.05, 0.0005, 0.001)
                d = abstand(np.array([g(s_, u_, v_) for u_ in us]))
                k = np.nonzero(d < 0)[0]
                row.append("%6.3f" % us[k[0]] if len(k) else "  -   ")
            print("  LINKS  s %+.2f: %s" % (s_, " ".join(row)))
    palmar = _n(-achse_u + J20.HAND_UMGREIFEN20 * achse_v)
    distal = _n(achse_v + J20.HAND_UMGREIFEN20 * achse_u + 0.10 * achse_s)
    welt = HB.rahmen(np.zeros(3), distal, palmar, spiegeln=True)
    ziel = g(*(np.array(J20.HAND_MCP20) + HAND_VERSATZ21))
    welt = HB.rahmen(ziel - (welt(np.array([HB.FINGER["mittel"][0]]))[0]), distal, palmar, spiegeln=True)
    H = HB.haltung("pistole")
    for f in ("mittel", "ring", "klein"):
        H[f] = (H[f][0], 0.0, 5.0, 5.0)
    for _ in range(4):
        P = welt(np.vstack(HB.mittelhand(H, "key")))
        e = float(np.min(abstand(P))) - LUFT
        welt = HB.rahmen(welt.o + palmar * e, distal, palmar, spiegeln=True)
    log = []
    # 1. Daumen: Bahn zuerst, ruhige Linie, Polster zum Griff (+u)
    zl = welt.zurueck(np.array([g(*q) for q in _ziele_env("JAEGER_DT", DAUMEN21)]))
    pol = (welt.zurueck(np.array([o0 + achse_u * 0.01])) - welt.zurueck(np.array([o0])))[0]
    H, schub = HB.daumen_ruhig(H, zl, welt, abstand, _n(pol), luft=LUFT, protokoll=log)
    pts, _ = HB.daumen_kette(H)
    knicke = [round(float(np.degrees(np.arccos(np.clip(_n(pts[i + 1] - pts[i]) @ _n(pts[i + 2] - pts[i + 1]), -1, 1)))), 1)
              for i in range(2)]
    log.append(("daumen Bahn (s,u,v)", griff(welt(pts)).tolist(), "Knick MCP/IP Grad", knicke))
    # 2. Finger wie Runde 20
    H = HB.anlegen(H, abstand, welt, finger=("mittel", "ring", "klein"), luft=LUFT, protokoll=log)
    # 3. Zeigefinger flach am Buegel
    zl = welt.zurueck(np.array([g(*q) for q in _ziele_env("JAEGER_ZT", ZEIGE21)]))
    H, rest = HB.finger_flach(H, "zeige", zl, welt, abstand, luft=LUFT)
    log.append(("zeige", tuple(round(x, 1) for x in H["zeige"]), round(rest, 4)))
    # 4. Schwimmhaut: liegt der Daumen links und der Zeigefinger rechts, liefe der Keil quer durch den Griffruecken
    H, sch = HB.schwimmhaut_frei(H, welt, abstand, luft=LUFT * 0.5, richtung=SCHWIMM_RICHTUNG21)
    log.append(("Schwimmhaut zum Handruecken mm", round(sch * 1000, 1)))
    for f in ("daumen", "zeige"):
        G = HB._glied_punkte(f, H, "key")
        log.append((f + " Abstand je Glied", [round(float(np.min(abstand(welt(g_)))), 4) for g_ in G]))
    GLOBAL["hand21"] = {f: [round(float(np.min(abstand(welt(g_)))), 4) for g_ in HB._glied_punkte(f, H, "key")]
                        for f in ("daumen", "zeige")}
    if DEBUG:
        for f in ("daumen", "zeige"):
            pts, _ = HB.daumen_kette(H) if f == "daumen" else HB.finger_kette(f, H)
            print("HAND21 %s (s,u,v):" % f, griff(welt(pts)).tolist())
        for gi, G in enumerate(HB._glied_punkte("daumen", H, "key")):
            d = abstand(welt(G))
            for q, dd in zip(griff(welt(G)), d):
                if dd < LUFT * 0.5:
                    print("   daumen glied %d nah s %+.3f u %+.3f v %+.3f d %.4f" % (gi, q[0], q[1], q[2], dd))
    print("HAND21 rechts angelegt:", log)
    ruecken = welt(np.array([(0.0, 0.0, -1.0)]))[0] - welt(np.zeros((1, 3)))[0]
    GLOBAL["knoechel21"] = (welt(HB.knoechel_punkte(H)), ruecken)
    m = HB.netz(H, "key", mit_stulpe=False)
    m.v = [tuple(q) for q in welt(np.array(m.v))]
    if DEBUG:                                            # Handecken im oder dicht am Griff (Griffrahmen)
        V = np.array(m.v)
        d = abstand(V)
        for k in np.argsort(d)[:12]:
            print("   HAND21 nah Ecke %d s,u,v %s d %.4f" % (k, griff(V[k:k + 1])[0].tolist(), d[k]))
        for q in (os.environ.get("JAEGER_PUNKT") or "").split(";"):
            if q:
                w = np.array([float(x) for x in q.split(",")])
                print("   HAND21 Punkt", q, "-> s,u,v", griff(w[None])[0].tolist(),
                      "naechste Handecke", int(np.argmin(np.linalg.norm(V - w, axis=1))))
    arm = _n(J11.WJ_P - J11.W0_P)
    hinten, w_neu = pm(np.array([J11.WJ_P + arm * 0.050]))[0], welt(np.zeros((1, 3)))[0]
    st_welt = HB.rahmen(w_neu, w_neu - hinten, palmar, spiegeln=True)
    st = HB.Netz()
    HB._schlauch(st, HB.stulpe("key", laenge=float(np.linalg.norm(w_neu - hinten)), weite=J20.HAND_STULPE20), None,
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
    print("HAND21 Dreiecke rechts %d, links %d" % (HB.dreiecke(m), HB.dreiecke(hl)))
    return neu_


# ---------------------------------------------------------------------------------------------------------------------------
# Schattierung der Hand (Regel 33): Ecken-AO der Hand mit dem Griff im Strahlenbaum (Fugen zwischen den Fingern und Anlage
# am Griff dunkler), Lichtkante auf den Knoecheln (nur im Key-Art-Atlas; im 128er Atlas waere sie kleiner als 2x2 Texel)
# ---------------------------------------------------------------------------------------------------------------------------
J18, TB, J16 = J20.J18, J20.TB, J20.J16
_WERTE18, _SCHATT18 = J18.werte_backen, J18.schattierung
SCHATTEN21 = os.environ.get("JAEGER_HANDSCHATTEN", "an") == "an"
KNOECHEL_HELL21 = 1.2          # Stufen heller auf dem Knoechel
HAND_AO_WEITE21 = 0.035        # nahe AO: Fugen zwischen den Fingern, Anlage am Griff
HAND_AO_NAH21 = 1.6            # Verstaerkung der nahen AO (Anteil getroffener Strahlen ist in Fugen selten ueber 0.5)
HAND_AO_FERN21 = 0.45          # Daempfung der weiten Figur-AO auf der Hand
_CACHE21 = {}


def werte_backen21(fig):
    w = _WERTE18(fig)
    hand = [o for o in fig if o.name == "hand_r"]
    if not SCHATTEN21 or not hand or os.environ.get("JAEGER_HAND") == "20":
        return w
    if "hand_r" not in _CACHE21:
        import bpy
        pist = [o for o in bpy.data.objects if o.type == "MESH" and o.name in J16.PISTOLE]
        baum = TB.bvh_aus(list(fig) + pist)[0]
        nah = TB.ao_ecken(fig, strahlen=48, weite=HAND_AO_WEITE21, baum=baum, nur={"hand_r"})["hand_r"]
        alt = w["hand_r"][:, 0]
        # nahe AO (Fugen, Griff) voll, die weite AO der Figur (Koerper, Arm) nur gedaempft: sonst ist die ganze Hand
        # gleichmaessig dunkel und Fugen und Knoechel heben sich nicht ab
        _CACHE21["hand_r"] = np.maximum(HAND_AO_FERN21 * alt, nah * HAND_AO_NAH21)
        print("HAND21 AO Perzentile 10/25/50/75/90: Figur", np.round(np.percentile(alt, [10, 25, 50, 75, 90]), 2).tolist(),
              "nah", np.round(np.percentile(nah, [10, 25, 50, 75, 90]), 2).tolist())
        print("HAND21 AO: Figur Mittel %.3f, nah Mittel %.3f, neu Mittel %.3f; ueber Schwelle %.2f -> %.2f"
              % (alt.mean(), nah.mean(), _CACHE21["hand_r"].mean(), (alt > 0.12).mean(), (_CACHE21["hand_r"] > 0.12).mean()))
    w["hand_r"][:, 0] = _CACHE21["hand_r"]
    return w


def schattierung21(c, reihe, v, w):
    out = _SCHATT18(c, reihe, v, w)
    if SCHATTEN21 and c["name"] == "hand_r" and c["res"] >= 512 and "knoechel21" in GLOBAL             and os.environ.get("JAEGER_HAND") != "20":
        K, ruecken = GLOBAL["knoechel21"]
        hell = HB.knoechel_licht(c["G"], c["N"], K, ruecken)
        frei = 1.0 - np.clip((w[:, 0] - 0.12) / 0.45, 0, 1)            # in der AO-Fuge keine Lichtkante
        out = out + KNOECHEL_HELL21 * hell * frei
    return out


J18.werte_backen, J18.schattierung = werte_backen21, schattierung21


# ---------------------------------------------------------------------------------------------------------------------------
# Bandelier: die Helfer aus Runde 20 liegen jetzt in tools/models/ausruestung_bausteine.py (gleiches Verhalten)
# ---------------------------------------------------------------------------------------------------------------------------
AB = J20.AB


def ausreisser_glaetten21(P, N, grenze=0.010, runden=4):
    P, N, zahl = AB.ausreisser_glaetten(P, N, grenze=grenze, runden=runden)
    print("BANDAUSREISSER %d Punkte geglaettet" % zahl)
    return P, N


def band_frei21(alle, P, N, schritt=0.0015, runden=20):
    namen = [t for t in ("body", "collar", "arm_l", "arm_r", "belt", "buckle", "coat_*", "jabot_*", "pelerine")
             if J20.da(alle, t)]
    baeume = [(t, J20.baum_aus(alle, [t])) for t in namen]
    P, schub, wer, r = AB.band_frei_dreiecke(baeume, P, N, J19.BAND_BREITE, J19.BAND_DICKE, geschlossen=True,
                                             schritt=schritt, runden=runden)
    print("BANDFREI %d Runden, Schub max %.4f" % (r, schub.max()))
    return P, schub


J20.ausreisser_glaetten, J20.band_frei = ausreisser_glaetten21, band_frei21
J20.HAENDE20_ALT = J20.haende20
J20.haende20 = haende21
J9.export = J20.export20
J14.main14()
