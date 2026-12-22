"""Zieht das Kanban-Board (GitHub-Projekt 1 von flubby2222) nach (Issue #308).

Aufruf:
  python tools/board.py                                        Vorschau aller Aenderungen
  python tools/board.py --anwenden                             dieselben Aenderungen schreiben
  python tools/board.py --setze 1389 "In Arbeit"               Vorschau fuer eine Karte
  python tools/board.py --setze 1389 "In Arbeit" --anwenden    eine Karte setzen

Ohne --anwenden liest das Skript nur. Es aendert nie ein Datum und loescht nie eine Karte.
Exitcode 0: fertig; 1: mindestens ein Schreiben gescheitert; 2: Abbruch, nichts geschrieben.
Die Regeln stehen in docs/changelog-und-listen.md, Abschnitt "Board nachziehen".
"""

import argparse
import json
import subprocess
import sys
from dataclasses import dataclass
from datetime import date

BESITZER = "flubby2222"
PROJEKT = "1"
REPO = "flubby2222/silver-and-ash"
# Obergrenze je Liste. Wird sie erreicht, bricht das Skript ab, statt mit einem Teil zu rechnen.
LIMIT = 5000

BACKLOG = "Backlog"
TERMIN = "Termin Anfangen"
DEADLINE = "Deadline Beachten"
ARBEIT = "In Arbeit"
REVIEW = "Review"
FERTIG = "Fertig"
SPALTEN = (BACKLOG, TERMIN, DEADLINE, ARBEIT, REVIEW, FERTIG)

STATUSFELD = "Status"
FELD_BEGINN = "Beginn"
FELD_FAELLIG = "Fällig"


class Abbruch(Exception):
    """Etwas fehlt oder ist unvollstaendig; weiterrechnen waere falsch."""


@dataclass(frozen=True)
class Karte:
    nummer: int
    item_id: str
    spalte: str | None
    titel: str = ""
    beginn: date | None = None
    faellig: date | None = None


@dataclass(frozen=True)
class Inhalt:
    """Ein Issue oder Pull Request des Repositorys."""

    nummer: int
    ist_pr: bool
    offen: bool
    titel: str = ""


@dataclass(frozen=True)
class Aenderung:
    nummer: int
    titel: str
    von: str | None  # None: die Karte hat keine Spalte oder fehlt
    nach: str
    grund: str
    item_id: str | None  # None: die Karte fehlt und wird erst angelegt
    ist_pr: bool = False


@dataclass(frozen=True)
class Meldung:
    nummer: int
    titel: str
    text: str


# ---------------------------------------------------------------- Entscheidung (ohne gh)

def zeitraum_begonnen(beginn: date | None, faellig: date | None, heute: date) -> bool:
    """Ab Beginn; fehlt Beginn, ab dem Faelligkeitstag."""
    start = beginn or faellig
    return start is not None and start <= heute


def ziel_fuer(karte: Karte, inhalt: Inhalt, prs_zum_issue: list[int], pr_ohne_issue: bool,
              heute: date) -> tuple[str | None, str]:
    """(Zielspalte, Grund). Ohne Zielspalte bleibt die Karte stehen; dann ist ein Grund eine Meldung."""
    if not inhalt.offen:
        return FERTIG, "PR gemergt oder geschlossen" if inhalt.ist_pr else "Issue geschlossen"

    if inhalt.ist_pr:
        if pr_ohne_issue:
            return REVIEW, "offener PR ohne Issue"
        return None, ""

    if prs_zum_issue:
        return REVIEW, "offener PR " + ", ".join(f"#{n}" for n in prs_zum_issue) + " schliesst das Issue"

    hat_termin = karte.beginn is not None or karte.faellig is not None
    begonnen = zeitraum_begonnen(karte.beginn, karte.faellig, heute)

    if karte.spalte is None:
        if begonnen:
            return DEADLINE, "ohne Spalte, Zeitraum laeuft"
        if hat_termin:
            return TERMIN, "ohne Spalte, hat einen Termin"
        return BACKLOG, "ohne Spalte, ohne Termin"
    if karte.spalte == TERMIN:
        if begonnen:
            return DEADLINE, "Zeitraum hat begonnen"
        return None, "" if hat_termin else "steht in Termin Anfangen, hat aber keinen Termin"
    if karte.spalte == REVIEW:
        return None, "steht in Review, aber kein offener PR zeigt darauf"
    if karte.spalte == FERTIG:
        return None, "steht in Fertig, das Issue ist aber offen"
    if karte.spalte == BACKLOG and hat_termin:
        return None, "steht im Backlog, hat aber einen Termin"
    return None, ""


