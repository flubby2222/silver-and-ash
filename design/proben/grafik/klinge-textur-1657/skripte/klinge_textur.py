"""Neue Bemalung der Silberklinge (Issue #1657): Form, Atlas und UVs kommen unveraendert aus klinge.py (#1583), nur malen() ist neu.

Fassung A "nach der alten Klinge": helles, ruhiges Silber mit langen weichen Schleifspuren, graue Hohlkehle, drei geritzte Ringe am Heft.
Fassung B "nach der Pistole": angelaufenes Silber mit Wolken und harten Glanzstellen, Hohlkehle und Knauf aus dunklem Stahl.
Farben: nur Waffenpalette (#1476), Reihen Klingensilber, Stahl und Holz; dazu die Zeile der acht Lederstufen der Hand (unveraendert).
Aufruf: blender --background --python klinge_textur.py -- <Ausgabeordner> <A|B> [--ohne-schattierung], danach bauen.py (#1583) mit
demselben Ordner fuer Faust und Aermel."""
import math, os, sys
sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__)); WURZEL = os.path.abspath(os.path.join(HERE, *[".."] * 5))
sys.path.insert(0, os.path.join(WURZEL, "design", "proben", "animation", "klinge-ausholen-1583", "skripte"))
import numpy as np
import klinge as KL
from klinge import TB, TEX, MM, RECTS, STANGE, KNAUF_Z, KNAUF_R, KNAUF_H, HOHL, halb, flach, halbe_tiefe, uv_in

HEX = lambda s: np.array([[int(h[i:i + 2], 16) for i in (0, 2, 4)] for h in s.split()], float)
SILBER = HEX("71717c 878994 9799a3 a1a3ad acafbb bbbec9 cbcfdb e4e9f6")
STAHL = HEX("211f24 37343b 454147 5d5a5f 6f6f75 808088 a8aab5")
HOLZ = HEX("2e1f16 3a271b 432d1e 493121 513625 5b3d29 6a4731")
# Eine Leiter von der tiefsten Fuge bis zur Schneide: 0..3 Stahl, 4..11 Klingensilber.
M = np.vstack([STAHL[:4], SILBER])


