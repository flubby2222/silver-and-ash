"""Vergleicht zwei Aufnahmen derselben Szene (`--clip`) Bild für Bild (Issue #1860).

    python -X utf8 tools/clip-vergleich.py <vorher> <nachher> [--out <ordner>] [--zeilen 6] [--breite 1920]
        [--verschiebung 10]

<vorher> und <nachher> sind die Szenen-Ordner mit frame-0000.png, frame-0001.png ... (also `<lauf>/<szene>`).
Verglichen werden Rot, Grün und Blau jedes Pixels, der Alphawert zählt nicht.

Ausgabe: gleich, verschoben oder verschieden; Zahl der abweichenden Bilder, das erste und das größte. In den Ordner
--out (Standard: `<nachher>-vergleich` neben dem Nachher-Ordner) kommen bei Abweichungen
- vergleich.csv: je Bildnummer die Zahl der veränderten Pixel und ihr Rahmen,
- blatt.png: das erste abweichende Bild und die größten Unterschiede, je Zeile vorher | nachher | Unterschied
  (geänderte Pixel magenta, gelber Rahmen darum). Die Zahlen über der Zeile: Bildnummer, dann Zahl der Pixel.

Exit-Code: 0 gleich, 1 verschieden oder verschoben, 2 nicht vergleichbar (Ordner oder ffmpeg fehlt, Datei defekt).
Nur Standardbibliothek und ffmpeg im PATH.
"""

import argparse
import hashlib
import os
import re
import struct
import subprocess
import sys

NAME = re.compile(r"^frame-(\d{4,})\.png$")
MAGENTA = b"\xff\x00\xff"
GELB = b"\xff\xe0\x00"
WEISS = b"\xff\xff\xff"
GRAU = b"\x50\x50\x50"
TRENNER = 8
KOPF = 36
# 3 x 5 Punkte je Zeichen, zeilenweise; drawtext von ffmpeg scheitert unter Windows an der Schriftdatei.
ZEICHEN = {
    "0": "111101101101111", "1": "010110010010111", "2": "111001111100111", "3": "111001111001111",
    "4": "101101111001001", "5": "111100111001111", "6": "111100111101111", "7": "111001010010010",
    "8": "111101111101111", "9": "111101111001111", " ": "000000000000000",
}


class NichtVergleichbar(Exception):
    pass


def bilder(ordner):
    """Die Bilder einer Aufnahme als Liste (Pfad, (Breite, Höhe)), Nummer = Index."""
    if not os.path.isdir(ordner):
        raise NichtVergleichbar(f"Ordner fehlt: {ordner}")
    nummern = sorted((int(m.group(1)), name) for name in os.listdir(ordner) if (m := NAME.match(name)))
    if not nummern:
        raise NichtVergleichbar(f"Keine Bilder frame-0000.png ... in {ordner} (gemeint ist der Ordner der Szene, <lauf>/<szene>).")
    if [n for n, _ in nummern] != list(range(len(nummern))):
        raise NichtVergleichbar(f"Die Bildnummern in {ordner} haben Lücken.")
    ergebnis = []
    for _, name in nummern:
        pfad = os.path.join(ordner, name)
        with open(pfad, "rb") as datei:
            kopf = datei.read(24)
        if len(kopf) < 24 or kopf[:8] != b"\x89PNG\r\n\x1a\n":
            raise NichtVergleichbar(f"Keine PNG-Datei: {pfad}")
        ergebnis.append((pfad, struct.unpack(">II", kopf[16:24])))
    return ergebnis


def lesen(ordner, liste, von=0, bis=None):
    """Die Pixel der Bilder von..bis als RGB-Bytes, eines nach dem anderen. Ein ffmpeg je Strecke gleicher Größe:
    Wechselt die Größe mitten in einer Folge, skaliert ffmpeg sonst still auf die erste."""
    bis = len(liste) if bis is None else bis
    muster = os.path.join(ordner, "").replace("%", "%%")
    while von < bis:
        groesse = liste[von][1]
        ende = von
        while ende < bis and liste[ende][1] == groesse:
            ende += 1
        befehl = ["ffmpeg", "-v", "error", "-nostdin", "-start_number", str(von), "-i", muster + "frame-%04d.png",
                  "-frames:v", str(ende - von), "-fps_mode", "passthrough", "-f", "rawvideo", "-pix_fmt", "rgb24", "-"]
        laenge = groesse[0] * groesse[1] * 3
        try:
            prozess = subprocess.Popen(befehl, stdout=subprocess.PIPE)
        except FileNotFoundError as fehler:
            raise NichtVergleichbar("ffmpeg nicht gefunden (muss im PATH stehen).") from fehler
        with prozess:
            for nummer in range(von, ende):
                daten = prozess.stdout.read(laenge)
                if len(daten) != laenge:
                    raise NichtVergleichbar(f"ffmpeg konnte Bild {nummer} in {ordner} nicht lesen.")
                yield daten
        if prozess.returncode:
            raise NichtVergleichbar(f"ffmpeg brach mit Code {prozess.returncode} ab ({ordner}).")
        von = ende


