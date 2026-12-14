"""Schulter-Bausteine: Aermel mit eingesetzter Armkugel statt Rohr am Rumpf. Entstanden am Jaeger (Runde 23, Issue #938:
"Der uebergang Arm- Schulter - Oberkoerper koennte noch feinschliff vertragen"), gedacht fuer jede Figur mit Aermeln.

Alle Punkte in Spielachsen (x rechts, y oben, z vorn; Meter). Reines numpy, kein Blender.

Aufbau eines Aermels (aermel):
- Armloch: eine Ellipse in der Seitenebene des Rumpfes (oben die Schulterspitze, unten die Achsel), Punkt fuer Punkt
  waagerecht auf die Rumpfoberflaeche gelegt. Ring 0 liegt knapp im Rumpf (das offene Ende bleibt verdeckt), Ring 1 steht
  als Naht einige Millimeter vor: die Aermelnaht ist eine echte Kante, kein Strich.
- Armkugel: die Ringe zwischen Armloch und Oberarm liegen auf der Sehne vom Armloch zum ersten Armring und woelben sich
  davon weg (Richtung vom Gelenkpunkt aus) in einem flachen Bogen, aussen staerker (Deltamuskel, `wolbung`, `delta`). So rundet sich die Schulter ohne Knick
  in den Arm, statt dass ein Rohr an einem Kasten steckt.
- Oberarm, Ellenbogen, Unterarm: Ringe entlang der Armkurve wie vorher, Rahmen parallel verschoben.
- Spannung (0 haengender Arm .. 1 erhobener Arm): gespannt liegt der Stoff glatt und straff ueber der Schulter (weniger
  Aufwoelbung oben), in der Achsel staut er sich zu Falten (Rippen innen an der Armkugel); haengend faellt er ruhig.
Die Rueckgabe enthaelt die Naht (geschlossener Linienzug), den Achselpunkt und die Faltenlinien, damit die Bemalung
(Regel 33) daran Verdeckung, Lichtkante und Nahtschatten setzen kann: siehe schulter_malen.

Beispiel (design/proben/grafik/jaeger-key-art/runde-23/jaeger23.py):
    a = SCH.aermel(SH_R, EL_R, WR_R, +1, torso_sdf, radial_hit, spannung=1.0)
    finish_multi("arm_r", a["v"], a["f"], [0] * len(a["f"]), [COAT], [BRIGHT])
torso_sdf(P) ist das Distanzfeld des Rumpfes (negativ innen), radial_hit(fn, O, D, rmax) liefert den ersten Uebergang
innen -> aussen entlang O + r D.
"""
import math

import numpy as np


def _n(v):
    v = np.asarray(v, float)
    return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-12)


def _gauss(x, m, s):
    return np.exp(-0.5 * ((np.asarray(x, float) - m) / s) ** 2)


def kurve(punkte, n):
    """Catmull-Rom durch die Punkte, n Stuetzstellen."""
    P = np.asarray(punkte, float)
    P = np.vstack([2 * P[0] - P[1], P, 2 * P[-1] - P[-2]])
    out = []
    seg = len(P) - 3
    for t in np.linspace(0, seg, n):
        i = min(int(t), seg - 1)
        u = t - i
        p0, p1, p2, p3 = P[i:i + 4]
        out.append(0.5 * ((2 * p1) + (-p0 + p2) * u + (2 * p0 - 5 * p1 + 4 * p2 - p3) * u * u
                          + (-p0 + 3 * p1 - 3 * p2 + p3) * u ** 3))
    return np.array(out)


def rahmen(d, seite):
    """Ring-Rahmen fuer die Armachse d: (aussen, vorn). aussen zeigt vom Rumpf weg, vorn nach +z."""
    d = _n(d)
    L = np.array((float(seite), 0.0, 0.0))
    e_out = _n(L - d * (L @ d))
    f = np.array((0.0, 0.0, 1.0))
    f = f - d * (f @ d) - e_out * (f @ e_out)
    return e_out, _n(f)


def _grad(fn, P, eps=5e-4):
    g = np.zeros_like(P)
    for k in range(3):
        e = np.zeros(3)
        e[k] = eps
        g[:, k] = fn(P + e) - fn(P - e)
    return _n(g)


