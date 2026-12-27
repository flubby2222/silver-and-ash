"""Traegt die Changelog-Zeile und die Zeile(n) der Spieltest-Liste eines Pull Requests ein (Issue #1724).

Aufruf (im Arbeitsplatz oder mit --ordner):
    python tools/pr-eintrag.py --abschnitt Behoben --zeilen tmp/zeilen.md --nach 150

--zeilen  Datei (UTF-8): erste Zeile die Changelog-Zeile ("- ..."), danach eine oder mehrere
          Tabellenzeilen der Spieltest-Liste ("| 151 | ... |"). Leerzeilen zaehlen nicht.
--abschnitt  Unterabschnitt von "Unveroeffentlicht": Hinzugefuegt, Geändert oder Behoben, wie im Changelog.
--nach    Anker: Nummer der Zeile der Spieltest-Liste, hinter die die neuen Zeilen kommen.
--ordner  Wurzel der Arbeitskopie (Vorgabe: der aktuelle Ordner).

Die Changelog-Zeile kommt ganz oben in den Abschnitt (docs/changelog-und-listen.md). Geschrieben wird
erst, wenn alles geprueft ist: entweder beide Dateien oder keine (laesst sich eine nicht schreiben, kommt
die andere auf ihren alten Stand zurueck). Exit 0 = eingetragen, 1 = abgebrochen,
2 = falscher Aufruf.
"""
import argparse
import re
import sys
from pathlib import Path

CHANGELOG = "CHANGELOG.md"
LISTE = "docs/spieltest-liste.md"
NUMMER = re.compile(r"^\|\s*(\d+)\s*\|")


class Abbruch(Exception):
    pass


def lesen(pfad):
    """Zeilen und Zeilenende der Datei; ein BOM bleibt als Zeichen der ersten Zeile erhalten."""
    try:
        text = pfad.read_bytes().decode("utf-8")
    except (OSError, UnicodeDecodeError) as fehler:
        raise Abbruch(f"{pfad} ist nicht lesbar: {fehler}")
    ende = "\r\n" if "\r\n" in text else "\n"
    zeilen = text.split(ende)
    if any(z.startswith(("<<<<<<< ", ">>>>>>> ")) for z in zeilen):
        raise Abbruch(f"{pfad} enthaelt noch Konfliktmarken.")
    return zeilen, ende


def neue_zeilen(pfad):
    try:
        alle = [z.rstrip() for z in Path(pfad).read_text(encoding="utf-8-sig").splitlines() if z.strip()]
    except (OSError, UnicodeDecodeError) as fehler:
        raise Abbruch(f"{pfad} ist nicht lesbar: {fehler}")
    if len(alle) < 2 or not alle[0].startswith("- "):
        raise Abbruch("Erwartet: erste Zeile '- ...' (Changelog), danach mindestens eine Zeile '| Nr | ... |'.")
    for zeile in alle[1:]:
        if not NUMMER.match(zeile) or not zeile.endswith("|"):
            raise Abbruch(f"Keine Zeile der Spieltest-Liste: {zeile[:60]}")
    return alle[0], alle[1:]


def mit_changelog_zeile(zeilen, abschnitt, neu):
    anfang = next((i for i, z in enumerate(zeilen) if z.startswith("## [Unveröffentlicht]")), None)
    if anfang is None:
        raise Abbruch(f"{CHANGELOG} hat keinen Abschnitt '## [Unveröffentlicht]'.")
    ende = next((i for i in range(anfang + 1, len(zeilen)) if zeilen[i].startswith("## [")), len(zeilen))
    if neu in (z.rstrip() for z in zeilen):
        raise Abbruch("Die Changelog-Zeile steht schon im Changelog.")
    kopf = next((i for i in range(anfang + 1, ende) if zeilen[i].rstrip() == f"### {abschnitt}"), None)
    if kopf is None:
        da = [z[4:].strip() for z in zeilen[anfang:ende] if z.startswith("### ")]
        raise Abbruch(f"Unter 'Unveröffentlicht' gibt es keinen Abschnitt '### {abschnitt}' (da: {', '.join(da) or 'keiner'}).")
    stelle = kopf + 1
    erste = next((i for i in range(stelle, ende) if zeilen[i].strip()), None)
    if erste is not None and zeilen[erste].startswith("- "):
        stelle = erste
    return zeilen[:stelle] + [neu] + zeilen[stelle:]


