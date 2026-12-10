"""Funkenflug: animiert Funken und Glutflocken ueber einem Standbild, als nahtlose Schleife (MP4, WebM, GIF, drei Einzelbilder).

Aufruf (Blender liefert numpy und das PNG-Lesen, nichts weiter noetig):
  blender -b --python funkenflug.py -- --hintergrund bild_ohne_logo.png [--mit-logo bild_mit_logo.png] --aus ordner --name header
        [--richtung links|rechts|auf|ab] [--anzahl 520] [--dauer 6] [--fps 30] [--seed 7] [--tiefen 3]
        [--sperre x0,y0,x1,y1] [--neigung GRAD --schwere 0.6 --kmin 3] [--staerke 1.0] [--auf-ab 5] [--ohne-video] [--frames 0]

- Die Funken sind periodisch: Jedes Teilchen legt in `dauer` Sekunden ein ganzzahliges Vielfaches der Bildbreite (bei auf/ab: der Hoehe) zurueck
  und laeuft ueber den Rand um; Auf und Ab (Sinus) und Flackern haben ganzzahlig viele Perioden. Bild 0 und das (gedachte) Bild N sind gleich.
- --neigung GRAD kippt die Bahn nach unten (nur links/rechts; 0 = wie bisher). Je Schleife sinkt jedes Teilchen um ganze Bildhoehen j (nahtlos);
  --schwere 0..1: nahe Funken sinken staerker. --kmin: Bildbreiten der fernsten Teilchen (je kleiner, desto steiler die kleinste moegliche Neigung).
- --tiefe PFAD (Tiefenkarte aus tools/steam/tiefenkarte.sh, EXR, Rot = Kameraabstand) schaltet auf die 3D-Fassung: Jeder Funke bekommt einen echten Abstand
  z (log-gleichverteilt zwischen --zmin und --zmax, Szeneneinheiten), Groesse, Tempo, Helligkeit und Unschaerfe folgen aus z (Perspektive), und er ist nur
  dort sichtbar, wo er naeher ist als die Szene (weiche Kanten ueber 3x3 Teilproben je Bildpunkt). --form scheibe|partikel (Standard scheibe), --spur, --kern-max: siehe ebene_3d_partikel. --tiefe-ausschnitt x,y,b,h: Ausschnitt des Formats im
  Master (aus pruefung.txt), --hfov: Blickfeld des Masters, --wind: Windtempo in Einheiten/s, --kmin/--kmax: Umlaeufe je Schleife (ganzzahlig),
  --nebel: Daempfung ferner Funken, --zfokus: Abstand, unter dem die Funken unscharf werden. --neigung wirkt wie oben (j ganze Bildhoehen je Schleife).
- Tiefe (ohne --tiefe): ferne Teilchen sind klein, matt, langsam (1 Bildbreite je Schleife); nahe gross, heller, schneller (bis `tiefen` Bildbreiten).
- --mit-logo: das gleiche Bild mit Logo; wo es vom Hintergrund abweicht (Logo), kommt es obenauf, die Funken fliegen dahinter.
- --sperre: Rechteck (Anteile 0..1 der Bildbreite/-hoehe), in dem Funken ausgeblendet werden (z. B. Kopf des Jaegers).
- --boe-schwankung S [--boe-hz 0.25 --boe-seed 5 --boe-form 1.6]: boeiger Wind aus tools/steam/windkurve.py; die Funken fliegen in Boeen
  schneller (Spur laenger), in Flauten langsamer, je Schleife aber denselben Weg (nahtlos). Dieselben Werte an tools/steam/mantel_wind.py geben.
- Runde 9t: alle Schalter aus windkurve.PARAMETER (--wind-art boegen --boegen 5 --bogen-dauer 1.4,4.6 --bogen-hoehe 0.35,1.7 --bogen-schief 0.3
  --bogen-grund 0.45 --wellen 0.25 --boe-seed 14 --gier-grad 15 --nick-grad 5 --richtung-seed 11). gier nimmt waagerechtes Tempo weg (cos),
  nick laesst die Funken periodisch steigen und sinken (Versatz mit Mittel 0, nahtlos); die Spur zeigt in die augenblickliche Flugrichtung.
- --delta ORDNER (braucht --tiefe und --tiefe-ausschnitt): bewegter Hintergrund, z. B. der Mantel im Wind (tools/steam/mantel_szene.py). Der Ordner
  haelt meta.json (Breite der Ansicht, Delta-Fenster) und f000.npy ... (Aenderung gegen die Ruhelage, 0..255); jedes Bild bekommt das auf das Format
  verkleinerte Delta auf den Hintergrund addiert, fehlende Zwischenbilder werden linear (zyklisch) gemischt.
- Ausgabe in <aus>: <name>.mp4 (H.264), <name>.webm (VP9), <name>.gif (kleine Vorschau, halbe Groesse), <name>-anfang/-mitte/-ende.png.
ffmpeg: Umgebungsvariable FFMPEG, sonst PATH, sonst WinGet-Ordner.
"""
import glob
import math
import os
import shutil
import struct
import subprocess
import sys
import zlib

