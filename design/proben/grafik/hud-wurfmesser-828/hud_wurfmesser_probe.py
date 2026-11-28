"""Probestueck: HUD-Zeichen der Wurfmesser in zwei Fassungen (Issue #828). Nichts hiervon liegt im Spiel.

Aufruf (Blender dient als Python mit numpy; nichts wird heruntergeladen):
  blender --background --python design/proben/grafik/hud-wurfmesser-828/hud_wurfmesser_probe.py -- <Ordner> zeichen
  blender --background --python design/proben/grafik/hud-wurfmesser-828/hud_wurfmesser_probe.py -- <Ordner> blatt

zeichen: zeichnet die Fassungen a (ein Messer von der Breitseite, schraeg) und b (Faecher aus drei Messern) als einfarbige
  helle Zeichen mit derselben Zeichenflaeche, denselben Farben, demselben Verlauf und demselben Schatten wie icon_club
  (tools/hud/hud_atlas_doppelt.py), schreibt sie in Ruhe und gewaehlt nach zeichen/ neben dieses Skript und legt je Fassung
  eine Kopie des Atlas assets/hud/hud_parts_x2.png nach <Ordner>/atlas-<fassung>/, in der nur die Flaechen von icon_knives
  und icon_knives_active ersetzt sind (gleiche Rechtecke, die Massetabelle bleibt). Diese Kopie dient nur den Spielfotos.
blatt: setzt aus den Spielfotos in <Ordner>/foto/ (siehe LIESMICH.md) und den Zeichen die Bilder dieser Probe zusammen.

Das Spiel zeichnet das HUD immer aus dem doppelten Atlas (AtlasChoice): im Fenster 854 x 480 also in halber Groesse
(29 x 18 Bildpunkte), in 1708 x 960 eins zu eins (58 x 36).
"""
import sys, os, math, importlib.util
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", "..", "..", ".."))
ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
WORK = ARGS[0] if ARGS else os.path.join(HERE, "arbeit")   # zuerst der Ordner: die geladenen Skripte lesen ihn auch
MODE = ARGS[1] if len(ARGS) > 1 else "zeichen"


def _load(name, path):
    spec = importlib.util.spec_from_file_location(name, path)
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


HHM = _load("hud_hoch", os.path.join(REPO, "tools", "hud", "hud_hochaufgeloest.py"))
LB = _load("hud_lebensbalken", os.path.join(REPO, "tools", "hud", "hud_lebensbalken.py"))
HB = HHM.HB


class AD:
    """Aus tools/hud/hud_atlas_doppelt.py uebernommen (das Skript baut beim Laden den ganzen Atlas und laesst sich deshalb
    nicht als Modul laden): Farben und Groesse der Waffen-Zeichen, Zeichenflaeche mit Alpha."""
    WEAPON = ((228, 224, 202), (162, 168, 140))       # Waffe in Ruhe
    WEAPON_ACT = ((246, 242, 224), (198, 202, 168))   # gewaehlte Waffe
    K_ICON = 1.15

    class ACanvas(HHM.Canvas):
        def __init__(self):
            self.img = np.zeros((960, 1708, 4), np.float32)
            self.H, self.W = 960, 1708
            self.hard = True
            self.s = 2.0

        def blend(self, x0, y0, cov, col, alpha=1.0):
            h, w = cov.shape
            xa, ya = max(x0, 0), max(y0, 0)
            xb, yb = min(x0 + w, self.W), min(y0 + h, self.H)
            if xb <= xa or yb <= ya:
                return
            c = cov[ya - y0:yb - y0, xa - x0:xb - x0, None] * alpha
            if isinstance(col, np.ndarray) and col.ndim == 3:
                rgb = col[ya - y0:yb - y0, xa - x0:xb - x0]
            else:
                rgb = np.broadcast_to(HHM.c01(col), (yb - ya, xb - xa, 3))
            col4 = np.concatenate([rgb, np.ones((yb - ya, xb - xa, 1), np.float32)], axis=2)
            reg = self.img[ya:yb, xa:xb]
            self.img[ya:yb, xa:xb] = reg * (1 - c) + col4 * c

    @staticmethod
    def to_rgba8(img):
        a = img[..., 3]
        safe = np.where(a > 0, a, 1.0)[..., None]
        rgb = np.clip(img[..., :3] / safe, 0, 1)
        a8 = np.rint(a * 255).astype(np.uint8)
        out = np.zeros(a.shape + (4,), np.uint8)
        out[..., :3] = np.rint(rgb * 255).astype(np.uint8)
        out[..., 3] = a8
        out[a8 == 0] = 0
        return out

