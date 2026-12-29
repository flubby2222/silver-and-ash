"""Seitenansicht und Draufsicht eines Drehs, aus den Matrizen, die das Spiel wirklich gezeichnet hat (AXT_LOG aus drehen.sh).
Aufruf (Blenders Python): python -X utf8 -I ansicht.py <log> <von> <bis> <ziel.mkv> [<bild.png> <nr,nr,...>]
Je Bild 640x360: links von der Seite (vorn = rechts), rechts von oben (vorn = oben). Das Schrumpfen zum Auge ist
herausgerechnet: Man sieht Axt und Arm so groß und so weit weg, wie sie im Bild wirken. Gelb: der Weg des Axtkopfs seit
Schwungbeginn. Weiße Linie: Blickrichtung aus dem Auge."""
import os
import subprocess
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from hieb6 import h  # noqa: E402

W, H, PPM, FERN = 320, 360, 345.0, 100.0
AXT = h.ax[0]
TEILE = [(AXT, h.ax[1]), (h.cuff[0], h.cuff[1]), (h.fore[0] - h.PIV, h.fore[1])]   # der Unterarm wird um seinen Drehpunkt gezeichnet
KOPF = AXT[h.kopf].mean(0)[None]
SICHT = {  # (rechts, oben, Tiefe) im Bild aus (x, y, z) der Kamera; Bildmitte in Metern
    "seite": (np.array([[0, 0, 1.0], [0, 1, 0], [-1, 0, 0]]), (0.27, -0.10)),
    "oben": (np.array([[1.0, 0, 0], [0, 0, 1], [0, -1, 0]]), (-0.13, 0.27)),
}


def lies_log(pfad):
    aus = []
    for zeile in open(pfad):
        z = np.array(zeile.split(), float)
        m = z[3:3 + 48].reshape(3, 4, 4)
        aus.append((z[1], z[2], ohne_schrumpfen(m[:3])))
    return aus


def ohne_schrumpfen(m):
    m = m.copy()
    m[:, :, :3] /= np.cbrt(abs(np.linalg.det(m[1, :3, :3])))   # die Stulpe hat in ihrer Datei schon ihre wahre Größe
    return m


def punkt(p, sicht):
    dreh, mitte = SICHT[sicht]
    q = p @ dreh.T
    return np.stack([W / 2 + (q[:, 0] - mitte[0]) * PPM, H / 2 - (q[:, 1] - mitte[1]) * PPM], 1)


def male(bild, a, b, farbe, dick=1):
    for t in np.linspace(0, 1, int(np.abs(b - a).max()) * 2 + 2):
        x, y = np.round(a + (b - a) * t).astype(int)
        bild[max(0, y - dick):max(0, y + dick), max(0, x - dick):max(0, x + dick)] = farbe


def ansicht(mats, spur, sicht):
    dreh, mitte = SICHT[sicht]
    liste, hell, n = [], [], 1
    for (v, f), m in zip(TEILE, mats):
        q = h.wende(v, m) @ dreh.T
        t = q[f]
        nn = np.cross(t[:, 1] - t[:, 0], t[:, 2] - t[:, 0])
        nn /= np.maximum(np.linalg.norm(nn, axis=1), 1e-12)[:, None]
        nn *= np.where(nn[:, 2] > 0, -1, 1)[:, None]
        hell.append(0.62 + 0.45 * (nn @ h.LICHT))
        s = np.stack([(q[:, 0] - mitte[0]) * PPM / 343 * FERN, (q[:, 1] - mitte[1]) * PPM / 343 * FERN, np.full(len(q), FERN)], 1)
        s *= ((FERN + q[:, 2]) / FERN)[:, None]                 # senkrechte Projektion, die Tiefe bleibt für das Verdecken
        liste.append((s, f, np.arange(n, n + len(f))))
        n += len(f)
    b = h.raster(liste, 1)[240 - H // 2:240 + H // 2, 427 - W // 2:427 + W // 2]
    bild = np.zeros((H, W, 3))
    bild[:] = (40, 36, 44)
    auge = punkt(np.zeros((1, 3)), sicht)[0]
    male(bild, auge, punkt(np.array([[0, 0, 0.70]]), sicht)[0], (120, 120, 126))
    male(bild, auge - 4, auge + 4, (235, 235, 235), 3)
    m = b > 0
    bild[m] = np.clip(h.FARBE[b[m] - 1] * np.concatenate(hell)[b[m] - 1][:, None], 0, 255)
    if len(spur) > 1:
        q = punkt(np.array(spur), sicht)
        for a, c in zip(q, q[1:]):
            male(bild, a, c, (250, 205, 60))
    bild[:, :2] = bild[:2] = 90
    return bild.astype(np.uint8)


if __name__ == "__main__":
    log, von, bis, ziel = lies_log(sys.argv[1]), int(sys.argv[2]), int(sys.argv[3]), sys.argv[4]
    spur, bilder = [], {}
    for i, (swing, _, mats) in enumerate(log[:bis + 1]):
        if i and swing < log[i - 1][0]:
            spur = []
        if swing * h.TICKS <= 17.3:
            spur.append(h.wende(KOPF, mats[0])[0])
        if i >= von:
            bilder[i] = np.hstack([ansicht(mats, spur if swing < 1 else [], s) for s in SICHT])
    if ziel != "-":
        subprocess.run(["ffmpeg", "-v", "error", "-y", "-f", "rawvideo", "-pix_fmt", "rgb24", "-s", f"{2 * W}x{H}", "-r", "60", "-i", "-",
                        "-c:v", "ffv1", ziel], input=np.stack(list(bilder.values())).tobytes(), check=True)
    if len(sys.argv) > 6:
        h.schreibe(sys.argv[5], np.hstack([bilder[int(n)] for n in sys.argv[6].split(",")]))
