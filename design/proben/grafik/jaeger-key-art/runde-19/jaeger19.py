"""Jaeger Runde 19 (Issue #938): Bandelier (A) und Pelerine (B) zusammen, ohne Clipping; Pistolenhand umschliesst den Griff.

Urteil des Menschen zu Runde 18: "Kombo aus A und B. Achte auf Clipping." Dazu zwei Nachtraege: Bandelier vorn ueberarbeiten
(die hellen Ladungen und Kappen lasen sich wie Splitter) und die Hand steckt von hinten gesehen im Griff der Pistole.

Laedt jaeger18.py ohne dessen Hauptaufruf. Vor dem Export:
1. Saum wie Runde 18.
2. Pistolenhand neu gelegt statt Ecken zu schieben: im Rahmen des Griffs (s laengs nach unten, u nach aussen, v nach
   vorn) ist der Griff ein Kasten; Finger laufen als Fuenf-Punkt-Bogen mit 1,2 mm Luft aussen um ihn herum, Daumen auf
   der Innenseite, Handballen und eine Schwimmhaut hinter dem Rueckenstueck, der Griff ragt unten aus der Faust.
   griff_raeumen und hand_frei bleiben als Netz. Die Ecken, die den Griff beruehren, und der Griffrahmen stehen in
   <modell>.kontakt.json (fuer figur_pruefen.ps1 -Gehalten und tools/models/gehalten_nah.py).
3. Pelerine ueber der linken Schulter (Seite ohne Pistole), neu gebaut: Hoehenfeld um einen Schulterpunkt. Je Gitterpunkt
   wird der aeusserste Treffer auf Koerper, Kragen, Arm und Jabot gesucht und 12 mm Luft dazugegeben: das Tuch liegt von
   Anfang an ausserhalb. Unter der Schulter haengt es senkrecht, mit Falten nach aussen und vom Wind gehobener hinterer
   Haelfte. Dicke 8 mm, Saum 14 mm. Abstand wird ohne Vorzeichen gemessen (luft_pruefen), weil abstand_halten an duennen,
   offenen Flaechen falsch "innen" meldet.
4. Bandelier ueber der Pelerine (haelt sie fest, braucht keine Spange): Radialprofil des Koerperschnitts in der Gurtebene
   (360 Winkel, Maximum ueber fuenf versetzte Ebenen, geglaettet), 3 mm Luft. Vorn drei Pulverbuechsen (Holz,
   Lederdeckel, dunkles Halteband). Der Beutel aus der ersten Fassung entfiel: wenige grosse Formen.
5. Dolch wie Runde 18 (jetzt auch gegen Pelerine und Bandelier ausgerichtet).
Malen: Haar dunkler mit ruhigen Laengsbaendern und einem queren Glanzband, Saum vorn ohne helle Spritzer.

Aufruf:  blender --background --python jaeger19.py      Umgebung: JAEGER_HUT=an|aus (Vorgabe an).
"""
import json
import math
import os
import sys
import types

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", "..", "..", ".."))
SUFFIX = ("_ohne_hut" if os.environ.get("JAEGER_HUT", "an") == "aus" else "_mit_hut")
os.environ.setdefault("JAEGER_AUS", os.path.join(HERE, "jaeger19%s.glb" % SUFFIX))
os.environ.setdefault("JAEGER_ATLAS", os.path.join(HERE, "texturatlas%s" % SUFFIX))
os.environ.setdefault("JAEGER_UV", os.path.join(HERE, "uv_layout%s.png" % SUFFIX))
os.environ["JAEGER_VARIANTE"] = "AB"


def load_r18():
    path = os.path.abspath(os.path.join(HERE, "..", "runde-18", "jaeger18.py"))
    src = open(path, encoding="utf-8").read()
    src = src[:src.rfind("\nJ9.export = export18")]
    mod = types.ModuleType("jaeger18")
    mod.__file__ = path
    exec(compile(src, path, "exec"), mod.__dict__)
    return mod


J18 = load_r18()
J16, TB, J9, J14, AB, FB = J18.J16, J18.TB, J18.J9, J18.J14, J18.AB, J18.FB
R, breite, gross = J18.R, J18.breite, J18.gross
neu, baum_aus, _n, GLOBAL = J18.neu, J18.baum_aus, J18._n, J18.GLOBAL
J16.ERLAUBT_SPIEL["Haarbraun"] = [1, 2, 3]


def treffer(baum, A, Z):
    """Erster Treffer des Strahls von A nach Z (Spielachsen) oder None."""
    from mathutils import Vector
    a, z = FB.spiel_zu_blender(np.asarray(A, float)), FB.spiel_zu_blender(np.asarray(Z, float))
    d = z - a
    lang = float(np.linalg.norm(d))
    hit, _, _, _ = baum.ray_cast(Vector(a), Vector(d / lang), lang)
    return None if hit is None else FB.blender_zu_spiel(np.array(tuple(hit)))