def maske(a, b):
    """Je Pixel ein Byte, ungleich 0, wenn sich Rot, Grün oder Blau unterscheiden."""
    laenge = len(a)
    anders = (int.from_bytes(a, "little") ^ int.from_bytes(b, "little")).to_bytes(laenge, "little")
    kanaele = [int.from_bytes(anders[k::3], "little") for k in range(3)]
    return (kanaele[0] | kanaele[1] | kanaele[2]).to_bytes(laenge // 3, "little")


def rahmen(m, breite):
    """(x0, y0, x1, y1) um alle geänderten Pixel, Grenzen eingeschlossen."""
    ohne_anfang = m.lstrip(b"\0")
    oben = (len(m) - len(ohne_anfang)) // breite
    unten = (len(m.rstrip(b"\0")) - 1) // breite
    links, rechts = breite, -1
    for y in range(oben, unten + 1):
        zeile = m[y * breite:(y + 1) * breite]
        rest = zeile.lstrip(b"\0")
        if rest:
            links = min(links, breite - len(rest))
            rechts = max(rechts, len(zeile.rstrip(b"\0")) - 1)
    return links, oben, rechts, unten


def vergleiche(vorher, nachher):
    """Vergleicht Bilder gleicher Nummer. Gibt je gemeinsamer Nummer (Pixelzahl, Rahmen) zurück und die Prüfsummen
    aller Bilder beider Seiten (für die Suche nach einer Verschiebung). Rahmen None bei gleichem Bild."""
    (ordner_a, liste_a), (ordner_b, liste_b) = vorher, nachher
    unterschiede, summen_a, summen_b = [], [], []
    strom_a, strom_b = lesen(ordner_a, liste_a), lesen(ordner_b, liste_b)
    for nummer in range(max(len(liste_a), len(liste_b))):
        a = next(strom_a) if nummer < len(liste_a) else None
        b = next(strom_b) if nummer < len(liste_b) else None
        if a is not None:
            summen_a.append((liste_a[nummer][1], hashlib.sha1(a).digest()))
        if b is not None:
            summen_b.append((liste_b[nummer][1], hashlib.sha1(b).digest()))
        if a is None or b is None:
            continue
        breite, hoehe = liste_a[nummer][1]
        if liste_a[nummer][1] != liste_b[nummer][1]:
            andere = liste_b[nummer][1]
            unterschiede.append((max(breite * hoehe, andere[0] * andere[1]), None))
        elif a == b:
            unterschiede.append((0, None))
        else:
            m = maske(a, b)
            unterschiede.append((len(m) - m.count(0), rahmen(m, breite)))
    # Die Ströme zu Ende führen, damit ein Fehler von ffmpeg nach dem letzten Bild nicht untergeht.
    next(strom_a, None)
    next(strom_b, None)
    return unterschiede, summen_a, summen_b


def verschiebung(summen_a, summen_b, weit):
    """Sucht k mit vorher[i] == nachher[i + k]. Gibt (k, gleiche Paare, Paare) für das k mit dem größten Anteil
    zurück (bei Gleichstand das kleinste |k|, k ungleich 0), oder None. Ein k zählt nur, wenn sich mindestens die
    Hälfte der kürzeren Aufnahme überlappt."""
    mindestens = max(1, (min(len(summen_a), len(summen_b)) + 1) // 2)
    beste = None
    for k in sorted(range(-weit, weit + 1), key=lambda k: (abs(k), -k)):
        if k == 0:
            continue
        paare = [(summen_a[i], summen_b[i + k]) for i in range(max(0, -k), min(len(summen_a), len(summen_b) - k))]
        if len(paare) < mindestens:
            continue
        gleich = sum(a == b for a, b in paare)
        if beste is None or gleich * beste[2] > beste[1] * len(paare):
            beste = (k, gleich, len(paare))
    return beste


def auswahl(unterschiede, zeilen):
    """Die Bildnummern des Blatts: das erste abweichende und die größten Unterschiede; Nachbarn (weniger als 5 Bilder)
    eines schon gewählten Bildes erst, wenn sonst Zeilen frei blieben."""
    anders = [n for n, (pixel, _) in enumerate(unterschiede) if pixel]
    if not anders or zeilen < 1:
        return []
    nach_groesse = sorted(anders, key=lambda n: (-unterschiede[n][0], n))
    gewaehlt = [anders[0]]
    for abstand in (5, 1):
        for n in nach_groesse:
            if len(gewaehlt) < zeilen and all(abs(n - g) >= abstand for g in gewaehlt):
                gewaehlt.append(n)
    return sorted(gewaehlt)


def schrift(zeilen, x, y, text, punkt=6):
    for zeichen in text:
        punkte = ZEICHEN[zeichen]
        for i, an in enumerate(punkte):
            if an == "1":
                fuellen(zeilen, x + (i % 3) * punkt, y + (i // 3) * punkt, punkt, punkt, WEISS)
        x += 4 * punkt


def fuellen(zeilen, x, y, breite, hoehe, farbe):
    for zeile in zeilen[max(0, y):max(0, y + hoehe)]:
        von = max(0, x) * 3
        bis = min(len(zeile), (x + breite) * 3)
        if bis > von:
            zeile[von:bis] = farbe * ((bis - von) // 3)


def feld(daten, groesse, breite, hoehe):
    """Ein Bild als Liste von Zeilen, rechts und unten grau auf breite x hoehe aufgefüllt."""
    b, h = groesse
    rest = GRAU * (breite - b)
    zeilen = [bytearray(daten[y * b * 3:(y + 1) * b * 3] + rest) for y in range(h)]
    zeilen += [bytearray(GRAU * breite) for _ in range(hoehe - h)]
    return zeilen


def unterschied_bild(a, b, groesse_a, groesse_b, rahmen_, breite, hoehe):
    if groesse_a != groesse_b:
        return [bytearray(MAGENTA * breite) for _ in range(hoehe)]
    dunkel = bytes(w * 35 // 100 for w in range(256))
    daten = bytearray(b.translate(dunkel))
    for treffer in re.finditer(rb"[^\0]+", maske(a, b)):
        daten[treffer.start() * 3:treffer.end() * 3] = MAGENTA * (treffer.end() - treffer.start())
    zeilen = feld(daten, groesse_a, breite, hoehe)
    x0, y0, x1, y1 = rahmen_
    d = 4
    x0, y0, x1, y1 = x0 - 2 * d, y0 - 2 * d, x1 + 2 * d + 1, y1 + 2 * d + 1
    for stelle in ((x0, y0, x1 - x0, d), (x0, y1 - d, x1 - x0, d), (x0, y0, d, y1 - y0), (x1 - d, y0, d, y1 - y0)):
        fuellen(zeilen, *stelle, GELB)
    return zeilen


def blatt(ziel, vorher, nachher, unterschiede, nummern, zielbreite):
    (ordner_a, liste_a), (ordner_b, liste_b) = vorher, nachher
    breite = max(max(liste_a[n][1][0], liste_b[n][1][0]) for n in nummern)
    hoehe = max(max(liste_a[n][1][1], liste_b[n][1][1]) for n in nummern)
    gesamt = 3 * breite + 2 * TRENNER
    rohdaten = bytearray()
    for n in nummern:
        a = next(lesen(ordner_a, liste_a, n, n + 1))
        b = next(lesen(ordner_b, liste_b, n, n + 1))
        pixel, rahmen_ = unterschiede[n]
        kopf = [bytearray(GRAU * gesamt) for _ in range(KOPF)]
        schrift(kopf, 10, 3, f"{n}   {pixel}")
        felder = (feld(a, liste_a[n][1], breite, hoehe), feld(b, liste_b[n][1], breite, hoehe),
                  unterschied_bild(a, b, liste_a[n][1], liste_b[n][1], rahmen_, breite, hoehe))
        for zeile in kopf:
            rohdaten += zeile
        for links, mitte, rechts in zip(*felder):
            rohdaten += links + GRAU * TRENNER + mitte + GRAU * TRENNER + rechts
    gesamthoehe = len(rohdaten) // (gesamt * 3)
    befehl = ["ffmpeg", "-v", "error", "-y", "-f", "rawvideo", "-pix_fmt", "rgb24", "-s", f"{gesamt}x{gesamthoehe}",
              "-i", "-", "-vf", f"scale='min({zielbreite},iw)':-2:flags=area", "-frames:v", "1", "-update", "1", ziel]
    if subprocess.run(befehl, input=bytes(rohdaten)).returncode:
        raise NichtVergleichbar(f"ffmpeg konnte das Blatt nicht schreiben: {ziel}")


def tabelle(ziel, unterschiede, liste_a, liste_b):
    with open(ziel, "w", encoding="utf-8", newline="\n") as datei:
        datei.write("bild,pixel,anteil_prozent,x0,y0,x1,y1\n")
        for n, (pixel, r) in enumerate(unterschiede):
            flaeche = max(liste_a[n][1][0] * liste_a[n][1][1], liste_b[n][1][0] * liste_b[n][1][1])
            ecken = ",".join(map(str, r)) if r else ",,,"
            datei.write(f"{n},{pixel},{100 * pixel / flaeche:.3f},{ecken}\n")


def groessen(liste):
    verschieden = list(dict.fromkeys(g for _, g in liste))
    if len(verschieden) == 1:
        return f"{verschieden[0][0]} x {verschieden[0][1]}"
    erste = next(n for n, (_, g) in enumerate(liste) if g != liste[0][1])
    return (", ".join(f"{b} x {h}" for b, h in verschieden)
            + f" (ACHTUNG: die Größe wechselt in der Aufnahme, ab Bild {erste})")


def main(args):
    p = argparse.ArgumentParser(description="Vergleicht zwei Clip-Aufnahmen Bild für Bild.")
    p.add_argument("vorher")
    p.add_argument("nachher")
    p.add_argument("--out", help="Ordner für vergleich.csv und blatt.png")
    p.add_argument("--zeilen", type=int, default=6, help="Zeilen des Blatts (Standard 6, 0 = kein Blatt)")
    p.add_argument("--breite", type=int, default=1920, help="größte Breite des Blatts in Pixeln (Standard 1920)")
    p.add_argument("--verschiebung", type=int, default=10, help="so viele Bilder weit wird nach Versatz gesucht")
    a = p.parse_args(args)
    ordner_a, ordner_b = os.path.abspath(a.vorher), os.path.abspath(a.nachher)
    aus = os.path.abspath(a.out) if a.out else ordner_b + "-vergleich"
    try:
        vorher, nachher = (ordner_a, bilder(ordner_a)), (ordner_b, bilder(ordner_b))
        unterschiede, summen_a, summen_b = vergleiche(vorher, nachher)
        liste_a, liste_b = vorher[1], nachher[1]
        print(f"Vorher : {ordner_a} ({len(liste_a)} Bilder, {groessen(liste_a)})")
        print(f"Nachher: {ordner_b} ({len(liste_b)} Bilder, {groessen(liste_b)})")
        # Reste eines früheren Laufs in --out würden sonst für diesen gehalten.
        for name in ("vergleich.csv", "blatt.png"):
            if os.path.exists(os.path.join(aus, name)):
                os.remove(os.path.join(aus, name))
        anders = [n for n, (pixel, _) in enumerate(unterschiede) if pixel]
        if not anders and len(liste_a) == len(liste_b):
            print(f"Ergebnis: GLEICH - alle {len(liste_a)} Bilder Pixel für Pixel gleich.")
            return 0

        versatz = verschiebung(summen_a, summen_b, a.verschiebung)
        gleich_ohne_versatz = len(unterschiede) - len(anders)
        if versatz and versatz[1] == versatz[2] and anders:
            k, _, paare = versatz
            richtung = "später" if k > 0 else "früher"
            print(f"Ergebnis: VERSCHOBEN um {abs(k)} Bild(er): nachher zeigt dasselbe {richtung} (Bild i von vorher ist "
                  f"Bild i{k:+d} von nachher), alle {paare} überlappenden Bilder gleich.")
        else:
            print("Ergebnis: VERSCHIEDEN.")
            # Nur ein Hinweis, wenn der Versatz klar besser passt als gleiche Nummern.
            if versatz and versatz[1] >= 0.8 * versatz[2] and versatz[1] > gleich_ohne_versatz:
                print(f"Hinweis: um {versatz[0]:+d} verschoben sind {versatz[1]} von {versatz[2]} Bildern gleich, "
                      f"bei gleicher Nummer {gleich_ohne_versatz} von {len(unterschiede)}.")

        if len(liste_a) != len(liste_b):
            print(f"Bildzahl: vorher {len(liste_a)}, nachher {len(liste_b)}.")
        if anders:
            erste, groesste = anders[0], max(anders, key=lambda n: unterschiede[n][0])
            flaeche = liste_a[groesste][1][0] * liste_a[groesste][1][1]
            print(f"Abweichend bei gleicher Nummer: {len(anders)} von {len(unterschiede)} Bildern; erstes Bild {erste} "
                  f"({unterschiede[erste][0]} Pixel), größtes Bild {groesste} ({unterschiede[groesste][0]} Pixel, "
                  f"{100 * unterschiede[groesste][0] / flaeche:.2f} %).")
            os.makedirs(aus, exist_ok=True)
            tabelle(os.path.join(aus, "vergleich.csv"), unterschiede, liste_a, liste_b)
            print(f"Tabelle: {os.path.join(aus, 'vergleich.csv')}")
            nummern = auswahl(unterschiede, a.zeilen)
            if nummern:
                ziel = os.path.join(aus, "blatt.png")
                blatt(ziel, vorher, nachher, unterschiede, nummern, a.breite)
                print(f"Blatt  : {ziel} (Bilder {', '.join(map(str, nummern))})")
        else:
            print("Alle Bilder mit gleicher Nummer sind gleich.")
        return 1
    except NichtVergleichbar as fehler:
        print(f"Nicht vergleichbar: {fehler}", file=sys.stderr)
        return 2


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
