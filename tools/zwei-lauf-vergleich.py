"""Fuehrt einen Erzeuger zweimal aus und vergleicht die SHA-256 aller Ausgabedateien: bitgleich oder nicht (Issue #500).

Zwei Arten, je nachdem, ob der Erzeuger einen Ausgabeordner annimmt (normales Python 3, ohne Zusatzpakete):

    python tools/zwei-lauf-vergleich.py --arbeit tmp/zl -- python erzeugen.py --out '{aus}'
        {aus} wird durch einen leeren Ordner ersetzt, je Lauf neu und beide Male unter demselben Pfad. Danach liegen die
        Ausgaben in lauf1/ und lauf2/ eines neuen Ordners unter --arbeit (jeder Aufruf legt einen neuen an).
        Die Anfuehrungszeichen braucht PowerShell: ohne sie liest sie {aus} als Skriptblock.

    python tools/zwei-lauf-vergleich.py --ausgabe design/proben/x/runde-2 -- python design/proben/x/bauen.py
        Fuer Erzeuger mit festem Ziel: verglichen wird, was ein Lauf in diesem Ordner neu schreibt. Dateien, die schon
        vorher da lagen und nicht angefasst werden, werden nicht verglichen und am Ende genannt; schreibt nur einer der
        Laeufe eine Datei, ist das ein Unterschied. Ueberschrieben wird nur, was der Erzeuger selbst ueberschreibt.
        "Geschrieben" heisst: Aenderungszeit oder Groesse ist neu. Wer die alte Zeit wiederherstellt, faellt unter
        die nicht verglichenen Dateien.

    --ohne "*.blend"   Dateien, die nicht verglichen werden (Muster auf den Pfad im Ausgabeordner, mehrfach moeglich).
                       Blender schreibt Datum und Renderzeit in gerenderte PNGs, solche Bilder sind nie bitgleich.

Blender nie direkt aufrufen, sondern ueber tools/blender-start.py: ohne --python-exit-code endet Blender auch nach
einem Abbruch mit 0. Ein direkter Aufruf ohne diese Angabe vor dem Skript wird abgelehnt, auch mit etwas davor
(nice -n 10 blender.exe ...); Huellen, in denen Blender nicht als eigenes Wort steht (tools/models/gegenstaende_bauen.sh,
bash -c "..."), erkennt das Werkzeug nicht, ihr Rueckgabewert belegt nichts.

Ein Zwischenspeicher macht den zweiten Lauf wertlos: Ist SILVERASH_MUSIK_CACHE gesetzt, lesen die Musik-Erzeuger im
zweiten Lauf die Rohspuren des ersten (es kommt eine Warnung).

Rueckgabewert 0: bitgleich. 1: Unterschied. 2: nichts verglichen (falscher Aufruf, ein Lauf endet mit Fehler oder
schreibt keine Datei) -- dann ist nichts belegt.
"""

import argparse
import fnmatch
import hashlib
import os
import subprocess
import sys
import tempfile

PLATZHALTER = "{aus}"
CACHES = ("SILVERASH_MUSIK_CACHE",)
NENNEN = 20
BLENDER_SKRIPT = ("-P", "--python", "--python-expr", "--python-text")


class Abbruch(Exception):
    pass


def stand(ordner):
    """{relativer Pfad: (Aenderungszeit, Groesse)} aller Dateien unter ordner, ohne __pycache__."""
    funde = {}
    for wurzel, unterordner, namen in os.walk(ordner):
        unterordner[:] = [u for u in unterordner if u != "__pycache__"]
        for name in namen:
            pfad = os.path.join(wurzel, name)
            info = os.stat(pfad)
            funde[os.path.relpath(pfad, ordner).replace(os.sep, "/")] = (info.st_mtime_ns, info.st_size)
    return funde


def summe(pfad):
    h = hashlib.sha256()
    with open(pfad, "rb") as datei:
        for block in iter(lambda: datei.read(1 << 20), b""):
            h.update(block)
    return h.hexdigest()


def ausgenommen(rel, ohne):
    return any(fnmatch.fnmatch(rel, muster) for muster in ohne)


def blender_ohne_fehlercode(befehl):
    """Startet der Befehl Blender selbst (auch hinter nice o. ae.), ohne --python-exit-code vor dem ersten Skript?"""
    for stelle, teil in enumerate(befehl):
        name, endung = os.path.splitext(os.path.basename(teil).lower())
        if not name.startswith("blender") or endung not in ("", ".exe"):
            continue
        rest = befehl[stelle + 1:]
        if "--" in rest:
            rest = rest[:rest.index("--")]
        # Further back, only Blender's own options tell a start from a path handed on (blender-start.py --blender ...).
        if stelle and not any(wort in ("-b", "--background", *BLENDER_SKRIPT) for wort in rest):
            continue
        # Blender reads its arguments in order: a flag behind the script, or among the script's own, does not count.
        erstes = next((wort for wort in rest if wort == "--python-exit-code" or wort in BLENDER_SKRIPT), None)
        if erstes != "--python-exit-code":
            return True
    return False


