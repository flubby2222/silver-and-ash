"""Skelett mit Armbrust fuer das Spiel (Issue #497, ueberholt in #1377, Knochen als Knoten in #1537): ein Modell, zwei
Haltungen, Ruhe und Ankuendigung.

Die angenommene Fassung "Runde 4" aus dem Probestueck zu Issue #1377 (Urteil des Menschen vom 23.12.2026: "Ja,
uebernehmen"; Einbau Issue #1453). Geometrie und Textur sind dieselben wie in der Probe, hier ohne deren Kette aus vier
Skripten zusammengefasst; die Probe liegt unter design/proben/grafik/skelett-anatomisch-1377/. Haltungen (POSE),
Teilenamen und Armbrust-Masse sind die aus Issue #497.

Aufbau: Schaedel mit Unterkiefer am Gelenk (tools/models/schaedel_bausteine.py), Wirbelsaeule als ein Rohr mit
Wirbelwuelsten, sechs Rippenpaare mit Luecken, Becken, kraeftige Gliederknochen, greifende Haende, Armbrust mit flachem
Holzbogen, Koecher, Bandelier, Schulterplatte, Guertel und Tuchfetzen.

Alles aus einem Skript: Geometrie, Textur-Atlas (nur Farben der Hauptpalette, hoechstens 32), eine .glb und zwei .png
nach assets/models/. Nichts heruntergeladen.

Aufruf (aus dem Repository-Wurzelverzeichnis, ohne Argumente), danach die Pruefsummen neu schreiben:
    "D:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" --background --python-exit-code 1 --python tools/models/crossbow_skeleton.py
    python tools/models/checksums.py
Umgebungsvariable CROSSBOW_SKELETON_OUT leitet die Ausgabe in einen anderen Ordner (fuer den Vergleich zweier Laeufe).

Ausgabe: assets/models/crossbow_skeleton_rest.glb|png (Ruhe: Armbrust vor der Brust, tote Augenpunkte) und das Bild
crossbow_skeleton_announce.png (rote Pupillen; Rot steht nur dort und nur im Schaedel). Je Knochen ein Knoten mit
Drehpunkt (KNOTEN; Tabelle mit Erklaerung: design/proben/grafik/skelett-knoten-1537/knoten.md).
Die Ankuendigung (angelegt, Kopf auf dem Schaft, Kiefer offen, Sehne zur Nuss gezogen) ist eine Haltung desselben Netzes:
Das Skript baut sie zusaetzlich als Ziel, passt jeden Knoten starr darauf ein und druckt die Drehungen als Zeilen fuer
src/SilverAndAsh.Core/Presentation/CrossbowSkeletonLook.cs samt groesster Abweichung.
Koordinaten: Spiel-Achsen (x seitlich, y oben, z vorn = Blickrichtung der Figur), Meter, Ursprung zwischen den Fuessen.
"""

import json
import math
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
sys.path.insert(0, HERE)
import bmesh  # noqa: E402
import bpy  # noqa: E402
from mathutils import Matrix  # noqa: E402
import schaedel_bausteine as sb  # noqa: E402
from psx import (G, V, Part, tube, rects_from_pixels, vnoise, save_image, export_material, export_glb,  # noqa: E402
                 to_game, MATS)

OUT = os.environ.get("CROSSBOW_SKELETON_OUT") or os.path.join(ROOT, "assets", "models")
STANCES = ("rest", "announce")
MAX_TRIANGLES = 1288          # das angenommene Modell hatte 1286, die Sehne in zwei Haelften braucht 2 mehr; G1 nennt 800 bis 1200

# Je Knochen ein Knoten: (Name, Eltern, Drehpunkt in Ruhe). _r = -x = rechte Seite der Figur. Eltern vor Kindern; dieselbe
# Reihenfolge und dieselben Eltern stehen in CrossbowSkeletonLook.Parts.
KNOTEN = [
    ("becken", None, (0, 0.955, 0)),
    ("brust", "becken", (0, 0.985, -0.030)),
    ("hals", "brust", (0, 1.490, -0.045)),
    ("schaedel", "hals", (0, 1.7022, 0.0477)),
    ("kiefer", "schaedel", (0, 1.7169, 0.0708)),
    ("oberarm_r", "brust", (-0.210, 1.500, 0.030)),
    ("unterarm_r", "oberarm_r", (-0.1872, 1.3101, 0.2345)),
    ("hand_r", "unterarm_r", (-0.0110, 1.3050, 0.4520)),           # vordere Hand am Schaft
    ("oberarm_l", "brust", (0.210, 1.500, 0.030)),
    ("unterarm_l", "oberarm_l", (0.3445, 1.2544, 0.0293)),
    ("hand_l", "unterarm_l", (0.0910, 1.2920, 0.1420)),            # Hand am Abzug, traegt die Armbrust
    ("armbrust", "hand_l", (0.0550, 1.3400, 0.2300)),
    ("sehne_r", "armbrust", (-0.4650, 1.4300, 0.5500)),            # dreht um die Bogenspitze, wird entlang x laenger
    ("sehne_l", "armbrust", (0.5750, 1.4300, 0.5500)),
    ("bolzen", "armbrust", (0.0550, 1.4320, 0.9600)),              # Schaft: wird entlang z nach hinten laenger
    ("bolzenspitze", "armbrust", (0.0550, 1.4300, 0.9500)),
    ("koecher", "brust", (0.105, 1.500, -0.112)),
    ("schulterstueck", "brust", (-0.212, 1.512, 0.030)),
    ("schurz", "becken", (0, 1.040, 0.098)),
    ("lappen_r", "becken", (-0.167, 1.040, 0.050)),
    ("lappen_l", "becken", (0.167, 1.040, 0.050)),
    ("oberschenkel_r", "becken", (-0.072, 0.955, 0)),
    ("schienbein_r", "oberschenkel_r", (-0.110, 0.510, 0.020)),
    ("fuss_r", "schienbein_r", (-0.110, 0.090, -0.060)),
    ("oberschenkel_l", "becken", (0.072, 0.955, 0)),
    ("schienbein_l", "oberschenkel_l", (0.110, 0.510, 0.100)),
    ("fuss_l", "schienbein_l", (0.110, 0.090, 0.100)),
]
PARTS = tuple(k[0] for k in KNOTEN)
PIVOT = {k[0]: k[2] for k in KNOTEN}
STRECKT = {"sehne_r": 0, "sehne_l": 0, "bolzen": 2}     # Achse (x, y, z), entlang der die Haltung den Knoten strecken darf

PAL = {r["name"]: np.array(r["farben"], float)
       for k in ("grund", "akzent")
       for r in json.load(open(os.path.join(ROOT, "assets", "palette", "hauptpalette.json"), encoding="utf-8"))[k]}
HK, SF, HZ, EI, BR = PAL["Haut/Knochen"], PAL["Stoff"], PAL["Holz"], PAL["Eisen"], PAL["Blutrot"]

# --- Textur-Atlas 128 x 128 (y von unten) ----------------------------------------------------------------------------

RECTS_PX = {
    "skull": (0, 80, 64, 128), "bone": (64, 96, 96, 128), "bone_dark": (96, 96, 128, 128),
    "cloth": (0, 40, 32, 80), "cloth_dark": (32, 40, 64, 80), "iron": (64, 40, 96, 80),
    "wood": (96, 40, 128, 80), "leather": (0, 0, 32, 40), "cloth_light": (96, 0, 128, 40),
    "finger": (64, 80, 96, 96),                                       # Finger- und Fussstrahlen
    "kiefer_r": (32, 20, 64, 40), "kiefer_l": (32, 0, 64, 20),       # Unterkiefer, je Haelfte
    "oberkiefer": (64, 16, 96, 40), "rachen": (64, 0, 96, 16),
}
UV = rects_from_pixels(RECTS_PX, 128)