import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import windkurve  # noqa: E402


def argumente():
    a = dict(hintergrund=None, mit_logo=None, aus=None, name="funken", richtung="links", anzahl=520, dauer=6.0, fps=30, seed=7, tiefen=3,
             sperre=None, staerke=1.0, auf_ab=5.0, ohne_video=False, frames=0, neigung=0.0, schwere=0.0, kmin=1,
             tiefe=None, tiefe_ausschnitt=None, delta=None, boe_schwankung=0.0, boe_hz=0.25, boe_seed=5, boe_form=1.6, hfov=80.0, zmin=0.9, zmax=28.0, wind=1.0, kmax=8, nebel=12.0, zfokus=2.6, nahrest=1.0, form="scheibe", spur=1.0, kern_max=4.5)
    arg = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else sys.argv[1:]
    i = 0
    while i < len(arg):
        k = arg[i].lstrip("-").replace("-", "_")
        if k == "ohne_video":
            a[k] = True
            i += 1
            continue
        v = arg[i + 1]
        i += 2
        if k in ("anzahl", "fps", "seed", "tiefen", "frames", "kmin", "kmax", "boe_seed"):
            a[k] = int(v)
        elif k in ("dauer", "staerke", "auf_ab", "neigung", "schwere", "hfov", "zmin", "zmax", "wind", "nebel", "zfokus", "nahrest", "spur", "kern_max", "boe_schwankung", "boe_hz", "boe_form"):
            a[k] = float(v)
        elif k in windkurve.PARAMETER and k not in ("boe_schwankung", "boe_hz", "boe_form", "boe_seed"):
            a[k] = v                                    # Runde 9t: windkurve.parameter() wandelt um
        elif k == "tiefe_ausschnitt":
            a[k] = [int(t) for t in v.split(",")]
        elif k == "sperre":
            a[k] = [float(t) for t in v.split(",")]
        else:
            a[k] = v
    return a


def bild_laden(pfad):
    import bpy
    im = bpy.data.images.load(pfad)
    im.colorspace_settings.name = "Non-Color"          # rohe Anzeigewerte, keine Umrechnung
    w, h = im.size
    px = np.array(im.pixels[:], dtype=np.float32).reshape(h, w, 4)[::-1, :, :3]
    bpy.data.images.remove(im)
    return np.ascontiguousarray(px)


def png_schreiben(pfad, rgb8):
    h, w, _ = rgb8.shape
    roh = b"".join(b"\x00" + rgb8[y].tobytes() for y in range(h))

    def chunk(t, d):
        c = struct.pack(">I", len(d)) + t + d
        return c + struct.pack(">I", zlib.crc32(t + d) & 0xFFFFFFFF)
    with open(pfad, "wb") as f:
        f.write(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 2, 0, 0, 0)) + chunk(b"IDAT", zlib.compress(roh, 6)) + chunk(b"IEND", b""))


def ffmpeg_pfad():
    p = os.environ.get("FFMPEG") or shutil.which("ffmpeg")
    if p:
        return p
    t = glob.glob(os.path.join(os.environ.get("LOCALAPPDATA", ""), "Microsoft", "WinGet", "Packages", "Gyan.FFmpeg*", "*", "bin", "ffmpeg.exe"))
    if t:
        return t[0]
    raise SystemExit("ffmpeg nicht gefunden (Umgebungsvariable FFMPEG setzen)")