sd_poly, sd_circle, sd_seg, u_ = HB.sd_poly, HB.sd_circle, HB.sd_seg, HB.u_

RECT = (1389, 907, 58, 36)          # Rechteck von icon_club und icon_knives im doppelten Entwurf (Feld 0)
CENTRE = (709, 462)                 # Mitte wie icon_club (Einheiten des Entwurfs 854 x 480)
RADIUS = 10.5 * AD.K_ICON           # Radius wie icon_club
DETAIL = (40, 20, 10)               # dunkle Binnenzeichnung wie bei allen Zeichen
STATES = (("", AD.WEAPON), ("_active", AD.WEAPON_ACT))


# ---------------------------------------------------------------- das Messer "Schwarzruecken" als Umriss
def knife(p0, angle, length, grip=0.30, wide=1.0, ring=True):
    """Ein Messer im Einheitsfeld: Knauf bei p0, Spitze in Richtung angle (Grad, gegen den Uhrzeigersinn, 0 = rechts).
    Liefert (Form, Binnenzeichnung). Laengs u von 0 (Knauf) bis 1 (Spitze), quer v (positiv = Schneide)."""
    a = math.radians(angle)
    dx, dy = math.cos(a), -math.sin(a)
    px_, py_ = -dy, dx
    if px_ * 0 + py_ < 0:           # die Schneide zeigt immer nach unten
        px_, py_ = -px_, -py_

    def P(u, v):
        return (p0[0] + length * (u * dx + v * wide * px_), p0[1] + length * (u * dy + v * wide * py_))

    g0 = 0.10 if ring else 0.0      # Beginn des Griffs
    g1 = g0 + grip                  # Klingenansatz
    blade = sd_poly([P(g1, -0.062), P(0.80, -0.062), P(1.0, 0.0), P(0.86, 0.085), P(0.66, 0.118), P(g1 + 0.04, 0.085),
                     P(g1, 0.045)])
    handle = sd_poly([P(g0 - 0.02, -0.046), P(g1, -0.046), P(g1, 0.046), P(g0 - 0.02, 0.046)])
    forms = [blade, handle]
    if ring:
        outer, inner = sd_circle(*P(0.055, 0.0), 0.085 * length), sd_circle(*P(0.055, 0.0), 0.034 * length)
        forms.append(lambda x, y: np.maximum(outer(x, y), -inner(x, y)))
    bands = []
    n = 3
    for k in range(n):               # Wicklung: dunkle Baender quer ueber den Griff
        u = g0 + grip * (k + 0.62) / n
        bands.append(sd_poly([P(u - 0.022, -0.06), P(u + 0.022, -0.06), P(u + 0.022, 0.06), P(u - 0.022, 0.06)]))
    return u_(*forms), u_(*bands)


def variant_a():
    """Ein Messer von der Breitseite, schraeg: Knauf unten links, Spitze oben rechts."""
    return knife((-1.02, 0.50), 24.5, 2.24)


def variant_b():
    """Faecher aus drei Messern wie in der Hand: die Griffe laufen links zusammen, die Spitzen spreizen nach rechts."""
    pivot = (-1.12, 0.0)
    front, bands = knife(pivot, 0.0, 2.24, grip=0.26, wide=0.9)   # das mittlere Messer liegt vorn, ganz, mit Ring und Wicklung
    behind = [knife((pivot[0] + 0.14, pivot[1]), ang, 2.0, grip=0.24, wide=0.9, ring=False)[0] for ang in (16.0, -16.0)]
    back = u_(*behind)
    cut_back = lambda x, y: np.maximum(back(x, y), 0.085 - front(x, y))  # noqa: E731  Luecke um das vordere Messer
    return u_(front, cut_back), bands


VARIANTS = {"a": variant_a, "b": variant_b}


