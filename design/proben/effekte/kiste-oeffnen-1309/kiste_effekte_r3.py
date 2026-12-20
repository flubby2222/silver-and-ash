"""Runde 3 zu Issue #1309: die farbige Leuchtflaeche der Kistenoeffnung bekommt eine leichte, dauerhafte Bewegung.

Aufbau: laedt `kiste_effekte_r2.py` (Runde 2: Licht, Strahlen, Funken, Ringe, Tropfen, Kamera, Schrift) und ersetzt nur
  - die Truhe (modelle_r4/kiste_h2_platte_futter.glb: hohl, mit Knoten `glow` am Boden innen; die Flaeche ist der Inhalt der Truhe) und
  - die Leuchtflaeche: statt des Vierecks oben in der Oeffnung wird der Knoten `glow` gezeichnet, getoent in der Stufenfarbe.
Alles andere bleibt wie Runde 2.

Zwei Varianten der Bewegung (nur die Rasterung der Flaeche aendert sich, Farben bleiben Hauptpalette):
  schimmern  eine langsame Welle laeuft ueber die Flaeche; das Punktmuster wabert (hell / Hauptfarbe / dunkel)
  atmen      die ganze Flaeche wird gleichmaessig dichter und lichter, zur Mitte hin staerker
Vampiric hat schon den Herzschlag im Raum: dort folgt die Flaeche dem Herzschlag, statt eine zweite Bewegung daneben zu legen.

Aufruf (Blender-Python mit NumPy, ohne bpy):  python kiste_effekte_r3.py frames schimmern|atmen   (je Variante, parallel moeglich)
                                              python kiste_effekte_r3.py bauen                       (GIFs, Uebersicht, Messwerte)
"""
import importlib.util
import json
import math
import os
import sys

import numpy as np

_HERE = os.path.dirname(os.path.abspath(__file__))
_sp = importlib.util.spec_from_file_location("kiste_r2", os.path.join(_HERE, "kiste_effekte_r2.py"))
R = importlib.util.module_from_spec(_sp)
_sp.loader.exec_module(R)
globals().update({k: v for k, v in vars(R).items() if not k.startswith("__")})
HERE = _HERE

R.KISTE_R2 = os.environ.get("KISTE_GLB", r"D:\Game\.claude\worktrees\grafik-1307\design\proben\grafik\kistenmodell-1307\modelle_r4\kiste_h2_platte_futter.glb")
R._assets = None

VARIANTS = ["schimmern", "atmen"]
# Stufe 1..4: Staerke der Bewegung (Anteil an der Dichte) und Periode in Sekunden; Vampiric: Herzschlag
AMP = {"common": 0.10, "rare": 0.12, "epic": 0.14, "legendary": 0.17, "vampiric": 0.12}
PER_SCH = {"common": 3.2, "rare": 2.8, "epic": 2.4, "legendary": 2.0}
PER_ATM = {"common": 3.4, "rare": 3.0, "epic": 2.6, "legendary": 2.2}
GLOW_Y = 0.126
PFX = os.environ.get("R3_PREFIX", "r3_")   # r3h_ = Vorschlag mit hoeher gefuellter Flaeche
GLOW_LIFT = float(os.environ.get("GLOW_LIFT", "0"))   # nur fuer den Vorschlag 'hoeher gefuellt'; Standard 0 = Modell unveraendert
FPS = 12
T_GIF = 5.0


def beat_of(tier, t):
    ph = (t / 1.2) % 1.0
    return 1 + tier["pulse"] * (math.exp(-((ph - 0.08) / 0.05) ** 2) + 0.7 * math.exp(-((ph - 0.30) / 0.06) ** 2))