def teilchen(a, W, H):
    """Teilchenliste mit festem Seed: je Teilchen alle Parameter der Bahn (Zahlen, keine Zufallsaufrufe pro Bild)."""
    rng = np.random.default_rng(a["seed"])
    n = int(a["anzahl"] * (W * H) / (920.0 * 430.0))
    s = W / 920.0
    z = rng.random(n) ** 1.6                                   # 0 fern .. 1 nah, viele ferne
    gross = z > 0.965
    k = a["kmin"] + np.minimum(a["tiefen"] - 1, (z * a["tiefen"]).astype(int))   # Bildbreiten je Schleife: nah schneller
    # Neigung (nur links/rechts): Das Teilchen sinkt je Schleife um j ganze Bildhoehen, also bleibt die Schleife nahtlos. Die Neigung ist
    # tan(neigung) * (1 + schwere * (2z - 1)): schwere (nahe) Funken sinken staerker. j wird auf ganze Zahlen >= 1 gerundet.
    if a["neigung"] > 0 and a["richtung"] in ("links", "rechts"):
        soll = math.tan(math.radians(a["neigung"])) * (1 + a["schwere"] * (2 * z - 1))
        j = np.maximum(1, np.rint(k * W * np.maximum(soll, 0) / H)).astype(int)
    else:
        j = np.zeros(n, int)
    p = dict(
        n=n, j=j,
        x0=rng.uniform(0, W, n), y0=rng.uniform(0, H, n), z=z, k=k, gross=gross,
        r=np.where(gross, rng.uniform(7, 13, n), 0.7 + 1.5 * z + rng.uniform(0, 0.5, n)) * s,
        b=np.where(gross, rng.uniform(0.05, 0.11, n), (0.35 + 0.65 * z) * rng.uniform(0.6, 1.0, n)),
        funke=rng.random(n) < 0.58,
        m=rng.integers(1, 3, n), ph=rng.random(n), amp=rng.uniform(0.3, 1.0, n) * a["auf_ab"] * s * (0.5 + z),
        m2=rng.integers(2, 5, n), ph2=rng.random(n),
        f=rng.integers(3, 10, n), phf=rng.random(n), tiefe_flackern=np.where(rng.random(n) < 0.55, 0.45, 0.2),
    )
    return p


def sperrfaktor(x, y, W, H, sp):
    if not sp:
        return 1.0
    x0, y0, x1, y1 = sp[0] * W, sp[1] * H, sp[2] * W, sp[3] * H
    rand = 0.04 * W
    dx = max(x0 - x, 0.0, x - x1)
    dy = max(y0 - y, 0.0, y - y1)
    d = math.hypot(dx, dy) / rand
    return float(min(1.0, max(0.0, d)))


def ebene(a, p, t_rel, W, H):
    """Eine Ebene (H, W, 3) additiv fuer die Schleifenzeit t_rel in 0..1 (1 = Ende der Schleife = Anfang)."""
    lay = np.zeros((H, W, 3), np.float32)
    u, _ = weg(a, t_rel)
    rd = {"links": (-1, 0), "rechts": (1, 0), "auf": (0, -1), "ab": (0, 1)}[a["richtung"]]
    s = W / 920.0
    orange = np.array((1.0, 0.47, 0.20), np.float32)
    blass = np.array((0.75, 0.60, 0.67), np.float32) * 0.55
    tw = 2 * math.pi
    for i in range(p["n"]):
        lauf = p["k"][i] * u                              # ganzzahlig viele Umlaeufe -> nahtlos
        schwank = p["amp"][i] * (math.sin(tw * (p["m"][i] * t_rel + p["ph"][i])) + 0.4 * math.sin(tw * (p["m2"][i] * t_rel + p["ph2"][i])))
        if rd[0]:
            x = (p["x0"][i] + rd[0] * lauf * W + 0.0) % W
            y = (p["y0"][i] + p["j"][i] * H * u + schwank) % H
        else:
            x = (p["x0"][i] + schwank) % W
            y = (p["y0"][i] + rd[1] * lauf * H) % H
        fl = 1.0 - p["tiefe_flackern"][i] + p["tiefe_flackern"][i] * (0.5 + 0.5 * math.sin(tw * (p["f"][i] * t_rel + p["phf"][i])))
        if not p["funke"][i]:
            fl = 0.8 + 0.2 * fl
        b = p["b"][i] * fl * a["staerke"] * sperrfaktor(x, y, W, H, a["sperre"])
        if b < 0.004:
            continue
        r = p["r"][i]
        r_eff = max(r, 1.1 * s)
        b = b * (r / r_eff) ** 2 if r < r_eff else b
        farbe = (orange if p["funke"][i] else blass) * b
        R = int(math.ceil(r_eff * 1.7)) + 1
        for ox in (-W, 0, W):                                # Umlauf ueber den Rand
            for oy in (-H, 0, H):
                cx, cy = x + ox, y + oy
                if cx + R < 0 or cx - R >= W or cy + R < 0 or cy - R >= H:
                    continue
                x0_, x1_ = max(0, int(cx) - R), min(W, int(cx) + R + 1)
                y0_, y1_ = max(0, int(cy) - R), min(H, int(cy) + R + 1)
                yy, xx = np.mgrid[y0_:y1_, x0_:x1_].astype(np.float32)
                d = np.hypot(xx - cx, yy - cy) / r_eff
                if p["gross"][i]:
                    m = np.exp(-d * d * 2.2)
                else:
                    m = np.clip(1 - d, 0, 1) ** 1.5 + 0.35 * np.exp(-d * d * 1.5)   # heller Kern mit kleinem Hof
                lay[y0_:y1_, x0_:x1_] += m[..., None] * farbe[None, None, :]
    return lay