def draw_icon(key, colours):
    """Das Zeichen im Rechteck von icon_knives (58 x 36, RGBA 8 Bit), gezeichnet wie icon_club."""
    HB.ICON["probe_" + key] = VARIANTS[key]()
    cv = AD.ACanvas()
    cv.icon("probe_" + key, CENTRE[0], CENTRE[1], RADIUS, colours[0], colours[1], detail=DETAIL)
    im = AD.to_rgba8(cv.img)
    x, y, w, h = RECT
    crop = im[y:y + h, x:x + w].copy()
    lost = int(np.count_nonzero(im[..., 3] > 0) - np.count_nonzero(crop[..., 3] > 0))
    if lost:
        raise SystemExit(f"Fassung {key}: {lost} Bildpunkte ausserhalb des Rechtecks")
    return crop


def table():
    import json
    t = json.load(open(os.path.join(REPO, "assets", "hud", "hud_parts_x2.json"), encoding="utf-8"))
    return {p["name"]: p for p in t["parts"]}


def cut(atlas, p):
    return atlas[p["y"]:p["y"] + p["h"], p["x"]:p["x"] + p["w"]].copy()


def build_icons():
    atlas = LB.read_png(os.path.join(REPO, "assets", "hud", "hud_parts_x2.png"))
    parts = table()
    out = os.path.join(HERE, "zeichen")
    os.makedirs(out, exist_ok=True)
    for key in VARIANTS:
        patched = atlas.copy()
        for suffix, colours in STATES:
            icon = draw_icon(key, colours)
            LB.write_png(os.path.join(out, f"icon_knives_{key}{suffix}.png"), icon)
            p = parts["icon_knives" + suffix]
            assert (p["w"], p["h"]) == (RECT[2], RECT[3])
            patched[p["y"]:p["y"] + p["h"], p["x"]:p["x"] + p["w"]] = icon
        folder = os.path.join(WORK, "atlas-" + key)
        os.makedirs(folder, exist_ok=True)
        LB.write_png(os.path.join(folder, "hud_parts_x2.png"), patched)
    for suffix, _ in STATES:         # das heutige Zeichen zum Vergleich
        LB.write_png(os.path.join(out, f"icon_knives_jetzt{suffix}.png"), cut(atlas, parts["icon_knives" + suffix]))
    print("Zeichen geschrieben:", out, flush=True)
    preview(atlas, parts)