def luft_pruefen(baeume, P, N, mind):
    """Ehrliche Nachkontrolle statt Wegschieben: ungerichteter Abstand jeder Ecke zur naechsten Flaeche. Nur Ecken, die
    naeher als `mind` liegen, wandern um den Rest entlang N (kleine Korrektur). abstand_halten dreht die Flaechennormale
    nach N und haelt deshalb Punkte vor duennen, offenen Teilen (Jabot, Haarstraehnen, Kragen-Innenseite) faelschlich fuer
    eingesunken; das ergab 11 cm Scheinschub."""
    from mathutils import Vector
    P = np.array(P, float)
    form = P.shape
    Q, Nn = P.reshape(-1, 3), _n(np.asarray(N, float)).reshape(-1, 3)
    dmin = np.full(len(Q), 9.0)
    for b in baeume:
        Qb = FB.spiel_zu_blender(Q)
        for i in range(len(Q)):
            loc, _, _, dist = b.find_nearest(Vector(Qb[i]), 0.25)
            if loc is not None:
                dmin[i] = min(dmin[i], dist)
    schub = np.clip(mind - dmin, 0.0, None)
    return (Q + Nn * schub[:, None]).reshape(form), dmin.reshape(form[:-1])


def umgebung_max(F, faktor, i, j):
    """Maximum eines fein abgetasteten Feldes um den groben Gitterpunkt (i, j): +-2 feine Schritte bei Faktor 3, so dass
    jede Stelle zwischen zwei Gitterpunkten in beiden Nachbarn steckt (die Flaeche dazwischen ist nie enger)."""
    a, b = faktor * i, faktor * j
    return F[max(0, a - 2):a + 3, max(0, b - 2):b + 3].max()


# =================================================================================================================================
# PISTOLENHAND: die Faust liegt aussen um den Griff. Gemessener Griff (Kolben, Griff-Rahmen gp(s, u, v)): s 0..0.105,
# u +-0.024, v -0.037 (Rueckenstueck) .. +0.027 (Vorderseite). Runde 14-18 legten Knoechel und Handballen auf u 0.032 bzw.
# v -0.044 mit 16 mm halber Dicke: der Block ragte durch den Griff, von hinten sah man den Kolben im Handruecken.
# Jetzt sitzt jede Roehre mit ihrem Radius plus Luft ausserhalb, die Finger umschliessen die Vorderseite, der Daumen liegt
# links, unten ragt der Griff ab s 0.07 aus der Faust.
# =================================================================================================================================
J11, J12 = J14.J11, J14.J12
GU, GVB, GVF, GS = 0.0245, -0.0375, 0.0275, 0.110       # halbe Breite, Rueckenstueck, Vorderseite, unteres Ende
G_LUFT = 0.0012


def griff_lokal(P):
    """Pistolen-Koordinaten -> Griff-Rahmen (s, u, v)."""
    d = np.asarray(P, float) - J11.G_TOP
    return np.stack([d @ J11.G_AX, d @ J11.G_X, d @ J11.G_F], -1)


def finger19(s, k):
    """Finger um den Griff: Querschnitt ist ein um Radius + Luft vergroessertes Rechteck mit runden Ecken; je Ecke ein
    eigener Punkt, sonst schneidet die Sehne zwischen zwei Punkten die Griffkante."""
    r = J14.R_F * k
    rr = (r * 1.05, r, r * 0.97, r * 0.93, r * 0.85)
    o = [q + G_LUFT for q in rr]
    w = 0.7071
    uv = [(GU + o[0], -0.004), (GU + o[1] * w, GVF + o[1] * w), (0.0, GVF + o[2]), (-GU - o[3] * w, GVF + o[3] * w),
          (-GU - o[4], 0.008)]
    return [J11.gp(s + 0.0015 * i, u_, v_) for i, (u_, v_) in enumerate(uv)], rr


def daumen19():
    rr = (0.0175, 0.0155, 0.0135, 0.0118, 0.0100)
    w = 0.7071
    return [J11.gp(0.062, -0.016, GVB - rr[0] - 0.004), J11.gp(0.050, -GU - (rr[1] + G_LUFT) * w, GVB - (rr[1] + G_LUFT) * w),
            J11.gp(0.034, -(GU + rr[2] + G_LUFT), -0.024), J11.gp(0.016, -(GU + rr[3] + G_LUFT), -0.008),
            J11.gp(0.002, -(GU + rr[4] + G_LUFT), 0.004)], rr


def zeige19():
    pts, rr = ZEIGE_ALT()
    x = GU + rr[0] + G_LUFT + 0.004
    pts = [np.array(p, float) for p in pts]
    for p in pts:
        p[0] = max(p[0], x)
    return pts, rr


ZEIGE_ALT = J14.index_finger
J14.KNUCKLE = J11.gp(0.034, GU + 0.014 + 0.006, -0.004)      # Knoechellinie aussen rechts, Block 14 mm halbe Dicke
J14.HEEL = J11.gp(0.050, 0.008, GVB - 0.016 - 0.004)          # Ballen hinter dem Rueckenstueck


def griff_raeumen(V):
    """Sicherheitsnetz in Pistolen-Koordinaten: Ecken im (um G_LUFT vergroesserten) Griffquader wandern zur naechsten
    Seite hinaus. Gibt die neuen Ecken und die Zahl der bewegten zurueck."""
    V = np.array(V, float)
    L = griff_lokal(V)
    n = 0
    for i, (s_, u_, v_) in enumerate(L):
        if not (-0.004 < s_ < GS + G_LUFT):
            continue
        tiefe = {"u+": GU + G_LUFT - u_, "u-": u_ + GU + G_LUFT, "v+": GVF + G_LUFT - v_, "v-": v_ - GVB + G_LUFT}
        if min(tiefe.values()) <= 0:
            continue
        seite = min(tiefe, key=tiefe.get)
        ach = J11.G_X if seite[0] == "u" else J11.G_F
        V[i] += ach * tiefe[seite] * (1 if seite[1] == "+" else -1)
        n += 1
    return V, n