ARG_MASTER = [3840]


def tiefenproben(pfad, ausschnitt, W, H):
    """Tiefenkarte -> 9 Teilproben (3x3) je Bildpunkt des Formats, (9, H, W); der Ausschnitt ist x,y,b,h im Master."""
    d = bild_laden(pfad)[..., 0]
    Hm, Wm = d.shape
    ARG_MASTER[0] = Wm
    x, y, b, h = ausschnitt if ausschnitt else (0, 0, Wm, Hm)
    proben = []
    for sy in range(3):
        for sx in range(3):
            xi = np.clip((x + (np.arange(W) + (sx + 0.5) / 3.0) * b / W).astype(int), 0, Wm - 1)
            yi = np.clip((y + (np.arange(H) + (sy + 0.5) / 3.0) * h / H).astype(int), 0, Hm - 1)
            proben.append(d[np.ix_(yi, xi)])
    return np.stack(proben).astype(np.float32)


def teilchen_3d(a, W, H):
    """Teilchen mit echtem Abstand z; Tempo, Groesse und Helligkeit folgen aus z, Umlaeufe k und j (ganzzahlig) machen die Schleife nahtlos."""
    rng = np.random.default_rng(a["seed"])
    n = int(a["anzahl"] * (W * H) / (920.0 * 430.0))
    f_aus = (ARG_MASTER[0] / 2.0 / math.tan(math.radians(a["hfov"]) / 2)) * (W / float((a["tiefe_ausschnitt"] or [0, 0, ARG_MASTER[0], 0])[2]))   # Bildpunkte je Einheit bei z = 1
    u = rng.random(n)
    z = a["zmin"] * (a["zmax"] / a["zmin"]) ** (u ** 1.15)
    wind = a["wind"] * rng.uniform(0.8, 1.2, n)
    k = np.clip(np.rint(wind * f_aus / z * a["dauer"] / W), a["kmin"], a["kmax"]).astype(int)
    soll = math.tan(math.radians(a["neigung"]))
    j = np.maximum(1, np.rint(k * W * soll / H)).astype(int) if a["neigung"] > 0 else np.zeros(n, int)
    rw = rng.uniform(0.009, 0.015, n)
    p = dict(n=n, f=f_aus, z=z, k=k, j=j, x0=rng.uniform(0, W, n), y0=rng.uniform(0, H, n), rw=rw,
             b=rng.uniform(0.6, 1.0, n), funke=rng.random(n) < 0.58,
             m=rng.integers(1, 3, n), ph=rng.random(n), m2=rng.integers(2, 5, n), ph2=rng.random(n),
             f_fl=rng.integers(3, 10, n), phf=rng.random(n), tf=np.where(rng.random(n) < 0.55, 0.45, 0.2))
    if a["nahrest"] < 1.0:                                        # --nahrest: Anteil der Funken naeher als 1,5 * zfokus (grosse, unscharfe Vordergrundfunken), der bleibt
        zufall = np.random.default_rng(a["seed"] + 101).random(n)
        keep = (p["z"] >= 1.5 * a["zfokus"]) | (zufall < a["nahrest"])
        for key in list(p):
            if isinstance(p[key], np.ndarray):
                p[key] = p[key][keep]
        p["n"] = int(keep.sum())
    return p