def spalten(zeile):
    return len(re.findall(r"(?<!\\)\|", zeile)) - 1


def mit_listen_zeilen(zeilen, nach, neu):
    nummern = [int(m[1]) for z in zeilen if (m := NUMMER.match(z))]
    dazu = [int(NUMMER.match(z)[1]) for z in neu]
    doppelt = sorted({n for n in dazu if n in nummern or dazu.count(n) > 1})
    if doppelt:
        raise Abbruch(f"Nummer doppelt: {', '.join(map(str, doppelt))} (naechste freie: {max(nummern, default=0) + 1}).")
    anker = [i for i, z in enumerate(zeilen) if (m := NUMMER.match(z)) and int(m[1]) == nach]
    if not anker:
        raise Abbruch(f"Anker-Nummer {nach} steht nicht in {LISTE} (hoechste Nummer: {max(nummern, default=0)}).")
    if len(anker) > 1:
        raise Abbruch(f"Anker-Nummer {nach} steht {len(anker)}-mal in {LISTE}; erst von Hand bereinigen.")
    for zeile in neu:
        if spalten(zeile) != spalten(zeilen[anker[0]]):
            raise Abbruch(f"Zeile {NUMMER.match(zeile)[1]} hat {spalten(zeile)} Spalten, die Tabelle hat {spalten(zeilen[anker[0]])}.")
    return zeilen[: anker[0] + 1] + neu + zeilen[anker[0] + 1 :]


def schreiben(neu):
    """Alle Dateien oder keine. neu = [(pfad, neuer Inhalt)]."""
    alt = [(pfad, pfad.read_bytes()) for pfad, _ in neu]
    try:
        for pfad, inhalt in neu:
            pfad.write_bytes(inhalt)
    except OSError as fehler:
        for pfad, inhalt in alt:
            try:
                if pfad.read_bytes() != inhalt:
                    pfad.write_bytes(inhalt)
            except OSError:
                raise Abbruch(f"{fehler}. ACHTUNG: {pfad} liess sich nicht zuruecksetzen, bitte pruefen.")
        raise Abbruch(f"Schreiben fehlgeschlagen: {fehler}")


def eintragen(ordner, abschnitt, datei, nach):
    ordner = Path(ordner)
    zeile, reihen = neue_zeilen(datei)
    changelog, ende_c = lesen(ordner / CHANGELOG)
    liste, ende_l = lesen(ordner / LISTE)
    changelog = mit_changelog_zeile(changelog, abschnitt, zeile)
    liste = mit_listen_zeilen(liste, nach, reihen)
    schreiben([(ordner / CHANGELOG, ende_c.join(changelog).encode("utf-8")),
               (ordner / LISTE, ende_l.join(liste).encode("utf-8"))])
    return len(reihen)


def main(argumente=None):
    parser = argparse.ArgumentParser(description="Changelog- und Spieltest-Zeile eintragen.", allow_abbrev=False)
    parser.add_argument("--abschnitt", required=True)
    parser.add_argument("--zeilen", required=True)
    parser.add_argument("--nach", required=True, type=int)
    parser.add_argument("--ordner", default=".")
    a = parser.parse_args(argumente)
    try:
        anzahl = eintragen(a.ordner, a.abschnitt, a.zeilen, a.nach)
    except Abbruch as fehler:
        print(f"Abgebrochen, nichts geschrieben: {fehler}")
        return 1
    print(f"Eingetragen: 1 Zeile unter '{a.abschnitt}', {anzahl} in der Spieltest-Liste nach Nr. {a.nach}.")
    return 0


if __name__ == "__main__":
    for strom in (sys.stdout, sys.stderr):
        if hasattr(strom, "reconfigure"):
            strom.reconfigure(encoding="utf-8", errors="replace")
    sys.exit(main())