def build_grip_hand19(pm):
    m = J9.M()
    for s_, k in J14.WRAP:
        pts, rr = finger19(s_, k)
        J12.finger(m, pts, rr, sides=6, n=5, up=tuple(J11.G_AX))
    ip, rr = zeige19()
    J12.finger(m, ip, rr, sides=6, n=4, up=(1.0, 0, 0))
    tp, rr = daumen19()
    J12.finger(m, tp, rr, sides=6, n=4, up=(-1.0, 0, 0))
    wj, w0 = J11.WJ_P, J11.W0_P
    K, HEEL = J14.KNUCKLE, J14.HEEL
    d = _n(K - wj)
    # Handflaeche liegt ganz rechts am Griff: Mitte des Blocks bei u = Griffhaelfte + halbe Dicke + Luft
    mid = J11.gp(0.040, GU + 0.020 + 0.004, GVB - 0.006)
    J12.flat_tube(m, [wj - d * 0.004, mid, K - d * 0.006], (0.026, 0.040, 0.044), (0.022, 0.020, 0.014),
                  tuple(J11.G_AX), sides=8, n=4)
    J12.flat_tube(m, [HEEL + d * 0.012, J11.gp(0.040, -0.020, GVB - 0.015 - 0.004)], (0.020, 0.016), (0.016, 0.015),
                  tuple(J11.G_AX), sides=6, n=2)
    # Daumenwurzel: der Steg zwischen Daumen und Zeigefinger liegt oben auf dem Rueckenstueck (von hinten kein Griff im
    # Handruecken, sondern Hand)
    J12.finger(m, [J11.gp(0.016, GU + 0.006, GVB - 0.012 - G_LUFT), J11.gp(0.020, 0.0, GVB - 0.013 - G_LUFT),
                   J11.gp(0.030, -GU - 0.004, GVB - 0.012 - G_LUFT)], (0.012, 0.0125, 0.013), sides=6, n=3,
               up=tuple(J11.G_AX))
    u = _n(wj - w0)
    J12.flat_tube(m, [wj - u * 0.006, wj + u * 0.020], (0.031, 0.033), (0.031, 0.033), tuple(J11.G_AX), sides=8, n=2)
    V, nb = griff_raeumen(m.v)
    L = griff_lokal(np.array([wj]))[0]
    print("HAND19 Handgelenk im Griff-Rahmen s %.3f u %.3f v %.3f; Sicherheitsnetz bewegte %d von %d Ecken" % (
        L[0], L[1], L[2], nb, len(V)))
    GLOBAL["pistolen_karte"] = pm
    m.v = [tuple(q) for q in pm(V)]
    J9.finish("hand_r", m, J12.GLOVE, bright=1.45)


J12.build_grip_hand12 = build_grip_hand19


# =================================================================================================================================
# PELERINE (linke Schulter)
# =================================================================================================================================
PEL_S = np.array([-0.095, 1.445, -0.010])            # Bezugspunkt in der Schulter
PEL_LUFT = 0.012
PHIS = np.linspace(0.22, 2.98, 15)                    # 0 = vorn, pi/2 = links aussen, pi = hinten
POLS = np.array([0.50, 0.70, 0.90, 1.10, 1.30])       # obere Zeilen: Winkel von oben
N_UNTEN = 5                                           # haengende Zeilen bis zum Saum
FEIN = 3


def pel_saum(phi):
    """Saumhoehe: vorn hoeher als hinten, leicht gewellt."""
    return np.interp(phi, [0.22, 1.6, 2.98], [1.300, 1.200, 1.160]) + 0.012 * np.sin(3.3 * phi + 0.4)


def _hd(phi):
    phi = np.asarray(phi, float)
    return np.stack([-np.sin(phi), np.zeros_like(phi), np.cos(phi)], -1)


