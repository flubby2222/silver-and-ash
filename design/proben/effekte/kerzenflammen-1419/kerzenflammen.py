"""Effekt-Probestueck: Kerzenflammen auf dem Kerzenstaender (Silver & Ash, Issue #1419).

Vorlage ist die abgenommene Fackelflamme (#855): eine kleine gemalte Textur als Daumenkino in Messing/Gold, unbeleuchtet,
nur vom Nebel verdeckt. Die Kerzenflamme ist kleiner und ruhiger: 7 x 11 Texel statt 9 x 15, 5 Bilder je Sekunde
statt 10, keine Funken, kein abgerissenes Zuengchen; dafuer ein Luftzug, der einmal je Schleife von links nach rechts
durch die drei Kerzen geht. Das Kerzenlicht an der Umgebung gehoert zu #1409 und ist hier nicht gebaut.

Drei Varianten, die sich NUR in der Groesse unterscheiden (Kantenlaenge eines Texels):
    A  klein   0,8 cm  -> Flamme  8,8 cm hoch
    B  mittel  1,1 cm  -> Flamme 12,1 cm hoch
    C  gross   1,4 cm  -> Flamme 15,4 cm hoch

Raum, Kamera, Nebel und 15-Bit-Punktmuster stammen aus den angenommenen Bildern zu #1399 (bilder.py, psx.py):
ein Nachbau in Blender, kein Spielbild. Die Dochte liest das Skript aus dem Modell (Knoten "candles").

Aufruf (Blender nur im Hintergrund; TEMP/TMP auf einen freien Ordner; ffmpeg muss im PATH sein):
    blender --background --python kerzenflammen.py
Alle Ausgaben liegen neben diesem Skript und sind bei jedem Lauf gleich.
"""
import importlib.util
import math
import os
import shutil
import subprocess
import sys
import tempfile

import bpy
import numpy as np
from bpy_extras.object_utils import world_to_camera_view
from mathutils import Vector

HIER = os.path.dirname(os.path.abspath(__file__))
WURZEL = os.path.abspath(os.path.join(HIER, "..", "..", "..", ".."))
PROPS = os.path.join(WURZEL, "design", "proben", "grafik", "props-paket1-1399")
sys.dont_write_bytecode = True
sys.path.insert(0, PROPS)


def modul(name, pfad):
    spec = importlib.util.spec_from_file_location(name, pfad)
    m = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(m)
    return m


B = modul("bilder", os.path.join(PROPS, "bilder.py"))                                    # Raum, Kamera, Beschriftung
F = modul("fackel", os.path.join(WURZEL, "design", "proben", "effekte", "fackel", "fackel.py"))   # Palette, Fackelflamme
psx = B.psx
G, V = psx.G, psx.V

TMP = os.path.join(tempfile.gettempdir(), "kerzen1419")
BILDRATE = 20                       # Bilder je Sekunde im Video
SCHLEIFE = 2.0                      # Sekunden, dann wiederholt sich alles
SPIELPOSEN = 5                      # Posen je Sekunde (Fackel: 10)
VARIANTEN = {"A": 0.008, "B": 0.011, "C": 0.014}                       # Meter je Texel
NAMEN = {"A": "A klein, 8,8 cm", "B": "B mittel, 12,1 cm", "C": "C groß, 15,4 cm"}
FUSS_UEBER_DOCHTFUSS = 0.010       # der Wachsrand liegt 9 mm ueber dem Dochtfuss
NAH_HOEHE_PX = 8.0                 # darunter zeichnet die Fern-Flamme (ganze Bildpunkte statt Texel)

# --- Flammenbilder: Zeilen von oben nach unten, 7 Texel breit -----------------------------------------------------
# 0 = Messing 7 (Kern), 1 = 6, 2 = 5, 3 = 3 (Rand), 4 = Eisen 0 (der Docht, der unten in der Flamme steht)