def pick(n, levels, colors):
    """Wert 0..1 -> harte Stufen aus Palettenfarben (kein Verlauf)."""
    out = np.zeros(n.shape + (3,))
    idx = np.zeros(n.shape, int)
    for k, t in enumerate(levels):
        idx[n >= t] = k + 1
    for k, c in enumerate(colors):
        out[idx == k] = c
    return out


def p_bone(U, V_):
    h, w = U.shape
    col = pick(vnoise(h, w, 4, 4, 11), (0.3, 0.62), (HK[5], HK[6], HK[7]))
    col[np.abs(U - 0.5) < 0.1] = HK[7]                     # Licht von oben
    col[(U < 0.12) | (U > 0.88)] = HK[4]                   # Unterseite im Schatten
    col[(V_ < 0.1) | (V_ > 0.9)] = HK[4]                   # Gelenkenden
    dirt = vnoise(h, w, 6, 6, 21)
    col[((V_ < 0.22) | (V_ > 0.78)) & (dirt > 0.55)] = HK[3]    # Schmutz in den Gelenken
    crack = np.abs(U - (0.30 + 0.04 * np.sin(V_ * 14))) < 0.022
    col[crack & (V_ > 0.3) & (V_ < 0.72)] = HK[3]          # Riss laengs
    return col


def p_bone_dark(U, V_):
    h, w = U.shape
    col = pick(vnoise(h, w, 4, 4, 12), (0.35, 0.7), (HK[3], HK[4], HK[5]))
    col[np.abs(U - 0.5) < 0.1] = HK[5]
    col[(V_ < 0.08) | (V_ > 0.92)] = HK[3]
    return col


def p_cloth(U, V_):
    h, w = U.shape
    folds = 0.5 + 0.5 * np.cos(2 * np.pi * U * 8 + 2.5 * vnoise(h, w, 2, 6, 14))
    col = pick(folds, (0.35, 0.7), (SF[3], SF[4], SF[5]))
    col[V_ < 0.1] = SF[2]
    return col


def p_cloth_dark(U, V_):
    h, w = U.shape
    return pick(vnoise(h, w, 5, 5, 15), (0.4, 0.75), (SF[2], SF[3], SF[4]))


def p_cloth_light(U, V_):
    """Heller, abgetragener Stoff fuer Tuchfetzen: Falten, dunkler Saum, Flecken."""
    h, w = U.shape
    folds = 0.5 + 0.5 * np.cos(2 * np.pi * U * 6 + 2.0 * vnoise(h, w, 2, 5, 51))
    col = pick(folds, (0.3, 0.68), (SF[5], SF[6], SF[7]))
    col[V_ < 0.12] = SF[4]
    col[(V_ < 0.25) & (vnoise(h, w, 4, 6, 52) > 0.6)] = SF[3]       # Schmutz am Saum
    col[(V_ > 0.55) & (vnoise(h, w, 3, 3, 53) > 0.78)] = SF[4]       # Flecken
    col[(V_ > 0.92)] = SF[7]
    return col


def p_iron(U, V_):
    h, w = U.shape
    col = pick(vnoise(h, w, 4, 4, 16), (0.4, 0.75), (EI[5], EI[6], EI[7]))
    col[(V_ < 0.08) | (V_ > 0.92)] = EI[4]
    col[(U < 0.06) | (U > 0.94)] = EI[4]
    col[np.abs(V_ - (0.3 + 0.35 * U)) < 0.03] = EI[4]       # Kratzer
    return col


def p_wood(U, V_):
    h, w = U.shape
    grain = 0.5 + 0.5 * np.sin(2 * np.pi * (U * 5 + 3 * vnoise(h, w, 2, 2, 17)))
    col = pick(grain, (0.4, 0.8), (HZ[3], HZ[4], HZ[5]))
    knot = ((U - 0.7) / 0.1) ** 2 + ((V_ - 0.4) / 0.14) ** 2 < 1
    col[knot] = HZ[2]
    col[(V_ < 0.06) | (V_ > 0.94)] = HZ[2]
    return col


def p_leather(U, V_):
    h, w = U.shape
    col = pick(vnoise(h, w, 4, 4, 18), (0.45, 0.8), (HZ[3], HZ[4], HZ[5]))
    col[(np.abs(U - 0.5) < 0.04) & (((V_ * 14) % 1.0) < 0.5)] = HZ[7]      # Naht
    col[(V_ < 0.07) | (V_ > 0.93)] = HZ[2]
    return col


def m_hirnschaedel(angry):
    def paint(U, V_):
        h, w = U.shape
        n = vnoise(h, w, 4, 5, 13)
        A = np.abs(U - 0.5)
        col = pick(n, (0.32,), (HK[5], HK[6]))
        col[V_ > 0.60 + 0.5 * A] = HK[6]
        rand = A + 0.10 * (n - 0.5)
        col[(V_ > 0.72 + 0.9 * rand)] = HK[7]                                       # Licht auf der Stirn, laeuft seitlich aus
        col[(rand > 0.40) & (V_ < 0.86)] = HK[5]                                    # Hinterkopf
        col[(A > 0.33) & (V_ < 0.30 + 0.10 * n)] = HK[4]
        grube = ((A - 0.285 - 0.10 * (V_ - 0.4)) / 0.055) ** 2 + ((V_ - 0.40) / 0.17) ** 2 + 0.5 * (n - 0.5)
        col[grube < 1.3] = HK[5]
        col[grube < 0.8] = HK[4]                                                     # Schlaefengrube
        col[(grube < 0.35) & (V_ < 0.40)] = HK[3]
        col[V_ < 0.17] = HK[3]                                                      # Schaedelbasis, Schatten unter dem Jochbogen
        col[V_ < 0.06] = HK[2]
        col[(A < 0.21) & (V_ > 0.475) & (V_ < 0.56)] = HK[7]                         # Lichtkante auf dem Brauenwulst
        col[(A < 0.05) & (V_ > 0.44) & (V_ < 0.53)] = HK[5]                          # Kerbe ueber der Nasenwurzel
        riss = np.abs((V_ - 0.56) - 1.9 * (U - 0.60) - 0.02 * np.sign(np.sin(V_ * 40))) < 0.030
        col[riss & (V_ > 0.55) & (V_ < 0.90)] = HK[3]                                # Riss ueber einem Auge
        for sgn in (-1, 1):
            du = (U - 0.5) * sgn                                                     # nach aussen positiv
            dv = V_ - 0.325 - sgn * 0.010 + 0.45 * (du - 0.135)                       # aussen tiefer: muede, nicht boese-grinsend
            r = np.abs((du - 0.132) / 0.088) ** 2.6 + np.abs(dv / 0.140) ** 2.6
            col[r < 1.55] = HK[4]
            col[r < 1.0] = EI[0]
            pup = (np.abs(du - 0.125) < 0.030) & (np.abs(V_ - 0.325) < 0.045)
            if angry:
                col[pup] = BR[5]
                col[(np.abs(du - 0.125) < 0.016) & (np.abs(V_ - 0.325) < 0.045)] = BR[6]   # Blutrot, hart, ohne Schein
            else:
                col[(np.abs(du - 0.125) < 0.016) & (np.abs(V_ - 0.315) < 0.024)] = HK[2]   # truebe, tote Augenpunkte
        return col
    return paint


