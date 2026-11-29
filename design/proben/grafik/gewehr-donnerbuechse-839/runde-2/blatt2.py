"""Bilder zu Runde 2 der Probe Gewehr und Donnerbuechse (Issue #839): neue Griffe.

Liest die sechs glb aus griffe.py (muss vorher gelaufen sein), die beiden gewaehlten Entwuerfe der Runde 1 und die Modelle
des Spiels (Pistole, Stulpe, Pflockarmbrust). Bausteine (Kamera, Durchgaenge, Schrift, Film) kommen aus ../blatt.py.
Schreibt neben das Skript:
    vergleichsblatt-runde-2.png        je Waffe eine Zeile: Runde 1, g1, g2, g3 - gleiche Kamera, gleiche Groesse, mit Massen
    hud-drehlagen-runde-2.png          Bauart A "Kreisel" in 32 x 24: vier Drehlagen, echt und 5-fach
    hud-dreh-runde-2.gif               dasselbe als Film, eine Umdrehung
    messwerte.json                     Schattenriss, HUD-Pixel, Schnittpaare mit der Stulpe
und nach ansichten/:
    <fassung>-<vorn|seite|hinten|schraeg|unten|griff>.png   Blickwinkel je Fassung, ein Massstab (griff: doppelt so nah)
    <fassung>-ich-sicht-854x480.png                         in der Hand (Haltung fuer lange Waffen aus Runde 1)
    massstab-bestand-runde-2.png                            alle Fassungen neben Pistole und Pflockarmbrust (Regel 29)

Aufruf: blender --background --python blatt2.py -- <fotos>
<fotos>: Ordner mit dem Bild loot-shimmer-8m.png des Foto-Skripts (854 x 480); fehlt es, steht die Waffe vor der Nebelfarbe.
Ohne Zufall: zwei Laeufe liefern dieselben Bilder.
"""

import importlib.util
import json
import math
import os
import sys

import numpy as np

sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__))
_spec = importlib.util.spec_from_file_location("blatt", os.path.join(os.path.dirname(HERE), "blatt.py"))
B = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(B)
import bpy  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402
from psx import V, G, FOG_COLOR, setup_render, render_passes  # noqa: E402

WEAPONS = [("gewehr-b", "Gewehr b Dornbuechse", "gewehr-b-dornbuechse.glb", V(0, -0.02, 0.125)),
           ("donner-a", "Donnerbuechse a Glockenmaul", "donner-a-glockenmaul.glb", V(0, -0.015, 0.085))]
VARIANTS = [("r1", "Runde 1: Pistolengriff", None), ("g1", "g1 Kurzgriff", "kurzgriff"), ("g2", "g2 Schaftgriff", "schaftgriff"),
            ("g3", "g3 Kolbenhals", "kolbenhals")]
B.DESIGNS = [(f"{w}-{v}", v, label, f if v == "r1" else f"runde-2/{w}-{v}-{slug}.glb")
             for w, _n, f, _c in WEAPONS for v, label, slug in VARIANTS]
B.KEYS = KEYS = [d[0] for d in B.DESIGNS]
B.OUT = OUT = os.path.join(HERE, "ansichten")
CENTRE = {f"{w}-{v}": c for w, _n, _f, c in WEAPONS for v, _l, _s in VARIANTS}
LABEL = {d[0]: d[2] for d in B.DESIGNS}
REC = ("gewehr-b-g1", "donner-a-g1")                                  # Empfehlung je Waffe (im Blatt golden)
SCALE = 1.8                               # Dateimass = 1,8 x Skriptmass (masse.json steht im Skriptmass)
PANEL, BONE, QUIET, GOLD = B.PANEL, B.BONE, B.QUIET, B.GOLD
W, H = B.W, B.H
STAT = {k: {} for k in KEYS}
VIEWS = dict(B.VIEWS)
VIEWS["unten"] = V(-0.60, -0.55, -0.60)
GRIP_CENTRE = V(0, -0.03, 0.0)


def shot(S, objs, centre, direction, dist=1.0, size=(400, 300)):
    p = B.passes(objs, S.cam, G(centre + direction.normalized() * dist), G(centre), 33, size)
    return np.where(p["cov"][..., None], p["base"] * p["light"], np.array(FOG_COLOR, float)), p["cov"]


# --- Blickwinkel und Massstab --------------------------------------------------------------------------------------------

