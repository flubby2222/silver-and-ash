"""Gesicht-Bausteine (Issue #938, Runde 24): Kopf als Ringnetz mit modellierten Zuegen und die passende Bemalung.

Anlass: Das Gesicht des Jaegers wirkte "wie ein Legomaennchen". Augen, Brauen und Mund lagen als duenne Linien auf einer
glatten, fast zylindrischen Flaeche. Hier traegt die Form die Zuege (Brauenbogen, Augenhoehlen, Jochbein, Nasenruecken mit
Kante, Kieferwinkel, Kinn), und die Bemalung setzt nur Stufen darauf: Verdeckung in den Hoehlen, Lichtkanten auf Nase und
Jochbein, Mund als Flaechen, Bartschatten als Flaeche. Alles in Palettenstufen, Flecken mindestens 2 x 2 Texel.

Koordinaten (wie der Kopf der Jaeger-Runden 11 bis 23): Ursprung Kopfmitte, y oben, z Blickrichtung, x seitlich (Meter).
Die Grundform ist eine Ringtabelle; jede Zeile (y, Breite vorn, Breite hinten, Tiefe vorn, Tiefe hinten, Eckigkeit p, ...):
weitere Spalten werden ignoriert. Zwischen den Zeilen wird linear gemittelt, so passt Haar, das auf dieselbe Tabelle gesetzt
ist, weiter auf den Kopf.

Stile (STILE): "hager" (kantig, tiefe Augen, hohle Wangen) und "weich" (aelter, schwerer: Traenensaecke, tiefere Falten neben
der Nase, Hamsterbacken, runderes Kinn). Eigene Stile: ein Woerterbuch mit denselben Schluesseln (Werte in Metern).
Die alte Form (Ringe ohne Zuege) bleibt beim Aufrufer als Option; dieser Baustein ersetzt nichts, er baut nur neu.

Benutzung (Blender-frei, nur numpy):
    zeilen = kopf_zeilen(ROWS, stil="hager")            # Liste von Ringen (Punktlisten), fuer ein Raster mit Rundumnaht
    reihe, v = bemalen(L, px, gross, R, stil="hager")   # L: Texelpunkte im Kopfsystem, R: Reihen-Indizes der Palette
    scharfe_kanten(ob, ...)                              # (in Blender) harte Kanten an Nasenruecken, Brauen, Kiefer
"""
import math

import numpy as np

# ---------------------------------------------------------------------------------------------------------------------------
# Raster: Zeilen liegen auf den Linien der Zuege (Kinn, Lippen, Nasenbasis, Augen, Brauen), die Spalten vorn auf festen
# Breitenanteilen (u = x / Breite), damit Augenmitte, Nasenflanke und Jochbein je eine Ecke bekommen.
# ---------------------------------------------------------------------------------------------------------------------------
ZEILEN_Y = [-0.190, -0.140, -0.106, -0.088, -0.074, -0.063, -0.057, -0.052, -0.047, -0.041, -0.032, -0.024, -0.014,
            -0.004, 0.006, 0.016, 0.026, 0.040, 0.060, 0.088, 0.106]
SPALTEN_U = [0.0, 0.14, 0.28, 0.40, 0.50, 0.61, 0.73, 0.86]        # vorn, Anteil der halben Breite
SPALTEN_HINTEN = [90.0, 125.0, 155.0, 180.0]                         # Winkel (Grad) hinter der Wange: dort liegt Haar