def preview(atlas, parts):
    """Arbeitsbild: Keule und beide Fassungen achtfach, oben 1708 (58 x 36), unten 854 (halbe Groesse)."""
    icons = [cut(atlas, parts["icon_club_active"]), cut(atlas, parts["icon_blade_active"])]
    icons += [LB.read_png(os.path.join(HERE, "zeichen", f"icon_knives_{k}{s}.png")) for k in VARIANTS for s in ("_active", "")]
    k = 6
    img = np.zeros((2 * 36 * k + 8, len(icons) * (60 * k + 8), 3), np.uint8); img[...] = (22, 19, 30)
    for i, icon in enumerate(icons):
        tile = np.zeros((36, 60, 4), np.uint8); tile[..., :3] = (22, 19, 30); tile[..., 3] = 255
        over(tile, icon, 1, (36 - icon.shape[0]) // 2 // 2 * 2)
        x = i * (60 * k + 8)
        img[0:36 * k, x:x + 60 * k] = zoom(tile, k)[..., :3]
        img[36 * k + 8:, x:x + 60 * k] = zoom(half(tile), 2 * k)[..., :3]
    LB.write_png(os.path.join(WORK, "vorschau.png"), np.concatenate([img, np.full(img.shape[:2] + (1,), 255, np.uint8)], axis=2))


# ---------------------------------------------------------------- Blaetter aus Spielfotos
PANEL_BG = (30, 27, 38)
TEXT = (216, 210, 192)
DIMTEXT = (150, 148, 140)


def over(dst, src, x, y):
    """RGBA-Bild src ueber das RGB-Bild dst (uint8), Lage x, y."""
    h, w = src.shape[:2]
    a = src[..., 3:4].astype(np.float32) / 255.0
    reg = dst[y:y + h, x:x + w, :3].astype(np.float32)
    dst[y:y + h, x:x + w, :3] = np.rint(reg * (1 - a) + src[..., :3].astype(np.float32) * a).astype(np.uint8)


def zoom(im, k):
    return np.kron(im, np.ones((k, k, 1), im.dtype))


def half(im):
    """Halbe Groesse ohne Glaetten, wie das Spiel den doppelten Atlas im Fenster 854 x 480 zeichnet."""
    return im[0::2, 0::2].copy()


class Sheet:
    def __init__(self, w, h):
        self.cv = HHM.Canvas(np.zeros((h, w, 3), np.float32) + HHM.c01(PANEL_BG), True, 1.0)

    def text(self, s, x, y, cap=14, col=TEXT):
        self.cv.text(s, x, y, cap, col, "l", True)

    def paste(self, im, x, y):
        h, w = im.shape[:2]
        self.cv.img[y:y + h, x:x + w] = im[..., :3].astype(np.float32) / 255.0
        return x + w

    def save(self, path):
        rgb = np.rint(np.clip(self.cv.img, 0, 1) * 255).astype(np.uint8)
        out = np.concatenate([rgb, np.full(rgb.shape[:2] + (1,), 255, np.uint8)], axis=2)
        LB.write_png(path, out)
        print("geschrieben:", path, flush=True)


ROW854 = (670, 434, 184, 46)        # Ausschnitt der Waffenleiste im Fenster 854 x 480
SHIFT = (-18, -8)                   # so viel setzt das Spiel die Leiste gegen die Lage im Atlas (gemessen am Spielfoto)
LABEL = {"jetzt": "JETZT IM SPIEL", "a": "A   EIN MESSER VON DER BREITSEITE", "b": "B   DREI MESSER ALS FAECHER"}


def photo(key, size):
    return LB.read_png(os.path.join(WORK, "foto", f"{key}-{size}.png"))


def crop_row(im, k=1.0):
    x, y, w, h = [int(round(v * k)) for v in ROW854]
    return im[y:y + h, x:x + w].copy()


def composed_row(key, chosen, parts, atlas, bare854):
    """Waffenleiste in 1708 x 960 (Ausschnitt), aus dem Spielfoto ohne HUD und den Teilen des Atlas so zusammengesetzt, wie
    das Spiel sie setzt: Keule, Wurfmesser, Gewehr, Donnerbuechse; gewaehlt sind die Wurfmesser (chosen) oder die Keule."""
    big = zoom(bare854, 2)
    icon = LB.read_png(os.path.join(HERE, "zeichen", f"icon_knives_{key}{'_active' if chosen else ''}.png"))
    slots = (("frame_weapon_0" + ("" if chosen else "_active"), "icon_club" + ("" if chosen else "_active")),
             ("frame_weapon_1" + ("_active" if chosen else ""), None),
             ("frame_weapon_2", "icon_rifle"), ("frame_weapon_3", "icon_blunder"))
    for i, (frame, name) in enumerate(slots):
        f = parts[frame]
        over(big, cut(atlas, f), f["layoutX"] + SHIFT[0], f["layoutY"] + SHIFT[1])
        if name:
            p = parts[name]
            dx = 82 * i if name.startswith("icon_club") else 0
            over(big, cut(atlas, p), p["layoutX"] + dx + SHIFT[0], p["layoutY"] + SHIFT[1])
        else:
            over(big, icon, RECT[0] + 82 * i + SHIFT[0], RECT[1] + SHIFT[1])
    return crop_row(big, 2)


def build_sheets():
    atlas = LB.read_png(os.path.join(REPO, "assets", "hud", "hud_parts_x2.png"))
    parts = table()
    bare = photo("ohne-hud", 854)
    keys = ("jetzt", "a", "b")
    out = HERE
    # ---- Vergleich: je Fassung eine Zeile
    rw, rh = ROW854[2], ROW854[3]
    gap = 20
    x1 = 24
    x2 = x1 + rw + gap
    x3 = x2 + rw + gap
    x4 = x3 + 2 * rw + gap
    W, row_h = x4 + 4 * rw + 24, 4 * rh + 60
    sh = Sheet(W, 76 + row_h * len(keys))
    sh.text("WURFMESSER IM HUD   ISSUE 828   ZWEITES FELD VON LINKS", 24, 26)
    for x, s in ((x1, "854 GEWAEHLT"), (x2, "854 IN RUHE"), (x3, "1708 GEWAEHLT"),
                 (x4, "854 GEWAEHLT, VIERFACH")):
        sh.text(s, x, 58, 14, DIMTEXT)
    for r, key in enumerate(keys):
        y = 76 + r * row_h
        sh.text(LABEL[key], 24, y + 22)
        y += 36
        act854 = crop_row(photo(key, 854))
        rest, act = composed_row(key, False, parts, atlas, bare), composed_row(key, True, parts, atlas, bare)
        # Gegenprobe: das zusammengesetzte Feld der Wurfmesser gegen das Spielfoto (Flaeche des Zeichens, halbe Groesse)
        ix, iy = (RECT[0] + 82 + SHIFT[0] - 2 * ROW854[0] + 1) // 2, (RECT[1] + SHIFT[1] - 2 * ROW854[1] + 1) // 2
        mine, real = half(act)[iy:iy + 18, ix:ix + 29, :3].astype(int), act854[iy:iy + 18, ix:ix + 29, :3].astype(int)
        print(key, "Zeichen zusammengesetzt gegen Spielfoto 854: abweichende Bildpunkte",
              int(np.count_nonzero(np.abs(mine - real).max(axis=2) > 8)), "von", 29 * 18, flush=True)
        sh.paste(act854, x1, y)
        sh.paste(half(rest), x2, y)
        sh.paste(act, x3, y)
        sh.paste(zoom(act854, 4), x4, y)
        LB.write_png(os.path.join(out, f"{key}-854-gewaehlt-4fach.png"), zoom(act854, 4))
        LB.write_png(os.path.join(out, f"{key}-854-ruhe-4fach.png"), zoom(half(rest), 4))
        LB.write_png(os.path.join(out, f"{key}-1708-gewaehlt.png"), act)
        LB.write_png(os.path.join(out, f"{key}-1708-ruhe.png"), rest)
        LB.write_png(os.path.join(out, f"{key}-spiel-854x480.png"), photo(key, 854))
    sh.save(os.path.join(out, "vergleich.png"))
    # ---- alle Waffen-Zeichen nebeneinander: 1708 eins zu eins, darunter 854 achtfach
    names = ["icon_blade", "icon_club", "icon_pistol", "icon_rifle", "icon_blunder", "icon_axe", "icon_whip", "icon_crossbow"]
    icons = [(n[5:].upper(), cut(atlas, parts[n + "_active"])) for n in names]
    for key in ("a", "b"):
        icons.append(("WURFMESSER " + key.upper(), LB.read_png(os.path.join(HERE, "zeichen", f"icon_knives_{key}_active.png"))))
    tw, th, k = 64, 40, 8
    cell_w, cell_h = (tw // 2) * k + 16, th + 8 + (th // 2) * k + 44
    sh = Sheet(24 + 5 * cell_w + 8, 44 + 2 * cell_h)
    sh.text("ALLE WAFFEN-ZEICHEN, GEWAEHLT   OBEN 1708, DARUNTER 854 ACHTFACH", 24, 26)
    for i, (label, icon) in enumerate(icons):
        x, y = 24 + (i % 5) * cell_w, 44 + (i // 5) * cell_h
        tile = np.zeros((th, tw, 4), np.uint8); tile[..., :3] = (22, 19, 30); tile[..., 3] = 255
        over(tile, icon, (tw - icon.shape[1]) // 4 * 2, (th - icon.shape[0]) // 4 * 2)
        sh.paste(tile, x, y)
        sh.paste(zoom(half(tile), k), x, y + th + 8)
        sh.text(label, x, y + th + 8 + (th // 2) * k + 22, 14, DIMTEXT)
    sh.save(os.path.join(out, "alle-waffen-zeichen.png"))


if __name__ == "__main__":
    if MODE == "zeichen":
        build_icons()
    elif MODE == "blatt":
        build_sheets()
    else:
        raise SystemExit("Modus: zeichen oder blatt")