def glow_density(tier, variant, t, lx, lz, base):
    """Dichte (0..1) der hellen Punkte auf der Leuchtflaeche; Bayer-Schwelle entscheidet je Bildpunkt."""
    a = AMP[tier["key"]]
    vamp = tier["key"] == "vampiric"
    if vamp:
        pn = (beat_of(tier, t) - 1) / (tier["pulse"] * 1.7)
    if variant == "schimmern":
        if vamp:
            wave = np.sin(2 * math.pi * ((lx * 2.0 + lz * 2.6) - t / 2.4))
            return base * (0.74 + 0.10 * pn) + a * 0.7 * wave
        wave = np.sin(2 * math.pi * ((lx * 2.0 + lz * 2.6) - t / PER_SCH[tier["key"]]))
        return base * 0.84 + a * wave
    mid = 1 - np.clip(np.hypot(lx / 0.30, lz / 0.19), 0, 1)
    if vamp:
        return base * (0.62 + 0.30 * pn) + 0.10 * mid
    br = math.sin(2 * math.pi * t / PER_ATM[tier["key"]])
    return base * (0.80 + a * br) + 0.08 * mid * (0.5 + 0.5 * br)


def render_light3(cam, tier, t, variant, fx=True, stats=None, glow_only=False, glow_prev=None, t_switch=0.6, keep_open=False, no_item=False):
    """glow_prev: Stufe, deren Farbe die Flaeche bis t_switch zeigt (bisher erreichte Stufe); keep_open: Deckel bleibt offen (Stufenfolge)."""
    (chest, ctex), (item, itex) = assets()
    D = tier["D"]
    build = smooth(t / D) if fx else 0.0
    opened = 1.0 if keep_open else smooth((t - 0.1) / 0.5)
    beat = beat_of(tier, t) if (tier["beat"] and fx) else 1.0
    flick = 1 + 0.08 * math.sin(2 * math.pi * t * 7.0) * build if (tier["ring"] and not tier["beat"] and fx) else 1.0
    S = tier["S"] * (0.12 + 0.88 * build) * opened * beat * flick if fx else 0.0
    dim = 1 - (1 - tier["dim_end"]) * build * opened if fx else 1.0
    lpos = OPENING + np.array([0, 0.25, 0.0])
    lenv = make_light(tier, lpos, S, ENV_GAIN, dim)
    lwood = make_light(tier, lpos, S, WOOD_GAIN, dim)
    col, zb, Pw, floor = background(cam, -3.4, lenv)
    zb = zb.copy()
    if tier["ring"] and fx and t > 0.3 and not glow_only:
        dd = np.hypot(Pw[..., 0] - CHEST_C[0], Pw[..., 2] - CHEST_C[2])
        for k in range(tier["ring"]):
            ph = ((t - 0.3) / 1.1 + k / tier["ring"]) % 1.0
            r = (1.5 - ph * 1.05) if tier["beat"] else (0.45 + ph * 1.05)
            on = floor & (np.abs(dd - r) < 0.035 + 0.02 * (1 - ph)) & ((1 - ph) * build > cam.thr * 0.9)
            col[on] = tier["bright"] if ph < 0.5 else tier["main"]
    for nm in ("base", "lid", "lock"):
        part = chest[nm]
        V = part["P"] + part["T"]
        if nm == "lid":
            V = rot_x(V, (math.radians(LID_DEG) if keep_open else lid_angle(t)), part["T"])
        raster(cam, col, zb, V + CHEST_C, part["UV"], part["I"], ctex, lwood)
    # Leuchtflaeche: Knoten `glow` am Boden innen, Maske ueber den Tiefenpuffer (Kistenwand und Deckel verdecken)
    gmask = np.zeros(zb.shape, bool)
    if fx and opened > 0.05:
        gp = chest["glow"]
        scr = np.zeros_like(col)
        raster(cam, scr, zb, gp["P"] + gp["T"] + CHEST_C + np.array([0, GLOW_LIFT, 0]), gp["UV"], gp["I"], ctex, lwood, flat=np.array([255.0, 255.0, 255.0]))
        gmask = scr[..., 0] > 0
        d = cam.rays()
        with np.errstate(divide="ignore", invalid="ignore"):
            tt = (CHEST_C[1] + GLOW_Y + GLOW_LIFT - cam.eye[1]) / d[..., 1]
        Pg = cam.eye + d * tt[..., None]
        lx, lz = Pg[..., 0] - CHEST_C[0], Pg[..., 2] - CHEST_C[2]
        gt = glow_prev if (glow_prev is not None and t < t_switch) else tier
        base = (0.80 + 0.18 * build) * opened      # koerperhaft: von Anfang an dicht, die Stufenfarbe ist der Inhalt
        dens = glow_density(gt, variant, t, np.nan_to_num(lx), np.nan_to_num(lz), base)
        lvl = dens - cam.thr
        gcol = np.where((lvl > 0)[..., None], gt["bright"], np.where((lvl > -0.30)[..., None], gt["main"], gt["dark"]))
        # Koerper: unterste Randzeile dunkel (Vorderkante im Schatten der Wand), oberste hell (Hinterkante im Schein)
        below = np.zeros_like(gmask); below[:-1] = gmask[1:]
        above = np.zeros_like(gmask); above[1:] = gmask[:-1]
        gcol = np.where((gmask & ~below)[..., None], gt["dark"], np.where((gmask & ~above)[..., None], gt["bright"], gcol))
        col[gmask] = gcol[gmask]
    if glow_only:
        if stats is not None:
            stats.update(gmask=gmask)
        return quantize(col, cam)
    bstats = {"beam_px": 0}
    if fx and tier["beams"] and opened > 0.3:
        draw_beams(cam, col, zb, tier, t, build, opened, bstats)
    cen, spin, rise = item_pose(tier, t)
    if t > 0.55 * D and not no_item:
        parts = item_world(item, cen, spin, math.radians(35), 1.7)
        k = round((1 - math.cos(2 * math.pi * t / 1.73)) / 2 * 7) / 7
        glow = (0.20 + 0.50 * k) * (0.35 + 0.65 * build) if fx else 0.0

        def emi(P, rgb):
            return rgb * (1 - glow) + tier["main"] * glow
        for nm, p in parts.items():
            raster(cam, col, zb, p, item[nm]["UV"], item[nm]["I"], itex, lwood, emissive=emi, ymin=0.30)
    nsp = 0
    if fx and tier["sparks"]:
        rng = np.random.default_rng(1309 + tier["sparks"])
        sp = rng.uniform(0, 1, (tier["sparks"], 6))
        for j in range(tier["sparks"]):
            life = 1.1 + 0.5 * sp[j, 0]
            age = ((t - 0.3 * D) * 0.9 + sp[j, 1] * life) % life
            if t < 0.35 * D or sp[j, 2] > build:
                continue
            f = age / life
            if f > 0.9 and (j % 2):
                continue
            x = OPENING[0] + (sp[j, 3] - 0.5) * 0.7 + (sp[j, 4] - 0.5) * 0.25 * f
            z = OPENING[2] + (sp[j, 5] - 0.5) * 0.4
            y = OPENING[1] + 0.05 + (0.55 + 0.5 * sp[j, 0]) * age - 0.15 * age * age
            px_, py_, zz = cam.to_screen(np.array([[x, y, z]]))
            size = tier["spx"]
            c = tier["bright"] if f < 0.4 else (tier["main"] if f < 0.75 else tier["dark"])
            x0, y0 = int(round(px_[0] - size / 2)), int(round(py_[0] - size / 2))
            xa, xb, ya, yb = max(x0, 0), min(x0 + size, cam.W), max(y0, 0), min(y0 + size, cam.H)
            if xb > xa and yb > ya:
                cx_, cy_ = min(max(int(px_[0]), 0), cam.W - 1), min(max(int(py_[0]), 0), cam.H - 1)
                if zb[cy_, cx_] > zz[0] - 0.02:
                    col[ya:yb, xa:xb] = c
                    nsp += 1
    if fx and tier["drops"] and build > 0.6 and t > 0.55 * D:
        for j in range(tier["drops"]):
            ph = (t * 0.8 + j / tier["drops"]) % 1.0
            x = cen[0] + (j - (tier["drops"] - 1) / 2) * 0.05
            y = cen[1] - 0.12 - ph * (cen[1] - 0.5 - 0.12)
            px_, py_, _ = cam.to_screen(np.array([[x, y, -1.8 + 0.05 * (j % 2)]]))
            x0, y0 = int(round(px_[0] - 1)), int(round(py_[0] - 1))
            if 0 <= x0 < cam.W - 3 and 0 <= y0 < cam.H - 5:
                col[y0:y0 + 5, x0:x0 + 3] = tier["ramp"][3]
                nsp += 1
    if stats is not None:
        stats.update(gmask=gmask, beam_px=bstats["beam_px"], sparks_drawn=nsp)
    return quantize(col, cam)


