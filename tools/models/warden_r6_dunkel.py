"""Schreibt assets/models/warden_r6_glimm.png und warden_r6_aus.png: die Bilder des sterbenden Gruftwaechters (Issue #1546).

In beiden sind die warmen Glasfelder der Laterne und die Scheibe des Auges dunkler als in warden_r6.png - halb
("glimmt") und ganz ("aus"); Messing und Kaefig behalten ihre Farbe, alles andere ist Pixel fuer Pixel das Bild aus
tools/models/warden_r6.py. Das Spiel zeichnet damit die Teile `lantern` und `eyes`, waehrend die Laterne flackert und
erlischt. Uebergabe der abgenommenen Probe #1264, Runde 2 (design/proben/animation/tode-skelett-waechter-1264/runde2/bilder.py
auf dem Branch chore/tode-skelett-waechter-1264). Normales Python 3, keine Pakete.

Aufruf (aus dem Repository-Wurzelverzeichnis):
    python tools/models/warden_r6_dunkel.py [Quelle.png [Zielordner]]
danach `python tools/models/checksums.py`.

Das Skript notiert SHA-256 und Groesse der Quelle in tools/models/warden_r6_dunkel_sources.sha256; ein Test vergleicht
das mit assets/models/models.sha256 und schlaegt fehl, wenn sich warden_r6.png geaendert hat.
"""

import hashlib
import os
import sys

from warden_r6_auge import read_png, write_png

TOOLS = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.join(TOOLS, "..", "..")
SOURCE = os.path.join(ROOT, "assets", "models", "warden_r6.png")
TARGET = os.path.join(ROOT, "assets", "models")
SOURCES = os.path.join(TOOLS, "warden_r6_dunkel_sources.sha256")
LANTERN = (64, 42, 32, 24)  # x, y, Breite, Hoehe (Zeilen von oben): die Bildflaeche des Teils "lantern"
EYE = (96, 54, 12, 10)      # die Bildflaeche des Teils "eyes"
GLASS = (34.0, 26.0, 30.0)  # die Farbe der erloschenen Scheibe
SOCKET = (14.0, 12.0, 14.0)  # die leere Augenhoehle
# Dateiname, Anteil des warmen Lichts der Laterne (1 = wie es ist), Anteil des Auges.
PICTURES = (("warden_r6_glimm.png", 0.45, 0.5), ("warden_r6_aus.png", 0.04, 0.0))


def toward(colour, dark, share):
    """Die Farbe zwischen dark (share 0) und colour (share 1), abgeschnitten auf ganze Werte."""
    return bytes(int(min(max(d + (c - d) * share, 0.0), 255.0)) for c, d in zip(colour, dark))


def darkened(rows, glass_share, eye_share):
    copy = [bytearray(row) for row in rows]
    x0, y0, width, height = LANTERN
    for y in range(y0, y0 + height):
        for x in range(x0, x0 + width):
            r, g, b = copy[y][x * 3:x * 3 + 3]
            if r > 110 and r > b + 35:  # nur das warme Glas, nicht Messing und Kaefig
                copy[y][x * 3:x * 3 + 3] = toward((r, g, b), GLASS, glass_share)
    x0, y0, width, height = EYE
    for y in range(y0, y0 + height):
        for x in range(x0, x0 + width):
            copy[y][x * 3:x * 3 + 3] = toward(copy[y][x * 3:x * 3 + 3], SOCKET, eye_share)
    return copy


def write_sources(source):
    """SHA-256 und Groesse des gelesenen Bilds (wie stairs_sources.sha256)."""
    with open(source, "rb") as f:
        data = f.read()
    with open(SOURCES, "w", encoding="ascii", newline="\n") as f:
        f.write("# sha256 size name - the picture tools/models/warden_r6_dunkel.py built the two dark pictures from\n"
                f"{hashlib.sha256(data).hexdigest()} {len(data)} {os.path.basename(source)}\n")


def run(args):
    source = args[0] if len(args) > 0 else SOURCE
    folder = args[1] if len(args) > 1 else TARGET
    width, height, rows = read_png(source)
    for name, glass_share, eye_share in PICTURES:
        write_png(os.path.join(folder, name), width, height, darkened(rows, glass_share, eye_share))
        print(os.path.join(folder, name))
    if os.path.abspath(folder) == os.path.abspath(TARGET):  # ein Probelauf in einen anderen Ordner aendert die Notiz nicht
        write_sources(source)


if __name__ == "__main__":
    run(sys.argv[1:])
