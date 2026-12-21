"""PSNR und Zahl abweichender Pixel zwischen PNG-Bildern gleicher Größe (nur Standardbibliothek).

Aufruf: python tools/png-psnr.py <ordner-vorher> <ordner-nachher> [bild ...]
Ohne Bildnamen werden alle PNG im ersten Ordner verglichen. 8 Bit, RGB oder RGBA, ohne Zeilenverschränkung
(so schreibt Raylib). Gedacht für Vorher/Nachher-Belege bei Änderungen, die das Bild nicht ändern sollen.
"""
import math
import struct
import sys
import zlib
from pathlib import Path


def lesen(pfad):
    daten = Path(pfad).read_bytes()
    pos, idat, kopf = 8, b"", None
    while pos < len(daten):
        laenge, art = struct.unpack(">I4s", daten[pos:pos + 8])
        inhalt = daten[pos + 8:pos + 8 + laenge]
        if art == b"IHDR":
            kopf = struct.unpack(">IIBBBBB", inhalt)
        elif art == b"IDAT":
            idat += inhalt
        pos += 12 + laenge
    breite, hoehe, tiefe, farbe, _, _, verschraenkt = kopf
    assert tiefe == 8 and farbe in (2, 6) and verschraenkt == 0, "nur 8 Bit RGB/RGBA"
    kanaele = 3 if farbe == 2 else 4
    zeile = breite * kanaele
    roh = zlib.decompress(idat)
    bild, vorher = [], bytearray(zeile)
    for y in range(hoehe):
        filter_, zeilendaten = roh[y * (zeile + 1)], bytearray(roh[y * (zeile + 1) + 1:(y + 1) * (zeile + 1)])
        for i in range(zeile):
            a = zeilendaten[i - kanaele] if i >= kanaele else 0
            b = vorher[i]
            c = vorher[i - kanaele] if i >= kanaele else 0
            if filter_ == 1:
                zeilendaten[i] = (zeilendaten[i] + a) & 255
            elif filter_ == 2:
                zeilendaten[i] = (zeilendaten[i] + b) & 255
            elif filter_ == 3:
                zeilendaten[i] = (zeilendaten[i] + (a + b) // 2) & 255
            elif filter_ == 4:
                p = a + b - c
                pa, pb, pc = abs(p - a), abs(p - b), abs(p - c)
                zeilendaten[i] = (zeilendaten[i] + (a if pa <= pb and pa <= pc else b if pb <= pc else c)) & 255
        bild.append(zeilendaten)
        vorher = zeilendaten
    return breite, hoehe, kanaele, bild


def vergleichen(a, b):
    ba, ha, ka, za = lesen(a)
    bb, hb, kb, zb = lesen(b)
    assert (ba, ha, ka) == (bb, hb, kb), "Größe verschieden"
    fehler, verschieden = 0, 0
    for ya, yb in zip(za, zb):
        if ya == yb:
            continue
        for i in range(0, len(ya), ka):
            d = [ya[i + k] - yb[i + k] for k in range(3)]
            if any(d):
                verschieden += 1
                fehler += sum(x * x for x in d)
    psnr = math.inf if fehler == 0 else 10 * math.log10(255 * 255 * 3 * ba * ha / fehler)
    return psnr, verschieden, ba * ha


if __name__ == "__main__":
    vorher, nachher = Path(sys.argv[1]), Path(sys.argv[2])
    namen = sys.argv[3:] or sorted(p.name for p in vorher.glob("*.png"))
    for n in namen:
        psnr, anders, alle = vergleichen(vorher / n, nachher / n)
        print(f"{n}: PSNR {psnr:.2f} dB, {anders} von {alle} Pixeln verschieden")