def ebene_3d(a, p, t_rel, W, H, Ds):
    lay = np.zeros((H, W, 3), np.float32)
    u, _ = weg(a, t_rel)
    V, _, _ = steig(a, t_rel)
    tw = 2 * math.pi
    orange = np.array((1.0, 0.47, 0.20), np.float32)
    blass = np.array((0.75, 0.60, 0.67), np.float32) * 0.55
    for i in range(p["n"]):
        z = float(p["z"][i])
        px = p["f"] / z                                          # Bildpunkte je Einheit in dieser Tiefe
        schwank = 0.004 * a["auf_ab"] * px * (math.sin(tw * (p["m"][i] * t_rel + p["ph"][i])) + 0.4 * math.sin(tw * (p["m2"][i] * t_rel + p["ph2"][i])))
        x = (p["x0"][i] - p["k"][i] * W * u) % W
        y = (p["y0"][i] + p["j"][i] * H * u + schwank - p["k"][i] * W * V) % H
        fl = 1.0 - p["tf"][i] + p["tf"][i] * (0.5 + 0.5 * math.sin(tw * (p["f_fl"][i] * t_rel + p["phf"][i])))
        if not p["funke"][i]:
            fl = 0.8 + 0.2 * fl
        dunst = 0.4 + 0.6 * math.exp(-(z - a["zmin"]) / a["nebel"])              # ferne Funken: vom Nebel gedaempft
        coc = min(1.0, max(0.0, (a["zfokus"] - z) / (0.6 * a["zfokus"])))        # ganz nahe: unscharf
        r = p["rw"][i] * px
        r_eff = max(r, 1.1) * (1 + 1.6 * coc)
        b = p["b"][i] * fl * a["staerke"] * dunst * sperrfaktor(x, y, W, H, a["sperre"])
        if r < r_eff:
            b *= (r / r_eff) ** 2
        b *= 1.0 - 0.45 * coc
        if b < 0.004:
            continue
        farbe = (orange if p["funke"][i] else blass) * b
        R = int(math.ceil(r_eff * 1.7)) + 1
        for ox in (-W, 0, W):
            for oy in (-H, 0, H):
                cx, cy = x + ox, y + oy
                if cx + R < 0 or cx - R >= W or cy + R < 0 or cy - R >= H:
                    continue
                x0_, x1_ = max(0, int(cx) - R), min(W, int(cx) + R + 1)
                y0_, y1_ = max(0, int(cy) - R), min(H, int(cy) + R + 1)
                yy, xx = np.mgrid[y0_:y1_, x0_:x1_].astype(np.float32)
                d = np.hypot(xx - cx, yy - cy) / r_eff
                hart = np.clip(1 - d, 0, 1) ** 1.5 + 0.35 * np.exp(-d * d * 1.5)
                weich = np.exp(-d * d * 2.2)
                m = hart * (1 - coc) + weich * coc
                breite = 0.05 * z + 0.02                                           # weicher Rand der Verdeckung (Tiefenunterschied)
                vis = np.clip((Ds[:, y0_:y1_, x0_:x1_] - z) / breite, 0, 1)
                vis = (vis * vis * (3 - 2 * vis)).mean(axis=0)
                lay[y0_:y1_, x0_:x1_] += (m * vis)[..., None] * farbe[None, None, :]
    return lay


def steig(a, t_rel):
    """Runde 9t: (V, h, v) zur Zeit t_rel. V = senkrechter Versatz in Anteilen des waagerechten Wegs je Schleife (> 0 = nach oben),
    periodisch (Mittel des Steigens abgezogen); h, v = augenblickliches Tempo waagerecht und senkrecht relativ zum mittleren waagerechten Tempo."""
    if a.get("_steig") is None:
        return 0.0, 1.0, 0.0
    V, h, v = a["_steig"]
    return V(t_rel), windkurve.faktor_bei(h, t_rel), windkurve.faktor_bei(v, t_rel)