def pelerine19(fig):
    form = baum_aus(fig, ["body", "collar", "arm_l", "jabot_*"])
    S, up = PEL_S, np.array([0.0, 1.0, 0.0])
    phf = np.linspace(PHIS[0], PHIS[-1], (len(PHIS) - 1) * FEIN + 1)
    pof = np.linspace(POLS[0], POLS[-1], (len(POLS) - 1) * FEIN + 1)
    # --- obere Zeilen: Abstand vom Schulterpunkt entlang der Richtung, aeusserster Treffer
    rf = np.zeros((len(pof), len(phf)))
    for i, po in enumerate(pof):
        for j, ph in enumerate(phf):
            D = math.sin(po) * _hd(ph) + math.cos(po) * up
            h = treffer(form, S + 0.7 * D, S)
            rf[i, j] = 0.0 if h is None else float((h - S) @ D)
    rup = np.array([[umgebung_max(rf, FEIN, i, j) + PEL_LUFT for j in range(len(PHIS))] for i in range(len(POLS))])
    oben = np.array([[S + rup[i, j] * (math.sin(po) * _hd(ph) + math.cos(po) * up) for j, ph in enumerate(PHIS)]
                     for i, po in enumerate(POLS)])
    # --- haengende Zeilen: waagerecht zur senkrechten Achse durch S, von der letzten oberen Zeile bis zum Saum
    y0 = np.interp(phf, PHIS, oben[-1, :, 1])
    y1 = pel_saum(phf)
    tf = np.linspace(0, 1, N_UNTEN * FEIN + 1)
    hf = np.zeros((len(tf), len(phf)))
    for k, t in enumerate(tf):
        for j, ph in enumerate(phf):
            y = y0[j] + (y1[j] - y0[j]) * t
            ax = np.array([S[0], y, S[2]])
            h = treffer(form, ax + 0.7 * _hd(ph), ax)
            hf[k, j] = 0.0 if h is None else float(np.hypot(h[0] - S[0], h[2] - S[2]))
    r_h0 = np.hypot(oben[-1, :, 0] - S[0], oben[-1, :, 2] - S[2])
    rows = [r_h0]
    for k in range(1, N_UNTEN + 1):
        r = np.array([umgebung_max(hf, FEIN, k, j) + PEL_LUFT for j in range(len(PHIS))])
        rows.append(np.maximum(r, rows[-1] + 0.004))          # haengt: nie enger als die Zeile darueber
    t = np.arange(1, N_UNTEN + 1) / N_UNTEN
    falte = 0.5 + 0.5 * np.cos(7.0 * PHIS + 0.7)              # Falten nur nach aussen
    wind = TB.verlauf(PHIS, 1.5, 2.5)                          # hintere Haelfte weht nach hinten (wie der linke Schoss)
    unten = []
    for k in range(N_UNTEN):
        tk = t[k]
        r = rows[k + 1] + 0.014 * tk ** 1.5 * falte + 0.022 * tk ** 2 * wind
        y = oben[-1, :, 1] + (pel_saum(PHIS) - oben[-1, :, 1]) * tk + 0.014 * tk ** 2 * wind - 0.006 * tk * falte
        unten.append(np.stack([S[0] + r * _hd(PHIS)[:, 0], y, S[2] + r * _hd(PHIS)[:, 2]], 1))
    P = np.concatenate([oben, np.array(unten)], 0)
    # Normalen aus dem Gitter, nach aussen (weg von der Achse durch S)
    Tu = np.gradient(P, axis=1)
    Tv = np.gradient(P, axis=0)
    N = _n(np.cross(Tu, Tv))
    bezug = np.stack([np.full(P.shape[:2], S[0]), np.minimum(P[..., 1], S[1]), np.full(P.shape[:2], S[2])], -1)
    weg = P - bezug
    N = np.where((np.einsum("ijk,ijk->ij", N, weg) < 0)[..., None], -N, N)
    frei = [baum_aus(fig, [n]) for n in ("body", "collar", "arm_l", "jabot_*", "hair_*", "head")]
    P2, dmin = luft_pruefen(frei, P, N, 0.005)
    schub = np.linalg.norm(P2 - P, axis=-1)
    print("PELERINE kleinster Abstand zum Koerper %.4f m (Median %.4f)" % (dmin.min(), np.median(dmin)))
    if os.environ.get("JAEGER_DEBUG"):
        np.set_printoptions(precision=3, suppress=True, linewidth=200)
        print("RUP", rup); print("RH", np.array(rows)); print("SCHUB", schub); print("NY", N[..., 1]); print("P", P[:, ::7])
        for nm in ("body", "collar", "arm_l", "jabot_*", "hair_*", "head"):
            print("DMIN", nm, luft_pruefen([baum_aus(fig, [nm])], P, N, 0.005)[1].min())
    print("PELERINE Nachschub nach dem Aufbau: max %.4f m, %d von %d Punkten" % (schub.max(), (schub > 1e-5).sum(),
                                                                                  schub.size))
    n = FB.Netz()
    AB.ueberwurf(n, P2, N, dicke=0.008, saum_dicke=0.014)
    GLOBAL["pelerine_saum"] = P2[-1]
    return [neu("pelerine", n, "pelerine")]


# =================================================================================================================================
# BANDELIER (ueber der Pelerine)
# =================================================================================================================================
BAND_SCH = np.array([-0.150, 1.515, 0.0])
BAND_HUEFTE = np.array([0.180, 1.065, 0.0])
BAND_YMIN = 1.000
BAND_BREITE, BAND_DICKE = 0.044, 0.006


def huelle2d(Q):
    """Konvexe Huelle (monotone Kette), gegen den Uhrzeigersinn."""
    Q = sorted(set(map(tuple, np.round(Q, 6))))

    def kreuz(o, a, b):
        return (a[0] - o[0]) * (b[1] - o[1]) - (a[1] - o[1]) * (b[0] - o[0])
    lo, hi = [], []
    for p in Q:
        while len(lo) >= 2 and kreuz(lo[-2], lo[-1], p) <= 0:
            lo.pop()
        lo.append(p)
    for p in reversed(Q):
        while len(hi) >= 2 and kreuz(hi[-2], hi[-1], p) <= 0:
            hi.pop()
        hi.append(p)
    return np.array(lo[:-1] + hi[:-1])


def ring_neu_teilen(H, n):
    """Geschlossenen Polygonzug nach Bogenlaenge in n Punkte teilen."""
    Hc = np.vstack([H, H[:1]])
    s = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(Hc, axis=0), axis=1))])
    z = np.linspace(0, s[-1], n, endpoint=False)
    return np.stack([np.interp(z, s, Hc[:, 0]), np.interp(z, s, Hc[:, 1])], 1)


