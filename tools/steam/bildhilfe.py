"""Bild-Hilfen fuer die Steam-Grafiken (nur Blender-Python mit numpy, kein PIL).

Alle Bilder sind float32-Felder (Hoehe, Breite, 3 oder 4), Werte 0..255 (sRGB), Zeile 0 = oben.
Aufruf nur innerhalb von Blender (`blender --background --python <skript>`), weil Laden und Speichern ueber bpy laufen.
"""

import os

import numpy as np

import bpy


def load_png(path):
    img = bpy.data.images.load(path, check_existing=False)
    w, h = img.size
    arr = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, 4)[::-1] * 255.0
    bpy.data.images.remove(img)
    return arr


def save_png(arr, path):
    """arr: (h, w, 3 oder 4), 0..255, Zeile 0 oben."""
    arr = np.asarray(arr, np.float32)
    h, w = arr.shape[:2]
    if arr.shape[2] == 3:
        arr = np.concatenate([arr, np.full((h, w, 1), 255.0, np.float32)], axis=2)
    os.makedirs(os.path.dirname(os.path.abspath(path)), exist_ok=True)
    img = bpy.data.images.new(os.path.basename(path), w, h, alpha=True)
    img.pixels.foreach_set((np.clip(arr, 0, 255)[::-1] / 255.0).astype(np.float32).ravel())
    img.filepath_raw = path
    img.file_format = "PNG"
    img.save()
    bpy.data.images.remove(img)


def _area_matrix(n_in, n_out):
    """Gewichte (n_out, n_in): Mittel ueber die jeweils ueberdeckte Strecke (exakter Flaechenfilter)."""
    edges = np.linspace(0, n_in, n_out + 1)
    m = np.zeros((n_out, n_in), np.float32)
    for i in range(n_out):
        a, b = edges[i], edges[i + 1]
        for j in range(int(np.floor(a)), min(int(np.ceil(b)), n_in)):
            m[i, j] = max(0.0, min(b, j + 1) - max(a, j))
        m[i] /= m[i].sum()
    return m


def resize(arr, w, h):
    """Flaechenfilter (verkleinern) bzw. Rechteckfilter (vergroessern)."""
    arr = np.asarray(arr, np.float32)
    mh = _area_matrix(arr.shape[0], h)
    mw = _area_matrix(arr.shape[1], w)
    out = np.tensordot(mh, arr, axes=(1, 0))            # (h, W, c)
    out = np.tensordot(out, mw, axes=(1, 1))            # (h, c, w)
    return np.ascontiguousarray(np.moveaxis(out, 1, 2))


def resize_region(arr, x0, y0, w, h, out_w, out_h):
    """Beliebiger (auch gebrochener) Ausschnitt, flaechengemittelt auf out_w x out_h."""
    x0i, y0i = int(np.floor(x0)), int(np.floor(y0))
    x1i, y1i = int(np.ceil(x0 + w)), int(np.ceil(y0 + h))
    sub = arr[y0i:y1i, x0i:x1i]
    # Rand auf den gebrochenen Ausschnitt abbilden: gewichtete Zeilen/Spalten
    mh = _area_matrix_range(y0 - y0i, y0 - y0i + h, sub.shape[0], out_h)
    mw = _area_matrix_range(x0 - x0i, x0 - x0i + w, sub.shape[1], out_w)
    out = np.tensordot(mh, sub.astype(np.float32), axes=(1, 0))
    out = np.tensordot(out, mw, axes=(1, 1))
    return np.ascontiguousarray(np.moveaxis(out, 1, 2))


def _area_matrix_range(lo, hi, n_in, n_out):
    edges = np.linspace(lo, hi, n_out + 1)
    m = np.zeros((n_out, n_in), np.float32)
    for i in range(n_out):
        a, b = edges[i], edges[i + 1]
        for j in range(max(int(np.floor(a)), 0), min(int(np.ceil(b)), n_in)):
            m[i, j] = max(0.0, min(b, j + 1) - max(a, j))
        s = m[i].sum()
        if s > 0:
            m[i] /= s
    return m


def gaussian_blur(arr, sigma):
    """Weichzeichnen ueber FFT (arr: h, w, c)."""
    h, w = arr.shape[:2]
    fy = np.fft.fftfreq(h)[:, None]
    fx = np.fft.fftfreq(w)[None, :]
    kern = np.exp(-2 * (np.pi ** 2) * (sigma ** 2) * (fx ** 2 + fy ** 2))
    out = np.empty(arr.shape, np.float32)
    for c in range(arr.shape[2]):
        out[..., c] = np.real(np.fft.ifft2(np.fft.fft2(arr[..., c]) * kern))
    return out


BAYER4 = (np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]]) + 0.5) / 16


def nah_am_spiel(arr):
    """15 Bit (5 Bit je Kanal) mit 4x4-Bayer-Punktmuster, wie das Spielbild (Art Bible, Entscheidung 2026-11-16)."""
    h, w = arr.shape[:2]
    ys, xs = np.mgrid[0:h, 0:w]
    thr = BAYER4[ys % 4, xs % 4][..., None]
    out = np.array(arr, np.float32)
    out[..., :3] = np.clip(np.floor((out[..., :3] + (thr - 0.5) * 8) / 8) * 8 + 4, 0, 255)
    return out


def paste(base, layer, x0, y0):
    """layer (h, w, 4; Alpha 0..255) an Stelle (x0, y0) in base (h, w, 3) einsetzen, am Rand beschnitten."""
    h, w = layer.shape[:2]
    H, W = base.shape[:2]
    xa, ya = max(x0, 0), max(y0, 0)
    xb, yb = min(x0 + w, W), min(y0 + h, H)
    if xb <= xa or yb <= ya:
        return base
    sub = layer[ya - y0:yb - y0, xa - x0:xb - x0]
    a = sub[..., 3:4] / 255.0
    out = np.array(base, np.float32)
    out[ya:yb, xa:xb, :3] = out[ya:yb, xa:xb, :3] * (1 - a) + sub[..., :3] * a
    return out
