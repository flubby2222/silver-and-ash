"""Kartenbilder (Issue #1345): Front- oder Seitenansicht eines Stuecks aus seinem Modell, fuer das Bildfenster der Gegenstandskarte.

Aufruf (Blender rendert; nichts wird heruntergeladen):
  blender --background --python tools/models/kartenbild.py -- --out <ordner> [--nur axe,rifle] [--groesse 126x44] [--faktor 1]
      [--modelle assets/models] [--palette assets/palette/hauptpalette.json] [--ss 8] [--tabelle tabelle.json]

Je Stueck ein Tabelleneintrag (TABELLE unten oder --tabelle JSON mit derselben Form):
  name     Dateiname des Bildes: <ordner>/<name>.png
  modell   GLB unter --modelle (ohne Endung)
  ansicht  "seite" (Blick auf die linke Seite, Muendung/Spitze nach rechts), "front" (Blick von vorn) oder "oben"
           (Blick von oben, Spitze nach rechts: zeigt die breite Seite von Stuecken, die in der Seitenansicht nur eine Kante haben)
           oder "frei" mit az (0 = Seite, 90 = von vorn) und el (Grad ueber der Waagerechten)
  umriss   Farbe des Umrisses [r,g,b] (Vorgabe dunkel; hell hebt das Stueck vom dunklen Fenster ab)
  spreizen Kontrast: Helligkeit der Deckung wird auf den Bereich [unten, oben] gestreckt (Vorgabe 1: aus)
  drehung  Drehung des Bildes in der Bildebene in Grad (gegen den Uhrzeiger), damit lange Stuecke das breite Fenster fuellen
  ohne     Namensanfaenge von Teilen, die nicht ins Bild gehoeren (Muendungsfeuer, Hand, Aermel)
  waffe    True: nur Farben der Waffenpalette (assets/palette/waffenpalette.json, Art Bible, Farben, Regel 10) statt der
           Hauptpalette, die kein neutrales Grau hat (Stahl wird dort rosa)
  rahmen   Liste weiterer Modellnamen, deren Ausmasse den Bildausschnitt mitbestimmen (Bildfolgen ohne Wackeln)
  rand     Rand in Bildpunkten (1x), den das Stueck zum Fensterrand frei laesst
  warm     True: warme Bildpunkte bekommen nie eine kalte Palettenfarbe (dunkles Leder nicht Eisenblau)

Ablauf: Workbench-Render (ohne Glaettung) mit festem Licht -> Kasten-Mittel auf Fenstergroesse -> Deckung ab halber Abdeckung
(kein weicher Rand) -> jede Farbe auf die naechste der Hauptpalette (Schluessel "waffe": Waffenpalette) -> ein Pixel dunkler Umriss. Hintergrund durchsichtig.
Fenstergroesse 126 x 44 = Bildfenster der Karte (GearLayout.CardWidth - 2 * (Inset - 2), PictureHeight); --faktor 2 rechnet
doppelt so fein (fuer den x2-Atlas). Zwei Laeufe liefern bitgleiche Dateien.
"""
import os as _os, sys as _sys; _sys.path.append(_os.path.join(_os.path.dirname(_os.path.abspath(__file__)), ".."))
import arbeitsordner  # noqa: E402,F401  temporary files go to tmp/t of this worktree (#1563)
import argparse, json, math, os, sys, tempfile
import numpy as np
import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", ".."))