def bandelier19(fig, pel):
    alle = fig + pel
    ziele = baum_aus(alle, ["body", "collar", "arm_l", "belt", "buckle", "coat_*", "jabot_*", "pelerine"])
    c = 0.5 * (BAND_SCH + BAND_HUEFTE)
    u = _n(BAND_HUEFTE - BAND_SCH)
    w = np.array([0.0, 0.0, 1.0])
    nb = _n(np.cross(u, w))
    # Radialprofil statt konvexer Huelle: je Winkel der aeusserste Treffer ueber die ganze Riemenbreite; Mulden werden
    # nur ueber wenige Grad ueberbrueckt (der Riemen liegt straff, aber nicht wie eine Bruecke von Schulter zu Huefte).
    TH = np.linspace(0, 2 * math.pi, 360, endpoint=False)
    R = np.full(len(TH), np.nan)
    for o in np.linspace(-0.55, 0.55, 5) * BAND_BREITE:
        co = c + nb * o
        for k, th in enumerate(TH):
            D = math.cos(th) * u + math.sin(th) * w
            h = treffer(ziele, co + 0.9 * D, co)
            if h is None or h[1] < BAND_YMIN:
                continue
            r = float(np.hypot((h - c) @ u, (h - c) @ w))
            R[k] = r if np.isnan(R[k]) else max(R[k], r)
    ok = ~np.isnan(R)
    R = np.interp(TH, TH[ok], R[ok], period=2 * math.pi)
    R = np.array([R[np.arange(k - 4, k + 5) % len(R)].max() for k in range(len(R))])      # +-4 Grad ueberbruecken
    for _ in range(3):
        R = np.maximum(R, 0.25 * np.roll(R, 1) + 0.5 * R + 0.25 * np.roll(R, -1))
    H = np.stack([R * np.cos(TH), R * np.sin(TH)], 1)
    H = ring_neu_teilen(H, 110)
    T = np.roll(H, -1, 0) - np.roll(H, 1, 0)
    n2 = _n(np.stack([T[:, 1], -T[:, 0]], 1))                  # nach aussen (Huelle gegen den Uhrzeigersinn)
    N = n2[:, :1] * u + n2[:, 1:] * w
    P = c + H[:, :1] * u + H[:, 1:] * w + N * 0.0025
    frei = [baum_aus(alle, [n]) for n in ("body", "collar", "arm_l", "arm_r", "belt", "coat_*", "jabot_*", "pelerine",
                                          "hair_*")]
    T3 = _n(np.roll(P, -1, 0) - np.roll(P, 1, 0))
    Sk = _n(np.cross(N, T3))
    sch = np.zeros(len(P))
    for k in (-0.5, 0.0, 0.5):
        _, dm = luft_pruefen(frei, P + Sk * k * BAND_BREITE, N, 0.0)
        sch = np.maximum(sch, 0.003 - dm)
    P2 = P + N * sch[:, None]
    print("BANDELIER Nachschub: max %.4f m; tiefster Punkt y %.3f" % (np.linalg.norm(P2 - P, axis=1).max(), P2[:, 1].min()))
    P = P2
    # Aufliegen pruefen: Abstand der Unterseite zur naechsten Flaeche (vorn)
    from mathutils import Vector
    allb = baum_aus(alle, ["body", "collar", "arm_l", "belt", "buckle", "coat_*", "jabot_*", "pelerine"])
    gaps = []
    for p in P:
        loc, _, _, dist = allb.find_nearest(Vector(FB.spiel_zu_blender(p)), 0.5)
        gaps.append(dist if loc is not None else 0.5)
    gaps = np.array(gaps)
    vorn = N[:, 2] > 0.5
    print("BANDELIER Luft unter dem Riemen vorn: median %.4f, max %.4f; hinten median %.4f, max %.4f" % (
        np.median(gaps[vorn]), gaps[vorn].max(), np.median(gaps[~vorn]), gaps[~vorn].max()))
    n = FB.Netz()
    AB.riemen(n, P, N, breite=BAND_BREITE, dicke=BAND_DICKE, geschlossen=True)
    obs = [neu("bandolier", n, "riemen")]
    GLOBAL["bandelier"] = (P, N)
    obs += buechsen(alle + obs, P, N)
    # Beutel entfaellt (Runde 19): wenige grosse Formen am Gurt
    return obs


BUECHSE_R, BUECHSE_H, DECKEL_R, DECKEL_H = 0.0175, 0.050, 0.0195, 0.016


