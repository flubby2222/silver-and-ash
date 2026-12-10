"""Bausteine der Nachbearbeitung fuer Key-Art (nur numpy, laeuft unter Blender-Python): Lichtsaum, Lichtstrahlen,
Farbstimmung, Vignette, Asche und Funken. Alle Bilder sind linear (h, w, 3), Masken (h, w) mit 0..1.

Benutzt von design/proben/steam/key-art-9/szene.py; die Bausteine sind unabhaengig von der Szene und kehren fuer
spaetere Stuecke (Trailer-Standbild, Banner) wieder.
"""

import numpy as np

import bildhilfe as bh


def _smooth(t):
    t = np.clip(t, 0, 1)
    return t * t * (3 - 2 * t)


def _blur2(m, sigma):
    """Weichzeichnen einer Maske (h, w)."""
    return bh.gaussian_blur(m[..., None].astype(np.float32), sigma)[..., 0]


def _versatz(m, dx, dy):
    """Maske um (dx, dy) Pixel verschieben: Ergebnis[p] = m[p + (dx, dy)], ausserhalb 0."""
    h, w = m.shape
    out = np.zeros_like(m)
    ys, ye = max(0, -dy), min(h, h - dy)
    xs, xe = max(0, -dx), min(w, w - dx)
    if ye > ys and xe > xs:
        out[ys:ye, xs:xe] = m[ys + dy:ye + dy, xs + dx:xe + dx]
    return out


def lichtsaum(img, maske, richtung, staerke, farbe, breite_px, weich=0.5):
    """Rotes Randlicht des Mondes um eine Silhouette. richtung = (dx, dy) in Bildpunkten zum Licht hin (y nach unten).
    Beleuchtet werden die Pixel der Maske, vor denen auf der Lichtseite nichts mehr von der Maske liegt; mehrere Breiten ergeben
    einen weichen Verlauf. Gibt (neues Bild, Saum-Maske) zurueck."""
    d = np.asarray(richtung, float)
    d = d / (np.linalg.norm(d) + 1e-9)
    saum = np.zeros_like(maske, np.float32)
    for f, g in ((0.35, 1.0), (0.7, 0.6), (1.3, 0.35)):
        s = max(1, int(round(breite_px * f)))
        nach = _versatz(maske, int(round(d[0] * s)), int(round(d[1] * s)))
        saum += np.clip(maske - nach, 0, 1) * g
    # auch seitlich versetzt, damit die Kante bei schraegem Licht nicht abreisst
    saum = _blur2(np.clip(saum, 0, 1.4), max(0.8, breite_px * weich * 0.5)) * maske
    # Kanten, die vom Licht abgewandt sind, bleiben dunkel: Naeherung ueber die Abnahme der Maske in Lichtrichtung
    st = np.asarray(staerke, np.float32)                       # Zahl oder Karte (h, w), z. B. schwaecher an den Beinen
    out = img + np.asarray(farbe, np.float32)[None, None, :] * (saum * st)[..., None]
    return out, saum


def strahlen(img, quelle, hell, sperre, staerke, farbe, dichte=0.75, schritte=36, teiler=4, abklang=0.965):
    """Lichtstrahlen (God Rays) durch Nebel und Wald: radiale Verwischung von `hell` (Mondscheibe) von der Quelle weg;
    `sperre` (1 = undurchsichtig: Gelaende, Schloss, Baeume) blockt das Licht. quelle = (x, y) in Bildpunkten, darf ausserhalb liegen."""
    h, w = hell.shape
    lh, lw = h // teiler, w // teiler
    L = bh.resize((hell * (1 - sperre))[..., None].astype(np.float32), lw, lh)[..., 0]
    yy, xx = np.mgrid[0:lh, 0:lw].astype(np.float32)
    sx, sy = quelle[0] / teiler, quelle[1] / teiler
    acc = np.zeros((lh, lw), np.float32)
    g = 1.0
    sumw = 0.0
    for i in range(schritte):
        t = 1.0 - dichte * (i / schritte)
        px = np.clip((sx + (xx - sx) * t).astype(int), 0, lw - 1)
        py = np.clip((sy + (yy - sy) * t).astype(int), 0, lh - 1)
        acc += L[py, px] * g
        sumw += g
        g *= abklang
    acc = acc / sumw
    acc = bh.resize(acc[..., None], w, h)[..., 0]
    return img + np.asarray(farbe, np.float32)[None, None, :] * (acc * staerke)[..., None], acc