def step_ansichten(S):
    S.clear()
    for k in KEYS:
        B.place(S.m[k], Matrix())
        for name, d in VIEWS.items():
            img, cov = shot(S, S.m[k], CENTRE[k], d)
            B.save(img, f"{k}-{name}.png")
            if name == "seite":
                STAT[k]["seite_pixel"] = int(cov.sum())
                ys, _xs = np.nonzero(cov)
                STAT[k]["seite_hoehe_pixel"] = int(ys.max() - ys.min() + 1)
        img, _cov = shot(S, S.m[k], GRIP_CENTRE, VIEWS["seite"], dist=0.5)
        B.save(img, f"{k}-griff.png")
        B.place(S.m[k], B.AWAY)
    for w, _n, _f, _c in WEAPONS:
        bare = STAT[f"{w}-g3"]["seite_pixel"]
        for v, _l, _s in VARIANTS:
            s = STAT[f"{w}-{v}"]
            s["griff_anteil"] = round((s["seite_pixel"] - bare) / s["seite_pixel"], 4)
            print(f"BILD {w}-{v}: Schattenriss Seite {s['seite_pixel']} Pixel, {s['seite_hoehe_pixel']} hoch, Anteil des Griffs {s['griff_anteil'] * 100:.1f} %")
    order = ["pistol"] + KEYS[:4] + ["crossbow"] + KEYS[4:]
    names = {"pistol": "Bestand: Pistole", "crossbow": "Bestand: Pflockarmbrust"}
    names.update({f"{w}-{v}": f"{n}, {l}" for w, n, _f, _c in WEAPONS for v, l, _s in VARIANTS})
    objs = []
    for i, k in enumerate(order):
        col, row = i // 5, i % 5
        B.place(S.m[k], Matrix.Translation(G(V(0, 0.60 - row * 0.31, -0.42 + col * 0.84 - 0.10))))
        objs += S.m[k]
    p = B.passes(objs, S.cam, G(V(-4.2, 0.0, 0.0)), G(V(0, 0.0, 0.0)), math.degrees(2 * math.atan(0.8 / 4.2)), (1100, 900))
    img = np.where(p["cov"][..., None], p["base"] * p["light"], np.array(PANEL, float))
    for i, k in enumerate(order):
        col, row = i // 5, i % 5
        B.text(img, f"{names[k]} ({S.tris[k]} Dreiecke)", 30 + col * 560, 14 + int(row * 0.31 * 562.5), BONE, 1)
    B.text(img, "Ein Massstab, Seitenansicht, Schussrichtung nach rechts", 30, 876, QUIET, 2)
    B.save(img, "massstab-bestand-runde-2.png")
    S.clear()


# --- in der Hand --------------------------------------------------------------------------------------------------------

def backdrop():
    for path in (os.path.join(B.FOTOS, "loot-shimmer-8m-854x480", "loot-shimmer-8m.png"), os.path.join(B.FOTOS, "loot-shimmer-8m.png")):
        if os.path.exists(path):
            img = B.read(path)[..., :3]
            if img.shape[:2] == (H, W):
                return img
    print("ICH kein Spielfoto gefunden: Hintergrund ist die Nebelfarbe")
    return np.full((H, W, 3), FOG_COLOR, float)


def step_ich(S):
    S.clear()
    back = backdrop()
    thr = B.thr_of(H, W)
    hp = B.world_points(S.hand)
    print(f"ICH Stulpe im Griff-Raum: x {hp[:, 0].min():.3f}..{hp[:, 0].max():.3f}, y(-vorn) {hp[:, 1].min():.3f}..{hp[:, 1].max():.3f}, "
          f"z(oben) {hp[:, 2].min():.3f}..{hp[:, 2].max():.3f}")
    for k in KEYS:
        B.place(S.m[k], B.held(k, True))
        B.place(S.hand, B.held(k, True))
        p = B.passes(S.m[k] + S.hand, S.cam, G(B.EYE), G(B.EYE + V(0, 0, 1)), B.FOV, (W, H))
        col = B.finish(p["base"] * p["light"] * B.lantern(p["d"]), p["d"], thr)
        B.save(np.where(p["cov"][..., None], col, back), f"{k}-ich-sicht-854x480.png")
        pw = B.passes(S.m[k], S.cam, G(B.EYE), G(B.EYE + V(0, 0, 1)), B.FOV, (W, H))
        n, _pts = B.pierce(S.m[k], S.hand)
        wp = B.world_points(S.m[k])
        inside = wp[(wp[:, 1] > hp[:, 1].min()) & (wp[:, 1] < hp[:, 1].max()) & (wp[:, 2] < hp[:, 2].max())]
        STAT[k]["schnittpaare_stulpe"] = int(n)
        STAT[k]["ich_pixel_waffe"] = int(pw["cov"].sum())
        STAT[k]["griff_unter_stulpenrand_mm"] = round(float(hp[:, 2].max() - wp[:, 2].min()) * 1000, 1)
        print(f"ICH {k}: {n} Schnittpaare Waffe/Stulpe, Waffe allein {STAT[k]['ich_pixel_waffe']} Pixel, "
              f"Unterkante der Waffe {STAT[k]['griff_unter_stulpenrand_mm']} mm unter dem oberen Rand der Stulpe, {len(inside)} Ecken im Stulpenbereich")
        B.place(S.m[k], B.AWAY)
    S.clear()


