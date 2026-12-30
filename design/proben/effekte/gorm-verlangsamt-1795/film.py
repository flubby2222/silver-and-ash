"""Baut aus den Einzelbildern von aufnehmen.py den Film mit Beschriftung.

  python -X utf8 film.py <arbeitsordner>
"""
import os, subprocess, sys

arbeit = os.path.abspath(sys.argv[1])
FONT = r'C\:/Windows/Fonts/arialbd.ttf'
# (take, szene, Sekunden, Beschriftung)
TEILE = [
    ('heute-near', 'near', 6.0, 'HEUTE - nah'), ('a-near', 'near', 6.0, 'A  Sinkende Winkel - nah'), ('b-near', 'near', 6.0, 'B  Schwere Funken - nah'),
    ('heute-far', 'far', 7.5, 'HEUTE - ab 10 m'), ('a-far', 'far', 7.5, 'A  Sinkende Winkel - ab 10 m'), ('b-far', 'far', 7.5, 'B  Schwere Funken - ab 10 m'),
    ('heute-both', 'both', 4.0, 'HEUTE - Stun und Grabeskälte zugleich'), ('a-both', 'both', 4.0, 'A - Stun und Grabeskälte zugleich'),
    ('b-both', 'both', 4.0, 'B - Stun und Grabeskälte zugleich'),
    ('heute-chill', 'chill', 3.5, 'Vergleich - nur Grabeskälte an Gorm'), ('heute-ghoul', 'ghoul', 4.0, 'Vergleich - Stun am Ghul (steht still)'),
]


def lauf(befehl):
    subprocess.run(befehl, check=True, creationflags=subprocess.BELOW_NORMAL_PRIORITY_CLASS)


liste = []
for take, szene, sekunden, text in TEILE:
    ordner = os.path.join(arbeit, 'bilder', take, f'p1795-{szene}')
    ziel = os.path.join(arbeit, f'teil-{take}.mp4')
    zeichnen = (f"drawtext=fontfile='{FONT}':text='{text}':fontcolor=white:fontsize=30:box=1:boxcolor=black@0.75:"
                f"boxborderw=10:x=30:y=110,format=yuv420p")
    lauf(['ffmpeg', '-v', 'error', '-y', '-framerate', '30', '-i', os.path.join(ordner, 'frame-%04d.png'),
          '-t', str(sekunden), '-vf', zeichnen, '-c:v', 'libx264', '-crf', '14', '-preset', 'fast', '-threads', '4', ziel])
    liste.append(ziel)

verzeichnis = os.path.join(arbeit, 'teile.txt')
with open(verzeichnis, 'w', encoding='utf-8') as f:
    f.writelines(f"file '{p}'\n".replace('\\', '/') for p in liste)
film = os.path.join(arbeit, 'gorm-verlangsamt-1795.mp4')
lauf(['ffmpeg', '-v', 'error', '-y', '-f', 'concat', '-safe', '0', '-i', verzeichnis, '-c:v', 'libx264', '-crf', '24',
      '-preset', 'slow', '-threads', '4', '-movflags', '+faststart', film])
print(film, round(os.path.getsize(film) / 1e6, 1), 'MB')
