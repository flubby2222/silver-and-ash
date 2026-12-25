"""Prueft eine Textur (PNG) gegen die Regeln der Art Bible: Groesse, Farbzahl und ob jede Farbe in der Hauptpalette liegt
(bei Waffen: in der Waffenpalette).

Reines Python (zlib), kein Blender, kein NumPy. Liest 8-Bit-PNGs mit RGB oder RGBA, ohne Interlacing.

Aufruf (aus dem Repository-Wurzelverzeichnis):
    python tools/models/textur_pruefen.py <bild.png> [--max-farben 32] [--groesse 128]
           [--extra "58,36,40;98,64,60"] [--palette assets/palette/hauptpalette.json] [--waffe] [--karte] [--alle]

  --max-farben   hoechstens so viele verschiedene Farben (Art Bible: 32 je Figur); 0 = nicht pruefen
  --groesse      Breite und Hoehe muessen genau so gross sein; 0 = nicht pruefen
  --extra        zusaetzlich erlaubte Farben, die nicht in der Palette stehen (z. B. eine gemeldete Hautreihe);
                 sie werden im Bericht eigens gezaehlt, damit die Abweichung sichtbar bleibt
  --waffe        die Textur gehoert zu einer Waffe: dann gilt NUR die Waffenpalette (assets/palette/waffenpalette.json)
                 statt Hauptpalette und Zusatzreihen
  --karte        das Bild ist das Kartenbild einer Waffe (assets/hud/karten): wie --waffe, dazu ist der Umriss
                 (150, 153, 158) erlaubt, und durchsichtige Punkte (Hintergrund) zaehlen nicht mit
  --alle         jede Farbe mit Reihe und Stufe und Anteil auflisten

Zusatzreihen (ZUSATZREIHEN unten) sind vom Menschen angenommene Reihen, die noch nicht in hauptpalette.json stehen
(Art Bible, Abschnitt Palette). Sie gelten als erlaubt und werden im Bericht eigens gezaehlt.

Die Waffenpalette (Art Bible "Farben" Regel 10) ist die einzige Quelle der Waffenfarben. Ohne --waffe bleiben ihre Farben
fremd, soweit sie nicht auch in der Hauptpalette stehen.

Ausgabe: je Farbe die Palettenreihe und Stufe, dazu "OK" oder "FEHLER". Rueckgabewert 1, wenn eine Regel verletzt ist.
"""
import argparse
import json
import os
import struct
import sys
import zlib

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))