def weg(a, t_rel):
    """Zurueckgelegter Anteil der Schleife u und Windfaktor zur Zeit t_rel. Ohne Boeen: u = t_rel, Faktor 1. Mit Boeen (windkurve.py,
    Mittel 1): u ist das Integral des Faktors, u(1) = 1 -> jedes Teilchen legt je Schleife denselben Weg zurueck, die Schleife bleibt nahtlos."""
    if a.get("_boe") is None:
        return t_rel, 1.0
    return a["_boe_u"](t_rel), windkurve.faktor_bei(a["_boe"], t_rel)


def ebene_3d_partikel(a, p, t_rel, W, H, Ds):
    """--form partikel: kleiner scharfer weiss-gelber Kern, enger orange-roter Glimmrand, kurze Spur gegen die Flugrichtung; Naehe = etwas groesser,
    laengere Spur, heller (nie unscharf). --kern-max: groesster Kerndurchmesser in Bildpunkten bei 920 px Breite, --spur: Spurlaenge als Faktor.
    Boeen (--boe-schwankung): Weg nach der verzerrten Zeit u, Spur waechst mit dem Faktor (schneller Wind = laengere Spur)."""
    lay = np.zeros((H, W, 3), np.float32)
    u, fak = weg(a, t_rel)
    V, h_rel, v_rel = steig(a, t_rel)
    tw = 2 * math.pi
    kern = np.array((1.0, 0.93, 0.62), np.float32)
    rand = np.array((1.0, 0.36, 0.10), np.float32)
    asche = np.array((0.85, 0.62, 0.62), np.float32)
    skal = W / 920.0
    for i in range(p["n"]):
        z = float(p["z"][i])
        px = p["f"] / z
        schwank = 0.004 * a["auf_ab"] * px * (math.sin(tw * (p["m"][i] * t_rel + p["ph"][i])) + 0.4 * math.sin(tw * (p["m2"][i] * t_rel + p["ph2"][i])))
        x = (p["x0"][i] - p["k"][i] * W * u) % W
        y = (p["y0"][i] + p["j"][i] * H * u + schwank - p["k"][i] * W * V) % H
        flick = 0.2 + 0.5 * ((p["ph2"][i] * 7.3) % 1.0)                          # Formvielfalt: manche flackern stark
        fl = 1.0 - flick + flick * (0.5 + 0.5 * math.sin(tw * (p["f_fl"][i] * t_rel + p["phf"][i])))
        funke = bool(p["funke"][i])
        dunst = 0.4 + 0.6 * math.exp(-(z - a["zmin"]) / a["nebel"])
        nah = min(1.0, a["zmin"] * 2.2 / z)                                       # 0 fern .. 1 ganz nah
        rk = min(a["kern_max"] * skal / 2.0, max(0.55 * skal, p["rw"][i] * px * 0.5))
        vx, vy = -p["k"][i] * W * h_rel, p["j"][i] * H * h_rel - p["k"][i] * W * v_rel   # Flugrichtung jetzt (Bildpunkte je Schleife)
        vl = math.hypot(vx, vy)
        dx, dy = vx / vl, vy / vl
        lang = 0.6 + 1.1 * ((p["ph"][i] * 5.1) % 1.0)                              # laenglich oder kompakt
        L = a["spur"] * rk * (1.5 + 7.0 * nah) * lang * fak
        b = p["b"][i] * fl * a["staerke"] * dunst * (0.8 + 0.5 * nah) * sperrfaktor(x, y, W, H, a["sperre"])
        if not funke:
            b *= 0.55
        if b < 0.01:
            continue
        R = int(math.ceil(L + 3.2 * rk)) + 2
        for ox in (-W, 0, W):
            for oy in (-H, 0, H):
                cx, cy = x + ox, y + oy
                if cx + R < 0 or cx - R >= W or cy + R < 0 or cy - R >= H:
                    continue
                x0_, x1_ = max(0, int(cx) - R), min(W, int(cx) + R + 1)
                y0_, y1_ = max(0, int(cy) - R), min(H, int(cy) + R + 1)
                yy, xx = np.mgrid[y0_:y1_, x0_:x1_].astype(np.float32)
                rx, ry = xx - cx, yy - cy
                t = np.clip(-(rx * dx + ry * dy) / max(L, 1e-3), 0, 1)           # Spur liegt hinter dem Kopf (gegen die Flugrichtung)
                sx, sy = rx + t * L * dx, ry + t * L * dy
                ds2 = sx * sx + sy * sy
                dh2 = rx * rx + ry * ry
                c = np.exp(-dh2 / (rk * rk) * 1.6)                                  # scharfer heisser Kern
                glimm = 0.8 * np.exp(-dh2 / ((rk * 1.9) ** 2) * 1.6)                # enger Glimmrand
                w = rk * 0.75
                spur = 0.75 * (1 - t) ** 1.6 * np.exp(-ds2 / (w * w) * 1.4) * (t > 0)
                if funke:
                    farbe = c[..., None] * kern + (glimm + spur)[..., None] * rand
                else:
                    farbe = (c + 0.5 * glimm + 0.3 * spur)[..., None] * asche
                breite = 0.05 * z + 0.02
                vis = np.clip((Ds[:, y0_:y1_, x0_:x1_] - z) / breite, 0, 1)
                vis = (vis * vis * (3 - 2 * vis)).mean(axis=0)
                lay[y0_:y1_, x0_:x1_] += farbe * (b * vis)[..., None]
    return lay