def plane(karten: list[Karte], inhalte: dict[int, Inhalt], offene_prs: dict[int, set[int]],
          heute: date) -> tuple[list[Aenderung], list[Meldung]]:
    """offene_prs: PR-Nummer -> Nummern der Issues, die er schliesst (leer: PR ohne Issue)."""
    prs_je_issue: dict[int, list[int]] = {}
    for pr, issues in sorted(offene_prs.items()):
        for issue in issues:
            prs_je_issue.setdefault(issue, []).append(pr)

    aenderungen: list[Aenderung] = []
    meldungen: list[Meldung] = []
    vorhanden = set()

    for karte in sorted(karten, key=lambda k: k.nummer):
        vorhanden.add(karte.nummer)
        inhalt = inhalte.get(karte.nummer)
        if inhalt is None:
            meldungen.append(Meldung(karte.nummer, karte.titel, "Stand des Inhalts unbekannt"))
            continue
        ohne_issue = karte.nummer in offene_prs and not offene_prs[karte.nummer]
        ziel, grund = ziel_fuer(karte, inhalt, prs_je_issue.get(karte.nummer, []), ohne_issue, heute)
        if ziel is None:
            if grund:
                meldungen.append(Meldung(karte.nummer, inhalt.titel, grund))
        elif ziel != karte.spalte:
            aenderungen.append(Aenderung(karte.nummer, inhalt.titel, karte.spalte, ziel, grund,
                                         karte.item_id, inhalt.ist_pr))

    for nummer, inhalt in sorted(inhalte.items()):
        if nummer in vorhanden or not inhalt.offen:
            continue
        if inhalt.ist_pr:
            if nummer not in offene_prs or offene_prs[nummer]:
                continue
            ziel, grund = REVIEW, "offener PR ohne Issue fehlt auf dem Board"
        else:
            # Eine fehlende Karte hat noch keine Datumsfelder, also auch keinen Termin.
            ziel, grund = ziel_fuer(Karte(nummer, "", None), inhalt, prs_je_issue.get(nummer, []), False, heute)
            grund = grund if ziel == REVIEW else "offenes Issue fehlt auf dem Board"
        aenderungen.append(Aenderung(nummer, inhalt.titel, None, ziel, grund, None, inhalt.ist_pr))

    return aenderungen, meldungen


# ---------------------------------------------------------------- Antworten von gh auswerten (ohne gh)

def pruefe_vollstaendig(was: str, anzahl: int, gesamt: int | None, limit: int) -> None:
    abgeschnitten = anzahl < gesamt if gesamt is not None else anzahl >= limit
    if abgeschnitten:
        von = f" von {gesamt}" if gesamt is not None else ""
        raise Abbruch(f"{was}: nur {anzahl}{von} Eintraege gelesen (Limit {limit}). "
                      "LIMIT in tools/board.py erhoehen.")


def _datum(eintrag: dict, feld: str) -> date | None:
    for name, wert in eintrag.items():
        if name.lower() == feld.lower() and wert:
            return date.fromisoformat(wert)
    return None


def karten_aus(antwort: dict, limit: int = LIMIT) -> list[Karte]:
    """Aus `gh project item-list`. Entwuerfe und Karten fremder Repositorys bleiben unberuehrt."""
    eintraege = antwort["items"]
    pruefe_vollstaendig("Board", len(eintraege), antwort.get("totalCount"), limit)
    karten = []
    for eintrag in eintraege:
        inhalt = eintrag.get("content") or {}
        if inhalt.get("type") not in ("Issue", "PullRequest"):
            continue
        if str(inhalt.get("repository", "")).lower() != REPO.lower():
            continue
        karten.append(Karte(inhalt["number"], eintrag["id"], eintrag.get("status") or None,
                            inhalt.get("title", ""), _datum(eintrag, FELD_BEGINN), _datum(eintrag, FELD_FAELLIG)))
    return karten


