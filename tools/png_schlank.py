"""Verkleinert PNG-Dateien verlustfrei, nur mit zlib und struct (kein PIL).

Ist der Alphakanal ueberall deckend (255), wird er weggelassen (RGB). Hat das Bild hoechstens 256 Farben, kommt eine
Palette. Gespeichert wird mit zlib 9 und Filter je Zeile nach kleinster Summe. Vor dem Ueberschreiben wird Pixel fuer
Pixel verglichen (als RGBA); weicht ein Pixel ab, bricht das Werkzeug ab und laesst die Datei unveraendert.
Nur Bilder mit 8 Bit, ohne Verschachtelung (Adam7), Farbtyp 0, 2, 3, 4 oder 6; andere werden uebersprungen.

Aufruf: python tools/png_schlank.py [--rgb] <datei-oder-ordner> [...]   (Ordner rekursiv)

--rgb schreibt nie eine Palette, sondern immer RGB (oder RGBA) und ueberschreibt auch, wenn die Datei dabei waechst: fuer
Texturen unter assets/, die wie alle anderen dort ohne Palette liegen (der PNG-Leser der Tests kennt keine).
"""
import os
import struct
import sys
import zlib

SIG = b"\x89PNG\r\n\x1a\n"
KANAELE = {0: 1, 2: 3, 3: 1, 4: 2, 6: 4}


def lesen(daten):
    """Gibt (breite, hoehe, farbtyp, roh, palette) zurueck; roh = entfilterte Zeilen. None, wenn nicht unterstuetzt."""
    if daten[:8] != SIG:
        return None
    pos, idat, pal, kopf = 8, [], None, None
    while pos < len(daten):
        n, typ = struct.unpack(">I4s", daten[pos:pos + 8])
        blk = daten[pos + 8:pos + 8 + n]
        pos += 12 + n
        if typ == b"IHDR":
            kopf = struct.unpack(">IIBBBBB", blk)
        elif typ == b"PLTE":
            pal = blk
        elif typ == b"IDAT":
            idat.append(blk)
        elif typ == b"tRNS":
            return None
    b, h, tiefe, ft, _, _, ver = kopf
    if tiefe != 8 or ver != 0 or ft not in KANAELE:
        return None
    k = KANAELE[ft]
    zeile = b * k
    raw = zlib.decompress(b"".join(idat))
    out = bytearray(h * zeile)
    prev = bytearray(zeile)
    for y in range(h):
        f = raw[y * (zeile + 1)]
        cur = bytearray(raw[y * (zeile + 1) + 1:(y + 1) * (zeile + 1)])
        if f == 1:
            for i in range(k, zeile):
                cur[i] = (cur[i] + cur[i - k]) & 255
        elif f == 2:
            for i in range(zeile):
                cur[i] = (cur[i] + prev[i]) & 255
        elif f == 3:
            for i in range(zeile):
                a = cur[i - k] if i >= k else 0
                cur[i] = (cur[i] + ((a + prev[i]) >> 1)) & 255
        elif f == 4:
            for i in range(zeile):
                a = cur[i - k] if i >= k else 0
                c = prev[i - k] if i >= k else 0
                p = a + prev[i] - c
                pa, pb, pc = abs(p - a), abs(p - prev[i]), abs(p - c)
                pr = a if pa <= pb and pa <= pc else prev[i] if pb <= pc else c
                cur[i] = (cur[i] + pr) & 255
        out[y * zeile:(y + 1) * zeile] = cur
        prev = cur
    return b, h, ft, bytes(out), pal


def als_rgba(b, h, ft, roh, pal):
    """Liste von (r,g,b,a)-Tupeln."""
    k = KANAELE[ft]
    px = []
    for i in range(0, b * h * k, k):
        if ft == 6:
            px.append(tuple(roh[i:i + 4]))
        elif ft == 2:
            px.append((roh[i], roh[i + 1], roh[i + 2], 255))
        elif ft == 0:
            px.append((roh[i], roh[i], roh[i], 255))
        elif ft == 4:
            px.append((roh[i], roh[i], roh[i], roh[i + 1]))
        else:
            j = roh[i] * 3
            px.append((pal[j], pal[j + 1], pal[j + 2], 255))
    return px