HELL = (150, 153, 158)  # Umriss aus der Palette (Stein), hebt das Stueck vom dunklen Fenster ab
SPREIZEN = [70, 235]    # Standard-Kontrast, gilt fuer jeden Eintrag ohne eigene Angabe
# Ein Stueck = ein Eintrag; name = Kennung im Code (WeaponKind/ItemKind), damit das Spiel per Name zuordnet.
# Die Pfeilrichtung der Modelle ist +z (Muendung/Spitze); "seite" legt sie nach rechts.
TABELLE = [
    dict(name="SilverBlade", modell="blade_whole", ansicht="oben", drehung=20, waffe=True, hell=.8, spreizen=[40, 225],
         reihen=["Klingensilber", "Waffe Stahl", "Waffe Holz"]),
    dict(name="Pistol", modell="pistol", ansicht="seite", ohne=["flash"]),
    dict(name="Club", modell="club", ansicht="oben", drehung=20, waffe=True, hell=.8, spreizen=[36, 112],
         reihen=["Waffe Stahl", "Waffe Holz"]),
    dict(name="Rifle", modell="rifle", ansicht="seite", ohne=["flash", "muzzle"], waffe=True, hell=.8, spreizen=[40, 205],
         reihen=["Waffe Silber", "Waffe Stahl", "Waffe Holz"]),
    dict(name="Blunderbuss", modell="blunderbuss", ansicht="seite", ohne=["flash", "muzzle"], waffe=True, hell=.8, spreizen=[40, 170],
         reihen=["Waffe Messing", "Waffe Stahl", "Waffe Holz"]),
    dict(name="HuntersAxe", modell="hunters_axe", ansicht="oben", drehung=30, ohne=["flash"], waffe=True, hell=.8, spreizen=[40, 225],
         reihen=["Klingensilber", "Waffe Stahl", "Waffe Holz"]),
    dict(name="Whip", modell="whip_rest", ansicht="oben", waffe=True, hell=1.0, spreizen=[36, 205],
         reihen=["Waffe Silber", "Waffe Holz"]),
    dict(name="StakeCrossbow", modell="stake_crossbow_loaded", ansicht="frei", az=60, el=40, ohne=["flash"], rand=5, waffe=True),
    dict(name="ThrowingKnives", modell="throwing_knife", ansicht="oben", drehung=20, waffe=True, hell=.8, spreizen=[40, 225],
         reihen=["Klingensilber", "Waffe Stahl", "Waffe Holz"]),
    # Gegenstaende (ItemKind), Issue #1345 Teil 2: Modelle assets/models/item_*.glb (Bau: tools/models/gegenstaende_bauen.sh), Sichten = die angenommenen
    dict(name="HuntersBoots", modell="item_hunters_boots", ansicht="frei", az=-18, el=12, hell=.5, spreizen=[30, 150], reihen=["Holz", "Eisen"], warm=True),
    dict(name="IronFlask", modell="item_iron_flask", ansicht="seite", drehung=60),
    dict(name="SilverRosary", modell="item_silver_rosary", ansicht="front", drehung=90),  # haengt im Modell aufrecht (#1588), im breiten Fenster quer
    dict(name="QuickdrawHolster", modell="item_quickdraw_holster", ansicht="frei", az=0, el=0, hell=.5, spreizen=[30, 150], reihen=["Holz", "Eisen"], drehung=55),
    dict(name="BladeParry", modell="item_parry_shield", ansicht="frei", az=85, el=10, hell=.5, spreizen=None, reihen=["Eisen", "Holz", "Messing/Gold"]),
    dict(name="HuntersEye", modell="item_hunters_eye", ansicht="front"),
    dict(name="Leech", modell="item_leech", ansicht="front", hell=.5, spreizen=None, reihen=["Stein", "Blutrot", "Haut/Knochen"]),
    dict(name="AshenHeart", modell="item_ashen_heart", ansicht="front", hell=.5, spreizen=None, reihen=["Stein", "Blutrot", "Messing/Gold"], drehung=35),
    dict(name="RedThread", modell="item_red_thread", ansicht="front", hell=.5, spreizen=None, reihen=["Blutrot", "Holz", "Eisen"]),
]
INK = (16, 11, 20)
WAFFENPALETTE = os.path.join(REPO, "assets", "palette", "waffenpalette.json")


def args():
    a = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", required=True)
    ap.add_argument("--nur", default="")
    ap.add_argument("--groesse", default="126x44")
    ap.add_argument("--faktor", type=int, default=1)
    ap.add_argument("--ss", type=int, default=8)
    ap.add_argument("--modelle", default=os.path.join(REPO, "assets", "models"))
    ap.add_argument("--palette", default=os.path.join(REPO, "assets", "palette", "hauptpalette.json"))
    ap.add_argument("--tabelle", default="")
    ap.add_argument("--hell", type=float, default=0.48, help="Gamma der Aufhellung (kleiner = heller), je Stueck mit \"hell\" ueberschreibbar")
    return ap.parse_args(a)


def palette(pfad, reihen=None):
    """Alle Palettenfarben; mit reihen=[Namen] nur diese Reihen (Eintrag-Schluessel "reihen": haelt z. B. Leder bei Holz-Toenen)."""
    d = json.load(open(pfad, encoding="utf-8"))
    cols = []
    for gruppe in ("grund", "akzent", "reihen"):          # "reihen": Aufbau der Waffenpalette
        for reihe in d.get(gruppe, []):
            if reihen and reihe["name"] not in reihen:
                continue
            cols += [tuple(c) for c in reihe["farben"]]
    return np.array(sorted(set(cols)), np.float32)