def malen(fassung, feld, ohne):
    A = fassung == "A"
    P = feld["P"] / MM
    q, x, y, z = P[..., 0], np.abs(P[..., 0]), P[..., 2], -P[..., 1]      # Blender-Achsen -> Datei: z zur Spitze
    ao = np.zeros_like(x) if ohne else np.clip(feld["werte"][..., 0], 0, 1)
    belegt, rgb = feld["obj"] >= 0, np.zeros((TEX, TEX, 3))
    yy, xx = np.mgrid[0:TEX, 0:TEX]
    def maske(k): x0, y0, x1, y1 = RECTS[k]; return belegt & (xx >= x0) & (xx < x1) & (yy >= y0) & (yy < y1)
    def setzen(m, v, unten=4, oben=11, reihe=M): rgb[m] = reihe[TB.stufe_waehlen(np.broadcast_to(v, m.shape)[m], range(unten, oben + 1))]
    def rau(sx, sy, sz, seed): return TB.rauschen3((P * (sx, sz, sy)).reshape(-1, 3), 1.0, seed=seed).reshape(x.shape)
    zug = rau(0.36, 0, 0.016, 5) + 0.5 * rau(0.7, 0, 0.03, 9)                                # Schleifspuren: lang entlang der Klinge, schmal quer
    wolke = rau(0.10, 0.10, 0.050, 12)                           # Anlauf: weiche Flecken

    narbe = rau(0.30, 0.30, 0.12, 31)                            # Narben im dunklen Stahl, wie am Lauf
    # --- Klinge ---------------------------------------------------------------------------------------------------------------
    m, w, b = maske("klinge"), halb(z), flach(z)
    licht = np.where(q < 0, 1.0, -1.0)                           # die eine Fase faengt das Licht, die andere liegt im Halbschatten
    fase = m & (x > b) & (z > 44)
    if A:
        setzen(m, 9.5 + 1.5 * zug + 0.8 * np.minimum(wolke, 0) - 2.4 * ao, 5, 10)
        setzen(fase, 9.9 + 0.7 * licht + 1.1 * zug, 8, 11)
    else:
        setzen(m, 7.6 + 0.9 * zug + 2.8 * wolke - 2.4 * ao, 4, 11)
        setzen(fase, 8.6 + 1.0 * licht + 0.6 * zug + 2.6 * wolke, 5, 11)
    rgb[m & (x > b - 0.1) & (x < b + 0.9) & (z > 46) & (z < 262) & (licht < 0)] = M[6 if A else 5]
    rgb[m & (x > b - 0.1) & (x < b + 0.9) & (z > 46) & (z < 262) & (licht > 0)] = M[11]
    rgb[m & (w - x < 1.7) & (z > 46)] = M[11]                    # geschliffene Schneide
    rgb[m & (z <= 46) & (x > 9.5)] = M[6 if A else 5]            # Fehlschaerfe: stumpf, gebrochene Kante
    # Hohlkehle mit spitzem Ende: Wand auf der Lichtseite im Schatten, gegenueber eine Lichtkante.
    e = np.minimum(z - HOHL[0], (HOHL[1] - z) * 0.42)
    breit = np.where(e > 0, np.clip(4.6 * np.sqrt(np.clip(e / 15, 0, 1)), 0, 4.6), -1)
    hohl = m & (x < breit)
    if A:
        setzen(hohl, 4.6 - 0.5 * licht + 0.5 * zug, 4, 5)
        rgb[hohl & (x > breit - 1.1)] = M[6]
    else:
        setzen(hohl, 1.9 - 0.6 * licht + 1.3 * narbe, 1, 3)
    rgb[m & ~hohl & (breit > 0) & (x < breit + 1.1)] = M[10]
    if A:                                                        # drei geritzte Ringe am Heft: Fuge und Lichtkante, gerade zum Texelraster
        lage = np.mod((z - 17.0) / 8.4, 1.0); feld_ = m & (z > 17.0) & (z < 42.2) & (x < 9.5)
        rgb[feld_ & (lage < 0.3)] = M[5]; rgb[feld_ & (lage >= 0.3) & (lage < 0.6)] = M[10]

    # --- Parierstange ---------------------------------------------------------------------------------------------------------
    sx = [s[0] for s in STANGE]
    z0, z1, t = np.interp(x, sx, [s[1] for s in STANGE]), np.interp(x, sx, [s[2] for s in STANGE]), halbe_tiefe(x)
    hoch = np.clip((z - z0) / (z1 - z0), 0, 1)                   # 0 zur Hand, 1 zur Spitze
    st, vo, hi = maske("stange"), maske("vorn"), maske("hinten")
    # Grat statt Brett: jede breite Flaeche ist als Dach mit Mittelgrat gemalt, eine Seite im Licht, die andere im Schatten.
    dach = np.where(st, hoch - 0.52, y / (2 * t))                # -0.5 .. 0.5 quer ueber die Flaeche
    seite = np.where(dach > 0, 1.0, -1.0) * np.clip(1.25 - 1.3 * np.abs(dach), 0, 1)
    glanz = np.sin(x * 0.17 + dach * 1.6 + 0.6)
    hals = np.exp(-((x - 50) / 4.5) ** 2)                        # Einschnuerung vor der Tatze
    grund = np.where(hi, -0.7, 0.0) + 1.2 * seite - 1.5 * hals - 2.6 * ao - 0.9 * TB.verlauf(x, 58, 66)
    if A: v = 7.9 + grund + 0.7 * glanz + 0.5 * wolke
    else: v = 7.5 + grund + 0.9 * glanz + 2.6 * wolke
    setzen(st | vo | hi, v, 4, 10 if A else 11)
    for k in ("vorn", "hinten"): rgb[maske(k) & (yy == (RECTS[k][1] + RECTS[k][3]) // 2)] = M[10 if A else 11]     # Lichtkante auf dem Grat
    # Tatze: eine Kehle teilt das breite Ende in zwei schlanke Krallen, das Stirnende liegt im Schatten.
    kehle = (x > 53) & (np.abs(hoch - 0.46) < 0.02 + 0.016 * (x - 53))
    rgb[st & kehle] = M[4 if A else 2]
    rgb[st & (x > 53) & ~kehle & (hoch > 0.46) & (np.abs(hoch - 0.46) < 0.10 + 0.016 * (x - 53))] = M[10]
    setzen(maske("klein"), 4.6 if A else 4.0, 4, 5)
    # Kanten: blanke Oberkante, dunkle Unterkante.
    rgb[st & (z1 - z < 1.5)] = M[11]; rgb[st & (z - z0 < 1.3)] = M[5 if A else 4]
    for k, s in (("vorn", 10), ("hinten", 8 if A else 7)): rgb[maske(k) & ((yy == RECTS[k][1]) | (yy == RECTS[k][3] - 1))] = M[s]

    # --- Knauf ----------------------------------------------------------------------------------------------------------------
    sch, r = maske("scheibe"), np.abs(q) / KNAUF_R
    r8 = np.abs(z - KNAUF_Z) / KNAUF_H; r = np.maximum(np.maximum(r, r8), (r + r8) * 0.7071)     # Achteck: folgt der Fase
    oben = np.clip((z - KNAUF_Z) / KNAUF_H, -1, 1)
    if A: setzen(sch, 7.2 + 1.2 * oben + 0.5 * glanz - 1.6 * ao, 5, 9)
    else: setzen(sch, 1.9 + 0.6 * oben + 1.0 * narbe - 0.8 * ao, 1, 3)
    setzen(sch & (r > 0.73), 8.2 + 1.8 * oben + (0 if A else 1.4) * wolke, 5, 11)
    if not A:                                                    # weicher Rand: Stufe nach dem Anteil des Texels, der im Silber liegt, sonst zackt er
        gy, gx = np.gradient(r); im = np.clip(0.5 + (r - 0.685) / np.maximum(np.hypot(gx, gy), 1e-6) / 2.4, 0, 1)
        setzen(sch & (r < 0.85) & (im > 0) & (im < 1), 2.0 + im * (6.4 + 1.8 * oben), 2, 8)
    cx, cy = [int(round(c * TEX - 0.5)) for c in uv_in("scheibe", 0.5, 0.5)]
    kreuz = {(i, d) for i in (0, 1) for d in range(-4, 5)} | {(d, 1) for d in range(-3, 5)}
    for i, j in kreuz:
        rgb[cy + j, cx + i] = M[3 if A else 10]
        if A and (i + 1, j) not in kreuz: rgb[cy + j, cx + i + 1] = M[10]
        if A and (i, j - 1) not in kreuz: rgb[cy + j - 1, cx + i] = M[10]
    ra = maske("rand"); setzen(ra, 7.4 + (0 if A else 1.6 * wolke) - 1.8 * ao, 4, 9)
    rgb[ra & (np.abs(np.abs(y) - 3.2) < 0.9)] = M[10]
    niet = ra & (z < KNAUF_Z - 9)
    rgb[niet & (x < 5.5) & (np.abs(y) < 2.4)] = M[11]; rgb[niet & (x > 5.5) & (x < 7.5) & (np.abs(y) < 2.8)] = M[3]

    # --- Griff: schraege Lederwicklung mit Silberdraht ---------------------------------------------------------------------------
    g = maske("griff"); lage = np.mod(z / 13.0 + np.arctan2(y, q) / (2 * math.pi), 1.0)
    setzen(g, np.where(lage < 0.16, 0, np.where(lage > 0.80, 5, np.where(lage > 0.42, 4, 2))), 0, 5, HOLZ)
    rgb[g & (lage < 0.09)] = STAHL[4 if A else 3]
    rgb = TB.ausbluten(rgb, belegt, 6); rgb[rgb.sum(-1) == 0] = STAHL[1]
    return rgb


if __name__ == "__main__":
    a = sys.argv[sys.argv.index("--") + 1:]
    assert a[1] in ("A", "B"), a
    KL.malen = lambda feld, ohne: malen(a[1], feld, ohne)
    KL.main()