FARBEN = np.array([F.GOLD[7], F.GOLD[6], F.GOLD[5], F.GOLD[3], F.IRON[0]])
_FUSS = [".31013.",
         ".21012.",
         ".21012.",
         ".31413.",
         "..343.."]
_MITTE = ["..212..",
          "..212..",
          ".31113."] + _FUSS
_POSEN = {
    "ruhe":   ["...3...", "...2...", "..323.."] + _MITTE,
    "hoch":   ["...3...", "...3...", "...2...", "..323..", "..212..", "..212..", "..212.."] + _FUSS,
    "breit":  ["...3...", "..323..", "..212..", ".31113.", ".31013."] + _FUSS,
    "links":  ["..3....", "..2....", "..32..."] + _MITTE,
    "rechts": ["....3..", "....2..", "...23.."] + _MITTE,
    "zug":    [".....3.", "....23.", "...323.", "...212.", "..3113.", ".31113."] + _FUSS,
}


def textur(zeilen):
    """Zeichenzeilen -> Indizes [y][x], y = 0 unten, -1 durchsichtig."""
    return np.array([[-1 if c == "." else int(c) for c in z] for z in zeilen[::-1]])


POSEN = {k: textur(v) for k, v in _POSEN.items()}
# Folge ueber eine Schleife (10 Schritte zu 0,2 s); jede Kerze startet an einer anderen Stelle.
FOLGE = ["ruhe", "ruhe", "hoch", "ruhe", "links", "ruhe", "breit", "ruhe", "hoch", "rechts"]
VERSATZ = (0, 3, 7)                # Start je Kerze (links, Mitte, rechts)
ZUG_START = (1.2, 1.35, 1.5)       # Luftzug: Sekunden in der Schleife, je Kerze 0,15 s spaeter
ZUG_DAUER = 0.2


def pose(kerze, t):
    t = t % SCHLEIFE
    if ZUG_START[kerze] <= t < ZUG_START[kerze] + ZUG_DAUER:
        return "zug"
    return FOLGE[(int(t * SPIELPOSEN + 1e-6) + VERSATZ[kerze]) % len(FOLGE)]


# --- Modell ausmessen -------------------------------------------------------------------------------------------

def teile_von(obj):
    """Zusammenhaengende Teile eines Netzes als Listen von Weltpunkten (Ecken an gleicher Stelle zaehlen als eine)."""
    co = [tuple(round(c, 4) for c in (obj.matrix_world @ v.co)) for v in obj.data.vertices]
    ids = {}
    idx = [ids.setdefault(c, len(ids)) for c in co]
    eltern = list(range(len(ids)))

    def f(a):
        while eltern[a] != a:
            eltern[a] = eltern[eltern[a]]
            a = eltern[a]
        return a

    for p in obj.data.polygons:
        vs = [idx[i] for i in p.vertices]
        for v in vs[1:]:
            eltern[f(v)] = f(vs[0])
    teile = {}
    for i, p in enumerate(ids):
        teile.setdefault(f(i), []).append(Vector(p))
    return list(teile.values())


def dochte(netze):
    """Dochtfuss und -spitze je Kerze aus dem Modell. Docht = duennes Teil (< 2 cm breit) im Knoten candles."""
    obj = next(o for o in netze if o.name.startswith("candles"))
    out = []
    for teil in teile_von(obj):
        lo = Vector([min(p[k] for p in teil) for k in range(3)])
        hi = Vector([max(p[k] for p in teil) for k in range(3)])
        if max(hi.x - lo.x, hi.y - lo.y) < 0.02:
            unten = [p for p in teil if p.z < lo.z + 0.002]
            oben = [p for p in teil if p.z > hi.z - 0.002]
            out.append((sum(unten, Vector()) / len(unten), sum(oben, Vector()) / len(oben)))
    return obj, sorted(out, key=lambda d: d[0].x)          # von links nach rechts (Blender-x = Spiel-x)


# --- Szene je Entfernung ----------------------------------------------------------------------------------------