def armloch(rumpf_sdf, treffer, seite, phi, mitte=(0.150, 1.392, -0.004), hoehe=0.076, tiefe=0.056, vorlage=0.008,
            x0=0.03):
    """Armloch-Ellipse (phi 0 = Schulterspitze oben, pi = Achsel, +pi/2 = vorn) waagerecht auf den Rumpf gelegt.
    Rueckgabe: Punkte auf der Oberflaeche und deren Normalen."""
    phi = np.asarray(phi, float)
    y = mitte[1] + hoehe * np.cos(phi)
    z = mitte[2] + tiefe * np.sin(phi) + vorlage * np.cos(phi)
    O = np.stack([np.full_like(phi, seite * x0), y, z], 1)
    D = np.tile((float(seite), 0.0, 0.0), (len(phi), 1))
    P = treffer(rumpf_sdf, O, D, 0.35)
    return P, _grad(rumpf_sdf, P)


def aermel(sh, el, wr, seite, rumpf_sdf, treffer, *, seiten=12, spannung=0.0, radien=None, armloch_mitte=None,
           armloch_hoehe=0.076, armloch_tiefe=0.056, delta=0.004, wolbung=0.12, naht=0.0025, kugel_bis=0.10, falten=3,
           falten_tiefe=0.0045, ende=0.040):
    """Aermel als ein Netz (Ringe, Kappen an beiden Enden). Rueckgabe dict: v (Punkte), f (Vierecke/Dreiecke),
    naht (Linienzug der Aermelnaht, geschlossen), achsel (Punkt), falten (Liste von Linienzuegen in den Faltentaelern),
    ringe (Anzahl), kugel (Mittelpunkt der Armkugel)."""
    sh, el, wr = (np.asarray(p, float) for p in (sh, el, wr))
    u = _n(wr - el)
    we = wr - ende * u
    d0 = _n(el - sh)
    radien = radien or [0.050, 0.053, 0.047, 0.045, 0.040, 0.039, 0.039]
    # Armkurve (wie bisher: Schulter, Oberarmmitte, Ellenbogen, Unterarmmitte, Ende unter dem Aufschlag)
    start = sh - d0 * 0.010
    pfad = kurve([start, sh + (el - sh) * 0.5, el, el + (we - el) * 0.5, we], 80)
    s_pfad = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(pfad, axis=0), axis=1))])
    L = s_pfad[-1]
    s_el = s_pfad[np.argmin(np.linalg.norm(pfad - el, axis=1))]

    def an(s):
        p = np.stack([np.interp(s, s_pfad, pfad[:, k]) for k in range(3)], -1)
        i = np.clip(np.searchsorted(s_pfad, s), 1, len(pfad) - 1)
        t = _n(pfad[i] - pfad[i - 1])
        return p, t

    def radius(s):
        return np.interp(s / L, np.linspace(0, 1, len(radien)), radien)

    # Rahmen parallel verschieben
    stationen = [kugel_bis, kugel_bis + 0.07, s_el - 0.045, s_el, s_el + 0.07, L - 0.03, L]
    stationen = sorted(set(round(float(s), 4) for s in stationen if 0 < s <= L))
    e_out, e_fwd = rahmen(d0, seite)
    rahmen_je = []
    a_prev, t_prev = e_out, d0
    for s in stationen:
        p, t = an(s)
        a = a_prev - t * (a_prev @ t)
        a = _n(a)
        rahmen_je.append((p, t, a, np.cross(t, a) * (1 if (np.cross(d0, e_out) @ e_fwd) > 0 else -1)))
        a_prev = a
    phi = np.linspace(0, 2 * np.pi, seiten, endpoint=False)
    cphi, sphi = np.cos(phi), np.sin(phi)
    innen = np.clip(-cphi, 0, 1)                                     # Achselseite
    oben = np.clip(cphi + 0.35, 0, 1.35) / 1.35                      # Schulter, aussen

    def ring(i, extra=0.0):
        p, t, a, b = rahmen_je[i]
        s = stationen[i]
        r = radius(s) + extra
        r = r + 0.0035 * _gauss(phi, np.pi, 0.7) * _gauss(s, 0.55 * s_el, 0.2 * s_el)      # Trizeps hinten-innen
        return p + r[..., None] * (a * cphi[:, None] + b * sphi[:, None]) if np.ndim(r) else \
            p + r * (a * cphi[:, None] + b * sphi[:, None])

    # Armloch: Ellipse auf dem Rumpf (oben aussen = phi 0, vorn = +pi/2 gleich wie am Arm)
    mitte = armloch_mitte or (seite * 0.150, 1.392, -0.004)
    mitte = (abs(mitte[0]), mitte[1], mitte[2])
    A, NA = armloch(rumpf_sdf, treffer, seite, phi, mitte, armloch_hoehe, armloch_tiefe)
    R0 = A - NA * 0.0020                                             # im Rumpf: offenes Ende verdeckt
    R1 = A + NA * naht + d0 * 0.0015                                 # Naht steht vor
    # Armkugel: Kugelbahnen um den Gelenkpunkt vom Armloch zum ersten Armring
    kugel = sh - e_out * 0.018 - np.array((0.0, 0.006, 0.0))
    Z = ring(0)
    gespannt = 1.0 - 0.45 * spannung                                 # erhobener Arm: Stoff straff ueber der Schulter
    ringe = [R0, R1]
    talpunkte = []
    for w in (0.18, 0.40, 0.62, 0.82):
        P = (1 - w) * A + w * Z                                      # Sehne vom Armloch zum ersten Armring
        aus = _n(P - kugel)
        sehne = np.linalg.norm(Z - A, axis=1)
        bausch = np.sin(np.pi * w)
        # Woelbung ueber der Sehne: aussen der Deltamuskel (flacher Bogen, keine Kugel), ringsum etwas Stoff
        hoch = bausch * sehne * (wolbung * oben * gespannt + 0.05)
        hoch = hoch + delta * bausch * oben * gespannt
        hoch = hoch + 0.001 * (w < 0.2) * (1 - innen)                # gleich hinter der Naht faellt der Stoff ueber die Kante
        if falten and spannung > 0:                                  # Achsel: Stoff staut sich in Rippen
            rippe = np.cos(falten * 2 * (phi - np.pi))
            hoch = hoch + spannung * falten_tiefe * innen ** 1.5 * rippe * bausch
        else:                                                        # haengend: ruhig, eine weiche Mulde unter der Achsel
            hoch = hoch - 0.002 * innen * bausch
        ringe.append(P + aus * hoch[:, None])
    for i in range(len(stationen)):
        ringe.append(ring(i))
    # Faltentaeler (fuer die Bemalung): Winkel, an denen die Rippe am tiefsten ist, entlang der Armkugel
    if falten and spannung > 0:
        for k in range(falten * 2):
            ph = np.pi + (k + 0.5) * np.pi / falten
            if np.cos(ph) > -0.35:
                continue
            j = int(round(ph / (2 * np.pi) * seiten)) % seiten
            talpunkte.append(np.array([rg[j] for rg in ringe[2:7]]))
    V = np.vstack(ringe)
    nr = len(ringe)
    F = []
    for r_ in range(nr - 1):
        for c in range(seiten):
            c2 = (c + 1) % seiten
            F.append((r_ * seiten + c, r_ * seiten + c2, (r_ + 1) * seiten + c2, (r_ + 1) * seiten + c))
    V = list(map(tuple, V))
    for ri, flip in ((0, True), (nr - 1, False)):
        ctr = len(V)
        V.append(tuple(np.asarray(V[ri * seiten:(ri + 1) * seiten]).mean(0)))
        for c in range(seiten):
            t = (ri * seiten + c, ri * seiten + (c + 1) % seiten, ctr)
            F.append(t[::-1] if flip else t)
    # Ausrichtung pruefen: Flaechen nach aussen (vom Armpfad weg)
    Va = np.asarray(V)
    s_ = 0.0
    for f in F[:nr * seiten]:
        p = Va[list(f)]
        nrm = np.cross(p[1] - p[0], p[2] - p[0])
        c = p.mean(0)
        j = np.argmin(((pfad - c) ** 2).sum(1))
        s_ += math.copysign(1.0, float(nrm @ (c - pfad[j])) or 1.0)
    if s_ < 0:
        F = [f[::-1] for f in F]
    achsel = A[np.argmax(innen)]
    return {"v": V, "f": F, "naht": np.vstack([R1, R1[:1]]), "achsel": achsel, "falten": talpunkte, "ringe": nr,
            "kugel": kugel, "armloch": A}