def szene(W, H):
    sc = bpy.context.scene
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o)
    sc.render.engine = "BLENDER_WORKBENCH"
    sc.display.render_aa = "OFF"
    sh = sc.display.shading
    sh.light = "STUDIO"; sh.color_type = "TEXTURE"; sh.show_shadows = False; sh.show_cavity = False
    sh.show_object_outline = False; sh.show_specular_highlight = False
    sc.render.film_transparent = True
    sc.view_settings.view_transform = "Standard"; sc.view_settings.look = "None"
    sc.render.image_settings.file_format = "PNG"; sc.render.image_settings.color_mode = "RGBA"
    sc.render.resolution_x, sc.render.resolution_y, sc.render.resolution_percentage = W, H, 100
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam)
    cam.data.type = "ORTHO"; cam.data.clip_start = 0.01; cam.data.clip_end = 50; sc.camera = cam
    return sc, cam


def basis(ansicht, grad, az=0.0, el=0.0):
    """(rechts, oben, blickrichtung) in Blender-Achsen (glTF x,y,z = Blender x,-z,y), Bild um `grad` gedreht."""
    if ansicht == "seite":
        look, up = Vector((1, 0, 0)), Vector((0, 0, 1))     # von glTF -x, glTF +z (Muendung) nach rechts
    elif ansicht == "front":
        look, up = Vector((0, 1, 0)), Vector((0, 0, 1))     # von glTF +z, glTF +x nach rechts
    elif ansicht == "oben":
        look, up = Vector((0, 0, -1)), Vector((1, 0, 0))    # von glTF +y herab, Muendung nach rechts (breite Seite flach liegender Stuecke)
    elif ansicht == "frei":
        a, h = math.radians(az), math.radians(el)           # az 0 = Seite, 90 = von vorn; el = Hoehenwinkel (Blick von oben herab)
        look = -Vector((-math.cos(a) * math.cos(h), -math.sin(a) * math.cos(h), math.sin(h)))
        up = Vector((0, 0, 1))
    else:
        raise SystemExit("ansicht muss seite, front, oben oder frei sein: " + ansicht)
    r = look.cross(up).normalized()
    up = r.cross(look).normalized()
    t = math.radians(grad)
    return r * math.cos(t) - up * math.sin(t), r * math.sin(t) + up * math.cos(t), look


def render_stueck(sc, cam, e, W, H, ss, modelle, tmp):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=os.path.join(modelle, e["modell"] + ".glb"))
    neu = [o for o in bpy.data.objects if o not in before]
    for o in neu:
        if o.type != "MESH" or any(o.name.startswith(p) for p in e.get("ohne", [])):
            o.hide_render = True
    sichtbar = [o for o in neu if o.type == "MESH" and not o.hide_render]
    bpy.context.view_layer.update()
    pts = np.array([tuple(o.matrix_world @ v.co) for o in sichtbar for v in o.data.vertices], np.float64)
    r, u, look = basis(e["ansicht"], e.get("drehung", 0), e.get("az", 0), e.get("el", 0))
    for fremd in e.get("rahmen", []):      # Bildausschnitt aus mehreren Modellen (Bildfolgen ruhig, ohne Wackeln)
        vor = set(bpy.data.objects)
        bpy.ops.import_scene.gltf(filepath=os.path.join(modelle, fremd + ".glb"))
        nn = [o for o in bpy.data.objects if o not in vor]
        bpy.context.view_layer.update()
        pts = np.vstack([pts] + [np.array([tuple(o.matrix_world @ v.co) for v in o.data.vertices], np.float64) for o in nn if o.type == "MESH"])
        for o in nn:
            bpy.data.objects.remove(o, do_unlink=True)
    x, y = pts @ np.array(r), pts @ np.array(u)
    rand = e.get("rand", 3) * ss / ss  # in Bildpunkten (1x) der Fenstergroesse
    px = W - 2 * rand * W / W  # nutzbare Breite in Bildpunkten
    py = H - 2 * rand
    bw, bh = x.max() - x.min(), y.max() - y.min()
    pro_px = max(bw / (W - 2 * rand), bh / (H - 2 * rand))  # Meter je Bildpunkt
    cam.data.ortho_scale = pro_px * W
    cx, cy = (x.max() + x.min()) / 2, (y.max() + y.min()) / 2
    mitte = r * cx + u * cy
    m = Matrix([[r[0], u[0], -look[0]], [r[1], u[1], -look[1]], [r[2], u[2], -look[2]]]).to_4x4()
    cam.matrix_world = m
    cam.location = mitte - look * 5.0
    sc.render.resolution_x, sc.render.resolution_y = W * ss, H * ss
    pfad = os.path.join(tmp, "k.png")
    sc.render.filepath = pfad
    bpy.ops.render.render(write_still=True)
    for o in neu:
        bpy.data.objects.remove(o)
    im = bpy.data.images.load(pfad)
    im.colorspace_settings.name = "Non-Color"; im.alpha_mode = "CHANNEL_PACKED"
    w, h = im.size
    a = np.empty(w * h * 4, np.float32); im.pixels.foreach_get(a)
    bpy.data.images.remove(im)
    return a.reshape(h, w, 4)[::-1].copy()