def aufnehmen(dist):
    """Raum und Staender aus dist Metern, Augen 1,6 m (wie die angenommenen Bilder zu #1399). Zeile 0 ist unten."""
    B.szene((3.0, 3.5, -12.0, 3.0), ende=-3.0)
    netze = B.stueck("kerzenstaender", 0.0, 0.0, 20.0)
    kerzen, paare = dochte(netze)
    ziel = {2: 1.06 * 0.55, 10: 1.2}[dist]
    cam = psx.camera()
    psx.setup_render(854, 480)
    cam.data.angle = math.radians(70)
    ort = G(V(0.0, 1.6, dist))
    psx.aim(cam, ort, G(V(0.0, ziel, 0.0)))
    bpy.context.view_layer.update()
    passes = psx.render_passes("alle_%d" % dist)
    nur_kerzen = psx.render_passes("kerzen_%d" % dist, visible=[kerzen])
    for o in bpy.context.scene.objects:
        o.hide_render = False
    anker = []
    for fuss, spitze in paare:
        punkte = []
        for welt in (fuss + Vector((0, 0, FUSS_UEBER_DOCHTFUSS)), fuss, spitze):
            n = world_to_camera_view(bpy.context.scene, cam, welt)
            punkte.append((n.x * 854, n.y * 480, (welt - ort).length, n.z))
        anker.append(punkte)
    fokus = (480 / 2) / math.tan(math.radians(35))         # Bildpunkte je Meter in 1 m Tiefe
    szene = dict(grund=psx.compose(passes, "nebel"), tiefe=passes["dist"][..., 0].copy(),
                 deckung=passes["base"][..., 3] > 0.5, kerzen=nur_kerzen["base"][..., 3] > 0.5,
                 anker=anker, fokus=fokus, dochte=paare)
    bpy.data.objects.remove(cam)
    return szene


# --- Flamme zeichnen --------------------------------------------------------------------------------------------

def fern_flamme(hoehe_px, name):
    """Von weitem: 3 Bildpunkte breit, mindestens 4 hoch. Kern unten in der Mitte, die Pose lenkt die Spitze."""
    h = max(4, int(round(hoehe_px)))
    t = np.full((h, 3), -1)
    t[0, 1] = 2
    t[1, :] = (2, 0, 2)                # Raender Messing 5, nicht 3: sonst sind zwei von drei Spalten fast unsichtbar
    t[2, :] = (2, 0, 2)
    t[3:h, 1] = 2
    t[h - 1, 1] = 3
    if name in ("links",):
        t[h - 1] = (3, -1, -1)
    if name in ("rechts", "zug"):
        t[h - 1] = (-1, -1, 3)
    if name == "hoch":
        t = np.vstack([t, [-1, 3, -1]])
    return t


def zeichnen(szene, variante, t):
    """Bild (Zeile 0 unten, vor der Koernung) mit drei Flammen und je Flamme eine Maske der sichtbaren Punkte."""
    img = szene["grund"].copy()
    masken = []
    texel = VARIANTEN[variante]
    for k, (fuss, _, _) in enumerate(szene["anker"]):
        spalte, zeile, abstand, z = fuss
        name = pose(k, t)
        sc = texel * szene["fokus"] / z                       # Bildpunkte je Texel
        if 11 * sc < NAH_HOEHE_PX:
            tex, sc = fern_flamme(11 * sc, name), 1.0
        else:
            tex = POSEN[name]
        th, tw = tex.shape
        mitte = math.floor(spalte) + 0.5                      # auf die Bildpunktmitte gerastet: symmetrisch
        unten = math.floor(zeile)
        links = mitte - tw / 2 * sc
        r = np.arange(unten, min(480, unten + int(math.ceil(th * sc)) + 1))
        c = np.arange(max(0, int(links) - 1), min(854, int(links + tw * sc) + 2))
        rr, cc = np.meshgrid(r, c, indexing="ij")
        ty = np.floor((rr + 0.5 - unten) / sc).astype(int)
        tx = np.floor((cc + 0.5 - links) / sc).astype(int)
        ok = (tx >= 0) & (tx < tw) & (ty >= 0) & (ty < th)
        idx = np.full(rr.shape, -1)
        idx[ok] = tex[ty[ok], tx[ok]]
        # eigenes Wachs und eigener Docht (gleiche Entfernung) schneiden die Flamme nicht ab, alles Naehere schon
        sichtbar = (idx >= 0) & (~szene["deckung"][rr, cc] | (szene["tiefe"][rr, cc] > abstand - 0.05))
        neb = np.clip((abstand - psx.FOG_START) / (psx.FOG_END - psx.FOG_START), 0, 1)
        neb = neb * neb * (3 - 2 * neb)
        farbe = FARBEN * (1 - neb) + psx.FOG_COLOR * neb      # unbeleuchtet, nur der Nebel (wie im Spiel)
        img[rr[sichtbar], cc[sichtbar]] = farbe[idx[sichtbar]]
        maske = np.zeros((480, 854), bool)
        maske[rr[sichtbar], cc[sichtbar]] = True
        masken.append(maske)
    return img, masken