def _strecken(linienzuege):
    seg = []
    for P in linienzuege:
        P = np.asarray(P, float)
        if len(P) >= 2:
            seg.append(np.stack([P[:-1], P[1:]], 1))
    return np.concatenate(seg) if seg else np.zeros((0, 2, 3))


def rumpf_falten(achsel, seite, spannung):
    """Zugfalten von der Achsel schraeg zur Brust und zum Ruecken (Linienzuege auf Hoehe der Achsel, fuer die Bemalung).
    Erhobener Arm: drei vorn, zwei hinten, laenger; haengender Arm: je eine kurze."""
    a = np.asarray(achsel, float)
    out = []
    n_v, n_h, lang = (3, 2, 1.0) if spannung > 0.5 else (1, 1, 0.55)
    for k in range(n_v):
        ziel = a + lang * np.array((-seite * (0.055 + 0.012 * k), 0.030 - 0.022 * k, 0.070 - 0.004 * k))
        out.append(kurve([a + np.array((0, 0.004, 0.012)), (a + ziel) / 2 + np.array((0, 0.006, 0.010)), ziel], 6))
    for k in range(n_h):
        ziel = a + lang * np.array((-seite * (0.050 + 0.014 * k), 0.026 - 0.024 * k, -0.068))
        out.append(kurve([a + np.array((0, 0.004, -0.012)), (a + ziel) / 2 + np.array((0, 0.006, -0.010)), ziel], 6))
    return out