def png_lesen(pfad, ohne_durchsichtige=False):
    """Liefert (breite, hoehe, liste von (r, g, b)) je Pixel, Zeile fuer Zeile von oben. Mit ohne_durchsichtige fehlen
    die Punkte mit Deckung 0 in der Liste."""
    daten = open(pfad, "rb").read()
    if daten[:8] != b"\x89PNG\r\n\x1a\n":
        raise ValueError("keine PNG-Datei: %s" % pfad)
    pos, idat, kopf = 8, b"", None
    while pos < len(daten):
        laenge, typ = struct.unpack(">I4s", daten[pos:pos + 8])
        inhalt = daten[pos + 8:pos + 8 + laenge]
        if typ == b"IHDR":
            kopf = struct.unpack(">IIBBBBB", inhalt)
        elif typ == b"IDAT":
            idat += inhalt
        elif typ == b"IEND":
            break
        pos += 12 + laenge
    w, h, tiefe, farbtyp, _, _, interlace = kopf
    if tiefe != 8 or farbtyp not in (2, 6) or interlace:
        raise ValueError("nur 8-Bit-RGB/RGBA ohne Interlacing (Tiefe %d, Farbtyp %d)" % (tiefe, farbtyp))
    bpp = 3 if farbtyp == 2 else 4
    roh = zlib.decompress(idat)
    zeile = w * bpp
    vorher = bytearray(zeile)
    pixel = []
    i = 0
    for _ in range(h):
        f = roh[i]
        z = bytearray(roh[i + 1:i + 1 + zeile])
        i += 1 + zeile
        for x in range(zeile):
            a = z[x - bpp] if x >= bpp else 0
            b = vorher[x]
            c = vorher[x - bpp] if x >= bpp else 0
            if f == 1:
                z[x] = (z[x] + a) & 255
            elif f == 2:
                z[x] = (z[x] + b) & 255
            elif f == 3:
                z[x] = (z[x] + (a + b) // 2) & 255
            elif f == 4:
                p = a + b - c
                pa, pb, pc = abs(p - a), abs(p - b), abs(p - c)
                z[x] = (z[x] + (a if pa <= pb and pa <= pc else b if pb <= pc else c)) & 255
        pixel.extend(tuple(z[x:x + 3]) for x in range(0, zeile, bpp)
                     if not (ohne_durchsichtige and bpp == 4 and z[x + 3] == 0))
        vorher = z
    return w, h, pixel


# Vom Menschen angenommen, noch nicht in hauptpalette.json (Art Bible, Palette; 2026-12-07)
ZUSATZREIHEN = {
    "Haarbraun": [(34, 27, 26), (50, 40, 36), (68, 54, 46), (90, 72, 58), (114, 92, 72)],
}


KARTEN_UMRISS = (150, 153, 158)  # HELL in tools/models/kartenbild.py, gehoert nicht zur Waffe
WAFFENPALETTE = os.path.join(ROOT, "assets", "palette", "waffenpalette.json")


def palette_farben(pfad):
    d = json.load(open(pfad, encoding="utf-8"))
    farben = {}
    for art in ("grund", "akzent"):
        for reihe in d.get(art, []):
            for stufe, f in enumerate(reihe["farben"]):
                farben.setdefault(tuple(f), "%s %d" % (reihe["name"], stufe))
    return farben


def zusatz_farben(pal):
    """Farben der Zusatzreihen, die nicht schon in der Palette stehen -> 'Reihe Stufe'."""
    return {tuple(f): "%s %d (Zusatzreihe)" % (n, i) for n, r in ZUSATZREIHEN.items() for i, f in enumerate(r)
            if tuple(f) not in pal}


def waffen_farben(pfad=WAFFENPALETTE):
    """Alle Farben der Waffenpalette -> 'Reihe Stufe'."""
    farben = {}
    for reihe in json.load(open(pfad, encoding="utf-8"))["reihen"]:
        for stufe, f in enumerate(reihe["farben"]):
            farben.setdefault(tuple(f), "%s %d" % (reihe["name"], stufe))
    return farben


def main(argv=None):
    ap = argparse.ArgumentParser()
    ap.add_argument("bild")
    ap.add_argument("--max-farben", type=int, default=32)
    ap.add_argument("--groesse", type=int, default=0)
    ap.add_argument("--extra", default="")
    ap.add_argument("--palette", default=os.path.join(ROOT, "assets", "palette", "hauptpalette.json"))
    ap.add_argument("--waffe", action="store_true")
    ap.add_argument("--karte", action="store_true")
    ap.add_argument("--alle", action="store_true")
    a = ap.parse_args(argv)
    a.waffe = a.waffe or a.karte
    w, h, pixel = png_lesen(a.bild, ohne_durchsichtige=a.karte)
    pal = {} if a.waffe else palette_farben(a.palette)
    zusatz = {} if a.waffe else zusatz_farben(pal)
    waffe = waffen_farben() if a.waffe else {}
    if a.karte:
        waffe[KARTEN_UMRISS] = "Umriss des Kartenbilds"
    extra = {}
    for i, t in enumerate(x for x in a.extra.split(";") if x.strip()):
        extra[tuple(int(v) for v in t.split(","))] = "extra %d" % i
    zahl = {}
    for p in pixel:
        zahl[p] = zahl.get(p, 0) + 1
    fehler = []
    if a.groesse and (w, h) != (a.groesse, a.groesse):
        fehler.append("Groesse %d x %d statt %d x %d" % (w, h, a.groesse, a.groesse))
    if a.max_farben and len(zahl) > a.max_farben:
        fehler.append("%d Farben, erlaubt %d" % (len(zahl), a.max_farben))
    fremd = [f for f in zahl if f not in pal and f not in zusatz and f not in waffe and f not in extra]
    if fremd:
        fehler.append("%d Farben ausserhalb der Palette: %s" % (len(fremd), ", ".join(str(f) for f in fremd[:8])))
    n_extra = sum(zahl[f] for f in zahl if f in extra and f not in pal)
    n_zusatz = sum(1 for f in zahl if f in zusatz)
    print("%s: %d x %d, %d Farben, davon %d in der Palette, %d aus Zusatzreihen, %d Extra (%.1f %% der Texel), %d fremd"
          % (os.path.basename(a.bild), w, h, len(zahl), sum(1 for f in zahl if f in pal), n_zusatz,
             sum(1 for f in zahl if f in extra and f not in pal and f not in zusatz), 100.0 * n_extra / len(pixel),
             len(fremd))
          + (", %d aus der Waffenpalette" % sum(1 for f in zahl if f in waffe) if a.waffe else ""))
    if a.alle:
        for f, n in sorted(zahl.items(), key=lambda kv: -kv[1]):
            print("  %-16s %-20s %5.1f %%" % (f, pal.get(f) or zusatz.get(f) or waffe.get(f) or extra.get(f) or "FREMD", 100.0 * n / len(pixel)))
    for t in fehler:
        print("FEHLER:", t)
    if not fehler:
        print("OK")
    return 1 if fehler else 0


if __name__ == "__main__":
    sys.exit(main())