def farbstimmung(img, staerke, schatten=(0.55, 1.0, 1.12), hebung=(0.004, 0.014, 0.018), grenze=0.16):
    """Schatten kuehl blaugruen: dunkle Bereiche verlieren Rot und bekommen einen kalten Grundton; helle Bereiche (Mond, Fenster)
    bleiben unberuehrt und damit warm."""
    lum = img @ np.array([0.2126, 0.7152, 0.0722], np.float32)
    w = (1 - _smooth(lum / grenze))[..., None] * staerke
    sch = np.asarray(schatten, np.float32)[None, None, :]
    return img * (1 + w * (sch - 1)) + np.asarray(hebung, np.float32)[None, None, :] * w


def vignette(img, staerke=0.45, unten=0.0):
    """Randabdunklung; `unten` dunkelt zusaetzlich das untere Drittel ab (ruhige Flaeche fuer den Schriftzug)."""
    h, w = img.shape[:2]
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    r2 = ((xx / w - 0.5) ** 2) * 1.2 + ((yy / h - 0.5) ** 2) * 1.6
    v = 1 - staerke * np.clip(r2 / 0.55, 0, 1.3) ** 1.3
    if unten > 0:
        v = v * (1 - unten * _smooth((yy / h - 0.62) / 0.38))
    return img * v[..., None]


def _stempel(layer, cx, cy, r, farbe, wert, hart):
    """Weiche Scheibe (hart 0..1: Anteil der Kante) mit Farbe * wert additiv in layer (h, w, 3)."""
    h, w = layer.shape[:2]
    R = int(np.ceil(r * 1.6)) + 1
    x0, x1 = max(0, int(cx) - R), min(w, int(cx) + R + 1)
    y0, y1 = max(0, int(cy) - R), min(h, int(cy) + R + 1)
    if x1 <= x0 or y1 <= y0:
        return
    yy, xx = np.mgrid[y0:y1, x0:x1].astype(np.float32)
    d = np.hypot(xx - cx, yy - cy) / r
    if hart > 0:
        m = (1 - _smooth((d - hart) / max(1e-3, 1 - hart + 0.25))) * (d < 1.25)
    else:
        m = np.exp(-d * d * 2.2)
    layer[y0:y1, x0:x1] += m[..., None] * (np.asarray(farbe, np.float32) * wert)[None, None, :]


def asche(h, w, seed, sperre, funken_farbe, flocken_farbe, skala=None, anzahl=(1.0, 1.0, 1.0)):
    """Asche und Funken als zwei Ebenen (additiv) mit festem Seed.
    - kleine, viele (hinten): Funken (glimmend, orange) und Flocken (matt, blassrosa)
    - mittlere (Mitte)
    - wenige grosse, unscharfe (vorn)
    sperre (h, w) 0..1: dort bleibt alles frei (Gesicht und Hutkrempe des Jaegers, Schriftzug); Teilchen werden dort gar nicht
    gesetzt und am Rand ausgeblendet. Gibt (funken, flocken) zurueck, beide (h, w, 3) linear."""
    rng = np.random.default_rng(seed)
    s = (w / 3840.0) if skala is None else skala
    frei = 1 - _blur2(np.clip(sperre, 0, 1), 6 * s)
    funken = np.zeros((h, w, 3), np.float32)
    flocken = np.zeros((h, w, 3), np.float32)

    # Stroemung: Teilchen steigen schraeg auf, die Verteilung dichtet sich zur Mitte rechts (Schloss) hin leicht
    def verteilung(n):
        x = rng.uniform(0, w, n)
        y = h * rng.uniform(0, 1, n) ** 1.15
        return x, y

    # (anzahl, Radius px bei 3840, Funkenanteil, Helligkeit, Haerte)
    ebenen = [
        (int(1500 * anzahl[0]), (1.1, 2.6), 0.45, (0.5, 1.6), 0.55),
        (int(240 * anzahl[1]), (3.0, 6.5), 0.5, (0.7, 1.8), 0.4),
        (int(26 * anzahl[2]), (16.0, 34.0), 0.5, (0.10, 0.22), 0.0),
    ]
    for n, (r0, r1), spark, (b0, b1), hart in ebenen:
        x, y = verteilung(n)
        for i in range(n):
            xi, yi = int(x[i]), int(y[i])
            if frei[min(yi, h - 1), min(xi, w - 1)] < 0.5:
                continue
            r = rng.uniform(r0, r1) * s
            b = rng.uniform(b0, b1) * frei[min(yi, h - 1), min(xi, w - 1)]
            if rng.uniform() < spark:
                _stempel(funken, x[i], y[i], r, funken_farbe, b, hart)
            else:
                _stempel(flocken, x[i], y[i], r, flocken_farbe, b * 0.55, hart)
    return funken, flocken