def make_cam():
    return Cam([0, 1.6, 0], [0, 0.88, -1.8], 230, 270)


def cmd_frames(variant):
    """Alle Bilder einer Variante (GIF-Takt) und die Messreihe der Flaeche (nur Kiste, ohne Stueck) je Stufe."""
    cam = make_cam()
    n = int(T_GIF * FPS)
    lum = lambda a: (np.asarray(a, float) * LUMA).sum(-1)
    out = {}
    meas = {}
    for tier in TIERS:
        fr = np.stack([render_light3(cam, tier, i / FPS, variant).astype(np.uint8) for i in range(n)])
        out["f_" + tier["key"]] = fr
        # Messreihe: Beharrungszustand ab D + 0.3 s, 10 s lang (ohne Stueck, damit nichts die Flaeche verdeckt)
        t0 = tier["D"] + 0.3
        ts = [t0 + i / FPS for i in range(int(10 * FPS))]
        ser, chg, st = [], [], {}
        prev = None
        stack = []
        m0 = None
        for t in ts:
            img = render_light3(cam, tier, t, variant, True, st, glow_only=True)
            m = st["gmask"]
            ser.append(float(lum(img[m]).mean()))
            if m0 is None:
                m0 = m.copy()
            if (m == m0).all():
                stack.append(lum(img[m0]))
            if prev is not None:
                if (prev[1] == m).all():
                    chg.append(float((np.abs(lum(img) - prev[0])[m] > 6).sum() / max(m.sum(), 1)))
            prev = (lum(img), m)
        meas[tier["key"]] = dict(serie=ser, wechselnd=chg, glow_px=int(st["gmask"].sum()), pixstd=float(np.std(np.array(stack), axis=0).mean()) if stack else None)
        print(variant, tier["name"], "min/max", round(min(ser), 1), round(max(ser), 1), "px", int(st["gmask"].sum()), flush=True)
    np.savez_compressed(os.path.join(SCR, f"r3_{variant}.npz"), **out)
    with open(os.path.join(SCR, f"r3_{variant}_meas.json"), "w") as fh:
        json.dump(meas, fh)