def lauf(nummer, befehl, ordner, ohne):
    """Ein Lauf; liefert ({relativer Pfad: SHA-256} der geschriebenen Dateien, Anzahl ausgenommener Dateien)."""
    vorher = stand(ordner)
    print(f"--- Lauf {nummer}", flush=True)
    try:
        code = subprocess.run([teil.replace(PLATZHALTER, ordner) for teil in befehl]).returncode
    except OSError as fehler:
        raise Abbruch(f"Lauf {nummer} startet nicht: {befehl[0]}: {fehler}")
    if code != 0:
        raise Abbruch(f"Lauf {nummer} endet mit Fehler (Rueckgabewert {code}). Nichts verglichen.")
    geschrieben = [rel for rel, info in stand(ordner).items() if vorher.get(rel) != info]
    behalten = [rel for rel in geschrieben if not ausgenommen(rel, ohne)]
    if not behalten:
        raise Abbruch(f"Lauf {nummer} hat in {ordner} keine Datei geschrieben, die verglichen wird. Nichts verglichen.")
    return {rel: summe(os.path.join(ordner, rel)) for rel in behalten}, len(geschrieben) - len(behalten)


def getrennte_ordner(befehl, arbeit, ohne):
    """Beide Laeufe schreiben nacheinander in denselben leeren Pfad (er darf so in den Ausgaben stehen), dann umbenannt."""
    if not any(PLATZHALTER in teil for teil in befehl):
        raise Abbruch(f"Mit --arbeit muss der Befehl {PLATZHALTER} enthalten (den Ausgabeordner). In PowerShell in Anfuehrungszeichen.")
    os.makedirs(arbeit, exist_ok=True)
    neu = tempfile.mkdtemp(prefix="zweilauf-", dir=os.path.abspath(arbeit))
    aus = os.path.join(neu, "aus")
    ergebnisse = []
    for nummer in (1, 2):
        os.mkdir(aus)
        ergebnisse.append(lauf(nummer, befehl, aus, ohne))
        os.rename(aus, os.path.join(neu, f"lauf{nummer}"))
    print(f"Ausgaben: {neu}")
    return ergebnisse


def fester_ordner(befehl, ausgabe, ohne):
    """Die beiden Laeufe und dazu die Dateien im Ordner, die keiner von ihnen geschrieben hat."""
    ordner = os.path.abspath(ausgabe)
    os.makedirs(ordner, exist_ok=True)
    ergebnisse = [lauf(nummer, befehl, ordner, ohne) for nummer in (1, 2)]
    geschrieben = set(ergebnisse[0][0]) | set(ergebnisse[1][0])
    return ergebnisse, sorted(rel for rel in stand(ordner) if rel not in geschrieben and not ausgenommen(rel, ohne))


def nennen(unberuehrt):
    """Zeilen zu den Dateien, die da liegen, aber nicht verglichen wurden."""
    if not unberuehrt:
        return []
    zeilen = [f"{len(unberuehrt)} Datei(en) lagen schon da und wurden nicht geschrieben: nicht verglichen"]
    zeilen += [f"  {rel}" for rel in unberuehrt[:NENNEN]]
    if len(unberuehrt) > NENNEN:
        zeilen.append(f"  ... und {len(unberuehrt) - NENNEN} weitere")
    return zeilen


def vergleichen(erster, zweiter):
    """Zeilen zu allen Unterschieden; leer heisst bitgleich."""
    zeilen = []
    for rel in sorted(set(erster) | set(zweiter)):
        a, b = erster.get(rel), zweiter.get(rel)
        if a is None:
            zeilen.append(f"  nur in Lauf 2 geschrieben: {rel}")
        elif b is None:
            zeilen.append(f"  nur in Lauf 1 geschrieben: {rel}")
        elif a != b:
            zeilen.append(f"  verschieden: {rel}  Lauf 1 {a[:16]}  Lauf 2 {b[:16]}")
    return zeilen


def main(argv):
    if "--" in argv:
        trenner = argv.index("--")
        eigene, befehl = argv[:trenner], argv[trenner + 1:]
    else:
        eigene, befehl = argv, []
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter,
                                     usage="%(prog)s (--arbeit ORDNER | --ausgabe ORDNER) [--ohne MUSTER] -- BEFEHL ...")
    ziel = parser.add_mutually_exclusive_group(required=True)
    ziel.add_argument("--arbeit", help="Ordner fuer die beiden Laeufe; der Befehl schreibt nach {aus}")
    ziel.add_argument("--ausgabe", help="fester Ausgabeordner des Erzeugers")
    parser.add_argument("--ohne", action="append", default=[], help="Dateimuster, das nicht verglichen wird")
    args = parser.parse_args(eigene)
    if not befehl:
        parser.error("nach -- fehlt der Befehl")
    if blender_ohne_fehlercode(befehl):
        parser.error("Blender direkt ohne --python-exit-code endet auch nach einem Abbruch mit 0. Starte es ueber "
                     "tools/blender-start.py.")
    for name in CACHES:
        if os.environ.get(name):
            print(f"WARNUNG: {name} ist gesetzt: Lauf 2 kann lesen, was Lauf 1 gerechnet hat. Fuer den Beleg leeren.")
    unberuehrt = []
    try:
        if args.arbeit:
            (erster, weg1), (zweiter, weg2) = getrennte_ordner(befehl, args.arbeit, args.ohne)
        else:
            ((erster, weg1), (zweiter, weg2)), unberuehrt = fester_ordner(befehl, args.ausgabe, args.ohne)
    except (Abbruch, OSError) as fehler:
        print(f"FEHLER: {fehler}")
        return 2
    if weg1 or weg2:
        print(f"Ausgenommen durch --ohne: {max(weg1, weg2)} Datei(en)")
    for zeile in nennen(unberuehrt):
        print(zeile)
    zeilen = vergleichen(erster, zweiter)
    if zeilen:
        print(f"NICHT BITGLEICH: {len(zeilen)} von {len(set(erster) | set(zweiter))} Datei(en)")
        print("\n".join(zeilen))
        return 1
    print(f"BITGLEICH: {len(erster)} Datei(en), SHA-256 in beiden Laeufen gleich")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