def spiegelung(img, dist, maske, cam_pos, cam_R, hfov_rad, dirs, wellen=0.0, seed=1, schritte=72, ersatz=None):
    """Spiegelung einer ebenen Wasserflaeche im Bildraum (Screen Space Reflection).
    Fuer jedes Pixel der Maske (h, w) wird der Treffpunkt auf dem Wasser aus der Entfernungskarte `dist` (h, w, 1) bestimmt und der
    an der Ebene gespiegelte Strahl durch die Entfernungskarte verfolgt; der erste Treffer liefert die Farbe aus `img` (linear).
    Ohne Treffer (Strahl verlaesst das Bild) liefert ersatz(richtungen (n, 3)) -> (n, 3) die Farbe.
    cam_R: 3x3 Kamera nach Welt (Blender matrix_world), dirs: Blickrichtungen je Pixel (h, w, 3).
    Gibt (y0, y1, x0, x1, farbe) fuer die Randbox der Maske zurueck, bei leerer Maske None."""
    H, W = maske.shape
    ys, xs = np.where(maske > 0.01)
    if len(xs) == 0:
        return None
    y0, y1, x0, x1 = ys.min(), ys.max() + 1, xs.min(), xs.max() + 1
    d = dirs[y0:y1, x0:x1].reshape(-1, 3).astype(np.float64)
    dd = dist[y0:y1, x0:x1, 0].reshape(-1).astype(np.float64)
    cam = np.asarray(cam_pos, float)
    P = cam + d * dd[:, None]
    dm = d * np.array((1.0, 1.0, -1.0))
    if wellen > 0:                                           # Wellen: Spiegelrichtung leicht verwackeln
        rng = np.random.default_rng(seed)
        rau = rng.normal(0, 1, (y1 - y0, x1 - x0, 1)).astype(np.float32)
        n1 = bh.gaussian_blur(rau, 2.0 * W / 3840.0)[..., 0].reshape(-1) * 6.0
        dm[:, 0] += wellen * n1
        dm[:, 2] += wellen * 0.5 * n1
        dm /= np.linalg.norm(dm, axis=1, keepdims=True)
    th = np.tan(hfov_rad / 2)
    n = len(d)
    farbe = np.zeros((n, 3), np.float32)
    gesetzt = np.zeros(n, bool)
    aktiv = np.ones(n, bool)
    for t in np.geomspace(0.12, 4500.0, schritte):
        idx = np.nonzero(aktiv)[0]
        if len(idx) == 0:
            break
        rel = P[idx] + dm[idx] * t - cam
        dc = rel @ cam_R                                     # Welt -> Kamera
        zc = dc[:, 2]
        vor = zc < -1e-3
        nz = np.where(vor, -zc, 1.0)
        sx = np.where(vor, dc[:, 0] / nz / th, 9.0)
        sy = np.where(vor, dc[:, 1] / nz / (th * H / W), 9.0)
        px = np.floor((sx + 1) / 2 * W).astype(int)
        py = np.floor((1 - sy) / 2 * H).astype(int)
        drin = vor & (px >= 0) & (px < W) & (py >= 0) & (py < H)
        aktiv[idx[~drin]] = False                            # Strahl hat das Bild verlassen
        j = np.nonzero(drin)[0]
        if len(j) == 0:
            continue
        cd = np.linalg.norm(rel[j], axis=1)
        sd = dist[py[j], px[j], 0]
        tr = (cd > sd + 0.02) & (cd < sd + 0.6 + 0.15 * sd)
        k = idx[j[tr]]
        farbe[k] = img[py[j][tr], px[j][tr]]
        gesetzt[k] = True
        aktiv[k] = False
    if ersatz is not None and not gesetzt.all():
        fehl = np.nonzero(~gesetzt)[0]
        farbe[fehl] = ersatz(dm[fehl])
    return y0, y1, x0, x1, farbe.reshape(y1 - y0, x1 - x0, 3)