def period_of(ser):
    s = np.array(ser) - np.mean(ser)
    if np.allclose(s, 0):
        return None
    pad = 8192
    f = np.abs(np.fft.rfft(s * np.hanning(len(s)), pad))
    fr = np.fft.rfftfreq(pad, 1 / FPS)
    f[fr < 0.15] = 0
    return round(float(1 / fr[int(np.argmax(f))]), 2)


SCR = os.environ.get("R3_SCRATCH", os.path.join(os.environ.get("TEMP", "."), "r3"))
os.makedirs(SCR, exist_ok=True)


def crop_box(cam):
    st = {}
    render_light3(cam, TIERS[3], 3.4, "atmen", True, st, glow_only=True)
    ys, xs = np.nonzero(st["gmask"])
    return max(ys.min() - 14, 0), min(ys.max() + 14, cam.H), max(xs.min() - 22, 0), min(xs.max() + 22, cam.W), int(st["gmask"].sum())


SEQ = [("common", 1.6, None), ("rare", 1.8, "common"), ("epic", 2.2, "rare")]


def cmd_folge():
    """Stufenfolge an derselben Kiste: Common, dann Rare, dann Epic; vor dem Schlag zeigt die Flaeche die bisher erreichte Stufe."""
    cam = make_cam()
    W, H = cam.W, cam.H
    byk = {t["key"]: t for t in TIERS}
    head = 14
    gif = []
    nseg = [int(d * FPS) for _, d, _ in SEQ]
    for i in range(sum(nseg)):
        k = 0
        j = i
        while j >= nseg[k]:
            j -= nseg[k]
            k += 1
        key, _, prev = SEQ[k]
        t = j / FPS
        row = np.tile(BG, (H + head, 2 * (W + 2) + 2, 1))
        for vi, v in enumerate(VARIANTS):
            img = render_light3(cam, byk[key], t, v, True, None, glow_prev=byk[prev] if prev else None, t_switch=0.6, keep_open=True, no_item=True)
            x = 2 + vi * (W + 2)
            row[head:, x:x + W] = img
            label(row, f"{v} {byk[key]['name']} T={t:.2f}", 4, x + 2, 1, byk[key]["bright"])
        gif.append(np.rint(row).astype(np.uint8))
    p = os.path.join(HERE, PFX + "stufenfolge-common-rare-epic.gif")
    F.save_gif(gif, p, 100 // FPS)
    print("GIF", p, os.path.getsize(p) // 1024, "KB", flush=True)
    cells = []
    t0 = 0
    for k, (key, d, prev) in enumerate(SEQ):
        for dt in (0.3, 0.9, 1.4):
            cells.append(gif[t0 + int(dt * FPS)])
        t0 += nseg[k]
    F.save_png(np.concatenate([np.concatenate(cells[:3], 1), np.concatenate(cells[3:6], 1), np.concatenate(cells[6:], 1)], 0), os.path.join(HERE, PFX + "stufenfolge-streifen.png"))


def cmd_bauen():
    cam = make_cam()
    W, H = cam.W, cam.H
    head = 14
    frames = {v: {t["key"]: np.load(os.path.join(SCR, f"r3_{v}.npz"))["f_" + t["key"]] for t in TIERS} for v in VARIANTS}
    meas = {v: json.load(open(os.path.join(SCR, f"r3_{v}_meas.json"))) for v in VARIANTS}
    n = int(T_GIF * FPS)
    res = {"fps": FPS, "messfenster_s": 10, "varianten": {}}
    for v in VARIANTS:
        gif = []
        for i in range(n):
            row = np.tile(BG, (H + head, 5 * (W + 2) + 2, 1))
            for ti, tier in enumerate(TIERS):
                x = 2 + ti * (W + 2)
                row[head:, x:x + W] = frames[v][tier["key"]][i]
                label(row, f"{ti + 1} {tier['name']} {v}", 4, x + 2, 1, tier["bright"])
            gif.append(np.rint(row).astype(np.uint8))
        p = os.path.join(HERE, PFX + f"stufenlicht-{v}.gif")
        F.save_gif(gif, p, 100 // FPS)
        res["varianten"][v] = {"gif_kb": os.path.getsize(p) // 1024}
        for tier in TIERS:
            m = meas[v][tier["key"]]
            ser = m["serie"]
            res["varianten"][v][tier["key"]] = dict(
                helligkeit_min=round(min(ser), 1), helligkeit_max=round(max(ser), 1), helligkeit_mittel=round(float(np.mean(ser)), 1),
                schwankung_prozent=round((max(ser) - min(ser)) / max(np.mean(ser), 1e-6) * 100, 1),
                periode_s=period_of(ser), flaeche_px=m["glow_px"],
                streuung_je_bildpunkt=round(m["pixstd"], 1) if m.get("pixstd") is not None else None,
                bildpunkte_je_bildpaar_wechselnd_prozent=round(float(np.mean(m["wechselnd"])) * 100, 1) if m["wechselnd"] else None)
    # Sichtbarkeit der Flaeche aus Spielhoehe bei Deckel 65 Grad
    (chest, ctex), _ = assets()
    gp = chest["glow"]
    unocc = np.full((H, W), 1e9)
    scr = np.zeros((H, W, 3))
    raster(cam, scr, unocc, gp["P"] + gp["T"] + CHEST_C, gp["UV"], gp["I"], ctex, lambda P, N, l: l, flat=np.array([255.0, 255.0, 255.0]))
    full_px = int((scr[..., 0] > 0).sum())
    vis = {}
    for tier in TIERS:
        st = {}
        render_light3(cam, tier, tier["D"] + 0.9, "atmen", True, st, glow_only=True)
        vis[tier["key"]] = round(int(st["gmask"].sum()) / full_px * 100, 1)
    res["sichtbarkeit"] = dict(flaeche_ohne_verdeckung_px=full_px, sichtbar_anteil_prozent=vis,
                               flaeche_anteil_am_bild_prozent=round(full_px / (W * H) * 100, 2),
                               kamera="Augenhoehe 1,6 m, Abstand 1,8 m, Deckel 65 Grad")
    # Uebersicht: je Variante und Stufe sechs Ausschnitte der Flaeche im Beharrungszustand (zeigt die Bewegung)
    y0, y1, x0, x1, _ = crop_box(cam)
    ch, cw = y1 - y0, x1 - x0
    rows = []
    for v in VARIANTS:
        for ti, tier in enumerate(TIERS):
            times = [tier["D"] + 0.2 + k * 0.45 for k in range(6)]
            r = np.tile(BG, (ch + 14, len(times) * (cw + 2) + 2, 1))
            for k, tm in enumerate(times):
                i = min(int(round(tm * FPS)), n - 1)
                r[14:, 2 + k * (cw + 2):2 + k * (cw + 2) + cw] = frames[v][tier["key"]][i][y0:y1, x0:x1]
                label(r, f"{v} {tier['name']} T={i / FPS:.2f}", 4, 4 + k * (cw + 2), 1, INK)
            rows.append(r)
    F.save_png(np.concatenate(rows, 0), os.path.join(HERE, PFX + "uebersicht.png"))
    # Vergleich Runde 2 (eingecheckt) gegen Runde 3, Endzustand
    r2img = F.load_png_rgb(os.path.join(HERE, "r2_stufenlicht-schwebend.png")).astype(float)
    wtot = r2img.shape[1]
    parts = []
    ban = lambda s: (lambda b: (label(b, s, 3, 4, 2, INK), b)[1])(np.tile(BG, (14, wtot, 1)))
    parts += [ban("RUNDE 2 (TRUHE VOLL, FLAECHE OBEN IN DER OEFFNUNG, STARR)"), r2img]
    for v in VARIANTS:
        fin = np.tile(BG, (H + head, wtot, 1))
        for ti, tier in enumerate(TIERS):
            i = min(int(round((tier["D"] + 0.9) * FPS)), n - 1)
            fin[head:, 2 + ti * (W + 2):2 + ti * (W + 2) + W] = frames[v][tier["key"]][i]
            label(fin, f"{ti + 1} {tier['name']}  SCHWEBEND", 4, 4 + ti * (W + 2), 1, INK)
        parts += [ban(f"RUNDE 3 {v.upper()} (TRUHE HOHL, FLAECHE AM BODEN, GETOENT)"), fin]
    F.save_png(np.concatenate(parts, 0), os.path.join(HERE, PFX + "vergleich-runde2-runde3.png"))
    with open(os.path.join(HERE, PFX + "messwerte.json"), "w", encoding="utf8") as fh:
        json.dump(res, fh, indent=1, ensure_ascii=False)
    print(json.dumps(res["sichtbarkeit"]))
    for v in VARIANTS:
        print(v, res["varianten"][v]["gif_kb"], "KB")


if __name__ == "__main__":
    if sys.argv[1] == "frames":
        cmd_frames(sys.argv[2])
    elif sys.argv[1] == "test":
        cam = make_cam()
        v = sys.argv[2]
        imgs = [render_light3(cam, TIERS[i], TIERS[i]["D"] + 0.9, v).astype(np.uint8) for i in (0, 3, 4)]
        F.save_png(np.concatenate(imgs, 1), sys.argv[3])
    elif sys.argv[1] == "folge":
        cmd_folge()
    else:
        cmd_bauen()
