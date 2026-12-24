"""Schreibt assets/models/warden_r6_announce.png: das Bild des Gruftwächters (warden_r6.png) mit blutrotem Auge.

Das Spiel zeichnet das Auge-Teil (`eyes`) während des Ausholens mit diesem Bild statt mit dem eigenen (Issue #1331); alles
andere ist Pixel für Pixel das Bild aus tools/models/warden_r6.py. Die Augenscheibe (Insel "eye" des Atlas, UV des
Teils `eyes`) liegt in x 96 bis 108 und y 54 bis 64 des 128 x 128 großen Bildes. Sie wird in drei Ringen rot, vom Rand
zur Mitte dunkel, mittel und hell aus "Blutrot" der Hauptpalette, so wie im Ruhebild die drei Stufen aus Eisen liegen (bis
auf die Ecken, die das Achteck des Teils nicht deckt). Normales Python 3, keine Pakete.

Aufruf (aus dem Repository-Wurzelverzeichnis):
    python tools/models/warden_r6_auge.py [Quelle.png [Ziel.png]]
danach `python tools/models/checksums.py`.

Schreibt das Skript die Datei des Spiels, notiert es SHA-256 und Groesse der Quelle in
tools/models/warden_r6_auge_sources.sha256; ein Test vergleicht das mit assets/models/models.sha256 und schlaegt fehl,
wenn sich warden_r6.png geaendert hat und das Bild mit dem roten Auge nicht neu erzeugt ist.
"""

import hashlib
import os
import struct
import sys
import zlib

TOOLS = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.join(TOOLS, "..", "..")
SOURCE = os.path.join(ROOT, "assets", "models", "warden_r6.png")
TARGET = os.path.join(ROOT, "assets", "models", "warden_r6_announce.png")
SOURCES = os.path.join(TOOLS, "warden_r6_auge_sources.sha256")
FIELD = (96, 54, 108, 64)  # x0, y0, x1, y1 (Zeilen von oben)
# Rand, Ring und Mitte der Augenscheibe: die Eisenstufe in warden_r6.png und das Blutrot 150 / 200 / 225 an ihrer Stelle.
IRON = ((38, 36, 56), (73, 83, 112), (126, 144, 165))
RED = ((150, 20, 30), (200, 30, 40), (225, 58, 48))


def read_png(path):
    data = open(path, "rb").read()
    pos, idat = 8, b""
    while pos < len(data):
        length, kind = struct.unpack_from(">I4s", data, pos)
        chunk = data[pos + 8:pos + 8 + length]
        if kind == b"IHDR":
            width, height, depth, colour = struct.unpack(">IIBB", chunk[:10])
        elif kind == b"IDAT":
            idat += chunk
        pos += 12 + length
    assert depth == 8 and colour == 2, "erwartet: RGB, 8 Bit"
    raw, stride, rows, prev, at = zlib.decompress(idat), width * 3, [], bytearray(width * 3), 0
    for _ in range(height):
        kind, line = raw[at], bytearray(raw[at + 1:at + 1 + stride])
        at += 1 + stride
        for i in range(stride):
            a = line[i - 3] if i >= 3 else 0
            b = prev[i]
            c = prev[i - 3] if i >= 3 else 0
            if kind == 1:
                line[i] = (line[i] + a) & 255
            elif kind == 2:
                line[i] = (line[i] + b) & 255
            elif kind == 3:
                line[i] = (line[i] + (a + b) // 2) & 255
            elif kind == 4:
                pa, pb, pc = abs(b - c), abs(a - c), abs(a + b - 2 * c)
                line[i] = (line[i] + (a if pa <= pb and pa <= pc else b if pb <= pc else c)) & 255
        rows.append(line)
        prev = line
    return width, height, rows


def write_png(path, width, height, rows):
    def chunk(kind, body):
        return struct.pack(">I", len(body)) + kind + body + struct.pack(">I", zlib.crc32(kind + body))

    raw = b"".join(b"\x00" + bytes(row) for row in rows)
    png = b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", width, height, 8, 2, 0, 0, 0))
    png += chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b"")
    open(path, "wb").write(png)


def main(source, target):
    width, height, rows = read_png(source)
    x0, y0, x1, y1 = FIELD
    changed = 0
    for y in range(y0, y1):
        for x in range(x0, x1):
            # Abstand zur Mitte, 1 am Rand des Felds
            d = max(abs(2 * x + 1 - x0 - x1) / (x1 - x0), abs(2 * y + 1 - y0 - y1) / (y1 - y0))
            ring = 0 if d > 0.8 else 1 if d > 0.45 else 2
            colour = tuple(rows[y][x * 3:x * 3 + 3])
            assert d > 0.8 or colour == IRON[ring], f"unerwartete Farbe {colour} im Augenfeld bei ({x}, {y})"
            rows[y][x * 3:x * 3 + 3] = bytes(RED[ring])
            changed += 1
    write_png(target, width, height, rows)
    print(f"{target}: {changed} Pixel im Augenfeld rot")


def write_sources(source):
    """SHA-256 und Groesse des gelesenen Bilds (wie stairs_sources.sha256)."""
    with open(source, "rb") as f:
        data = f.read()
    with open(SOURCES, "w", encoding="ascii", newline="\n") as f:
        f.write("# sha256 size name - the picture tools/models/warden_r6_auge.py built warden_r6_announce.png from\n"
                f"{hashlib.sha256(data).hexdigest()} {len(data)} {os.path.basename(source)}\n")


def run(args):
    src = args[0] if len(args) > 0 else SOURCE
    dst = args[1] if len(args) > 1 else TARGET
    main(src, dst)
    if os.path.abspath(dst) == os.path.abspath(TARGET):  # ein Probelauf in eine andere Datei aendert die Notiz nicht
        write_sources(src)


if __name__ == "__main__":
    run(sys.argv[1:])