STILE = {
    # hager und kantig: ein Mann, der wenig schlaeft und viel draussen ist
    "hager": dict(
        nase_wurzel=0.004, nase_spitze=0.021, nase_breite=(0.0090, 0.0125), nase_y=(0.012, -0.023, -0.032),
        nasenwurzel=-0.003, braue=0.0065, hoehle=-0.0095, hoehle_r=(0.018, 0.011), jochbein=0.0070, wange=-0.0070,
        falte=-0.0015, traenensack=0.0, oberlippe=0.0020, spalte=-0.0025, unterlippe=0.0025, kinnfurche=-0.0020,
        kinn=0.0050, kinn_r=(0.015, 0.010), kiefer=0.0020, backe=0.0, schlaefe=-0.0035,
        # Grundform unten: schmaler und weniger kastig als ROWS_B (p 3.6-3.8 machte den Klotz-Kiefer)
        zeilen=[(-0.088, 0.046, 0.048, 0.058, 0.068, 2.6), (-0.074, 0.051, 0.052, 0.078, 0.074, 2.7),
                (-0.058, 0.055, 0.055, 0.084, 0.080, 2.5), (-0.045, 0.058, 0.057, 0.086, 0.084, 2.4),
                (-0.022, 0.063, 0.064, 0.083, 0.094, 2.5)],
        # Bemalung
        bart=0.75, wangenrot=0.0, stirnfalten=0, lichter=0.7, hoehle_malen=0.55),
    # weicher, aelter: Gewicht im Gesicht, tiefe Falten, schwere Lider
    "weich": dict(
        nase_wurzel=0.003, nase_spitze=0.020, nase_breite=(0.0105, 0.0150), nase_y=(0.010, -0.024, -0.033),
        nasenwurzel=-0.002, braue=0.0040, hoehle=-0.0065, hoehle_r=(0.019, 0.012), jochbein=0.0020, wange=0.0,
        falte=-0.0032, traenensack=0.0022, oberlippe=0.0015, spalte=-0.0022, unterlippe=0.0030, kinnfurche=-0.0015,
        kinn=0.0035, kinn_r=(0.020, 0.012), kiefer=0.0010, backe=0.0032, schlaefe=-0.0015,
        zeilen=[(-0.088, 0.051, 0.048, 0.062, 0.068, 2.8), (-0.072, 0.057, 0.052, 0.080, 0.074, 2.8),
                (-0.045, 0.060, 0.057, 0.086, 0.084, 2.5)],
        bart=0.45, wangenrot=0.0, stirnfalten=2, lichter=0.5, hoehle_malen=0.45),
}


def _p(rows, y):
    rows = sorted(rows, key=lambda r: r[0])
    ys = [r[0] for r in rows]
    y = min(max(y, ys[0]), ys[-1])
    return [float(np.interp(y, ys, [r[k] for r in rows])) for k in range(1, 6)]


def ring_punkt(rows, y, phi_deg):
    """Punkt der Grundform (ohne Zuege) und waagrechte Flaechennormale (nx, nz)."""
    wf, wb, zf, zb, p = _p(rows, y)
    ph = math.radians(phi_deg)
    s, c = math.sin(ph), math.cos(ph)
    e = 2.0 / p
    w = wb + (wf - wb) * (c + 1) / 2
    d = zf if c >= 0 else zb
    x = w * math.copysign(abs(s) ** e, s)
    z = d * math.copysign(abs(c) ** e, c)
    gx = math.copysign(abs(x / w) ** (p - 1), x) / w if w > 0 else 0.0
    gz = math.copysign(abs(z / d) ** (p - 1), z) / d if d > 0 else 0.0
    n = math.hypot(gx, gz) or 1.0
    return np.array((x, y, z)), (gx / n, gz / n)


def phi_aus_u(rows, y, u):
    """Winkel, unter dem die Grundform vorn den Breitenanteil u erreicht."""
    p = _p(rows, y)[4]
    return math.degrees(math.asin(min(1.0, u ** (p / 2.0))))


def _blob(x, y, cx, cy, rx, ry):
    r2 = ((x - cx) / rx) ** 2 + ((y - cy) / ry) ** 2
    return np.clip(1.0 - r2, 0.0, 1.0) ** 2