def buechsen(alle, P, N):
    """Drei Pulverbuechsen vorn, senkrecht, gleich weit entlang des Riemens; Mitte auf der Riemenmitte, ein dunkles
    Lederband um jede Buechse liegt hinten am Riemen an (die dunkle Fuge)."""
    ziele = baum_aus(alle, ["body", "collar", "belt", "buckle", "coat_*", "jabot_*", "pelerine", "bandolier", "arm_r"])
    vorn = np.nonzero((N[:, 2] > 0.6) & (P[:, 1] > 1.15) & (P[:, 1] < 1.31))[0]
    vorn = vorn[np.argsort(-P[vorn, 1])]
    bogen = np.concatenate([[0.0], np.cumsum(np.linalg.norm(np.diff(P[vorn], axis=0), axis=1))])
    wahl = vorn[[int(np.argmin(np.abs(bogen - z))) for z in np.linspace(0.1, 0.9, 3) * bogen[-1]]]
    kb, kd, kr = FB.Netz(), FB.Netz(), FB.Netz()
    y_ax = np.array([0.0, 1.0, 0.0])
    lagen = []
    for i in wahl:
        p = P[i]
        hz = _n(np.array([N[i, 0], 0.0, N[i, 2]]))
        qh = _n(np.cross(y_ax, hz))
        yb = p[1] - 0.5 * (BUECHSE_H + DECKEL_H) + 0.004       # Mitte der ganzen Buechse etwas ueber der Riemenmitte
        tief = []
        for y in np.linspace(yb - 0.002, yb + BUECHSE_H + DECKEL_H + 0.002, 7):
            for s in (-1.0, -0.5, 0.0, 0.5, 1.0):
                a0 = np.array([p[0], y, p[2]]) + qh * (s * DECKEL_R)
                h = treffer(ziele, a0 + hz * 0.3, a0 - hz * 0.3)
                if h is not None:
                    tief.append(h @ hz)
        d = max(tief) + DECKEL_R + 0.0035
        m = np.array([p[0], 0, p[2]]) - hz * (np.array([p[0], 0, p[2]]) @ hz) + hz * d
        m[1] = yb
        lagen.append((m.copy(), hz, qh))
        # Koerper: leicht verjuengt (unten schmaler), Boden etwas eingezogen
        AB.strang(kb, [m + y_ax * 0.0, m + y_ax * 0.004, m + y_ax * BUECHSE_H], y_ax, qh,
                  [(BUECHSE_R * 0.86, BUECHSE_R * 0.86), (BUECHSE_R * 0.95, BUECHSE_R * 0.95), (BUECHSE_R, BUECHSE_R)],
                  n_seiten=8)
        # Deckel: breiter, mit Rand; oben flach mit kleinem Knauf
        top = m + y_ax * BUECHSE_H
        AB.strang(kd, [top - y_ax * 0.0005, top + y_ax * (DECKEL_H - 0.003), top + y_ax * DECKEL_H],
                  y_ax, qh, [(DECKEL_R, DECKEL_R), (DECKEL_R, DECKEL_R), (DECKEL_R * 0.82, DECKEL_R * 0.82)], n_seiten=8)
        AB.strang(kd, [top + y_ax * (DECKEL_H - 0.001), top + y_ax * (DECKEL_H + 0.007)], y_ax, qh,
                  [(0.006, 0.006), (0.0045, 0.0045)], n_seiten=6)
        # Halteband um die Buechse auf Hoehe der Riemenmitte (hinten am Riemen)
        yr = p[1] - yb
        if yr < 0.008 or yr > BUECHSE_H - 0.008:
            yr = 0.5 * BUECHSE_H
        th = np.linspace(0, 2 * math.pi, 12, endpoint=False)
        rr = BUECHSE_R + 0.0008
        Pr = np.array([m + y_ax * yr + rr * (math.cos(a) * qh + math.sin(a) * hz) for a in th])
        Nr = _n(Pr - (m + y_ax * yr))
        AB.riemen(kr, Pr, Nr, breite=0.011, dicke=0.0025, geschlossen=True)
    GLOBAL["buechsen"] = lagen
    return [neu("charges", kb, "buechse"), neu("charge_caps", kd, "deckel"), neu("charge_straps", kr, "lederband")]


def beutel19(alle, P, N):
    """Lederbeutel an der rechten Huefte, an einem kurzen Riemen vom tiefsten Punkt des Bandeliers."""
    ziele = baum_aus(alle, ["body", "belt", "buckle", "coat_*"])
    tief = P[np.argmax(P[:, 0] - 2.0 * np.abs(P[:, 2]))]
    yb = tief[1] - 0.062
    h = treffer(ziele, (0.6, yb, 0.02), (0.0, yb, 0.02))
    cb = (h if h is not None else np.array([0.2, yb, 0.02])) + np.array([0.022, 0, 0])
    nb = FB.Netz()
    AB.beutel(nb, cb, (1.0, 0.0, 0.12), (0.0, 1.0, 0.0), breite=0.085, hoehe=0.075, tiefe=0.034, klappe=0.040)
    AB.riemen(nb, np.array([tief + np.array([0.004, -0.012, 0]), cb + np.array([0.0, 0.036, 0])]),
              np.tile(np.array([1.0, 0, 0]), (2, 1)), breite=0.018, dicke=0.004)
    GLOBAL["beutel"] = cb
    return [neu("pouch", nb, "beutel19")]


# =================================================================================================================================
# PISTOLENHAND: Griff nicht im Handruecken
# =================================================================================================================================
HAND_LUFT = 0.002


def _innen(baum, p):
    """Liegt p (Blender-Welt) in einem geschlossenen Teil? Paritaet ueber drei Strahlen, Mehrheit."""
    from mathutils import Vector
    stimmen = 0
    for d in (Vector((0.31, 0.83, 0.47)), Vector((-0.72, 0.21, -0.66)), Vector((0.12, -0.55, 0.83))):
        d = d.normalized()
        o, k = p.copy(), 0
        for _ in range(20):
            hit, _, _, dist = baum.ray_cast(o, d, 1.0)
            if hit is None:
                break
            k += 1
            o = hit + d * 1e-5
        stimmen += k % 2
    return stimmen >= 2


