"""Misst im Bild (mit Blenders Python wegen numpy): python -I messen.py <ordner-leer> <ordner-fassung>. Ordner = frame-0000.png ... eines Clips; Effekt = Pixel, die gegen leer anders sind."""
import subprocess, sys
import numpy as np
leer, probe = sys.argv[1], sys.argv[2]
# Ausschnitt um die Truhe in den 1280x720-Bildern
X0, X1, Y0, Y1 = 340, 940, 120, 560

def lies(folder):
    cmd = ['ffmpeg', '-v', 'error', '-nostdin', '-framerate', '60', '-i', f'{folder}/frame-%04d.png',
           '-vf', f'crop={X1-X0}:{Y1-Y0}:{X0}:{Y0}', '-f', 'rawvideo', '-pix_fmt', 'rgb24', '-']
    raw = subprocess.run(cmd, capture_output=True, check=True).stdout
    return np.frombuffer(raw, np.uint8).reshape(-1, Y1-Y0, X1-X0, 3).astype(np.int16)

a, b = lies(leer), lies(probe)
diff = (np.abs(a-b).max(axis=3) > 24)
# Atem je Schlag (Bilder): Schlag n bei 50+54(n-1), Dauer 14,17,20,23,29
for n, span in enumerate([14, 17, 20, 23, 29], 1):
    hit = 50 + 54*(n-1)
    if hit >= len(b):
        break
    seg = diff[hit-span:hit]
    area = seg.sum(axis=(1, 2))
    runs = []
    for f in seg:
        for row in f[::2]:
            d = np.diff(np.concatenate(([0], row.view(np.int8), [0])))
            runs.extend(np.flatnonzero(d == -1) - np.flatnonzero(d == 1))
    runs = np.array(runs) if runs else np.array([0])
    # Flackern: an-aus-an oder aus-an-aus in drei aufeinanderfolgenden Bildern, je Effektpixel
    aba = 0
    for i in range(len(seg)-2):
        aba += int(((seg[i] == seg[i+2]) & (seg[i] != seg[i+1])).sum())
    used = int(sum(seg[i+1].sum() for i in range(len(seg)-2))) or 1
    ys = [np.flatnonzero(f.any(axis=1)) for f in seg]
    top = [int(Y1-Y0 - y.min()) if len(y) else 0 for y in ys]
    print(f'Schlag {n}: {span} Ticks, Flaeche max {int(area.max())} px, letzter Tick {int(area[-1])} px; '
          f'Elementbreite Median {int(np.median(runs))} px, unteres Viertel {int(np.percentile(runs, 25))} px (720p); '
          f'Einzelblitze {100*aba/used:.1f} %')