def delta_quelle(a, W, H):
    """--delta: liefert f(i, n_f) -> Aenderung (H, W, 3) in 0..1 fuer Bild i von n_f, auf das Format verkleinert (linear wie bh.resize_region)."""
    import json
    sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
    import bildhilfe as bh
    with open(os.path.join(a["delta"], "meta.json"), encoding="utf-8") as f:
        meta = json.load(f)
    s = meta["breite"] / float(ARG_MASTER[0])
    x, y, b, h = [v * s for v in a["tiefe_ausschnitt"]]
    bx0, by0, bx1, by1 = meta["delta"]
    mh = bh._area_matrix_range(y, y + h, meta["hoehe"], H)[:, by0:by1]
    mw = bh._area_matrix_range(x, x + b, meta["breite"], W)[:, bx0:bx1]
    da = sorted(int(os.path.basename(q)[1:4]) for q in glob.glob(os.path.join(a["delta"], "f[0-9][0-9][0-9].npy")))
    gesamt = meta["bilder_gesamt"]
    puffer = {}

    def klein(k):
        if k not in puffer:
            d = np.load(os.path.join(a["delta"], "f%03d.npy" % k)).astype(np.float32) / 255.0
            if len(puffer) > 4:
                puffer.clear()
            puffer[k] = np.stack([mh @ d[..., c] @ mw.T for c in range(3)], axis=-1)
        return puffer[k]

    def f(i, n_f):
        t = i * gesamt / float(n_f)
        unten = max([k for k in da if k <= t], default=da[-1] - gesamt)
        oben = min([k for k in da if k > t], default=da[0] + gesamt)
        w = (t - unten) / float(oben - unten)
        return klein(unten % gesamt) * (1 - w) + klein(oben % gesamt) * w if w > 1e-6 else klein(unten % gesamt)
    print("DELTA", a["delta"], len(da), "von", gesamt, "Bildern, Fenster", meta["delta"], flush=True)
    return f