def koernen(img):
    """Wie psx.compose "spiel": 4 x 4-Punktmuster, dann grob auf 8er-Stufen (ADR 0010)."""
    ys, xs = np.mgrid[0:480, 0:854]
    thr = psx.BAYER4[ys % 4, xs % 4][..., None]
    return np.clip(np.floor((img + (thr - 0.5) * 8) / 8) * 8 + 4, 0, 255)


def oben(img):
    """Zeile 0 oben, gerundet (so rechnen Ausschnitte, Beschriftung und Speichern)."""
    return np.round(img[::-1])


def speichern(img, name, ordner=HIER):
    psx.save_png(img[::-1], os.path.join(ordner, name + ".png"))


def lupe(img, kasten, faktor):
    x0, y0, x1, y1 = kasten
    return np.repeat(np.repeat(img[y0:y1, x0:x1], faktor, 0), faktor, 1)


def kasten_um(szene, breite, hoehe, versatz_oben):
    """Ausschnitt (Zeile 0 oben) um die mittlere Kerze."""
    spalte, zeile = szene["anker"][1][0][:2]
    x0 = int(round(spalte - breite / 2))
    y0 = int(round(480 - zeile - versatz_oben))
    return x0, y0, x0 + breite, y0 + hoehe


# --- Messen -----------------------------------------------------------------------------------------------------