def inhalte_aus(issues: list[dict], prs: list[dict], limit: int = LIMIT) -> dict[int, Inhalt]:
    """Aus `gh issue list` und `gh pr list`, je mit --state all."""
    inhalte = {}
    for was, liste, ist_pr in (("Issues", issues, False), ("Pull Requests", prs, True)):
        pruefe_vollstaendig(was, len(liste), None, limit)
        for e in liste:
            inhalte[e["number"]] = Inhalt(e["number"], ist_pr, e["state"] == "OPEN", e.get("title", ""))
    return inhalte


def offene_prs_aus(prs: list[dict], limit: int = LIMIT) -> dict[int, set[int]]:
    """Aus `gh pr list --state open --json number,closingIssuesReferences`."""
    pruefe_vollstaendig("Offene Pull Requests", len(prs), None, limit)
    ergebnis = {}
    for pr in prs:
        issues = set()
        for ref in pr.get("closingIssuesReferences") or []:
            repo = ref.get("repository") or {}
            name = f"{(repo.get('owner') or {}).get('login', '')}/{repo.get('name', '')}"
            if name.lower() == REPO.lower():
                issues.add(ref["number"])
        ergebnis[pr["number"]] = issues
    return ergebnis


def statusfeld_aus(antwort: dict) -> tuple[str, dict[str, str]]:
    """(ID des Statusfelds, Spaltenname -> Options-ID) aus `gh project field-list`."""
    felder = {f["name"]: f for f in antwort["fields"]}
    fehlt = [n for n in (STATUSFELD, FELD_BEGINN, FELD_FAELLIG) if n not in felder]
    if fehlt:
        raise Abbruch("Diese Felder fehlen im Projekt: " + ", ".join(fehlt))
    optionen = {o["name"]: o["id"] for o in felder[STATUSFELD].get("options", [])}
    fehlt = [s for s in SPALTEN if s not in optionen]
    if fehlt:
        raise Abbruch("Diese Spalten fehlen im Statusfeld: " + ", ".join(fehlt))
    return felder[STATUSFELD]["id"], optionen


# ---------------------------------------------------------------- gh

def rufe_gh(argumente: list[str]) -> str:
    try:
        lauf = subprocess.run(["gh", *argumente], capture_output=True, encoding="utf-8", timeout=600)
    except (OSError, subprocess.TimeoutExpired) as fehler:
        raise Abbruch(f"gh {' '.join(argumente[:2])}: {fehler}") from fehler
    if lauf.returncode != 0:
        raise Abbruch(f"gh {' '.join(argumente[:2])}: {lauf.stderr.strip()}")
    return lauf.stdout


def _json(gh, argumente: list[str]):
    ausgabe = gh(argumente)
    try:
        return json.loads(ausgabe)
    except ValueError as fehler:
        raise Abbruch(f"gh {' '.join(argumente[:2])}: keine lesbare JSON-Antwort") from fehler


def lies_karten(gh) -> list[Karte]:
    return karten_aus(_json(gh, ["project", "item-list", PROJEKT, "--owner", BESITZER,
                                 "--limit", str(LIMIT), "--format", "json"]))


def lies_statusfeld(gh) -> tuple[str, dict[str, str]]:
    return statusfeld_aus(_json(gh, ["project", "field-list", PROJEKT, "--owner", BESITZER,
                                     "--limit", "100", "--format", "json"]))


def lies_stand(gh) -> tuple[dict[int, Inhalt], dict[int, set[int]]]:
    gemeinsam = ["--repo", REPO, "--limit", str(LIMIT), "--json"]
    issues = _json(gh, ["issue", "list", "--state", "all", *gemeinsam, "number,state,title"])
    prs = _json(gh, ["pr", "list", "--state", "all", *gemeinsam, "number,state,title"])
    offen = _json(gh, ["pr", "list", "--state", "open", *gemeinsam, "number,closingIssuesReferences"])
    return inhalte_aus(issues, prs), offene_prs_aus(offen)