def m_oberkiefer(U, V_):
    h, w = U.shape
    A = np.abs(U - 0.5)
    x = np.floor(U * w).astype(int)
    y = np.floor(V_ * h).astype(int)                                                 # 24 Zeilen, je 8 je Ring
    col = np.zeros((h, w, 3)) + HK[6]
    col[(A > 0.30)] = HK[5]
    col[(A > 0.40)] = HK[3]                                                         # Wange faellt nach hinten in den Schatten
    col[(y >= 8) & (y < 13) & (A > 0.17) & (A < 0.33)] = HK[4]                       # hohle Wange neben der Nase
    # Nasenoeffnung: Birne, unten breiter, mit Steg
    halb = np.where(y < 13, 0, np.where(y < 16, 4, np.where(y < 19, 3, np.where(y < 22, 2, 0))))
    d = np.abs(x - 15.5)
    col[d < halb] = EI[0]
    col[(d < 1) & (y >= 13) & (y < 15)] = HK[4]                                      # Nasendorn
    col[(y >= 11) & (y < 13) & (d < 5)] = HK[7]                                      # Lichtkante unter der Nase
    # Zahnreihe: ungleich breite Zaehne, zwei Zeilen Wurzelschatten, eine Luecke
    grenze = {1, 4, 7, 10, 13, 16, 19, 21, 24, 27, 30}
    zahn = y < 7
    col[zahn] = HK[7]
    col[zahn & (A > 0.33)] = HK[5]
    col[(y >= 6) & (y < 8)] = HK[4]
    for g in grenze:
        col[(x == g) & (y < 7)] = HK[2]
    col[(x > 19) & (x < 21) & (y < 6)] = EI[0]
    col[(x > 10) & (x < 13) & (y < 2)] = HK[2]                                       # abgebrochener Schneidezahn
    col[(y < 1)] = np.where((col[y < 1] == HK[7]).all(-1)[:, None], HK[5], col[y < 1])
    return col


def m_kiefer(links):
    """u: Gelenk 0 -> Kinn 1; v: 0..0.7 aussen, darueber Oberkante und Innenseite."""
    def paint(U, V_):
        h, w = U.shape
        x, y = np.floor(U * w).astype(int), np.floor(V_ * h).astype(int)             # 32 x 20
        n = vnoise(h, w, 3, 5, 71 + links)
        col = pick(n, (0.35,), (HK[5], HK[6]))
        col[y < 4] = HK[4]                                                           # Unterkante im Schatten
        col[(U < 0.24)] = HK[4]                                                      # Ast liegt im Schatten des Jochbogens
        col[(U < 0.10)] = HK[3]
        col[(U > 0.24) & (U < 0.36) & (y > 1) & (y < 7)] = HK[6]                               # Kieferwinkel faengt Licht
        col[(U > 0.80) & (y > 2) & (y < 7)] = HK[7]                                  # Kinn faengt Licht
        col[(U > 0.55) & (U < 0.80) & (y > 4) & (y < 8)] = HK[5]
        zahn = (U > 0.67) & (y >= 9) & (y < 14)                                       # nur so weit wie die obere Reihe: kein Grinsen
        col[zahn] = HK[6]
        col[zahn & (U < 0.80)] = HK[5]                                               # Backenzaehne dunkler: die Ecken der Reihe leuchten nicht hoch
        col[zahn & (y == 13)] = HK[4]                                                # Schatten der oberen Zahnreihe
        for g in ((19, 22, 24, 27, 30) if not links else (19, 22, 25, 29)):
            col[(x == g) & (y >= 9) & (y < 14)] = HK[2]
        if links:
            col[(x > 22) & (x < 25) & (y >= 9) & (y < 16)] = EI[0]                   # fehlender Zahn
        col[(U > 0.67) & (y == 8)] = HK[4]
        col[(U > 0.36) & (U <= 0.67) & (y >= 10) & (y < 14)] = HK[4]                 # Kieferkoerper hinter der Zahnreihe, im Schatten
        col[(y >= 14) & (y < 16)] = HK[5]                                            # Kauflaeche
        col[y >= 16] = HK[2]                                                         # Innenseite dunkel
        return col
    return paint


