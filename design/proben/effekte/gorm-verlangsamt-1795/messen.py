"""Misst, was das Zeichen im Bild ändert: Bilder ohne Zeichen gegen dieselben Bilder mit (NumPy, Python von Blender).

  python -I messen.py <ordner-ohne> <ordner-mit> <name>
"""
import os, subprocess, sys
import numpy as np

ohne, mit, name = sys.argv[1:4]
W, H = 1280, 720


def lies(ordner):
    roh = subprocess.run(['ffmpeg', '-v', 'error', '-framerate', '30', '-i', os.path.join(ordner, 'frame-%04d.png'),
                          '-f', 'rawvideo', '-pix_fmt', 'rgb24', '-'], check=True, capture_output=True).stdout
    return np.frombuffer(roh, np.uint8).reshape(-1, H, W, 3)


a, b = lies(ohne), lies(mit)
n = min(len(a), len(b))
zahl, hoehe, breite, gorm = [], [], [], []
for i in range(n):
    # HUD (oben 80, unten 110 Zeilen) zählt nicht.
    diff = (np.abs(b[i].astype(np.int16) - a[i]).sum(axis=2) > 30)[80:-110]
    px = int(diff.sum())
    zahl.append(px)
    if px:
        ys, xs = np.nonzero(diff)
        hoehe.append((ys.min() + 80, ys.max() + 80))
        breite.append((xs.min(), xs.max()))
    bild = a[i][80:-110].astype(np.int16)
    # Gorms Haut ist grün (G über R und B); Arme, Brust und Ansage-Haltungen sind darin. Kette und Keule zählen nicht mit.
    haut = (bild[..., 1] > bild[..., 0] + 5) & (bild[..., 1] > bild[..., 2] + 5)
    if haut.sum() > 500:
        gorm.append(100.0 * int((haut & diff).sum()) / int(haut.sum()))
sichtbar = [z for z in zahl if z > 0]
print(f'{name}: {len(sichtbar)}/{n} Bilder mit Zeichen; Pixel je Bild Median {int(np.median(sichtbar)) if sichtbar else 0}, '
      f'min {min(sichtbar) if sichtbar else 0}, max {max(zahl)}; Zeilen {min(h[0] for h in hoehe) if hoehe else "-"}'
      f'..{max(h[1] for h in hoehe) if hoehe else "-"}; von Gorms Haut verdeckt Median {np.median(gorm):.1f} %, max {max(gorm):.1f} %',
      flush=True)