def schulter_malen(G, N, teil, daten, abstand_zu_kanten, gross=True, px=0.001):
    """Bemalung nach Regel 33 an Schulter und Achsel. teil: "arm" oder "rumpf"; daten: Liste von (aermel-Rueckgabe,
    seite, spannung). Rueckgabe (dv, dunkel, licht): Stufen auf den Grundwert, zusaetzliche Verdeckung (0..1, fuer die
    gebackene Schattierung) und zusaetzliche Lichtkante (0..1).
    - Achsel: Verdeckung, auf dem Rumpf und am Aermel.
    - Naht: dunkle Linie in der Fuge, auf dem Aermel dicht daneben eine helle Kante (die Naht steht vor); auf dem Rumpf
      unter der Naht ein schmaler Schatten.
    - Schulter oben: Lichtkante auf der Armkugel.
    - Falten: Taeler dunkel, die Seite zum Licht daneben heller (nur grosse Atlanten; im Spielatlas waeren es Balken)."""
    G, N = np.asarray(G, float), np.asarray(N, float)
    n = len(G)
    dv, dunkel, licht = np.zeros(n), np.zeros(n), np.zeros(n)
    b = max(0.0020, 1.0 * px)
    for a, seite, spannung in daten:
        ach = np.asarray(a["achsel"], float)
        da = np.linalg.norm(G - ach, axis=1)
        dunkel += (0.65 if teil == "rumpf" else 0.55) * _gauss(da, 0.0, 0.030) * (1 + 0.3 * spannung)
        dn, _ = abstand_zu_kanten(G, _strecken([a["naht"]]))
        if teil == "arm":
            dv -= 1.0 * (dn < b)
            dv += 0.6 * ((dn >= b) & (dn < 2.5 * b)) * (N[:, 1] > -0.2)
            kugel = np.asarray(a["kugel"], float)
            dk = np.linalg.norm(G - kugel, axis=1)
            licht += 0.8 * (dk < 0.085) * np.clip((N[:, 1] - 0.35) / 0.4, 0, 1)
        else:
            dunkel += 0.45 * (dn < 3.0 * b) * (G[:, 1] < a["kugel"][1] + 0.03)
            dv -= 0.6 * (dn < b)
        if not gross:
            continue
        linien = rumpf_falten(ach, seite, spannung) if teil == "rumpf" else a["falten"]
        if not linien:
            continue
        df, _ = abstand_zu_kanten(G, _strecken(linien))
        tief = 0.9 if spannung > 0.5 else 0.6
        nahe = np.minimum(1.0, da / 0.02) if teil == "rumpf" else 1.0
        dv -= tief * (df < b) * nahe
        oben_df, _ = abstand_zu_kanten(G - np.array((0.0, 1.6 * b, 0.0)), _strecken(linien))
        dv += 0.45 * ((oben_df < b) & (df >= b)) * nahe
    return dv, dunkel, licht