def m_finger(U, V_):
    """Vier Strahlen, v von der Wurzel (Handgelenk, Ferse) zur Spitze; Gelenke als dunkle Kerben, keine Koernung."""
    h, w = U.shape
    x, y = np.floor(U * w).astype(int), np.floor(V_ * h).astype(int)           # 32 x 16
    t = x % 8
    col = np.zeros((h, w, 3)) + HK[6]
    col[(t == 3) | (t == 4)] = HK[7]
    col[(t <= 1) | (t >= 6)] = HK[5]
    col[((y == 7) | (y == 11))] = HK[4]                                        # Fingergelenke
    col[((y == 8) | (y == 12)) & (t > 1) & (t < 6)] = HK[7]
    luecke = ((t == 0) & (x > 0)) | ((t == 7) & (x < w - 1))                  # Aussenkanten bleiben Knochen, sie faerben die Schmalseiten
    col[luecke & (y >= 5)] = HK[1]
    col[luecke & (y >= 3) & (y < 5)] = HK[3]
    wurzel = y < 3
    col[wurzel] = HK[5]
    col[wurzel & ((x // 5 + y // 2) % 2 == 0)] = HK[4]                         # Handwurzel
    col[y < 1] = HK[3]
    col[((x == 0) | (x == w - 1)) & (y >= 1)] = HK[6]                          # Schmalseite: Hand- und Fusskante hell, sonst dunkelgruene Fuesse
    return col


def make_atlas(angry):
    a = np.zeros((128, 128, 3)) + EI[0]
    painters = {"skull": m_hirnschaedel(angry), "bone": p_bone, "bone_dark": p_bone_dark, "cloth": p_cloth,
                "cloth_dark": p_cloth_dark, "iron": p_iron, "wood": p_wood, "leather": p_leather,
                "cloth_light": p_cloth_light, "finger": m_finger, "kiefer_r": m_kiefer(0), "kiefer_l": m_kiefer(1),
                "oberkiefer": m_oberkiefer,
                "rachen": lambda U, _v: np.zeros(U.shape + (3,)) + HK[3]}    # Rueckseite Oberkiefer: Schatten statt Loch
    for name, (x0, y0, x1, y1) in RECTS_PX.items():
        ph, pw = y1 - y0, x1 - x0
        U, V_ = np.meshgrid((np.arange(pw) + 0.5) / pw, (np.arange(ph) + 0.5) / ph)
        a[y0:y1, x0:x1] = painters[name](U, V_)

    # Licht: im Spiel blieb die Figur auf 10 m von vorn dunkler als die erste Fassung. Eine Stufe heller, wo die Flaeche
    # nach vorn zeigt; Raender, Fugen und Kratzer behalten ihre Stufe. (Spalten von, bis, Zeilen von, bis; Zeile 0 = unten)
    def heller(x0, x1, y0, y1, stufen):
        teil = a[y0:y1, x0:x1]
        alt = teil.copy()
        for n in stufen:
            teil[np.all(np.isclose(alt, HK[n], atol=1e-4), axis=2)] = HK[n + 1]
    heller(14, 50, 88, 128, (5, 6))                                            # Stirn, Brauen, Schlaefen vorn
    heller(68, 92, 98, 128, (3, 5, 6))                                         # Knochen, helle Bahn
    if angry:                                                                  # Warnzeichen: von vorn schaut nur der obere Rand der
        U, V_ = np.meshgrid((np.arange(64) + 0.5) / 64, (np.arange(48) + 0.5) / 48)   # Augenhoehlen ueber den Bogen, also Glut bis dorthin
        teil = a[80:128, 0:64]
        hoehle = np.all(np.isclose(teil, EI[0], atol=1e-4), axis=2) & (V_ > 0.28) & (V_ < 0.425)
        A = np.abs(np.abs(U - 0.5) - 0.125)
        teil[hoehle & (A < 0.048)] = BR[5]
        teil[(hoehle | np.all(np.isclose(teil, BR[5], atol=1e-4), axis=2)) & (A < 0.030) & (V_ < 0.40)] = BR[6]
    return a


# --- Bausteine -----------------------------------------------------------------------------------------------------

class Xf:
    """Starre Verschiebung/Drehung (Spiel-Achsen): pitch hebt die Vorderkante (+z) nach oben, yaw dreht nach +x."""

    def __init__(self, t=(0, 0, 0), pitch=0.0, yaw=0.0):
        self.t = V(*t)
        self.M = Matrix.Rotation(yaw, 3, "Y") @ Matrix.Rotation(-pitch, 3, "X")

    def p(self, q):
        return self.t + self.M @ V(*q)

    def d(self, q):
        return self.M @ V(*q)


def haut(p, rings, rect, us=None, vs=None, dunkel=None, pol=None):
    """Ringe gleicher Eckenzahl zu einem geschlossenen Koerper mit ebenen Kappen (n - 2 Dreiecke statt n).
    us: n + 1 Stellen rundherum, vs: je Ring eine Stelle (0..1). dunkel: (Rechteck, Seiten) - diese Seiten und die erste
    Kappe zeigen einfarbig die Mitte dieses Rechtecks. pol: die letzte Kappe als flache Kuppel zu diesem Punkt."""
    n, m = len(rings[0]), len(rings)
    us = us or [k / n for k in range(n + 1)]
    if vs is None:
        mitten = [sum(r, V(0, 0, 0)) / n for r in rings]
        weg = [0.0]
        for a, b in zip(mitten, mitten[1:]):
            weg.append(weg[-1] + (b - a).length)
        vs = [w / weg[-1] for w in weg]
    x0, y0, x1, y1 = p.rects[rect]
    uv = lambda k, i: (x0 + (x1 - x0) * us[k], y0 + (y1 - y0) * vs[i])       # noqa: E731
    verts = [[p.bm.verts.new(G(q - p.pivot)) for q in ring] for ring in rings]
    faces = []
    mitte = None
    if dunkel:
        a0, b0, a1, b1 = p.rects[dunkel[0]]
        mitte = ((a0 + a1) / 2, (b0 + b1) / 2)
    for i in range(m - 1):
        j = i + 1
        for k in range(n):
            q = [mitte] * 4 if dunkel and k in dunkel[1] else [uv(k, i), uv(k + 1, i), uv(k + 1, i + 1), uv(k, i + 1)]
            faces.append(p._face((verts[i][k], verts[i][(k + 1) % n], verts[j][(k + 1) % n], verts[j][k]), q))
    faces.append(p._face(list(reversed(verts[0])), [mitte] * n if dunkel else [uv(k, 0) for k in reversed(range(n))]))
    if pol is None:
        faces.append(p._face(verts[-1], [uv(k, m - 1) for k in range(n)]))
    else:
        o = p.bm.verts.new(G(pol - p.pivot))
        faces += [p._face((verts[-1][k], verts[-1][(k + 1) % n], o), [uv(k, m - 1), uv(k + 1, m - 1), uv(k, m - 1)]) for k in range(n)]
    bmesh.ops.recalc_face_normals(p.bm, faces=faces)


def spitz(p, a, rings, b, rect, us, vs):
    """Wie haut, aber beide Enden laufen in einem Punkt zusammen (a vor dem ersten, b nach dem letzten Ring).
    a oder b = None: dort schliesst eine ebene Kappe. vs: je Ring eine Stelle; die Punkte nehmen die ihres Rings."""
    n, m = len(rings[0]), len(rings)
    x0, y0, x1, y1 = p.rects[rect]
    uv = lambda k, i: (x0 + (x1 - x0) * us[k], y0 + (y1 - y0) * vs[i])       # noqa: E731
    vert = [[p.bm.verts.new(G(q - p.pivot)) for q in ring] for ring in rings]
    faces = []
    for i in range(m - 1):
        for k in range(n):
            l = (k + 1) % n
            faces.append(p._face((vert[i][k], vert[i][l], vert[i + 1][l], vert[i + 1][k]), [uv(k, i), uv(k + 1, i), uv(k + 1, i + 1), uv(k, i + 1)]))
    for o, i in ((a, 0), (b, m - 1)):
        if o is None:
            faces.append(p._face(vert[i], [uv(k, i) for k in range(n)]))
            continue
        s = p.bm.verts.new(G(V(*o) - p.pivot))
        for k in range(n):
            faces.append(p._face((vert[i][k], vert[i][(k + 1) % n], s), [uv(k, i), uv(k + 1, i), uv(k, i)]))
    bmesh.ops.recalc_face_normals(p.bm, faces=faces)


def rohr(p, pts, rad, rect="bone", sides=4, ref=(0, 1, 0), vs=None):
    """Knochen durch pts. rad je Punkt: Zahl oder (halbe Breite, Seite gegen ref, Seite zu ref). sides=3: flache Seite zu ref."""
    c = [V(*q) for q in pts]
    sh = [(r, r, r) if np.isscalar(r) else r for r in rad]
    haut(p, tube(c, sh, sides, ref_up=V(*ref)), rect, vs=vs)


def band(p, ringe, rect="finger"):
    """Flaches Band (Hand, Fuss). Ring = (Mitte, halbe Breite als Vektor, halbe Dicke als Vektor); die Breite traegt u."""
    rings = [[c - w + t, c + w + t, c + w - t, c - w - t] for c, w, t in ((V(*a), V(*b), V(*d)) for a, b, d in ringe)]
    haut(p, rings, rect, us=[0.0, 1.0, 1.0, 0.0, 0.0])


def xbox(P, X, lo, hi, rect):
    x0, y0, z0 = lo
    x1, y1, z1 = hi
    P.prism([X.p((x0, y0, z0)), X.p((x1, y0, z0)), X.p((x1, y0, z1)), X.p((x0, y0, z1))], X.d((0, y1 - y0, 0)), rect)


def head_xf(c, nod, dx):
    """Kopfhaltung: Drehung nach vorn (nod) um den Halsansatz, dazu seitlicher Versatz."""
    nk = c + V(0, -0.09, -0.02)
    M = Matrix.Rotation(nod, 3, "X")
    return lambda q: nk + M @ (V(*q) - nk) + V(dx, 0, 0)


def ik(S, H, pole, l1=0.28, l2=0.28):
    S, H = np.array(S, float), np.array(H, float)
    d = H - S
    dist = np.linalg.norm(d)
    u = d / dist
    dist = min(dist, (l1 + l2) * 0.995)
    a = (l1 * l1 - l2 * l2 + dist * dist) / (2 * dist)
    hh = math.sqrt(max(l1 * l1 - a * a, 0.0))
    pv = np.array(pole, float)
    pv = pv - u * pv.dot(u)
    pv /= np.linalg.norm(pv)
    return tuple(S + u * a + pv * hh)


# --- Rumpf -----------------------------------------------------------------------------------------------------------

# Je Paar: Hoehe hinten, halbe Breite, Tiefe vorn, halbe Hoehe der Rippe, Winkel (0 = vorn, 180 = Wirbelsaeule), Knorpelende.
# Die Knorpelenden stecken im Brustbein oder in der Rippe darueber, das letzte Paar endet frei.
RIPPEN = [
    (1.492, 0.100, 0.062, 0.017, (58, 146), (0.004, 1.462, 0.106)),
    (1.426, 0.142, 0.080, 0.020, (36, 92, 148), (-0.006, 1.396, 0.108)),
    (1.356, 0.167, 0.090, 0.021, (36, 92, 148), (-0.006, 1.328, 0.109)),
    (1.284, 0.175, 0.092, 0.021, (38, 93, 148), (-0.004, 1.264, 0.109)),
    (1.214, 0.164, 0.086, 0.020, (46, 95, 148), (0.004, 1.238, 0.107)),
    (1.150, 0.134, 0.070, 0.018, (92, 148), (0.098, 1.106, 0.072)),
]
MITTE_Z = 0.018


def rippen(p):
    for y, w, tief, d, winkel, ende in RIPPEN:
        halb = []
        for g in winkel:
            r = math.radians(g)
            z = MITTE_Z + (tief if g < 90 else 0.078) * math.cos(r)
            fall = 0.030 * min(1.0, (148 - g) / 56) + 0.010 * max(0.0, (92 - g) / 56)   # hinten steil, vorn flach abfallend
            halb.append(V(w * math.sin(r), y + 0.004 - fall, z))
        pts = halb + [V(-q.x, q.y, q.z) for q in reversed(halb)]
        ringe = []
        weg = [V(*ende)] + pts + [V(-ende[0], ende[1], ende[2])]
        for i, q in enumerate(pts):
            t = (weg[i + 2] - weg[i + 1]).normalized() + (weg[i + 1] - weg[i]).normalized()
            aus = V(-t.z, 0, t.x).normalized()
            if aus.dot(V(q.x, 0, q.z - MITTE_Z)) < 0:
                aus = -aus
            hoch = V(0, d, 0) - aus * (0.30 * d)                               # Aussenflaeche leicht nach oben geneigt: faengt Licht
            ringe.append([q + hoch + aus * 0.011, q - hoch + aus * 0.011, q - aus * 0.013])
        n = len(halb)
        v = {3: [0.20, 0.42, 0.62], 2: [0.28, 0.62]}[n]
        spitz(p, weg[0], ringe, weg[-1], "bone", [0.66, 0.34, 0.02, 0.66], v + v[::-1])


def rumpf(p, becken):
    # Wirbelsaeule: ein Rohr, flache Seite vorn, Grat hinten; Wuelste = Wirbel, Einschnuerungen = Bandscheiben (dunkel)
    linie = np.array([(0.90, -0.030), (0.99, -0.030), (1.10, -0.030), (1.22, -0.052), (1.40, -0.062), (1.50, -0.045)])
    z = lambda y: float(np.interp(y, linie[:, 0], linie[:, 1]))              # noqa: E731
    pts, rad, vs = [(0, 0.900, z(0.90)), (0, 1.000, z(1.0))], [0.020, 0.052], [0.10, 0.45]
    for y in (1.055, 1.125):                                                 # Lende, frei sichtbar
        pts += [(0, y - 0.030, z(y)), (0, y, z(y))]
        rad += [0.030, 0.050]
        vs += [0.0, 0.45]
    pts += [(0, 1.50, z(1.50))]
    rad += [0.032]
    vs += [0.9]
    rohr(p, pts, rad, "bone_dark", 3, ref=(0, 0, 1), vs=vs)
    p.prism([(-0.034, 1.515, 0.092), (0.034, 1.515, 0.092), (0.018, 1.225, 0.100), (-0.018, 1.225, 0.100)], (0, 0, 0.026), "bone")
    # Schluesselbeine als ein Bogen, Schulterblaetter
    rohr(p, [(0.205, 1.522, 0.030), (0.100, 1.550, 0.070), (0, 1.518, 0.106), (-0.100, 1.550, 0.070), (-0.205, 1.522, 0.030)],
         [0.027, 0.023, 0.024, 0.023, 0.027], "bone", 3, ref=(0, 1, 0))
    for s in (1, -1):
        if s < 0:                                                              # rechts verdeckt es der Koecher ganz
            p.prism([(s * 0.040, 1.500, -0.072), (s * 0.190, 1.505, -0.040), (s * 0.075, 1.315, -0.076)], (0, 0, -0.020), "bone")
        # Darmbeinschaufel, nach aussen gestellt
        becken.prism([(s * 0.045, 1.050, -0.055), (s * 0.165, 1.075, 0.005), (s * 0.150, 0.985, 0.045), (s * 0.070, 0.935, -0.010)],
                     (s * 0.018, 0.0, -0.022), "bone")
    rohr(becken, [(0.120, 0.955, 0.015), (0, 0.885, 0.045), (-0.120, 0.955, 0.015)],
         [0.026, 0.025, 0.026], "bone", 3, ref=(0, 0, 1))                                                       # Scham- und Sitzbein
    rippen(p)


# --- Beine, Arme, Haende ---------------------------------------------------------------------------------------------

def gelenk(p, soll):
    """Der Drehpunkt des Knotens liegt dort, wo die Bauweise das Gelenk hat (Ruhe)."""
    assert (V(*PIVOT[p.name]) - V(*soll)).length < 1e-4, (p.name, PIVOT[p.name], tuple(soll))


def bein(schenkel, schien, fuss, s, stride, spread, ruhe):
    fz = stride if s > 0 else -stride * 0.6
    knie, ank = V(s * (0.11 + spread * 0.5), 0.51, 0.05 + fz * 0.5), V(s * (0.11 + spread), 0.09, fz)
    kopf_, roll = V(s * 0.072, 0.955, 0.0), V(s * 0.128, 0.930, 0.0)
    if ruhe:
        for p, q in ((schenkel, kopf_), (schien, knie), (fuss, ank)):
            gelenk(p, q)
    rohr(schenkel, [kopf_, roll, (roll + knie) / 2 + V(0, 0, 0.012), knie + V(0, 0.012, 0)],
         [0.030, 0.042, 0.032, (0.048, 0.042, 0.050)], "bone", 4, ref=(0, 0, 1))
    rohr(schien, [knie + V(0, 0.022, 0), knie.lerp(ank, 0.55) + V(-s * 0.004, 0, 0.006), ank + V(0, -0.040, 0)],
         [(0.044, 0.038, 0.040), 0.030, (0.037, 0.034, 0.034)], "bone", 4, ref=(0, 0, 1))
    g = V(ank.x, 0, ank.z)
    band(fuss, [(g + V(0, 0.030, -0.055), (0.024, 0, 0), (0, 0.024, 0)), (g + V(0, 0.036, 0.035), (0.036, 0, 0), (0, 0.030, 0)),
                (g + V(s * 0.006, 0.018, 0.180), (0.042, 0, 0), (0, 0.012, 0))])


def arm(ober, unter, hand, sh, wr, pole, ruhe):
    S, W_ = V(*sh), V(*wr)
    E = V(*ik(sh, wr, pole))
    if ruhe:
        for p, q in ((ober, S), (unter, E), (hand, W_)):
            gelenk(p, q)
    d = (E - S).normalized()
    rohr(ober, [S - d * 0.026, S + d * 0.010, E - d * 0.006, E + d * 0.018], [0.022, 0.042, 0.035, 0.024], "bone", 4, ref=(0, 0, 1))
    f = (W_ - E).normalized()
    quer = f.cross(d)                                                          # Drehachse des Ellenbogens
    quer = quer.normalized() if quer.length > 0.1 else f.cross(V(0, 1, 0)).normalized()
    rohr(unter, [E - f * 0.022 + quer * 0.010, W_ + quer * 0.012], [0.030, 0.021], "bone", 3, ref=tuple(quer))
    rohr(unter, [E + f * 0.020 - quer * 0.017, W_ - quer * 0.012], [0.020, 0.025], "bone", 3, ref=tuple(-quer))


def finger(p, X, pts, breit, dick=0.012):
    """Ein Finger als Dreikant um den Schaft: flache Seite aussen, Grat zum Holz, Kuppe laeuft zusammen.
    pts in Armbrust-Koordinaten (Aussenlinie), der letzte ist die Kuppe. breit: halbe Breite entlang des Schafts je Ring."""
    c = [V(*q) for q in pts]
    ringe = []
    for i, q in enumerate(c[:-1]):
        t = (c[i + 1] - q).normalized() + ((q - c[i - 1]).normalized() if i else V(0, 0, 0))
        innen = V(t.y, -t.x, 0).normalized()                                   # Schaftachse z: die Drehung in der Querebene genuegt
        if innen.dot(V(0, -0.006, 0) - V(q.x, q.y, 0)) < 0:
            innen = -innen
        b = breit[i]
        ringe.append([X.p(q + V(0, 0, b)), X.p(q - V(0, 0, b)), X.p(q + innen * dick)])
    spitz(p, None, ringe, X.p(c[-1]), "bone", [0.66, 0.34, 0.02, 0.66], [0.02, 0.10, 0.60])


def haende(am, p, X, zl):
    """Beide Haende am Holz (Armbrust-Koordinaten). Liefert die Handgelenke. zl: Stelle der vorderen Hand am Schaft."""
    # Abzug (am, +x): Handruecken aussen am Griff, Finger vorn herum, Daumen hinten herum nach innen
    band(am, [(X.p(c), X.d(w), X.d(t)) for c, w, t in (
        ((0.036, -0.104, 0.120), (0, 0.018, 0.004), (0.013, 0, 0)), ((0.041, -0.068, 0.205), (0, 0.031, 0), (0.011, 0, 0)),
        ((0.034, -0.065, 0.254), (0, 0.031, 0), (0.008, 0, 0.008)), ((-0.030, -0.063, 0.253), (0, 0.028, 0), (0, 0, 0.008)))])
    rohr(am, [X.p((0.030, -0.090, 0.128)), X.p((-0.026, -0.060, 0.142)), X.p((-0.036, -0.044, 0.200))], [0.014, 0.014, 0.011],
         "bone", 3, ref=tuple(X.d((0, 1, 0))))
    # vorn (p, -x): Mittelhand schraeg unter den Schaft, vier Finger bei +x hoch und ueber die Kante, der Daumen gegenueber.
    # Der Bolzen liegt frei: keine Kuppe naeher als 16 mm an der Mitte.
    n0 = len(p.bm.faces)
    band(p, [(X.p(c), X.d(w), X.d(t)) for c, w, t in (
        ((-0.062, -0.092, zl - 0.070), (-0.012, 0, 0.016), (0, -0.012, 0)),
        ((-0.020, -0.053, zl - 0.010), (-0.008, 0, 0.034), (0, -0.010, 0)),
        ((0.028, -0.048, zl + 0.004), (0, 0, 0.037), (0.004, -0.008, 0)))])
    for dz, hoch, rein in ((0.030, 0.000, 0.018), (0.010, 0.002, 0.016), (-0.010, 0.000, 0.018), (-0.029, -0.003, 0.021)):
        z = zl + 0.004 + dz
        finger(p, X, [(0.018, -0.052, z), (0.040, -0.043, z), (0.039, 0.027 + hoch, z + 0.002), (rein, 0.031 + hoch, z + 0.003)], (0.0080, 0.0080, 0.0072), 0.010)
    finger(p, X, [(-0.028, -0.062, zl - 0.020), (-0.042, -0.040, zl - 0.010), (-0.040, 0.026, zl + 0.012), (-0.016, 0.031, zl + 0.018)], (0.021, 0.0150, 0.0110), 0.011)
    # Kein Punkt einer Flaeche der vorderen Hand liegt im Holz (Schaft x +-0.028, y -0.034..0.020)
    p.bm.faces.ensure_lookup_table()
    tief, MT = 0.0, X.M.transposed()
    for f in list(p.bm.faces)[n0:]:
        q = [MT @ (V(v.co.x, v.co.z, -v.co.y) + p.pivot - X.t) for v in f.verts]
        if min(c.z for c in q) < zl - 0.075:
            continue
        for i, k, j in ((i, k, j) for i in range(11) for k in range(11 - i) for j in range(1, len(q) - 1)):
            c = q[0] + (q[j] - q[0]) * (i / 10) + (q[j + 1] - q[0]) * (k / 10)
            tief = max(tief, min(0.028 - abs(c.x), c.y + 0.034, 0.020 - c.y))
    assert tief <= 0.001, "vordere Hand im Schaft: %.1f mm" % (tief * 1000)
    return tuple(X.p((0.036, -0.108, 0.112))), tuple(X.p((-0.066, -0.095, zl - 0.078)))


# --- Kopf und Hals ---------------------------------------------------------------------------------------------------

MUND = {"rest": 0, "announce": 4}        # Grad; weiter offen zieht die untere Zahnreihe von vorn zum Grinsen hoch


def kopf(p, kiefer, c, T, grad):
    W = lambda q: T(c + V(*q) * 1.05)                                          # noqa: E731
    # Hirnschaedel: 10 Ecken, 5 Ringe. (Hoehe vorn, hinten, halbe Breite, vorn, hinten, v im Feld "skull")
    winkel = (0, 58, 106, 138, 163, 180, 197, 222, 254, 302)
    alt_t = np.interp(np.arange(13) / 12, (0, 3 / 12, 4 / 12, 5 / 12, 7 / 12, 8 / 12, 9 / 12, 1), (0, 0.16, 0.29, 0.42, 0.58, 0.71, 0.84, 1))
    us = [float(np.interp(w, sb.WINKEL + (360,), alt_t)) for w in winkel + (360,)]
    rows = [(-0.046, -0.050, 0.038, 0.056, 0.058, 0.0), (0.000, -0.004, 0.064, 0.070, 0.099, 2 / 6), (0.024, 0.024, 0.068, 0.081, 0.105, 3 / 6),
            (0.078, 0.078, 0.067, 0.064, 0.093, 0.79), (0.106, 0.106, 0.036, 0.026, 0.050, 1.0)]
    rings = []
    for i, (yv, yh, w, vorn, hinten, _) in enumerate(rows):
        ring = []
        for k, g in enumerate(winkel):
            th = math.radians(g)
            t = -math.cos(th)
            fz = 0.80 if i == 1 and k in (3, 4, 6, 7) else 1.0
            fx = 0.93 if i in (1, 2) and k in (2, 8) else 1.0
            ring.append(W((w * math.sin(th) * fx, yh + (yv - yh) * (t + 1) / 2, t * (vorn if t > 0 else hinten) * fz)))
        rings.append(ring)
    haut(p, rings, "skull", us=us, vs=[r[5] for r in rows], pol=W((0, 0.113, -0.018)))

    # Oberkiefer: Zahnbogen, Rueckseite als Keil (liegt hinter Jochbogen und Kieferast)
    def ring(y, w, vorn, hinten, ecke=0.0):
        h = [(1.0, (vorn + hinten) * 0.50), (0.66, vorn - 0.012)]
        return [W((a * w, y - ecke * abs(a), b)) for a, b in [(0, hinten)] + h + [(0, vorn)] + [(-a, b) for a, b in reversed(h)]]
    haut(p, [ring(-0.070, 0.034, 0.077, 0.014, 0.005), ring(-0.028, 0.032, 0.077, 0.010), ring(-0.004, 0.012, 0.073, 0.020)], "oberkiefer",
         us=[0, 0.07, 0.30, 0.50, 0.70, 0.93, 1], vs=[0, 2 / 3, 1], dunkel=("rachen", (0, 5)))
    for s in (1, -1):
        rohr(p, [W((s * x, y, z)) for x, y, z in ((0.012, -0.034, 0.050), (0.045, -0.030, 0.048), (0.0625, -0.022, 0.016), (0.056, -0.016, -0.018))],
             [(0.013, 0.010, 0.013), (0.013, 0.009, 0.011), (0.009, 0.006, 0.008), (0.007, 0.005, 0.006)], "bone", 3, ref=tuple(W((s, 0, 0.6)) - W((0, 0, 0))))
    sb.unterkiefer(kiefer, W, grad, "kiefer_r", "kiefer_l", schief=0.003)
    return W


def hals(p, W):
    """Drei Halswirbel vom Brustkorb in die Schaedelbasis; der Kopf sitzt immer auf der Saeule."""
    a, b = V(0, 1.490, -0.045), W((0, -0.036, -0.026))
    pts, rad, vs = [], [], []
    for t, r, v in ((0, 0.038, 0.45), (0.24, 0.024, 0.0), (0.48, 0.036, 0.45), (0.72, 0.024, 0.0), (1, 0.036, 0.45)):
        q = a.lerp(b, t)
        pts.append(q + V(0, 0, 0.010 * math.sin(math.pi * t)))
        rad.append(r)
        vs.append(v)
    rohr(p, pts, rad, "bone_dark", 3, ref=(0, 0, 1), vs=vs)


# --- Armbrust mit flachem Holzbogen (Masse aus Issue #497, Fassung F) ------------------------------------------------
# Bogen: a = 0..1 vom Mittelpunkt zur Spitze. Der Bogen liegt waagerecht (keine Hebung der Spitzen), die Spitzen 0,18 m
# hinter der Mitte. In beiden Haltungen dieselbe Form; es aendern sich nur Sehne (zur Nuss gezogen) und Bolzen.

BOW = dict(tx=0.52, back=0.18, y0=0.030, w=(0.036, 0.013), v=(0.036, 0.013))
SEHNE_Y = 0.03        # Hoehe der Sehne in der Mitte = Hoehe der Bolzenachse
NUSS_Z = 0.34         # dorthin zieht die Ankuendigung die Sehne


def limb_point(u, zb):
    a = abs(u)
    s = 1 if u >= 0 else -1
    return (s * BOW["tx"] * a, BOW["y0"], zb - BOW["back"] * a ** 2)


def lerp(pair, a):
    return pair[0] + (pair[1] - pair[0]) * a ** 0.9


def armbrust(K, X, announce, long=0.80):
    """Armbrust in lokalen Koordinaten (Kolben bei z = 0, zeigt nach +z, y = 0 auf Hoehe der Sehne), per X versetzt.
    K: alle Knoten; Sehnenhaelften, Bolzenschaft und Bolzenspitze sind eigene."""
    P = K["armbrust"]
    xb = lambda lo, hi, r: xbox(P, X, lo, hi, r)                               # noqa: E731
    xb((-0.028, -0.034, 0.0), (0.028, 0.02, long), "wood")                     # Schaft
    xb((-0.04, -0.075, -0.005), (0.04, 0.034, 0.09), "wood")                   # Kolben
    xb((-0.022, -0.09, 0.16), (0.022, -0.030, 0.24), "wood")                   # Griff
    zb = long - 0.10
    oben = tuple(X.d((0, 1, 0)))

    def schenkel(us, grow, rect):
        # vier Ecken stehen auf der Spitze: 1,12 gleicht die gegenueber sechs Ecken kleinere Flaeche aus
        sh = [((lerp(BOW["w"], abs(u)) + grow) * 1.12, (lerp(BOW["v"], abs(u)) + grow) * 1.12, (lerp(BOW["v"], abs(u)) + grow) * 1.12) for u in us]
        haut(P, tube([X.p(limb_point(u, zb)) for u in us], sh, 4, ref_up=V(*oben)), rect)
    schenkel([-1.0, -0.72, -0.38, 0.0, 0.38, 0.72, 1.0], 0.0, "wood")          # Bogen von Spitze zu Spitze
    schenkel([-0.13, 0.13], 0.009, "leather")                                  # Wicklung und zwei Baender
    for s in (1, -1):
        schenkel([s * 0.50, s * 0.56], 0.006, "leather")
    # Sehne: zwei Haelften von der Bogenspitze zur Mitte; Ruhe gerade, Ankuendigung zur Nuss gezogen (nur sie bewegt sich)
    tipL, tipR = limb_point(-1.0, zb), limb_point(1.0, zb)
    zs = NUSS_Z if announce else tipL[2]
    mitte = (0.0, SEHNE_Y, zs)
    rohr(K["sehne_r"], [X.p(tipL), X.p(mitte)], [0.012] * 2, "bone", 3, ref=oben, vs=(0.0, 0.5))
    rohr(K["sehne_l"], [X.p(mitte), X.p(tipR)], [0.012] * 2, "bone", 3, ref=oben, vs=(0.5, 1.0))
    xb((-0.05, -0.06, long - 0.03), (0.05, 0.01, long + 0.035), "iron")        # Steigbuegel
    P.prism([X.p((-0.012, 0.012, 0.318)), X.p((-0.012, 0.034, 0.335)), X.p((-0.012, 0.012, 0.352))], X.d((0.024, 0, 0)), "bone")     # Nuss
    P.prism([X.p((-0.007, -0.030, 0.290)), X.p((-0.007, -0.030, 0.325)), X.p((-0.007, -0.074, 0.300))], X.d((0.014, 0, 0)), "iron")   # Abzug
    # Bolzen mit Spitze (Ruhe: hinten an der Sehne, Ankuendigung: auf der Nuss)
    z0 = 0.35 if announce else zs + 0.02
    rohr(K["bolzen"], [X.p((0, 0.032, z0)), X.p((0, 0.032, long + 0.13))], [0.014, 0.014], "wood", 3, ref=oben)
    K["bolzenspitze"].spike(X.p((0, 0.03, long + 0.12)), X.p((0, 0.03, long + 0.22)), 0.026, "iron", 3)


def ausruestung(N):
    """Ausruestung, bewusst ungleich: Schulterplatte links, Bandelier und Koecher rechts, Tuchfetzen am Becken."""
    K = N["koecher"]
    # Koecher: liegt schraeg auf Rippen und Schulterblatt, Oeffnung hinter der rechten Schulter
    unten, oben = V(-0.030, 1.165, -0.106), V(0.100, 1.530, -0.128)
    haut(K, tube([unten, oben], [(0.045, 0.036, 0.036), (0.057, 0.044, 0.044)], 5, ref_up=V(0, 0, 1)), "wood")
    ax = (oben - unten).normalized()
    for dx, dz, l in ((-0.026, 0.004, 0.105), (0.022, 0.014, 0.125), (0.012, -0.020, 0.085)):      # Bolzen: Befiederung oben breit, Schaft im Koecher
        K.spike(tuple(oben + ax * l + V(dx, 0, dz)), tuple(oben - ax * 0.10 + V(dx * 0.5, 0, dz * 0.5)), 0.021, "cloth_light", 3)
    # Bandelier: vom Koecher ueber die rechte Schulter und die Brust zum Guertel links
    rohr(N["brust"], [(0.105, 1.500, -0.112), (0.118, 1.572, -0.010), (0.108, 1.515, 0.098), (0.020, 1.350, 0.138), (-0.100, 1.180, 0.108), (-0.165, 1.060, 0.045)],
         [(0.030, 0.010, 0.012)] * 6, "leather", 3, ref=(0, 0, -1))
    # Schulterplatte links: Kuppel, nach aussen geneigt, der Oberarmkopf steckt darin
    c, n = V(-0.212, 1.512, 0.030), math.radians(16)
    kuppel = [[c + V(q[0] * math.cos(n) - y * math.sin(n), q[0] * math.sin(n) + y * math.cos(n), q[1])
               for q in ((rx * math.sin(math.pi * k / 3), rz * math.cos(math.pi * k / 3)) for k in range(6))]
              for y, rx, rz in ((-0.048, 0.112, 0.104), (0.020, 0.098, 0.092), (0.062, 0.044, 0.042))]
    haut(N["schulterstueck"], kuppel, "iron")
    # Guertel: haengt vorn von Darmbeinkamm zu Darmbeinkamm und traegt die Tuchfetzen
    rohr(N["becken"], [(0.172, 1.066, -0.020), (0.130, 1.040, 0.098), (-0.130, 1.040, 0.098), (-0.172, 1.066, -0.020)],
         [(0.021, 0.012, 0.012)] * 4, "leather", 3, ref=(0, 0, -1))
    # Tuchfetzen: vorn lang, links und rechts kurz; sie tragen die Silhouette auf 10 m
    N["schurz"].prism([(-0.135, 1.045, 0.092), (0.135, 1.045, 0.092), (0.105, 0.560, 0.100), (-0.085, 0.610, 0.100)], (0, 0, 0.018), "cloth_light")
    N["lappen_l"].prism([(0.130, 1.040, 0.080), (0.205, 1.040, 0.020), (0.205, 0.720, 0.030), (0.135, 0.760, 0.086)], (0.012, 0, 0.012), "cloth_light")
    N["lappen_r"].prism([(-0.130, 1.040, 0.080), (-0.205, 1.040, 0.020), (-0.208, 0.790, 0.030), (-0.135, 0.850, 0.086)], (-0.012, 0, 0.012), "cloth")


# --- Haltungen -------------------------------------------------------------------------------------------------------

POSE = {
    "rest": dict(butt=(0.055, 1.40, 0.03), pitch=0.0, yaw=0.0, stride=0.10, spread=0.0, nod=0.0, dx=0.0,
                 lh=(0.0, -0.07, 0.50), rpole=(1.0, -0.7, -0.3), lpole=(-0.7, -0.8, -0.1)),
    "announce": dict(butt=(0.115, 1.60, -0.015), pitch=0.02, yaw=-0.05, stride=0.22, spread=0.03, nod=0.22, dx=0.045,
                     lh=(0.0, -0.07, 0.46), rpole=(1.0, -0.4, -0.5), lpole=(-0.8, -0.7, 0.0)),
}


def flach(parts, bauen):
    """Fuehrt bauen() aus und schattiert alle dabei entstandenen Flaechen flach (Holz, Eisen, Leder, Stoff); Knochen bleiben weich."""
    alt = {p.name: set(p.bm.faces) for p in parts}
    bauen()
    for p in parts:
        for f in p.bm.faces:
            if f not in alt[p.name]:
                f.smooth = False


def build(stance):
    cfg = POSE[stance]
    ruhe = stance == "rest"
    N = {n: Part(n, (0, 0, 0), UV) for n in PARTS}         # am Platz in der Figur; put_in_scene setzt den Drehpunkt
    X = Xf(cfg["butt"], cfg["pitch"], cfg["yaw"])
    # Die Reihenfolge der Aufrufe ist die Reihenfolge der Ecken in der Datei
    rumpf(N["brust"], N["becken"])
    for s, a in ((1, "_l"), (-1, "_r")):
        bein(N["oberschenkel" + a], N["schienbein" + a], N["fuss" + a], s, cfg["stride"], cfg["spread"], ruhe)
    wr, wl = haende(N["hand_l"], N["hand_r"], X, cfg["lh"][2])
    arm(N["oberarm_l"], N["unterarm_l"], N["hand_l"], (0.21, 1.50, 0.03), wr, cfg["rpole"], ruhe)
    arm(N["oberarm_r"], N["unterarm_r"], N["hand_r"], (-0.21, 1.50, 0.03), wl, cfg["lpole"], ruhe)
    c = V(0, 1.740, 0.075)
    W = kopf(N["schaedel"], N["kiefer"], c, head_xf(c, cfg["nod"], cfg["dx"]), MUND[stance])
    if ruhe:
        gelenk(N["schaedel"], W((0, -0.036, -0.026)))
        gelenk(N["kiefer"], W(sb.GELENK))
        for n, q in (("armbrust", (0, -0.06, 0.20)), ("sehne_r", limb_point(-1.0, 0.70)), ("sehne_l", limb_point(1.0, 0.70)),
                     ("bolzen", (0, 0.032, 0.93)), ("bolzenspitze", (0, 0.03, 0.92))):
            gelenk(N[n], X.p(q))
    hals(N["hals"], W)
    for p in N.values():
        for f in p.bm.faces:
            f.smooth = True
    flach(N.values(), lambda: (armbrust(N, X, stance == "announce"), ausruestung(N)))
    return [N[n] for n in PARTS]


# --- Ankuendigung als Haltung desselben Netzes -------------------------------------------------------------------------

def ecken(p):
    """Ecken in Spiel-Achsen, am Platz in der Figur."""
    return np.array([(v.co.x, v.co.z, -v.co.y) for v in p.bm.verts])


def einpassen(a, b, pivot, achse):
    """Drehung R, Massstab s (je Achse) und Ort o des Drehpunkts mit b = R (s (a - pivot)) + o, kleinste Quadrate."""
    a = a - pivot
    s = np.ones(3)
    if achse is not None:
        A = np.linalg.lstsq(np.c_[a, np.ones(len(a))], b, rcond=None)[0][:3]
        s[achse] = np.linalg.norm(A[achse])
    a = a * s
    ca, cb = a.mean(0), b.mean(0)
    u, _, vt = np.linalg.svd((a - ca).T @ (b - cb))
    R = vt.T @ np.diag([1, 1, np.sign(np.linalg.det(vt.T @ u.T))]) @ u.T
    o = cb - R @ ca
    return R, s, o, np.linalg.norm(a @ R.T + o - b, axis=1).max()


def haltung(ruhe, ziel):
    """Je Knoten: Drehung (Quaternion x, y, z, w) gegen die Eltern, Verschiebung des Gelenks, Streckung, Abweichung in mm."""
    welt, zeilen = {}, []
    for (name, eltern, pivot), r, z in zip(KNOTEN, ruhe, ziel):
        fl = [[[v.index for v in f.verts] for f in p.bm.faces] for p in (r, z)]
        assert fl[0] == fl[1], "Netz in beiden Haltungen verschieden: " + name
        R, s, o, ab = einpassen(ecken(r), ecken(z), np.array(pivot, float), STRECKT.get(name))
        Re, oe = welt[eltern] if eltern else (np.eye(3), np.zeros(3))
        versatz = Re.T @ (o - oe) - (np.array(pivot, float) - (np.array(PIVOT[eltern], float) if eltern else 0))
        q = Matrix((Re.T @ R).tolist()).to_quaternion()
        q = np.array((q.x, q.y, q.z, q.w)) * (1 if q.w >= 0 else -1)
        welt[name] = (R, o)
        zeilen.append((name, q, versatz, s, ab * 1000))
    return zeilen


def put_in_scene(parts, mat, tag):
    """Wie Part.build, aber die Schattierung (weich, flach) bleibt je Flaeche, wie build sie gesetzt hat."""
    coll = bpy.data.collections.new(tag)
    bpy.context.scene.collection.children.link(coll)
    objs = []
    for p in parts:
        bmesh.ops.triangulate(p.bm, faces=list(p.bm.faces))
        ort = G(PIVOT[p.name])
        bmesh.ops.translate(p.bm, verts=list(p.bm.verts), vec=-ort)
        mesh = bpy.data.meshes.new(p.name)
        p.bm.to_mesh(mesh)
        p.bm.free()
        mesh.materials.append(mat)
        obj = bpy.data.objects.new(p.name, mesh)
        obj.matrix_world = Matrix.Translation(ort)
        coll.objects.link(obj)
        objs.append(obj)
    return objs


def extent(objs):
    lo, hi = np.full(3, 1e9), np.full(3, -1e9)
    for o in objs:
        for c in o.bound_box:
            g = to_game(o.matrix_world @ V(*c))
            lo, hi = np.minimum(lo, (g.x, g.y, g.z)), np.maximum(hi, (g.x, g.y, g.z))
    return lo, hi


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    MATS.clear()
    os.makedirs(OUT, exist_ok=True)
    atlas = {"rest": make_atlas(False), "announce": make_atlas(True)}
    for k, a in atlas.items():
        colours = len({tuple(c) for c in a.reshape(-1, 3).round().astype(int)})
        assert colours <= 32, (k, colours)
    # Rot (Blutrot) steht nur in der Ankuendigung
    blood = {tuple(c) for c in BR.round().astype(int)}
    red = {k: any(tuple(c) in blood for c in a.reshape(-1, 3).round().astype(int)) for k, a in atlas.items()}
    assert red == {"rest": False, "announce": True}, red
    bilder = {k: save_image("crossbow_skeleton_" + k, atlas[k], os.path.join(OUT, "crossbow_skeleton_" + k + ".png")) for k in STANCES}
    ruhe, ziel = build("rest"), build("announce")
    for p in ruhe + ziel:
        p.bm.verts.index_update()
    for name, q, versatz, s, ab in haltung(ruhe, ziel):
        print("HALTUNG", name, "Dreh", np.round(q, 5).tolist(), "Versatz mm", (versatz * 1000).round(2).tolist(), "Streckung", s.round(4).tolist(), "Abweichung %.2f mm" % ab)
    for p in ziel:
        p.bm.free()
    # Materialname wie in der abgenommenen Probe (#1377)
    objs = put_in_scene(ruhe, export_material("sk_runde4_rest", bilder["rest"]), "exp_rest")
    assert [o.name for o in objs] == list(PARTS), [o.name for o in objs]
    export_glb(objs, os.path.join(OUT, "crossbow_skeleton_rest.glb"))
    tris = {o.name: len(o.data.polygons) for o in objs}
    assert sum(tris.values()) <= MAX_TRIANGLES, sum(tris.values())
    lo, hi = extent(objs)
    print("Dreiecke", tris, "Summe", sum(tris.values()),
          "x %.2f..%.2f y %.3f..%.3f z %.2f..%.2f" % (lo[0], hi[0], lo[1], hi[1], lo[2], hi[2]))


main()