def schreibe(gh, aenderungen: list[Aenderung], feld_id: str, optionen: dict[str, str]) -> int:
    """Schreibt die Aenderungen einzeln; Rueckgabe: Zahl der gescheiterten."""
    if not aenderungen:
        return 0
    projekt_id = _json(gh, ["project", "view", PROJEKT, "--owner", BESITZER, "--format", "json"])["id"]
    gescheitert = 0
    for a in aenderungen:
        try:
            item_id = a.item_id
            if item_id is None:
                art = "pull" if a.ist_pr else "issues"
                item_id = _json(gh, ["project", "item-add", PROJEKT, "--owner", BESITZER,
                                     "--url", f"https://github.com/{REPO}/{art}/{a.nummer}",
                                     "--format", "json"])["id"]
            gh(["project", "item-edit", "--id", item_id, "--project-id", projekt_id,
                "--field-id", feld_id, "--single-select-option-id", optionen[a.nach]])
            print(f"  geschrieben: #{a.nummer} -> {a.nach}")
        except (Abbruch, KeyError) as fehler:
            gescheitert += 1
            print(f"  GESCHEITERT: #{a.nummer} -> {a.nach}: {fehler}")
    return gescheitert


# ---------------------------------------------------------------- Befehl

def zeile(a: Aenderung) -> str:
    von = a.von or ("(fehlt)" if a.item_id is None else "(ohne Spalte)")
    return f"  #{a.nummer:<5} {von:<17} -> {a.nach:<17} {a.grund} | {a.titel[:60]}"


def plane_einzeln(gh, nummer: int, spalte: str) -> list[Aenderung]:
    karte = next((k for k in lies_karten(gh) if k.nummer == nummer), None)
    if karte is not None:
        if karte.spalte == spalte:
            return []
        return [Aenderung(nummer, karte.titel, karte.spalte, spalte, "--setze", karte.item_id)]
    inhalt = _json(gh, ["api", f"repos/{REPO}/issues/{nummer}"])
    return [Aenderung(nummer, inhalt.get("title", ""), None, spalte, "--setze", None, "pull_request" in inhalt)]


def main(argv: list[str] | None = None, gh=rufe_gh, heute: date | None = None) -> int:
    parser = argparse.ArgumentParser(description="Kanban-Board nachziehen (ohne --anwenden nur Vorschau).",
                                     allow_abbrev=False)
    parser.add_argument("--anwenden", action="store_true", help="die Aenderungen wirklich schreiben")
    parser.add_argument("--setze", nargs=2, metavar=("NUMMER", "SPALTE"), help="eine Karte setzen")
    args = parser.parse_args(argv)

    nummer = spalte = None
    if args.setze:
        roh, name = args.setze
        if not roh.lstrip("#").isdecimal():
            parser.error(f"keine Nummer: {roh}")
        nummer = int(roh.lstrip("#"))
        spalte = next((s for s in SPALTEN if s.lower() == name.lower()), None)
        if spalte is None:
            parser.error(f"unbekannte Spalte '{name}'; es gibt: {', '.join(SPALTEN)}")

    try:
        feld_id, optionen = lies_statusfeld(gh)
        meldungen: list[Meldung] = []
        if nummer is not None:
            aenderungen = plane_einzeln(gh, nummer, spalte)
            if not aenderungen:
                print(f"#{nummer} steht schon in {spalte}.")
        else:
            # Erst die Karten, dann die Staende: so ist jede gelesene Karte in den Listen schon enthalten.
            karten = lies_karten(gh)
            inhalte, offene_prs = lies_stand(gh)
            aenderungen, meldungen = plane(karten, inhalte, offene_prs, heute or date.today())
            print(f"Gelesen: {len(karten)} Karten, {len(offene_prs)} offene PRs.")

        kopf = "Aenderungen" if args.anwenden else "Geplante Aenderungen"
        print(f"{kopf}: {len(aenderungen)}")
        for a in aenderungen:
            print(zeile(a))
        if meldungen:
            print(f"Nur gemeldet, nicht verschoben: {len(meldungen)}")
            for m in meldungen:
                print(f"  #{m.nummer:<5} {m.text} | {m.titel[:60]}")

        if not args.anwenden:
            print("Vorschau: nichts geschrieben. Schreiben mit --anwenden.")
            return 0
        gescheitert = schreibe(gh, aenderungen, feld_id, optionen)
        if gescheitert:
            print(f"{gescheitert} von {len(aenderungen)} Aenderungen sind gescheitert.")
        return 1 if gescheitert else 0
    except Abbruch as fehler:
        print(f"Abbruch: {fehler}", file=sys.stderr)
        return 2


if __name__ == "__main__":
    for strom in (sys.stdout, sys.stderr):
        strom.reconfigure(encoding="utf-8", errors="replace")
    sys.exit(main())