def chunk(typ, blk):
    return struct.pack(">I", len(blk)) + typ + blk + struct.pack(">I", zlib.crc32(typ + blk) & 0xFFFFFFFF)


def filtern(zeilen, k):
    """Je Zeile der Filter mit der kleinsten Betragssumme (0, 1, 2)."""
    prev = bytes(len(zeilen[0]))
    out = bytearray()
    for z in zeilen:
        kand = []
        kand.append((0, z))
        kand.append((1, bytes((z[i] - (z[i - k] if i >= k else 0)) & 255 for i in range(len(z)))))
        kand.append((2, bytes((z[i] - prev[i]) & 255 for i in range(len(z)))))
        f, d = min(kand, key=lambda t: sum(v if v < 128 else 256 - v for v in t[1]))
        out.append(f)
        out += d
        prev = z
    return bytes(out)


def kodieren(b, h, px, palette=True):
    """Kleinste Darstellung als PNG-Bytes (Palette, wenn erlaubt, RGB oder RGBA)."""
    farben = sorted(set(px))
    deckend = all(p[3] == 255 for p in px)
    if palette and len(farben) <= 256:
        idx = {c: i for i, c in enumerate(farben)}
        zeilen = [bytes(idx[px[y * b + x]] for x in range(b)) for y in range(h)]
        plte = b"".join(bytes(c[:3]) for c in farben)
        teile = [chunk(b"IHDR", struct.pack(">IIBBBBB", b, h, 8, 3, 0, 0, 0)), chunk(b"PLTE", plte)]
        if not deckend:
            teile.append(chunk(b"tRNS", bytes(c[3] for c in farben)))
        k = 1
    else:
        k = 3 if deckend else 4
        zeilen = [b"".join(bytes(p[:k]) for p in px[y * b:(y + 1) * b]) for y in range(h)]
        teile = [chunk(b"IHDR", struct.pack(">IIBBBBB", b, h, 8, 2 if deckend else 6, 0, 0, 0))]
    teile.append(chunk(b"IDAT", zlib.compress(filtern(zeilen, k), 9)))
    teile.append(chunk(b"IEND", b""))
    return SIG + b"".join(teile)


def schlank(pfad, palette=True):
    """Verkleinert eine Datei, wenn es sich lohnt (ohne Palette immer). Gibt (vorher, nachher) zurueck oder None."""
    with open(pfad, "rb") as f:
        alt = f.read()
    r = lesen(alt)
    if r is None:
        return None
    b, h, ft, roh, pal = r
    px = als_rgba(b, h, ft, roh, pal)
    neu = kodieren(b, h, px, palette)
    r2 = lesen(neu)
    if r2 is None or (r2[0], r2[1]) != (b, h) or als_rgba(*r2) != px:
        raise SystemExit(f"ABBRUCH: Pixelvergleich weicht ab bei {pfad}")
    if palette and len(neu) >= len(alt):
        return len(alt), len(alt)
    with open(pfad, "wb") as f:
        f.write(neu)
    return len(alt), len(neu)


def main(args):
    palette = "--rgb" not in args
    args = [a for a in args if a != "--rgb"]
    dateien = []
    for a in args:
        if os.path.isdir(a):
            for w, _, fs in os.walk(a):
                dateien += [os.path.join(w, f) for f in sorted(fs) if f.lower().endswith(".png")]
        else:
            dateien.append(a)
    vor = nach = 0
    for d in dateien:
        e = schlank(d, palette)
        if e is None:
            print(f"uebersprungen: {d}")
            continue
        vor += e[0]
        nach += e[1]
        print(f"{e[0]:>10} -> {e[1]:>10}  Pixel gleich  {d}")
    print(f"Summe {vor} -> {nach} Bytes")


if __name__ == "__main__":
    if len(sys.argv) < 2:
        raise SystemExit(__doc__)
    main(sys.argv[1:])