def messen(szene, variante):
    """Groesse je Flamme, Sitz am Docht und was direkt unter der Flamme liegt, ueber alle Bilder der Schleife."""
    n = int(BILDRATE * SCHLEIFE)
    hoch, breit, versatz_x, versatz_y, unterlage, fehlt = [], [], [], [], [], 0
    wechsel = []
    vorher = [None] * 3
    for i in range(n):
        _, masken = zeichnen(szene, variante, i / BILDRATE)
        for k, m in enumerate(masken):
            if not m.any():
                fehlt += 1
                continue
            ys, xs = np.nonzero(m)
            hoch.append(ys.max() - ys.min() + 1)
            breit.append(xs.max() - xs.min() + 1)
            unten = ys.min()
            spalten = xs[ys <= unten + 1]
            docht_spalte, docht_zeile = szene["anker"][k][1][0], szene["anker"][k][1][1]
            versatz_x.append((spalten.min() + spalten.max() + 1) / 2 - docht_spalte)
            versatz_y.append(unten - docht_zeile)
            fussspalten = xs[ys == unten]
            unterlage.append(np.mean(szene["kerzen"][unten - 1, fussspalten]))
            if vorher[k] is not None and i % (BILDRATE // SPIELPOSEN) == 0:
                wechsel.append(np.logical_xor(m, vorher[k]).sum() / np.logical_or(m, vorher[k]).sum())
            vorher[k] = m
    return dict(hoch=(min(hoch), max(hoch), float(np.median(hoch))), breit=(min(breit), max(breit), float(np.median(breit))),
                vx=(min(versatz_x), max(versatz_x)), vy=(min(versatz_y), max(versatz_y)),
                unterlage=float(np.mean(unterlage)), fehlt=fehlt, flammen=3 * n,
                wechsel=float(np.mean(wechsel)) if wechsel else 0.0)


def vergleich_fackel():
    """Unruhe der Kerzenflamme gegen die abgenommene Fackelflamme, aus den Texturen gerechnet: geaenderte Texel je
    Bildwechsel, Weg der Spitze in cm (Fackel 2,8 cm je Texel, Kerze je Variante) und Schwankung der Leuchtkraft
    (Summe der Helligkeit aller Texel je Bild)."""
    hell = np.array([0.2126, 0.7152, 0.0722])

    def werte(folge, farben):
        anteil = float(np.mean([np.logical_xor(a >= 0, b >= 0).sum() / np.logical_or(a >= 0, b >= 0).sum()
                                for a, b in zip(folge, folge[1:] + folge[:1])]))
        spitzen = [np.nonzero(b[np.nonzero((b >= 0).any(1))[0].max()] >= 0)[0].mean() for b in folge]
        summe = np.array([(farben[b[b >= 0]] @ hell).sum() for b in folge])
        return anteil, float(max(spitzen) - min(spitzen)), float((summe.max() - summe.min()) / 2 / summe.mean())

    hoch = max(len(z) for z in _POSEN.values())
    pad = lambda namen: [np.pad(POSEN[n], ((0, hoch - POSEN[n].shape[0]), (0, 0)), constant_values=-1) for n in namen]
    return dict(fackel=werte(F.flipbook_images(), np.array(F.A_COLOURS, float)),
                kerze=werte(pad(FOLGE), FARBEN.astype(float)),
                kerze_zug=werte(pad(FOLGE + ["zug"]), FARBEN.astype(float)))


# --- Ausgaben ---------------------------------------------------------------------------------------------------

def ffmpeg(rahmen, ziel):
    """Einzelbilder (rahmen/%03d.png) zweimal hintereinander als mp4; doppelte Kantenlaenge ohne Glaettung."""
    subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-stream_loop", "1", "-framerate", str(BILDRATE),
                    "-i", os.path.join(rahmen, "%03d.png"), "-vf", "scale=iw*2:ih*2:flags=neighbor",
                    "-c:v", "libx264", "-crf", "14", "-pix_fmt", "yuv420p", "-movflags", "+faststart",
                    os.path.join(HIER, ziel)], check=True)
    print("Video:", ziel)


def bilderfolge(name, bauen):
    rahmen = os.path.join(TMP, name)
    shutil.rmtree(rahmen, ignore_errors=True)
    os.makedirs(rahmen)
    for i in range(int(BILDRATE * SCHLEIFE)):
        img = bauen(i / BILDRATE)
        h, w = img.shape[:2]
        speichern(img[:h - h % 2, :w - w % 2], "%03d" % i, rahmen)
    return rahmen


def familie():
    """Fackelflamme (oben) und Kerzenflamme B (unten) in Bildpunkten wie aus 2 m, 2-fach vergroessert."""
    px_je_m = (480 / 2) / math.tan(math.radians(35)) / 2.0

    def feld(t, farben, texel):
        sc = texel * px_je_m
        img = np.full((90, 64, 3), 1.0) * psx.FOG_COLOR
        h, w = t.shape
        rr, cc = np.mgrid[0:90, 0:64]
        ty = np.floor((85 - rr - 0.5) / sc).astype(int)
        tx = np.floor((cc + 0.5 - (32 - w / 2 * sc)) / sc).astype(int)
        ok = (tx >= 0) & (tx < w) & (ty >= 0) & (ty < h)
        idx = np.full(rr.shape, -1)
        idx[ok] = t[ty[ok], tx[ok]]
        img[idx >= 0] = farben[idx[idx >= 0]]
        return np.repeat(np.repeat(img, 2, 0), 2, 1)

    fackel = [feld(t, np.array(F.A_COLOURS, float), F.A_TEXEL) for t in F.flipbook_images()]
    kerze = [feld(POSEN[n], FARBEN.astype(float), VARIANTEN["B"]) for n in ("ruhe", "hoch", "breit", "links", "zug")]
    fackel[0], kerze[0] = B.titel(fackel[0], "Fackel"), B.titel(kerze[0], "Kerze B")
    speichern(B.raster([fackel, kerze]), "familie")