def verkleinern(a, ss, pal, hell=0.48, umriss=INK, spreizen=None, warm=False):
    h, w = a.shape[0] // ss, a.shape[1] // ss
    b = a.reshape(h, ss, w, ss, 4)
    al = b[..., 3].mean(axis=(1, 3))
    rgb = (b[..., :3] * b[..., 3:4]).sum(axis=(1, 3)) / np.maximum(b[..., 3].sum(axis=(1, 3))[..., None], 1e-6)
    rgb = 255.0 * np.clip(rgb, 0, 1) ** hell  # Aufhellung: das Stueck liegt vor dem dunklen Fenstergrund
    deck = al >= 0.5
    if spreizen and deck.any():  # Kontrast: Helligkeit zwischen 2. und 98. Hundertstel auf [unten, oben] strecken
        lum = rgb @ np.array([0.30, 0.55, 0.15])
        p2, p98 = np.percentile(lum[deck], [2, 98])
        neu = spreizen[0] + np.clip((lum - p2) / max(p98 - p2, 1e-6), 0, 1) * (spreizen[1] - spreizen[0])
        rgb = np.clip(rgb * (neu / np.maximum(lum, 1.0))[..., None], 0, 255)
    d = ((rgb[:, :, None, :] - pal[None, None, :, :]) ** 2 * np.array([0.30, 0.55, 0.15])).sum(-1)
    if warm:  # ein warmes Pixel (Leder, Holz) wird nie zum kalten Eisenblau, nur weil es dunkel ist (#1783)
        d = np.where((rgb[:, :, 0] > rgb[:, :, 2])[..., None] & (pal[:, 2] > pal[:, 0])[None, None, :], np.inf, d)
    q = pal[d.argmin(-1)]
    out = np.zeros((h, w, 4), np.uint8)
    out[deck, :3] = q[deck].astype(np.uint8); out[deck, 3] = 255
    # ein Pixel Umriss (4er-Nachbarschaft) in der dunkelsten Palettenfarbe, nur auf leeren Pixeln
    n = np.zeros_like(deck)
    n[1:, :] |= deck[:-1, :]; n[:-1, :] |= deck[1:, :]; n[:, 1:] |= deck[:, :-1]; n[:, :-1] |= deck[:, 1:]
    rim = n & ~deck
    out[rim, :3] = umriss; out[rim, 3] = 255
    return out


def png_schreiben(pfad, rgba):
    import zlib, struct
    h, w = rgba.shape[:2]
    roh = b"".join(b"\x00" + rgba[y].tobytes() for y in range(h))
    def chunk(t, d):
        c = struct.pack(">I", len(d)) + t + d
        return c + struct.pack(">I", zlib.crc32(t + d) & 0xFFFFFFFF)
    with open(pfad, "wb") as f:
        f.write(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0))
                + chunk(b"IDAT", zlib.compress(roh, 9)) + chunk(b"IEND", b""))


def main():
    A = args()
    tabelle = json.load(open(A.tabelle, encoding="utf-8")) if A.tabelle else TABELLE
    nur = [s for s in A.nur.split(",") if s]
    W0, H0 = (int(v) for v in A.groesse.lower().split("x"))
    W, H = W0 * A.faktor, H0 * A.faktor
    pal = palette(A.palette)
    os.makedirs(A.out, exist_ok=True)
    sc, cam = szene(W, H)
    with tempfile.TemporaryDirectory(prefix="kartenbild") as tmp:   # verschwindet auch bei einem Abbruch (#1442)
        for e in tabelle:
            if nur and e["name"] not in nur:
                continue
            if not os.path.exists(os.path.join(A.modelle, e["modell"] + ".glb")):
                print("kartenbild", e["name"], "uebersprungen: Modell fehlt:", e["modell"])
                continue
            e = dict(e); e["rand"] = e.get("rand", 3) * A.faktor
            roh = render_stueck(sc, cam, e, W, H, A.ss, A.modelle, tmp)
            datei = WAFFENPALETTE if e.get("waffe") else A.palette
            bild = verkleinern(roh, A.ss, palette(datei, e.get("reihen")) if "reihen" in e or e.get("waffe") else pal, e.get("hell", A.hell), tuple(e.get("umriss", HELL)), e.get("spreizen", SPREIZEN), e.get("warm", False))
            png_schreiben(os.path.join(A.out, e["name"] + ".png"), bild)
            print("kartenbild", e["name"], bild.shape[1], "x", bild.shape[0], "Farben", len({tuple(p) for p in bild.reshape(-1, 4)}))


main()