def nase_hoehe(y, st):
    """Vorstehen des Nasenrueckens auf der Mittellinie (m), linear von der Wurzel zur Spitze, darunter steil zurueck."""
    yw, ys, yu = st["nase_y"]
    h = np.where(y > yw, st["nase_wurzel"] * np.clip(1 - (y - yw) / 0.008, 0, 1),
                 np.where(y > ys, st["nase_wurzel"] + (st["nase_spitze"] - st["nase_wurzel"]) * (yw - y) / (yw - ys),
                          st["nase_spitze"] * np.clip(1 - (ys - y) / (ys - yu), 0, 1) ** 0.7))
    return h


def nase_breite(y, st):
    yw, ys, _ = st["nase_y"]
    b0, b1 = st["nase_breite"]
    return b0 + (b1 - b0) * np.clip((yw - y) / (yw - ys), 0, 1)


def zuege(x, y, st):
    """Verschiebung entlang der Flaechennormale (m, + = nach aussen) an der Stelle (|x|, y) der Vorderseite."""
    x = np.abs(np.asarray(x, float))
    y = np.asarray(y, float)
    d = nase_hoehe(y, st) * np.clip(1 - x / nase_breite(y, st), 0, 1)                        # Keil: Kante auf der Mitte
    d = d + st["nasenwurzel"] * _blob(x, y, 0.0, 0.010, 0.013, 0.008)
    t = np.clip(x / 0.050, 0, 1)
    yb = 0.019 + 0.004 * t                                                                    # Brauenbogen, aussen hoeher
    quer = np.clip(1 - ((y - yb) / 0.0085) ** 2, 0, 1) * np.where(y < yb, 1.0, 0.7)
    laengs = np.clip((x - 0.007) / 0.009, 0, 1) * np.clip((0.060 - x) / 0.014, 0, 1)
    d = d + st["braue"] * quer * laengs
    rx, ry = st["hoehle_r"]
    d = d + st["hoehle"] * _blob(x, y, 0.033, 0.001, rx, ry)
    d = d + st["traenensack"] * _blob(x, y, 0.033, -0.012, 0.013, 0.0045)
    d = d + st["jochbein"] * _blob(x, y, 0.050, -0.016, 0.017, 0.010)
    d = d + st["wange"] * _blob(x, y, 0.046, -0.046, 0.015, 0.017)
    # Falte von der Nase zum Mundwinkel: schmale Rinne entlang einer Linie
    a, b = np.array((0.014, -0.027)), np.array((0.024, -0.052))
    ab = b - a
    s = np.clip(((x - a[0]) * ab[0] + (y - a[1]) * ab[1]) / (ab @ ab), 0, 1)
    dist = np.hypot(x - (a[0] + s * ab[0]), y - (a[1] + s * ab[1]))
    d = d + st["falte"] * np.clip(1 - dist / 0.004, 0, 1) * np.clip(s * 4, 0, 1)
    d = d + st["oberlippe"] * _blob(x, y, 0.0, -0.041, 0.018, 0.006)
    d = d + st["spalte"] * _blob(x, y, 0.0, -0.047, 0.020, 0.0026)
    d = d + st["unterlippe"] * _blob(x, y, 0.0, -0.052, 0.015, 0.0045)
    d = d + st["kinnfurche"] * _blob(x, y, 0.0, -0.058, 0.014, 0.0040)
    kx, ky = st["kinn_r"]
    d = d + st["kinn"] * _blob(x, y, 0.0, -0.072, kx, ky)
    d = d + st["kiefer"] * _blob(x, y, 0.058, -0.075, 0.013, 0.013)
    d = d + st["backe"] * _blob(x, y, 0.044, -0.064, 0.015, 0.011)
    d = d + st["schlaefe"] * _blob(x, y, 0.062, 0.028, 0.010, 0.028)
    return d


def grundform(rows, st):
    """ROWS_B mit den Zeilen des Stils (y, Breite vorn, Breite hinten, Tiefe vorn, Tiefe hinten, p) an deren Stelle: alle
    Grundzeilen zwischen der untersten und obersten Stilzeile fallen weg. Ohne `zeilen` bleibt die Grundform."""
    z = st.get("zeilen")
    if not z:
        return rows
    lo, hi = min(r[0] for r in z), max(r[0] for r in z)
    neu = [r for r in rows if r[0] < lo - 1e-9 or r[0] > hi + 1e-9] + [tuple(r) + (0.0, 0.0) for r in z]
    return sorted(neu, key=lambda r: r[0])