def hand_frei(objs, name="hand_r"):
    from mathutils import Vector
    from mathutils.bvhtree import BVHTree
    hand = next(o for o in objs if o.name == name)
    teile = [o for o in objs if o.type == "MESH" and o.name in J16.PISTOLE]
    baeume = [TB.bvh_aus([o])[0] for o in teile]
    M, Mi = hand.matrix_world, hand.matrix_world.inverted()
    me = hand.data
    luft = np.full(len(me.vertices), HAND_LUFT)
    vorher = None
    for runde in range(10):
        geschoben = 0
        for vi, v in enumerate(me.vertices):
            p = M @ v.co
            for b in baeume:
                loc, nor, _, dist = b.find_nearest(p, 0.08)
                if loc is None:
                    continue
                innen = _innen(b, p)
                if not innen and dist >= luft[vi]:
                    continue
                d = p - loc
                r = (-d if innen else d)
                r = r.normalized() if r.length > 1e-7 else nor.normalized()
                p = loc + r * luft[vi]
                geschoben += 1
            v.co = Mi @ p
        me.update()
        # Dreieck gegen Dreieck: wo noch geschnitten wird, die Ecken der Handdreiecke weiter hinaus
        verts = [M @ v.co for v in me.vertices]
        polys = [tuple(p.vertices) for p in me.polygons]
        th = BVHTree.FromPolygons(verts, polys)
        rest = set()
        for b in baeume:
            for a, _ in th.overlap(b):
                rest.update(polys[a])
        print("HAND Runde %d: %d Ecken geschoben, %d Ecken an Schnitten" % (runde, geschoben, len(rest)))
        if runde == 0:
            vorher = geschoben
        if not rest:
            break
        if runde == 9 and "pistolen_karte" in GLOBAL:
            pm = GLOBAL["pistolen_karte"]
            B = np.array([tuple(verts[i]) for i in sorted(rest)])
            L = griff_lokal((B - pm.Wb) @ pm.R + pm.WL)
            for i, q in zip(sorted(rest), L):
                print("  HAND REST Ecke %d  s %.3f u %.3f v %.3f" % (i, *q))
        for vi in rest:
            luft[vi] += 0.0015
    return vorher


def kontakt_schreiben(objs, path, name="hand_r", weite=0.0045, radius=0.005):
    """Kontaktflaechen der Hand: Ecken, die dem Griff zugewandt und naeher als `weite` sind (Innenflaeche von Fingern und
    Handballen). Kugeln (x, y, z, r) in Blender-Weltachsen, wie sie der glTF-Import wieder liefert."""
    hand = next(o for o in objs if o.name == name)
    teile = [o for o in objs if o.type == "MESH" and o.name in J16.PISTOLE]
    baum = TB.bvh_aus(teile)[0]
    M = hand.matrix_world
    N3 = M.to_3x3()
    kugeln = []
    for v in hand.data.vertices:
        p = M @ v.co
        loc, _, _, dist = baum.find_nearest(p, weite)
        if loc is None:
            continue
        if (N3 @ v.normal).normalized().dot((loc - p).normalized()) > 0.2:
            kugeln.append([round(p.x, 5), round(p.y, 5), round(p.z, 5), radius])
    daten = {"hinweis": "Kontaktflaechen (erlaubte Beruehrung) je Teil, Kugeln x y z r in Blender-Weltachsen; "
                        "erzeugt von runde-19/jaeger19.py", name: kugeln}
    pm = GLOBAL.get("pistolen_karte")
    if pm is not None:                      # Griff-Rahmen fuer Nahansichten (tools/models/gehalten_nah.py)
        def bl(g):
            q = pm(np.array([g]))[0]
            return np.array([q[0], -q[2], q[1]])
        o = bl(J11.gp(0.05, 0, 0))
        daten["rahmen"] = {"teil": name, "mitte": [round(float(x), 5) for x in o],
                           "s": [round(float(x), 5) for x in _n(bl(J11.gp(0.15, 0, 0)) - o)],
                           "u": [round(float(x), 5) for x in _n(bl(J11.gp(0.05, 0.1, 0)) - o)],
                           "v": [round(float(x), 5) for x in _n(bl(J11.gp(0.05, 0, 0.1)) - o)],
                           "hinweis": "s laengs des Griffs nach unten, u nach aussen (Handruecken), v nach vorn (Finger)"}
    for p in (path, path.replace(".glb", "_keyart.glb")):
        with open(p.replace(".glb", ".kontakt.json"), "w", encoding="utf-8") as f:
            json.dump(daten, f)
    print("KONTAKT %d Kugeln an %s" % (len(kugeln), name))


# =================================================================================================================================
# MALFUNKTIONEN
# =================================================================================================================================
def haar19(c):
    """Haarbraun eine Stufe dunkler. Grosser Atlas: ruhige, breite Laengsbaender statt feiner Striche, dazu ein quer
    laufendes Glanzband (zwei Hoehen); nur der Glanz erreicht die hellste Stufe."""
    G, N, n = c["G"], c["N"], len(c["G"])
    hc, krone = c["haar_mitte"], c["krone"]
    v = np.full(n, 1.85)
    if c["name"] == "hair_back":
        v -= 0.4
    d = np.linalg.norm(G - krone, axis=1)
    wurzel = TB.verlauf(d, 0.10, 0.045)
    v = v - 0.8 * wurzel - 0.45 * (N[:, 1] < -0.35)
    az = np.arctan2(G[:, 0] - hc[0], G[:, 2] - hc[2])
    if gross(c):
        per = 0.026
        phase = az * 0.09 / per + 0.20 * np.sin(2 * np.pi * G[:, 1] / 0.26 + az * 0.8)
        v = v + 0.42 * np.sin(2 * np.pi * phase) * (1 - 0.5 * wurzel)
    w = breite(c, 0.0075, 0.75)
    band = np.zeros(n, bool)
    for yb in (1.652, 1.588):
        y = yb + 0.008 * np.sin(az * 4.0 + yb * 40) + 0.003 * TB.rauschen3(G, 1.0 / 0.04, 111)
        band |= np.abs(G[:, 1] - y) < w
    band &= N[:, 1] > -0.30
    v = v + 1.5 * band
    return np.full(n, R["Haarbraun"]), np.clip(v, 0.0, 4.4)