def kneif(ohne, mit):
    """Kurzauftrag: auf 1/8 verkleinern und zurueck. Oben 2 m, unten 10 m; links ohne, rechts mit Variante B."""
    def klein(img):
        h, w = 480 // 8, 848 // 8
        m = img[:h * 8, :w * 8].reshape(h, 8, w, 8, 3).mean((1, 3))
        return np.repeat(np.repeat(m, 4, 0), 4, 1)

    speichern(B.raster([[B.titel(klein(ohne[d]), "%d m ohne" % d), B.titel(klein(mit[d, "B"]), "%d m B" % d)]
                        for d in (2, 10)]), "blatt-kneif")


def helligkeit(ohne, mit):
    """Fertiges Bild: Helligkeit (0..255) der geaenderten Punkte mit und ohne Flamme."""
    hell = np.array([0.2126, 0.7152, 0.0722])
    for (d, v), img in sorted(mit.items()):
        m = np.abs(img - ohne[d]).sum(2) > 0
        print("HELL %d m %s: %d Bildpunkte geaendert, Helligkeit %.0f mit, %.0f ohne"
              % (d, v, m.sum(), (img[m] @ hell).mean(), (ohne[d][m] @ hell).mean()))


def main():
    os.makedirs(TMP, exist_ok=True)
    os.makedirs(B.TMP, exist_ok=True)
    psx.TMP = os.path.join(TMP, "passes")
    szenen = {d: aufnehmen(d) for d in (2, 10)}

    for d, s in szenen.items():
        for fuss, spitze in s["dochte"]:
            print("DOCHT %d m: Fuss (%.3f, %.3f, %.3f) Spitze z %.3f, Hoehe %.1f cm"
                  % (d, fuss.x, fuss.y, fuss.z, spitze.z, (spitze.z - fuss.z) * 100))

    # Standbilder: ohne und mit Flamme (Zeitpunkt 0), volles Bild
    ohne = {d: oben(koernen(s["grund"])) for d, s in szenen.items()}
    mit = {}
    for d, s in szenen.items():
        speichern(ohne[d], "still-%dm-ohne" % d)
        for v in VARIANTEN:
            mit[d, v] = oben(koernen(zeichnen(s, v, 0.0)[0]))
            speichern(mit[d, v], "still-%dm-%s" % (d, v))

    familie()
    kneif(ohne, mit)
    helligkeit(ohne, mit)

    # Blatt: oben 2 m (3-fach), unten 10 m (6-fach), Spalten ohne | A | B | C
    nah = kasten_um(szenen[2], 96, 80, 45)
    fern = kasten_um(szenen[10], 48, 40, 17)
    zeilen = []
    for d, kasten, faktor in ((2, nah, 3), (10, fern, 6)):
        reihe = [B.titel(lupe(ohne[d], kasten, faktor), "%d m ohne" % d)]
        reihe += [B.titel(lupe(mit[d, v], kasten, faktor), "%d m %s" % (d, NAMEN[v])) for v in VARIANTEN]
        zeilen.append(reihe)
    speichern(B.raster(zeilen), "blatt-stills")

    # Streifen: je Variante 10 Bilder aus der 2-s-Schleife (alle 0,2 s), 2 m, 4-fach
    streifen_kasten = kasten_um(szenen[2], 96, 80, 45)
    alle = []
    for v in VARIANTEN:
        teile = []
        for i in range(10):
            t = i * 0.2 + 0.01
            img = lupe(oben(koernen(zeichnen(szenen[2], v, t)[0])), streifen_kasten, 3)
            teile.append(B.titel(img, "%.1f s" % (i * 0.2)))
        reihe = B.raster([teile[:5], teile[5:]])
        kopf = np.full((28, reihe.shape[1], 3), 30.0)
        B.text(kopf, "%s - 2 m, 3-fach, alle 0,2 s, Blender-Nachbau, kein Spielbild" % NAMEN[v], 4, 2, 17)
        blatt = np.concatenate([kopf, reihe], 0)
        speichern(blatt, "streifen-%s" % v)
        alle.append(blatt)
    speichern(B.raster([[b] for b in alle]), "blatt-streifen")

    # Videos: je Variante volles Bild aus 2 m; dazu ein Vergleich (oben 2 m, unten 10 m) nebeneinander
    for v in VARIANTEN:
        ffmpeg(bilderfolge("voll_" + v, lambda t, v=v: oben(koernen(zeichnen(szenen[2], v, t)[0]))),
               "bewegung-2m-%s.mp4" % v)

    def vergleich(t):
        zeilen = []
        for d, kasten, faktor in ((2, nah, 4), (10, fern, 8)):
            zeilen.append([B.titel(lupe(oben(koernen(zeichnen(szenen[d], v, t)[0])), kasten, faktor),
                                   "%d m  %s" % (d, NAMEN[v]), 17) for v in VARIANTEN])
        return B.raster(zeilen)

    rahmen = bilderfolge("vergleich", vergleich)
    subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-stream_loop", "2", "-framerate", str(BILDRATE),
                    "-i", os.path.join(rahmen, "%03d.png"), "-c:v", "libx264", "-crf", "14", "-pix_fmt", "yuv420p",
                    "-movflags", "+faststart", os.path.join(HIER, "bewegung-vergleich.mp4")], check=True)
    print("Video: bewegung-vergleich.mp4")

    # Messwerte
    for d, s in szenen.items():
        for v in VARIANTEN:
            m = messen(s, v)
            print("MASS %d m %s: hoch %d..%d (Median %.0f) px, breit %d..%d (Median %.0f) px, Versatz x %+.1f..%+.1f, "
                  "Unterkante ueber Dochtfuss %+.1f..%+.1f px, darunter Kerze %.0f %%, unsichtbar %d von %d, "
                  "geaendert je Posenwechsel %.0f %%"
                  % (d, v, *m["hoch"], *m["breit"], *m["vx"], *m["vy"], m["unterlage"] * 100, m["fehlt"], m["flammen"],
                     m["wechsel"] * 100))
    # Gegenprobe zum Sitz: Anker um 5 Bildpunkte angehoben, dann darf unter der Flamme keine Kerze mehr liegen
    falsch = dict(szenen[2])
    falsch["anker"] = [[(a[0][0], a[0][1] + 5, a[0][2], a[0][3]), a[1], a[2]] for a in szenen[2]["anker"]]
    m = messen(falsch, "B")
    print("GEGENPROBE 2 m B, 5 px zu hoch: Unterkante ueber Dochtfuss %+.1f..%+.1f px, darunter Kerze %.0f %%"
          % (*m["vy"], m["unterlage"] * 100))
    q = vergleich_fackel()
    fa, ke, kz = q["fackel"], q["kerze"], q["kerze_zug"]
    print("RUHE Fackel: 10 Bilder/s, %.0f %% Texel geaendert je Bild, Spitze %.1f cm, Leuchtkraft +-%.0f %%"
          % (fa[0] * 100, fa[1] * F.A_TEXEL * 100, fa[2] * 100))
    for v, texel in VARIANTEN.items():
        print("RUHE Kerze %s: %d Posen/s, %.0f %% geaendert, Spitze %.1f cm (mit Luftzug %.1f cm), Leuchtkraft +-%.0f %%"
              % (v, SPIELPOSEN, ke[0] * 100, ke[1] * texel * 100, kz[1] * texel * 100, ke[2] * 100))


if __name__ == "__main__":
    main()
