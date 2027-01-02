"""Bilder zum Probestueck #1829 (KEINE Spielbilder: Nachbau mit tools/models/raumbild.py).

  ansicht_<a|b>.png     vier Ansichten (vorn, Seite, hinten, schraeg oben) und darunter dieselben ohne gemalte Schattierung
  boden3m_<a|b>.png     854 x 480, Auge 1,6 m, Stuecke 3 m entfernt, mit Seltenheitsschimmer wie PickupView (Toenung
                        mittlerer Stufe, Bodenschein als Punktraster, Funken); daneben Gegenstaende aus dem Spiel und die
                        Spule "Red Thread" (#1830, noch nicht im Spiel)
  boden3m_gedreht.png   dieselbe Reihe mit weitergedrehten Stuecken (Beute dreht sich)
  boden3m_nah.png       Ausschnitte der drei Bilder, vierfach

Aufruf (Blenders Python, bringt numpy mit):  <blender-python> design/proben/grafik/still-hour-1829/bilder.py <ref-ordner>
<ref-ordner> enthaelt item_red_thread.glb (git show origin/feat/red-thread-1830:assets/models/item_red_thread.glb).
"""

import math
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", "..", "..", ".."))
sys.path.insert(0, os.path.join(REPO, "tools", "models"))
import raumbild as R  # noqa: E402

REF = os.path.abspath(sys.argv[1])
OUT = os.path.join(HERE, "ansichten")
MODELS = os.path.join(REPO, "assets", "models")
TEXT = os.path.join(REPO, "assets", "textures")
STUFE = {"common": (96, 170, 104), "epic": (174, 119, 209), "legendary": (234, 128, 38), "vampiric": (175, 25, 35)}
TOEN = {"common": 1.16, "epic": 1.27, "legendary": .92, "vampiric": 1.0}       # LootShimmer.FlashFactors
SCHEIN = {"common": .95, "epic": .92, "legendary": .71, "vampiric": .76}        # LootShimmer.GlowFactors
GRUND = (16, 11, 20)


def neu(name):
    return os.path.join(HERE, "modelle", name + ".glb")


STUECKE = {
    "a": neu("still_hour_a"), "b": neu("still_hour_b"),
    "flask": os.path.join(MODELS, "item_iron_flask.glb"), "heart": os.path.join(MODELS, "item_ashen_heart.glb"),
    "eye": os.path.join(MODELS, "item_hunters_eye.glb"), "shield": os.path.join(MODELS, "item_parry_shield.glb"),
    "thread": os.path.join(REF, "item_red_thread.glb"),
}


def masse(pfad):
    teile, _ = R.glb_teile(pfad)
    p = np.vstack([t[0] for t in teile])
    return p.min(0), p.max(0)


# ---------------------------------------------------------------------------------------------- Ansichten

def ansicht(pfad, az, el, groesse=300, fov=22.0, abstand=1.15):
    lo, hi = masse(pfad)
    mitte = (lo + hi) / 2
    s = R.Szene()
    s.modell(pfad, (-mitte[0], -mitte[1], -mitte[2]), 0.0)
    a, e = math.radians(az), math.radians(el)
    auge = (abstand * math.sin(a) * math.cos(e), abstand * math.sin(e), abstand * math.cos(a) * math.cos(e))
    return s.bild(auge, (0, 0, 0), groesse, groesse, fov, licht=False, hintergrund=(38, 34, 40))


def blatt_ansicht(k):
    name = "still_hour_" + k
    zeilen = []
    for ordner in ("modelle", "flach"):
        pfad = os.path.join(HERE, ordner, name + ".glb")
        if not os.path.exists(pfad):
            continue
        bilder = [ansicht(pfad, 0, 0), ansicht(pfad, -90, 0), ansicht(pfad, 180, 0), ansicht(pfad, 35, 32)]
        zeilen.append(np.concatenate([np.pad(b, ((2, 2), (2, 2), (0, 0))) for b in bilder], axis=1))
    R.speichern(os.path.join(OUT, f"ansicht_{k}.png"), np.concatenate(zeilen, axis=0))


# ---------------------------------------------------------------------------------------------- am Boden

def raum():
    s = R.Szene()
    wand, boden, decke = (os.path.join(TEXT, n) for n in ("catacomb_wall.png", "catacomb_floor.png", "catacomb_ceiling.png"))
    for i in (-2, -1, 0, 1):
        for j in (-3, -2, -1, 0, 1):
            s.zelle(i, j, 3.5, wand, boden, decke)
    return s