def kopf_zeilen(rows, stil="hager", zeilen_y=None, spalten_u=None, hinten=None):
    """Ringe des Kopfes (von unten nach oben), je Ring dieselbe Zahl Punkte, Naht hinten; fuer ein Raster mit Rundumnaht und
    Deckel oben. Die Zuege wirken nur vorn (Gewicht ueber die Normale), hinten bleibt die Grundform."""
    st = STILE[stil] if isinstance(stil, str) else stil
    rows = grundform(rows, st)
    zeilen_y = zeilen_y or ZEILEN_Y
    spalten_u = spalten_u or SPALTEN_U
    hinten = hinten or SPALTEN_HINTEN
    ringe = []
    for y in zeilen_y:
        vorn = [phi_aus_u(rows, y, u) for u in spalten_u]
        winkel = vorn + hinten
        alle = winkel + [-a for a in reversed(winkel[1:-1])]                           # 0 .. 180 .. -small
        ring = []
        for a in alle:
            P, (nx, nz) = ring_punkt(rows, y, a)
            gewicht = float(np.clip(nz / 0.35, 0, 1))                                  # nur, wo die Flaeche nach vorn sieht
            d = float(zuege(P[0], y, st)) * gewicht
            ring.append((P[0] + d * nx, y, P[2] + d * nz))
        ringe.append(ring)
    return ringe


def scharfe_kanten(ob, grad=38.0, nur_vorn=True, kopf_lokal=None):
    """Harte Kanten (Blender), wo zwei Flaechen staerker als `grad` knicken: Nasenruecken, Brauenkante, Kieferwinkel.
    kopf_lokal: Funktion Weltpunkte (n, 3, Spielachsen) -> Kopfsystem; mit nur_vorn zaehlen nur Kanten mit z > 0.02."""
    import bmesh
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    n = 0
    for e in bm.edges:
        if len(e.link_faces) != 2 or e.calc_face_angle(0.0) <= math.radians(grad):
            continue
        if nur_vorn and kopf_lokal is not None:
            m = (e.verts[0].co + e.verts[1].co) / 2
            L = kopf_lokal(np.array([(m.x, m.z, -m.y)]))[0]                           # Blender -> Spielachsen
            if L[2] < 0.02:
                continue
        e.smooth = False
        n += 1
    bm.to_mesh(ob.data)
    bm.free()
    return n