def saum_malen19(c, reihe, v):
    """Wie Runde 18, aber vorn (zum Betrachter) ohne helle Spritzer und ohne die hellste Staubstufe; Schmutz und dunkler
    Verlauf bleiben."""
    G, d = c["G"], c["saum"]
    vorn = G[:, 2] > 0.02
    zone = TB.verlauf(d, 0.26, 0.0)
    f1 = TB.rauschen3(G, 1.0 / 0.055, 101) * 0.5 + 0.5
    f2 = TB.rauschen3(G, 1.0 / 0.022, 102) * 0.5 + 0.5 if gross(c) else 0.5
    fl = 0.7 * f1 + 0.3 * f2
    staub = zone * (0.55 + 0.9 * fl) > 0.78
    erde = zone * (0.45 + 1.0 * (TB.rauschen3(G, 1.0 / 0.045, 103) * 0.5 + 0.5)) > 1.02
    v = np.where(staub, 3.0 + 1.0 * ((fl > 0.62) & ~vorn), v)
    reihe = np.where(staub | erde, R["Stein"], reihe)
    v = np.where(erde, 1.0 + 0.8 * (fl > 0.6), v)
    if gross(c):
        sp = (TB.rauschen3(G, 1.0 / 0.010, 104) > 0.62) & (TB.rauschen3(G, 1.0 / 0.08, 105) > 0.15) & (d < 0.30) & ~erde
        sp &= ~vorn
        reihe = np.where(sp, R["Stein"], reihe)
        v = np.where(sp, 4.5, v)
    rand = breite(c, 0.012, 1.0) * (0.6 + 0.9 * (TB.rauschen3(G, 1.0 / 0.03, 106) * 0.5 + 0.5))
    r = d < rand
    reihe = np.where(r, R["Stoff"], reihe)
    v = np.where(r, 0.2, v)
    return reihe, v


def riemen19(c):
    """Bandelier: mittleres Leder (Holz 2), helle Kante oben, Steppnaht im grossen Atlas."""
    G, N, n = c["G"], c["N"], len(c["G"])
    v = np.full(n, 1.9) + 0.5 * N[:, 1]
    v = v + 0.9 * (c["dk"] < breite(c, 0.0018, 0.8))
    if gross(c):
        v = v + 0.4 * TB.rauschen3(G, 1.0 / 0.012, 121)
        st = (np.abs(c["dk"] - 0.0045) < 0.0008) & (TB.streifen(c["sk"], 0.006, 0.0035) > 0.5)
        v = v - 1.0 * st
    return np.full(n, R["Holz"]), v


def buechse_malen(c):
    """Pulverbuechse: helleres Holz (Holz 3, oben 4), Maserung laengs, Boden dunkel."""
    G, N, n = c["G"], c["N"], len(c["G"])
    v = np.full(n, 3.0) + 0.6 * N[:, 1]
    if gross(c):
        m = np.array([b[0] for b in GLOBAL["buechsen"]])
        k = np.argmin(np.linalg.norm((G[:, None, :] - m[None]) * np.array([1, 0, 1]), axis=-1), axis=1)
        a = np.arctan2(G[:, 0] - m[k, 0], G[:, 2] - m[k, 2])
        v = v - 0.7 * (TB.streifen(a + 3.0 * (G[:, 1] - m[k, 1]), 0.9, 0.12) > 0.5)
    return np.full(n, R["Holz"]), v


def deckel_malen(c):
    """Lederdeckel: dunkel (Holz 1), Oberseite und Kante eine Stufe heller."""
    G, N, n = c["G"], c["N"], len(c["G"])
    v = np.full(n, 1.0) + 0.7 * (N[:, 1] > 0.6)
    v = v + 0.6 * (c["dk"] < breite(c, 0.0012, 0.6))
    return np.full(n, R["Holz"]), v


def lederband_malen(c):
    n = len(c["G"])
    return np.full(n, R["Holz"]), np.full(n, 0.6)


def beutel19_malen(c):
    G, N, n = c["G"], c["N"], len(c["G"])
    v = np.full(n, 2.2) + 0.6 * N[:, 1]
    v = v + 0.8 * (c["dk"] < breite(c, 0.0016, 0.7))
    if gross(c):
        v = v + 0.5 * TB.rauschen3(G, 1.0 / 0.012, 161, oktaven=2)
    return np.full(n, R["Holz"]), v


J18.haar18 = haar19
J18.saum_malen = saum_malen19
J18.MAL.update({"riemen": riemen19, "buechse": buechse_malen, "deckel": deckel_malen, "lederband": lederband_malen,
                "beutel19": beutel19_malen})


# =================================================================================================================================
# EXPORT
# =================================================================================================================================
def export19(objs, path):
    fig = [o for o in objs if o.type == "MESH" and o.name not in J16.PISTOLE]
    J18.saum_verformen(fig)
    hand_frei(objs)
    pel = pelerine19(fig)
    neue = pel + bandelier19(fig, pel)
    neue += J18.dolch_bauen(fig + neue)
    alle = list(objs) + neue
    gesamt = 0
    for o in alle:
        if o.type != "MESH":
            continue
        o.data.calc_loop_triangles()
        gesamt += len(o.data.loop_triangles)
    teile = {o.name: len(o.data.loop_triangles) for o in neue}
    print("DREIECKE Runde 19%s: gesamt %d, neue Teile %d %s" % (SUFFIX, gesamt, sum(teile.values()), teile))
    kontakt_schreiben(objs, path)
    J16.export16(alle, path)


J9.export = export19
J14.main14()