def boden(reihe, gier=0.0, sekunden=.4):
    """reihe: [(Stueck, Stufe, x)]. Auge in (0, 1.6, 0), Stuecke in z = -2.75 (3 m Sehstrecke)."""
    auge, ziel = (0.0, 1.6, 0.0), (0.0, .33, -2.75)
    leer = raum().bild(auge, ziel)
    s = raum()
    for stueck, stufe, x in reihe:
        pfad = STUECKE[stueck]
        lo, hi = masse(pfad)
        a = (.2 + .5 * .5) * TOEN[stufe]                                   # FlashAmount bei mittlerer Helligkeit
        erst = len(s.modelle)
        mx, mz = (lo[0] + hi[0]) / 2, (lo[2] + hi[2]) / 2
        g = math.radians(gier)
        versatz = (-(mx * math.cos(g) + mz * math.sin(g)), -(-mx * math.sin(g) + mz * math.cos(g)))
        s.modell(pfad, (x + versatz[0], .16 - lo[1], -2.75 + versatz[1]), gier)
        farbe = np.array(STUFE[stufe], float)
        for i in range(erst, len(s.modelle)):
            p, uv, h, bild, v = s.modelle[i]
            s.modelle[i] = (p, uv, h, np.clip(bild * (1 - a) + farbe * a, 0, 255).astype(np.uint8), v)
    img = s.bild(auge, ziel).astype(float)

    # Bodenschein und Funken auf die Bildpunkte.
    h, w = img.shape[:2]
    auge = np.array(auge)
    f = np.array(ziel) - auge
    f /= np.linalg.norm(f)
    r = np.cross(f, (0, 1, 0))
    r /= np.linalg.norm(r)
    o = np.cross(r, f)
    brenn = h / 2 / math.tan(math.radians(R.FOV / 2))
    yy, xx = np.mgrid[0:h, 0:w]
    strahl = (f[None, None, :] * brenn + r[None, None, :] * (xx + .5 - w / 2)[..., None]
              + o[None, None, :] * (h / 2 - yy - .5)[..., None])
    t = (.021 - auge[1]) / np.minimum(strahl[..., 1], -1e-6)
    welt = auge + strahl * t[..., None]
    frei = (strahl[..., 1] < 0) & (np.abs(img - leer).sum(-1) < 1)
    schwelle = (R.BAYER[(h - 1 - yy) % 4, xx % 4] + .5) / 16.0

    def nebel(farbe, d):
        n = np.clip((d - R.NEBEL_AB) / (R.NEBEL_BIS - R.NEBEL_AB), 0, 1)
        n = n * n * (3 - 2 * n)
        return np.array(farbe) * (1 - n) + R.NEBEL * 255 * n

    for stueck, stufe, x in reihe:
        d = np.hypot(welt[..., 0] - x, welt[..., 2] + 2.75)
        anteil = min(8 / 16 * SCHEIN[stufe], 15 / 16)
        for rand, teil in ((.36, .3), (.27, .6), (.16, 1.0)):
            m = frei & (d < rand) & (schwelle < anteil * teil)
            img[m] = nebel(STUFE[stufe], 3.0)
        for k in range(9):                                                  # LootShimmer.Sparks
            weg = (sekunden / 1.73 + k / 9) % 1.0
            if weg >= .75:
                continue
            w_ = math.radians(137.5 * k + 90 * weg)
            rad = .20 + .02 * (k * 7 % 5)
            p = np.array((x + math.cos(w_) * rad, .06 + .75 * weg, -2.75 + math.sin(w_) * rad)) - auge
            tiefe = p @ f
            sx, sy = w / 2 + (p @ r) / tiefe * brenn, h / 2 - (p @ o) / tiefe * brenn
            halb = (.03 if weg < .375 else .02) / tiefe * brenn / 2
            img[int(round(sy - halb)):int(round(sy + halb)), int(round(sx - halb)):int(round(sx + halb))] = STUFE[stufe]
    return np.clip(img, 0, 255).astype(np.uint8)


def main():
    os.makedirs(OUT, exist_ok=True)
    blatt_ansicht("a")
    blatt_ansicht("b")
    ra = [("flask", "common", -.85), ("a", "legendary", -.28), ("thread", "legendary", .28), ("heart", "vampiric", .85)]
    rb = [("eye", "epic", -.85), ("b", "legendary", -.24), ("thread", "legendary", .36), ("shield", "epic", .92)]
    bilder = {"boden3m_a": boden(ra), "boden3m_b": boden(rb),
              "boden3m_gedreht": boden([("flask", "common", -.85), ("a", "legendary", -.28), ("b", "legendary", .3),
                                        ("thread", "legendary", .85)], gier=68.0)}
    for name, img in bilder.items():
        R.speichern(os.path.join(OUT, name + ".png"), img)
    aus = [np.repeat(np.repeat(img[205:325, 277:577], 4, 0), 4, 1) for img in bilder.values()]
    R.speichern(os.path.join(OUT, "boden3m_nah.png"), np.concatenate([np.pad(a, ((0, 6), (0, 0), (0, 0))) for a in aus], 0))


main()