# ---------------------------------------------------------------------------------------------------------------------------
# Bemalung
# ---------------------------------------------------------------------------------------------------------------------------
def bemalen(L, px, gross, R, stil="hager", basis=3.0, augen=None, ruhig=None):
    """Reihe und Stufe je Texel des Kopfes. L: (n, 3) im Kopfsystem, px: Texelgroesse (m), gross: Key-Art-Atlas (fein),
    R: {"Haut", "Stein", "Haarbraun", "Knochen"} -> Reihenindex. Stufen als Kommazahl, gerundet wird beim Malen.

    Haut (eigene Reihe, 6 Stufen) traegt das Gesicht; Bartschatten in Stein 11/12 (kuehles Grauviolett der Palette, eine
    Flaeche ohne Koernung); Brauen Haarbraun; Augen ohne reines Weiss: dunkle Stein-Stufe mit kleinem Glanzpunkt.

    augen (Runde 25): "dunkel" (Runde 24: Augapfel Stein 5, wirkte "creepy"), "etwas" (Augapfel Knochen 5) oder "mehr"
    (Knochen 6, etwas groesser). Hell ist nur der Augapfel links und rechts der Iris; der obere Rand und die Winkel liegen
    eine Stufe tiefer (Schatten des Oberlids), die Iris bleibt dunkel und klein.
    ruhig (Runde 25): Schatten um Nase und Mund als zusammenhaengende Flaechen statt sich ueberlagernder Rechtecke
    (Nasenfluegel, Unterlippenlicht und halbe Randstufe des Bartes fallen weg, die Bartgrenze ist eine Kurve)."""
    st = STILE[stil] if isinstance(stil, str) else stil
    augen = augen or st.get("augen", "dunkel")
    ruhig = st.get("ruhig", False) if ruhig is None else ruhig
    x, y, z = np.abs(L[:, 0]), L[:, 1], L[:, 2]
    n = len(L)

    def b(m, f=1.0):                                    # Breite: m Meter, mindestens f Texel
        return max(m, f * px)

    vorn = z > 0.020
    reihe = np.full(n, R["Haut"])
    v = np.full(n, basis)
    v = v - 0.8 * (y < -0.092) - 0.4 * ((y < -0.080) & (y >= -0.092))                # Hals im Schatten des Kinns
    v = v + 0.25 * ((y > 0.034) & vorn)                                               # Stirn heller

    # Lichtkanten: Nasenruecken, Jochbein, Brauenbogen oben, Kinn (Licht von oben)
    li = st["lichter"]
    nh = nase_hoehe(y, st)
    v = v + 0.6 * li * ((x < b(0.0026, 1.0)) & (nh > 0.006) & (y > -0.026) & vorn)
    v = v + 0.8 * li * (_blob(x, y, 0.050, -0.012, 0.012, 0.005) > 0.25) * vorn
    v = v + 0.5 * li * ((_blob(x, y, 0.030, 0.025, 0.018, 0.0045) > 0.3) & vorn)

    # Verdeckung, halb so stark wie am Koerper (Gesicht bleibt lesbar): Augenhoehle (oben innen am tiefsten), unter der Nase,
    # Falte neben der Nase, unter der Unterlippe, unter dem Kinn
    rx, ry = st["hoehle_r"]
    hoehle = _blob(x, y, 0.031, 0.004, rx * 0.95, ry * 1.05)
    v = v - st["hoehle_malen"] * 2.0 * np.clip(hoehle - 0.15, 0, 1) * vorn
    if ruhig:                                       # ein Schatten unter Nase und Fluegeln, als Bogen statt zwei Rechtecke
        unter = ((x / b(0.0140, 1.5)) ** 2 + ((y + 0.0310 - 0.004 * (x / 0.014) ** 2) / b(0.0045, 1.0)) ** 2 < 1)
        v = v - 0.9 * (unter & vorn)
    else:
        v = v - 0.9 * ((x < b(0.0115, 1.0)) & (y > -0.036) & (y < -0.028) & vorn)    # Schatten unter der Nase
        v = v - 0.5 * ((x > 0.009) & (x < 0.016) & (y > -0.030) & (y < -0.020) & vorn)   # Nasenfluegel
    a, bb = np.array((0.014, -0.027)), np.array((0.024, -0.052))
    ab = bb - a
    s = np.clip(((x - a[0]) * ab[0] + (y - a[1]) * ab[1]) / (ab @ ab), 0, 1)
    dist = np.hypot(x - (a[0] + s * ab[0]), y - (a[1] + s * ab[1]))
    tief_falte = 0.5 if st["falte"] > -0.002 else 0.9
    v = v - tief_falte * ((dist < b(0.0016, 1.0)) & (s > 0.15) & vorn)
    if st["traenensack"] > 0 and gross:
        v = v - 0.5 * ((np.abs(y - (-0.0155 + 0.003 * ((x - 0.033) / 0.012) ** 2)) < b(0.0012, 1.0))
                       & (np.abs(x - 0.033) < 0.012) & vorn)
    if st["stirnfalten"] and gross:
        for k in range(st["stirnfalten"]):
            yf = 0.040 + 0.008 * k + 0.002 * (x / 0.03) ** 2
            v = v - 0.45 * ((np.abs(y - yf) < b(0.0010, 1.0)) & (x < 0.032) & (x > 0.004) & vorn)

    # Mund als Flaechen: Oberlippe eine halbe Stufe tiefer, Spalte dunkel, Unterlippe heller, darunter Schatten
    ym = -0.047 - 0.0020 * (x / 0.019) ** 2                                         # Winkel leicht nach unten (ernst)
    mund = (x < 0.019) & vorn
    v = v - 0.6 * ((y > ym) & (y < ym + b(0.0045, 1.0)) & (x < 0.017) & vorn)
    if not ruhig:
        v = v + 0.2 * ((y < ym - b(0.0012, 0.5)) & (y > ym - b(0.0045, 1.0)) & (x < 0.012) & vorn)
    v = v - 0.5 * ((y < ym - b(0.0055, 1.0)) & (y > ym - b(0.0085, 1.0)) & (x < 0.010) & vorn)
    spalte = (np.abs(y - ym) < b(0.0010, 0.5)) & mund
    v = np.where(spalte, 1.0, v)

    # Bartschatten: kuehle Flaeche an Kiefer, Kinn und Oberlippe (nicht auf den Lippen, nicht auf dem Kinnlicht)
    if st["bart"] > 0:
        bart = (y < -0.033) & (y > -0.093) & (z > -0.035)
        # Lippen bleiben im Bart: eine helle Unterlippe zwischen dunklem Spalt und Bart las sich im Gegenlicht als
        # gebleckte Zaehne. Der Mund ist der dunkle Spalt, die Lippe kommt aus der Form.
        tief = 2.0 if st["bart"] >= 0.6 else 2.4                                        # Haut 2: dunkler, ohne Farbsprung
        if ruhig:                                   # eine Flaeche, Oberkante als Kurve: Oberlippe, dann am Kiefer entlang
            t = np.clip((x - 0.016) / 0.016, 0, 1)
            bart &= y < -0.0355 - 0.0145 * t * t * (3 - 2 * t)
            v = np.where(bart, np.minimum(v, tief), v)
        else:
            bart &= (y < -0.040) | (x < 0.020)                                          # Wange frei, nur Oberlippe
            bart &= (y < -0.048) | (x < 0.040)                                          # Grenze folgt dem Kiefer
            rand = (y > -0.044) | (x > 0.050)                                            # Rand eine halbe Stufe weicher
            v = np.where(bart, np.minimum(v, np.where(rand, tief + 0.5, tief)), v)

    # Brauen: Haarbraun, breit, innen tiefer und naeher an der Nase (ernst), auf der Unterkante des Brauenbogens
    t = np.clip((x - 0.010) / 0.040, 0, 1)
    yb = 0.0165 + 0.0075 * t - 0.0045 * t * t
    hb = b(0.0055, 1.5) * (1.15 - 0.35 * t)
    brau = (np.abs(y - yb) < hb / 2) & (x > 0.010) & (x < 0.050) & vorn
    reihe = np.where(brau, R["Haarbraun"], reihe)
    v = np.where(brau, 0.6, v)

    # Augen: klein, tief; ohne reines Weiss
    ex, ey = 0.032, 0.0015
    dx, dy = x - ex, y - ey
    if augen != "dunkel":
        return _augen_hell(reihe, v, dx, dy, vorn, px, gross, R, augen)
    if gross:
        ew, eh = 0.0092, 0.0034
        auge = ((dx / ew) ** 2 + (dy / eh) ** 2 < 1) & vorn
        reihe = np.where(auge, R["Stein"], reihe)
        v = np.where(auge, 5.0, v)                                                      # Augapfel: dunkles Grau
        iris = (np.hypot(dx + 0.0008, dy) < 0.0029) & auge
        v = np.where(iris, 1.0, v)
        lid = (np.abs(dx) < ew * 1.08) & (dy > eh * np.sqrt(np.clip(1 - (dx / (ew * 1.08)) ** 2, 0, 1)) - b(0.0006, 0.5))
        lid &= (dy < eh * np.sqrt(np.clip(1 - (dx / (ew * 1.08)) ** 2, 0, 1)) + b(0.0011, 1.0)) & vorn
        reihe = np.where(lid, R["Stein"], reihe)
        v = np.where(lid, 0.0, v)
        glanz = (np.abs(dx + 0.0002) < b(0.0007, 1.0)) & (np.abs(dy - 0.0010) < b(0.0007, 1.0)) & auge
        reihe = np.where(glanz, R["Knochen"], reihe)
        v = np.where(glanz, 6.0, v)
    else:                                                                               # 128: dunkler Schlitz in der Hoehle
        auge = (np.abs(dx) < 0.010) & (np.abs(dy) < b(0.0030, 1.0) / 2 + 0.0005) & vorn
        reihe = np.where(auge, R["Stein"], reihe)
        v = np.where(auge, 1.0, v)
    return reihe, v


