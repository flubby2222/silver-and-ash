"""Jaeger Runde 15 (Issue #938): Haar ohne Hut aus flachen, breiten Baendern; Mantel deckt den Schritt.

Urteil zu Runde 14: Hand und Taille passen. Das Haar ohne Hut liest aus der Naehe wie Roehren oder Dreadlocks
(Rautenquerschnitt, runde Spitzen, Haken an den Enden). Unter dem Guertel zeigt sich zwischen den Mantelhaelften eine
Schrittform, die wie eine Unterhose wirkt.

Haar (nur JAEGER_HUT=aus; mit Hut bleibt alles wie in Runde 14, also Haar aus 13b):
- 7 Baender je Seite, 3 bis 4 cm breit, flach mit Woelbung quer (figur_bausteine.band_flach); sie ueberlappen
  wie Dachziegel: jedes Band ist zur Stirn hin gekippt, die vordere Kante liegt ueber dem naechsten Band.
- Enden in 2 oder 3 Zacken oder schraeg geschnitten, keine runden Spitzen; Welle und Locke sanft, keine Haken.
- Geschlossene Schale darunter (Kappe + Schale hinten und seitlich bis zur Schlaefe), Scheitel als 3 mm schmaler
  Hautstreifen.
- Ansatz eine Stufe dunkler: zweites Material im oberen Drittel jedes Bandes, am Wirbel der Kappe und in der Schale.

Mantel (beide Fassungen): Die Vorderkanten laufen unter dem Guertel bis auf knapp 1 cm zusammen und oeffnen sich erst ab
Kniehoehe; so sieht man darunter nur durchgehende Hosenbeine.

Aufruf:  blender --background --python jaeger15.py   (JAEGER_HUT=an|aus, JAEGER_AUS=pfad.glb)
Laedt runde-14/jaeger14.py ohne dessen main-Aufruf.
"""
import math
import os
import types

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
HUT = os.environ.get("JAEGER_HUT", "an")
os.environ.setdefault("JAEGER_AUS", os.path.join(HERE, "jaeger15_erhoben.glb" if HUT != "aus" else "jaeger15_ohne_hut_erhoben.glb"))


def load_r14():
    path = os.path.abspath(os.path.join(HERE, "..", "runde-14", "jaeger14.py"))
    src = open(path, encoding="utf-8").read()
    src = src[:src.rstrip().rfind("\nmain14()")]
    mod = types.ModuleType("jaeger14")
    mod.__file__ = path
    exec(compile(src, path, "exec"), mod.__dict__)
    return mod


J14 = load_r14()
J13B, J13, J12, J9, J11, sst, FB = J14.J13B, J14.J13, J14.J12, J14.J9, J14.J11, J14.sst, J14.FB
J12.HERE = HERE

# =================================================================================================================================
# MANTEL: Vorderkanten unter dem Guertel fast geschlossen (Spalt unter 1 cm), ab Kniehoehe wieder offen wie bisher
# =================================================================================================================================
SPALT = 0.025                                             # halber Spalt in rad (bei r ~ 0.17 m gut 4 mm je Seite)


def front_edges15(yn):
    a_r, b_l = J11.front_edges(yn)
    c = sst(0.60, 0.80, yn)                                # 1 von knapp ueber dem Knie bis zum Guertel
    return a_r + (SPALT - a_r) * c, b_l + (-SPALT - b_l) * c


def skirt_grid15(panel, cols, off=0.0, ys=J14.SKIRT_Y):
    yn = ys[:, None]
    u = np.linspace(0, 1, cols)[None, :]
    a_r, b_l = front_edges15(yn)
    if panel == "r":
        t0, t1 = a_r, np.pi - J11.vent(yn)
    else:
        t0, t1 = -np.pi + J11.vent(yn), b_l
    th = t0 + (t1 - t0) * u
    P = J12.coat12(th, yn + 0 * u, off)
    P = J11.push_out(P, 0.022 + off)
    return J14.waist_shape(th, yn + 0 * u, P, J14.COAT_R + off)


J14.skirt_grid14 = skirt_grid15

# =================================================================================================================================
# HAAR OHNE HUT
# =================================================================================================================================
HAIR = J13.HAIR13                                         # (80, 54, 37)
HAIR_DARK = tuple(int(round(c * 0.74)) for c in HAIR)     # eine Stufe dunkler: Ansatz, Wirbel, Schale
ANSATZ = 0.22                                             # mittlerer Anteil der Bandlaenge mit dunklerem Ansatz (je Band 0,12-0,32)
NEIGUNG = math.radians(14.0)

_ka = [p for p, _, _ in J13B._SIDE]
_ke = [ye for _, ye, _ in J13B._SIDE]
_rng = np.random.default_rng(15)
BANDS = []                                                # (phi, y_end, halbe Breite, Phase, Eindrehen, Zacken)
for i, p in enumerate((46, 66, 86, 106, 126, 146, 166)):
    for sg in (-1, 1):
        ye = float(np.interp(p, _ka, _ke)) + float(_rng.uniform(-0.018, 0.010)) * (0.5 if p < 70 else 1.0)
        w = (0.015 if p < 70 else 0.019) + float(_rng.uniform(-0.001, 0.001))
        curl = -1 if p < 70 else (1 if (i + (sg > 0)) % 3 else -1)
        BANDS.append((sg * p, ye, w, float(_rng.uniform(0, 2 * math.pi)), curl, (2, 3, 1)[(i + (sg > 0)) % 3]))

J13.LOCKS = [(phi, ye, w, ph, 1) for phi, ye, w, ph, _, _ in BANDS]   # Schale hinten folgt den Bandlaengen
J13.LOCK_N = 7