def main():
    a = argumente()
    bg = bild_laden(a["hintergrund"])
    H, W, _ = bg.shape
    maske = None
    mit = None
    if a["mit_logo"]:
        mit = bild_laden(a["mit_logo"])
        diff = np.abs(mit - bg).max(axis=2)
        maske = np.clip(diff * 10.0, 0, 1)[..., None]
    Ds = None
    if a["tiefe"]:
        Ds = tiefenproben(a["tiefe"], a["tiefe_ausschnitt"], W, H)
        p = teilchen_3d(a, W, H)
        print("3D: z", round(float(p["z"].min()), 2), "bis", round(float(p["z"].max()), 1), "k", int(p["k"].min()), "bis", int(p["k"].max()), flush=True)
    else:
        p = teilchen(a, W, H)
    delta = delta_quelle(a, W, H) if a["delta"] else None
    if a["neigung"] > 0 and not a["tiefe"]:
        w_ = np.degrees(np.arctan(p["j"] * H / (p["k"] * float(W))))
        print("NEIGUNG je Teilchen (Grad): fern", round(float(w_[p["z"] < 0.33].mean()), 1), "mittel", round(float(w_[(p["z"] >= 0.33) & (p["z"] < 0.66)].mean()), 1),
              "nah", round(float(w_[p["z"] >= 0.66].mean()), 1), flush=True)
    n_f = int(round(a["dauer"] * a["fps"]))
    if windkurve.aktiv(a):
        wk = windkurve.wind(a["dauer"], n_f, a)
        f = wk["f"]
        g, nk = np.radians(wk["gier"]), np.radians(wk["nick"])
        h = f * np.cos(g) * np.cos(nk)                    # waagerechtes Tempo im Bild (gier dreht etwas Weg auf die Kamera zu)
        v = f * np.sin(nk)                                # senkrechtes Tempo
        hm = h.mean()
        a["_boe"] = f                                     # Spurlaenge
        a["_boe_u"] = windkurve.zeitverzug(h)             # waagerechter Weg: u(1) = 1, nahtlos
        a["_steig"] = (windkurve.zeitverzug_offen((v - v.mean()) / hm), h / hm, (v - v.mean()) / hm)
        print("WINDKURVE Faktor min %.2f max %.2f, gier +-%.1f, nick +-%.1f, Boegen %s" % (f.min(), f.max(), np.abs(wk["gier"]).max(),
              np.abs(wk["nick"]).max(), wk["teile"]), flush=True)
    os.makedirs(a["aus"], exist_ok=True)

    def bild(i):
        lay = (ebene_3d_partikel if a["form"] == "partikel" else ebene_3d)(a, p, i / n_f, W, H, Ds) if Ds is not None else ebene(a, p, i / n_f, W, H)
        hg = np.clip(bg + delta(i, n_f), 0, 1) if delta else bg
        f = np.clip(1 - (1 - hg) * (1 - np.clip(lay, 0, 1)), 0, 1)       # Bildschirm-Mischung: nie ueberbelichtet
        if mit is not None:
            f = f * (1 - maske) + mit * maske
        return (f * 255 + 0.5).astype(np.uint8)

    nach = {0: "anfang", n_f // 2: "mitte", n_f - 1: "ende"}
    proc = None
    if not a["ohne_video"]:
        o = os.path.join(a["aus"], a["name"])
        cmd = [ffmpeg_pfad(), "-y", "-loglevel", "error", "-f", "rawvideo", "-pix_fmt", "rgb24", "-s", f"{W}x{H}", "-r", str(a["fps"]), "-i", "-",
               "-map", "0:v", "-c:v", "libx264", "-preset", "slow", "-crf", "15", "-pix_fmt", "yuv420p", "-colorspace", "bt709", "-color_primaries", "bt709",
               "-color_trc", "bt709", "-movflags", "+faststart", o + ".mp4",
               "-map", "0:v", "-c:v", "libvpx-vp9", "-b:v", "0", "-crf", "28", "-pix_fmt", "yuv420p", "-colorspace", "bt709", "-color_primaries", "bt709",
               "-color_trc", "bt709", "-row-mt", "1", o + ".webm",
               "-map", "0:v", "-vf", f"fps=15,scale={W // 2}:-1:flags=lanczos,split[x][y];[x]palettegen=max_colors=128[pl];[y][pl]paletteuse=dither=bayer:bayer_scale=3",
               o + ".gif"]
        proc = subprocess.Popen(cmd, stdin=subprocess.PIPE)
    frames = n_f if not a["frames"] else min(a["frames"], n_f)
    for i in range(frames):
        fr = bild(i)
        if proc:
            proc.stdin.write(fr.tobytes())
        if i in nach:
            png_schreiben(os.path.join(a["aus"], f"{a['name']}-{nach[i]}.png"), fr)
        if i % 30 == 0:
            print("Bild", i, "von", n_f, flush=True)
    if a["frames"] and (n_f - 1) not in range(frames):
        pass
    if proc:
        proc.stdin.close()
        proc.wait()
    print("FUNKENFLUG_FERTIG", W, H, n_f, "Bilder")


if __name__ == "__main__":
    main()