AUGEN_HELL = {"etwas": dict(stufe=6, ew=0.0094, eh=0.0037), "mehr": dict(stufe=7, ew=0.0097, eh=0.0039)}


def _augen_hell(reihe, v, dx, dy, vorn, px, gross, R, augen):
    """Augen mit gebrochenem Weiss (Runde 25): Knochen 6 ("etwas") oder Knochen 7 ("mehr", hellste warme Stufe unter
    Reinweiss). Weiss steht links und rechts der Iris; nur der obere Rand unter dem Lid liegt eine Stufe tiefer (Schatten des
    Oberlids), das Auge bleibt dadurch tief. Erster Versuch mit Knochen 5/6 und dunklen Winkeln las sich als Grau
    ("das weiss ist recht dunkel")."""
    a = AUGEN_HELL[augen]
    stufe, ew, eh = a["stufe"], a["ew"], a["eh"]

    def b(m, f=1.0):
        return max(m, f * px)

    if not gross:                               # 128: ein Texel hoch; Mitte dunkel (Iris), aussen Knochen 6
        auge = (np.abs(dx) < 0.0105) & (np.abs(dy) < b(0.0030, 1.0) / 2 + 0.0005) & vorn
        reihe = np.where(auge, R["Stein"], reihe)
        v = np.where(auge, 1.0, v)
        weiss = auge & (np.abs(dx + 0.0008) > (0.0040 if augen == "mehr" else 0.0055))
        reihe = np.where(weiss, R["Knochen"], reihe)
        return reihe, np.where(weiss, 6.0, v)
    oben = eh * np.sqrt(np.clip(1 - (dx / ew) ** 2, 0, 1))
    auge = ((dx / ew) ** 2 + (dy / eh) ** 2 < 1) & vorn
    reihe = np.where(auge, R["Knochen"], reihe)
    v = np.where(auge, float(stufe), v)
    schatten = auge & (dy > oben - b(0.0014, 1.0))
    v = np.where(schatten, stufe - 1.0, v)
    ic = np.hypot(dx + 0.0006, dy - 0.0007)
    iris = (ic < 0.0029) & auge                  # oben vom Lid angeschnitten: wach, aber nicht starr
    reihe = np.where(iris, R["Stein"], reihe)
    v = np.where(iris, 2.0, v)
    pup = (ic < b(0.0013, 1.0)) & auge
    v = np.where(pup, 0.0, v)
    lid = (np.abs(dx) < ew * 1.08) & (dy > eh * np.sqrt(np.clip(1 - (dx / (ew * 1.08)) ** 2, 0, 1)) - b(0.0006, 0.5))
    lid &= (dy < eh * np.sqrt(np.clip(1 - (dx / (ew * 1.08)) ** 2, 0, 1)) + b(0.0011, 1.0)) & vorn
    reihe = np.where(lid, R["Stein"], reihe)
    v = np.where(lid, 0.0, v)
    glanz = (np.abs(dx - 0.0004) < b(0.0005, 1.0)) & (np.abs(dy - 0.0015) < b(0.0005, 1.0)) & iris
    reihe = np.where(glanz, R["Knochen"], reihe)
    v = np.where(glanz, 6.0, v)
    return reihe, v