def band_path(phi, ye, phase, curl, amp=1.0):
    P = np.array(J13.lock_center(phi, ye))
    s = np.linspace(0.0, 1.0, len(P))
    aussen, quer = FB.richtungen(phi)
    env = sst(0.15, 0.50, s) * (0.4 + 0.6 * sst(50.0, 85.0, abs(phi)))
    return FB.welle_mit_locke(P, aussen, quer, amp, phase, curl, welle_quer=0.010, welle_aussen=0.004, huelle=env,
                              locke_aus=0.011, locke_ein=0.008, locke_hoch=0.003, locke_ab=0.55), aussen, quer


def add_band(m, lage, P, aussen, w, hoch, zacken, kerbe=0.10, ansatz=ANSATZ):
    """lage: je Flaeche die Lage entlang des Bandes, so verschoben, dass q < ANSATZ den dunklen Ansatz markiert."""
    lage += [q + ANSATZ - ansatz for q in FB.band_flach(m, P, aussen, w, neigung=NEIGUNG, hoch=hoch, zacken=zacken, kerbe=kerbe)]


def back_shell(m):
    """Schale unter den Baendern wie Runde 13, aber bis zur Schlaefe herumgezogen (keine Kopfhaut zwischen den Baendern)."""
    phis = list(np.linspace(52, 308, 13))
    ends = {abs(((lk[0] + 180) % 360) - 180): lk[1] for lk in J13.LOCKS}
    ka, kv = zip(*sorted(ends.items()))
    rows = []
    for t in np.linspace(0.0, 1.0, 6):
        row = []
        for ci, ph in enumerate(phis):
            pa = abs(((ph + 180) % 360) - 180)
            y_end = float(np.interp(pa, ka, kv)) + 0.020 + 0.005 * math.cos(ci * 2.3)
            prof = J13.lock_profile(pa, y_end)
            y = 0.050 + (y_end - 0.050) * t
            e = float(np.interp(-y, [-p[0] for p in prof[:5]], [p[1] for p in prof[:5]])) - 0.007
            row.append(tuple(J13.hair_point(ph, y, max(e, 0.004))))
        rows.append(row)
    m.grid(rows)


def build_hair15(var):
    # Kappe (Seitenscheitel und Stirnansatz aus Runde 14), Wirbel dunkler
    rows = J12.hair_cap_rows(var)
    cols = len(rows[0])
    m = J9.M()
    m.grid([[tuple(p) for p in r] for r in rows], wrap=True, cap0=True)
    x, _, z = m.v[-1]
    m.v[-1] = (x, J12.HEAD_TOP + 0.016, z)
    nq = (len(rows) - 1) * cols
    mat = [(1 if (k // cols) < 2 else 0) if k < nq else 1 for k in range(len(m.f))]
    J12.finish_multi("hair_mass", [tuple(p) for p in J11.head_to_game(np.array(m.v))], m.f, mat, (HAIR, HAIR_DARK), (1.0, 1.0))

    mb = J9.M()
    back_shell(mb)
    mb.v = J13.clear_collar([tuple(p) for p in J11.head_to_game(np.array(mb.v))])
    J9.finish("hair_back", mb, HAIR_DARK, solid=0.004, bright=1.0)

    ml, lage = J9.M(), []
    for phi, ye, w, ph, curl, zk in BANDS:
        P, aussen, quer = band_path(phi, ye, ph, curl, float(_rng.uniform(0.8, 1.1)))
        hoch = -math.copysign(1.0, phi) * quer               # Kante zur Stirn liegt oben (Dachziegel)
        add_band(ml, lage, P, aussen, w, hoch, zk, ansatz=float(_rng.uniform(0.12, 0.32)))
    # zwei Straehnen aus dem Scheitel in die Stirn, ebenfalls als flache Baender
    for (spec, w, spin), zk in zip(J14.FRINGE, (2, 1)):
        P = J14.fringe_center(spec)
        s = np.linspace(0, 1, len(P))
        P = P + np.array((0.0, 1.0, 0.0))[None, :] * (0.004 * sst(0.75, 1.0, s) ** 2)[:, None]
        aussen = FB.richtungen(J14.PART - 20 * spin)[0]
        add_band(ml, lage, P, aussen, w * 1.15, None, zk, kerbe=0.14, ansatz=0.10)
    ml.v = J13.clear_collar([tuple(p) for p in J11.head_to_game(np.array(ml.v))])
    J12.finish_multi("hair_locks", ml.v, ml.f, [1 if q < ANSATZ else 0 for q in lage], (HAIR, HAIR_DARK), (1.12, 1.0))

    # Scheitel: Hautstreifen, 3 mm breit
    import bpy
    front = J14.PART_LINE[-1][0]
    strahlen, breiten = [], []
    zs = np.linspace(front[2] - 0.003, -0.040, 12)
    for z in zs:
        f = (z - zs[-1]) / (zs[0] - zs[-1])
        x = front[0] * (0.55 + 0.45 * f)
        o_g, u_g, h_g = J11.head_to_game(np.array([(x, 0.30, z), (x, 0.20, z), (x, 0.30, z - 0.01)]))
        strahlen.append((o_g, u_g - o_g, h_g - o_g))
        breiten.append(0.0015 * (0.35 + 0.65 * math.sin(math.pi * (0.15 + 0.85 * f))))
    ms = J9.M()
    ms.grid(FB.streifen_per_strahl(bpy.data.objects["hair_mass"], strahlen, breiten, abheben=0.0012))
    J9.finish("hair_part", ms, J12.SKIN, bright=0.85)


if HUT == "aus":
    J12.build_hair = build_hair15

J14.main14()