# --- drehendes Bild im HUD (Bauart A "Kreisel", wie blatt.step_hud) ------------------------------------------------------

TW, TH, SS, COVER = B.TW, B.TH, B.SS, B.COVER
HUD = ["pistol"] + KEYS
SHORT = ["Pistole", "Gew. R1", "Gew. g1", "Gew. g2", "Gew. g3", "Don. R1", "Don. g1", "Don. g2", "Don. g3"]
TILES = {}


def step_hud(S):
    S.clear()
    n = len(HUD)
    norm, fit = {}, {}
    pose = Matrix.Rotation(math.radians(B.TILT), 4, "Y")
    p = math.radians(B.PITCH)
    for k in HUD:
        pts = B.world_points(S.m[k])
        rot = Matrix.Rotation(math.radians(90), 4, "Z")
        q = np.array([(rot @ Vector(v))[:] for v in pts])
        lo, hi = q.min(0), q.max(0)
        size = (hi - lo).max()
        norm[k] = Matrix.Scale(1.0 / size, 4) @ Matrix.Translation(Vector(-(lo + hi) / 2)) @ rot
        co = np.array([(pose @ norm[k] @ Vector(v))[:] for v in pts])
        mx = my = 1e-6
        for a in np.linspace(-math.pi, math.pi, 73):
            X = co[:, 0] * math.cos(a) - co[:, 1] * math.sin(a)
            Y = co[:, 0] * math.sin(a) + co[:, 1] * math.cos(a)
            mx, my = max(mx, np.abs(X).max()), max(my, np.abs(Y * math.sin(p) + co[:, 2] * math.cos(p)).max())
        fit[k] = min(0.47 * B.SLOT / mx, 0.47 * B.SLOT * 0.75 / my)
        if k in STAT:
            STAT[k]["hud_pixel_je_meter"] = round(fit[k] / size * TW / B.SLOT, 1)     # Abbildungsmassstab im Bild
    cam = S.cam
    objs = [o for k in HUD for o in S.m[k]]

    def tiles(angle):
        for i, k in enumerate(HUD):
            B.place(S.m[k], Matrix.Translation(((i - (n - 1) / 2) * B.SLOT, 0, 0)) @ Matrix.Rotation(angle, 4, "Z") @ Matrix.Scale(fit[k], 4) @ pose @ norm[k])
        setup_render(n * TW * SS, TH * SS)
        cam.data.type = "ORTHO"
        cam.data.sensor_fit = "HORIZONTAL"
        cam.data.ortho_scale = n * B.SLOT
        cam.location = (0, -10 * math.cos(p), 10 * math.sin(p))
        cam.rotation_euler = (math.pi / 2 - p, 0, 0)
        r = render_passes("b839hud2", objs)
        rgb = (r["base"][::-1, :, :3] * 255 * r["light"][::-1, :, :1])
        a = (r["base"][::-1, :, 3] > 0.5).astype(float)
        q = rgb.reshape(TH, SS, n * TW, SS, 3).transpose(0, 2, 1, 3, 4).reshape(TH, n * TW, SS * SS, 3)
        qa = a.reshape(TH, SS, n * TW, SS).transpose(0, 2, 1, 3).reshape(TH, n * TW, SS * SS)
        col = np.clip((q * qa[..., None]).sum(2) / np.maximum(qa.sum(2), 1)[..., None] * B.GAIN, 0, 255)
        cov = qa.mean(2) >= COVER
        return [(col[:, i * TW:(i + 1) * TW], cov[:, i * TW:(i + 1) * TW]) for i in range(n)]

    def put(img, tile, x, y, f=1):
        col, cov = B.big(tile[0], f), B.big(tile[1], f)
        reg = img[y:y + TH * f, x:x + TW * f]
        reg[cov] = col[cov]

    names = {"pistol": "Pistole (Bestand)"}
    names.update({f"{w}-{v}": f"{'Gewehr b' if w.startswith('gewehr') else 'Donnerb. a'}, {l}" for w, _n, _f, _c in WEAPONS for v, l, _s in VARIANTS})
    degs = (0, 45, 90, 135)
    still = [tiles(math.radians(d)) for d in degs]
    for i, k in enumerate(HUD):
        TILES[k] = [still[j][i] for j in range(4)]
    Z = 5
    cw, rh, lx, top = TW + 8 + TW * Z + 16, TH * Z + 10, 250, 44
    img = np.full((top + n * rh + 8, lx + 4 * cw, 3), PANEL, float)
    B.text(img, "HUD-Bild Bauart A Kreisel, Runde 2: 32 x 24 echt und 5-fach", 8, 6, BONE, 2)
    for j, d in enumerate(degs):
        B.text(img, f"{d} Grad", lx + j * cw + TW + 8, 28, QUIET, 1)
    for i, k in enumerate(HUD):
        y = top + i * rh
        B.text(img, names[k], 8, y + rh // 2 - 14, GOLD if k in REC else BONE, 1)
        if k in STAT:
            px = [int(still[j][i][1].sum()) for j in range(4)]
            yy, xx = np.nonzero(still[0][i][1])
            STAT[k]["hud_pixel"] = px
            STAT[k]["hud_breite_hoehe_0_grad"] = [int(xx.max() - xx.min() + 1), int(yy.max() - yy.min() + 1)]
            B.text(img, f"{px[0]} Pixel bei 0 Grad, {STAT[k]['hud_pixel_je_meter']:.0f} Pixel je m", 8, y + rh // 2 + 2, QUIET, 1)
            print(f"HUD {k}: Pixel je Drehlage {px}, bei 0 Grad {xx.max() - xx.min() + 1} x {yy.max() - yy.min() + 1}, Massstab {STAT[k]['hud_pixel_je_meter']} Pixel je m")
        for j in range(4):
            put(img, still[j][i], lx + j * cw, y + (rh - TH) // 2)
            put(img, still[j][i], lx + j * cw + TW + 8, y + 5, Z)
    B.save(img, "hud-drehlagen-runde-2.png", HERE)
    frames_n = int(round(B.TURN * B.FPS))
    Z = 4
    cw = TW * Z + 12
    Wf, Hf = 12 + n * cw, 22 + TH + 8 + TH * Z + 30
    Wf, Hf = Wf + Wf % 2, Hf + Hf % 2
    base = np.full((Hf, Wf, 3), PANEL, float)
    B.text(base, "HUD-Bild Bauart A Kreisel, Runde 2 (neue Griffe): 32 x 24 echt und 4-fach, eine Umdrehung in 5,2 s", 8, 4, BONE, 1)
    for i, s in enumerate(SHORT):
        B.text(base, s, 8 + i * cw, Hf - 20, GOLD if HUD[i] in REC else QUIET, 1)

    def film():
        for f in range(frames_n):
            t = tiles(2 * math.pi * f / frames_n)
            img = base.copy()
            for i in range(n):
                put(img, t[i], 8 + i * cw + (TW * Z - TW) // 2, 22)
                put(img, t[i], 8 + i * cw, 22 + TH + 8, Z)
            yield img
    B.gif(film(), Wf, Hf, os.path.join(HERE, "hud-dreh-runde-2.gif"), B.FPS)
    cam.data.type = "PERSP"
    cam.data.sensor_fit = "VERTICAL"
    S.clear()


# --- Vergleichsblatt -----------------------------------------------------------------------------------------------------

def mm(x):
    return f"{x * SCALE * 1000:.0f}"


def lines(key, m, tris):
    v = key.rsplit("-", 1)[1]
    s = STAT[key]
    if v == "g3":
        a = f"kein Griff unter dem Schaft; Hand am Kolbenhals ({m['winkel']:.0f} Grad zum Lauf)"
        b = f"Kolbenhals {mm(m['dicke'][0])} mm hoch, {mm(m['breite'][0])} mm breit"
    elif v == "g2":
        a = f"Stufe: Vorderkante {mm(m['laenge'])} mm, {mm(m['tiefe'])} mm unter dem Schaft, {m['winkel']:.0f} Grad zum Lauf"
        b = f"Schaft an der Stufe {mm(m['dicke'][0])} mm hoch, {mm(m['breite'][0])}-{mm(m['breite'][1])} mm breit"
    else:
        a = f"Griff: {mm(m['laenge'])} mm lang, {mm(m['tiefe'])} mm unter dem Schaft, {m['winkel']:.0f} Grad zum Lauf"
        b = f"Dicke {mm(m['dicke'][0])}-{mm(m['dicke'][1])} mm, Breite {mm(m['breite'][0])}-{mm(m['breite'][1])} mm"
    c = f"Waffe {mm(m['gesamtlaenge'])} x {mm(m['hoehe'])} mm, {tris} Dreiecke, Griff = {s['griff_anteil'] * 100:.0f} % der Seitenflaeche"
    return a, b, c


def step_blatt(S):
    with open(os.path.join(HERE, "masse.json"), encoding="utf-8") as f:
        M = json.load(f)
    cw, gap, lab = 427, 12, 22
    rows = [("Seite, Schussrichtung nach rechts", 300), ("Griff nah (Seite, doppelt so gross)", 300),
            ("in der Hand: Spielbild 854 x 480, rechte untere Haelfte 1:1", 300), ("HUD 32 x 24: vier Drehlagen 3-fach, darunter echte Groesse", 112)]
    head = 92
    block = 30 + head + sum(h + lab + gap for _t, h in rows)
    sheet = np.full((58 + 2 * block + 8, 4 * (cw + gap) + gap, 3), PANEL, float)
    B.text(sheet, "Silver & Ash - Gewehr und Donnerbuechse (Issue 839), Runde 2: neue Griffe", 12, 6, BONE, 2)
    B.text(sheet, "Lauf, Schloss, Schaft und Laenge wie in Runde 1. Alle Bilder einer Zeile: gleiche Kamera, gleiche Groesse. Masse im Spiel (Datei).", 12, 30, QUIET, 1)
    for r_w, (w, wname, _f, _c) in enumerate(WEAPONS):
        y0 = 58 + r_w * block
        B.text(sheet, wname, 12, y0, BONE, 2)
        for c, (v, label, _s) in enumerate(VARIANTS):
            k = f"{w}-{v}"
            x0 = gap + c * (cw + gap)
            rec = k in REC
            B.text(sheet, label + ("  -  Empfehlung" if rec else ""), x0, y0 + 30, GOLD if rec else BONE, 2)
            for i, s in enumerate(lines(k, M[k], S.tris[k])):
                B.text(sheet, s, x0, y0 + 52 + i * 13, QUIET, 1)
            y = y0 + 30 + head
            for r, (title, h) in enumerate(rows):
                B.text(sheet, title, x0, y + 4, QUIET, 1)
                yy = y + lab
                if r == 0:
                    B.paste(sheet, B.read(os.path.join(OUT, f"{k}-seite.png")), x0 + 13, yy)
                elif r == 1:
                    B.paste(sheet, B.read(os.path.join(OUT, f"{k}-griff.png")), x0 + 13, yy)
                elif r == 2:
                    B.paste(sheet, B.read(os.path.join(OUT, f"{k}-ich-sicht-854x480.png"))[180:480, 427:854], x0, yy)
                else:
                    for j in range(4):
                        col, cov = TILES[k][j]
                        reg = sheet[yy:yy + 72, x0 + j * 104:x0 + j * 104 + 96]
                        m3 = B.big(cov, 3)
                        reg[m3] = B.big(col, 3)[m3]
                        reg1 = sheet[yy + 80:yy + 104, x0 + j * 104 + 32:x0 + j * 104 + 64]
                        reg1[cov] = col[cov]
                y += h + lab + gap
    B.save(sheet, "vergleichsblatt-runde-2.png", HERE)


if __name__ == "__main__":
    stage = B.Stage()
    step_ansichten(stage)
    step_ich(stage)
    step_hud(stage)
    step_blatt(stage)
    with open(os.path.join(HERE, "messwerte.json"), "w", encoding="utf-8", newline="\n") as f:
        json.dump(STAT, f, indent=1, sort_keys=True)
