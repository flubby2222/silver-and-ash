"""Zieht das Kanban-Board (GitHub-Projekt 1 von flubby2222) nach (Issue #308).

Aufruf:
  python tools/board.py                                        Vorschau aller Aenderungen
  python tools/board.py --anwenden                             dieselben Aenderungen schreiben
  python tools/board.py --setze 1389 "In Arbeit"               Vorschau fuer eine Karte
  python tools/board.py --setze 1389 "In Arbeit" --anwenden    eine Karte setzen

Ohne --anwenden liest das Skript nur. Es aendert nie ein Datum und loescht nie eine Karte.
Gelesen wird mit eigenen, schmalen GraphQL-Abfragen (`gh project item-list` kostet rund 100 Punkte je Seite).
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

def pruefe_vollstaendig(was: str, anzahl: int, gesamt: int) -> None:
    if anzahl < gesamt:
        raise Abbruch(f"{was}: nur {anzahl} von {gesamt} Eintraegen gelesen (Limit {LIMIT}).")


def _dieses_repo(knoten: dict) -> bool:
    return str((knoten.get("repository") or {}).get("nameWithOwner", "")).lower() == REPO.lower()


def _datum(wert: dict | None) -> date | None:
    return date.fromisoformat(wert["date"]) if wert and wert.get("date") else None


def karten_aus(knoten: list[dict]) -> tuple[list[Karte], dict[int, Inhalt]]:
    """Karten und der Stand ihres Inhalts. Entwuerfe und fremde Repositorys bleiben unberuehrt."""
    karten, inhalte = [], {}
    for k in knoten:
        inhalt = k.get("content") or {}
        if inhalt.get("__typename") not in ("Issue", "PullRequest") or not _dieses_repo(inhalt):
            continue
        nummer, ist_pr = inhalt["number"], inhalt["__typename"] == "PullRequest"
        karten.append(Karte(nummer, k["id"], (k.get("status") or {}).get("name"), inhalt.get("title", ""),
                            _datum(k.get("beginn")), _datum(k.get("faellig"))))
        stand = inhalt["prState"] if ist_pr else inhalt["state"]
        inhalte[nummer] = Inhalt(nummer, ist_pr, stand == "OPEN", inhalt.get("title", ""))
    return karten, inhalte


def offene_prs_aus(knoten: list[dict]) -> dict[int, set[int]]:
    """PR-Nummer -> Nummern der Issues dieses Repositorys, die er schliesst."""
    ergebnis = {}
    for pr in knoten:
        refs = pr["closingIssuesReferences"]
        pruefe_vollstaendig(f"Issues zu PR #{pr['number']}", len(refs["nodes"]), refs["totalCount"])
        ergebnis[pr["number"]] = {r["number"] for r in refs["nodes"] if _dieses_repo(r)}
    return ergebnis


def statusfeld_aus(antwort: dict) -> tuple[str, dict[str, str]]:
    """(ID des Statusfelds, Spaltenname -> Options-ID) aus den Feldern des Projekts."""
    felder = {f["name"]: f for f in antwort["fields"] if f}
    fehlt = [n for n in (STATUSFELD, FELD_BEGINN, FELD_FAELLIG) if n not in felder]
    if fehlt:
        raise Abbruch("Diese Felder fehlen im Projekt: " + ", ".join(fehlt))
    optionen = {o["name"]: o["id"] for o in felder[STATUSFELD].get("options", [])}
    fehlt = [s for s in SPALTEN if s not in optionen]
    if fehlt:
        raise Abbruch("Diese Spalten fehlen im Statusfeld: " + ", ".join(fehlt))
    return felder[STATUSFELD]["id"], optionen


# ---------------------------------------------------------------- Abfragen
# Je Seite nur, was die Regeln brauchen. Issue und PR haben verschiedene state-Typen, daher prState.

_WERTE = f'''
status: fieldValueByName(name: "{STATUSFELD}") {{ ... on ProjectV2ItemFieldSingleSelectValue {{ name }} }}
beginn: fieldValueByName(name: "{FELD_BEGINN}") {{ ... on ProjectV2ItemFieldDateValue {{ date }} }}
faellig: fieldValueByName(name: "{FELD_FAELLIG}") {{ ... on ProjectV2ItemFieldDateValue {{ date }} }}
'''

FRAGE_PROJEKT = '''
query($login: String!, $nr: Int!) {
  rateLimit { cost }
  user(login: $login) { projectV2(number: $nr) {
    id
    fields(first: 50) { nodes {
      ... on ProjectV2FieldCommon { id name }
      ... on ProjectV2SingleSelectField { options { id name } }
    } }
  } }
}'''

FRAGE_KARTEN = '''
query($login: String!, $nr: Int!, $cursor: String) {
  rateLimit { cost }
  user(login: $login) { projectV2(number: $nr) {
    seite: items(first: 100, after: $cursor) {
      totalCount
      pageInfo { hasNextPage endCursor }
      nodes {
        id
        ''' + _WERTE + '''
        content {
          __typename
          ... on Issue { number title state repository { nameWithOwner } }
          ... on PullRequest { number title prState: state repository { nameWithOwner } }
        }
      }
    }
  } }
}'''

FRAGE_ISSUES = '''
query($owner: String!, $repo: String!, $cursor: String) {
  rateLimit { cost }
  repository(owner: $owner, name: $repo) {
    seite: issues(states: OPEN, first: 100, after: $cursor) {
      totalCount
      pageInfo { hasNextPage endCursor }
      nodes { number title }
    }
  }
}'''

FRAGE_PRS = '''
query($owner: String!, $repo: String!, $cursor: String) {
  rateLimit { cost }
  repository(owner: $owner, name: $repo) {
    seite: pullRequests(states: OPEN, first: 100, after: $cursor) {
      totalCount
      pageInfo { hasNextPage endCursor }
      nodes { number title closingIssuesReferences(first: 50) { totalCount nodes { number repository { nameWithOwner } } } }
    }
  }
}'''

_KARTEN_DES_INHALTS = '''projectItems(first: 20) { nodes { id project { id }
''' + _WERTE + '''} }'''

FRAGE_EINE = '''
query($owner: String!, $repo: String!, $nr: Int!) {
  rateLimit { cost }
  repository(owner: $owner, name: $repo) { issueOrPullRequest(number: $nr) {
    __typename
    ... on Issue { title ''' + _KARTEN_DES_INHALTS + ''' }
    ... on PullRequest { title ''' + _KARTEN_DES_INHALTS + ''' }
  } }
}'''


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


class Leser:
    """Liest per `gh api graphql` und zaehlt die Punkte, die GitHub dafuer berechnet."""

    def __init__(self, gh):
        self.gh = gh
        self.punkte = 0

    def frage(self, abfrage: str, **variablen) -> dict:
        argumente = ["api", "graphql", "-f", f"query={abfrage}"]
        for name, wert in variablen.items():
            # -F macht aus der Zahl eine GraphQL-Int, -f laesst Text Text.
            argumente += ["-F" if isinstance(wert, int) else "-f", f"{name}={wert}"]
        antwort = _json(self.gh, argumente)
        daten = antwort.get("data")
        if antwort.get("errors") or not daten:
            raise Abbruch(f"GraphQL: {antwort.get('errors') or 'keine Daten'}")
        self.punkte += daten["rateLimit"]["cost"]
        return daten

    def alle(self, was: str, abfrage: str, wurzel, **variablen) -> list[dict]:
        """Alle Seiten der Liste `seite` unter wurzel(daten)."""
        knoten: list[dict] = []
        cursor = None
        while True:
            weiter = {"cursor": cursor} if cursor else {}
            seite = wurzel(self.frage(abfrage, **variablen, **weiter))["seite"]
            knoten += seite["nodes"]
            cursor = seite["pageInfo"]["endCursor"]
            if not seite["pageInfo"]["hasNextPage"] or not seite["nodes"] or len(knoten) >= LIMIT:
                break
        pruefe_vollstaendig(was, len(knoten), seite["totalCount"])
        return knoten


def lies_projekt(leser: Leser) -> tuple[str, str, dict[str, str]]:
    """(Projekt-ID, ID des Statusfelds, Optionen)."""
    projekt = leser.frage(FRAGE_PROJEKT, login=BESITZER, nr=int(PROJEKT))["user"]["projectV2"]
    feld_id, optionen = statusfeld_aus({"fields": projekt["fields"]["nodes"]})
    return projekt["id"], feld_id, optionen


def lies_stand(leser: Leser) -> tuple[list[Karte], dict[int, Inhalt], dict[int, set[int]]]:
    """Erst die offenen Issues und PRs, dann die Karten: Was dazwischen auf das Board kommt, gilt nicht
    als fehlend. Fuer Karten zaehlt der Stand, den die Karte selbst mitbringt."""
    repo = {"owner": BESITZER, "repo": REPO.split("/")[1]}
    issues = leser.alle("Offene Issues", FRAGE_ISSUES, lambda d: d["repository"], **repo)
    prs = leser.alle("Offene Pull Requests", FRAGE_PRS, lambda d: d["repository"], **repo)
    karten, der_karten = karten_aus(leser.alle("Board", FRAGE_KARTEN, lambda d: d["user"]["projectV2"],
                                               login=BESITZER, nr=int(PROJEKT)))
    inhalte = {i["number"]: Inhalt(i["number"], False, True, i["title"]) for i in issues}
    inhalte |= {p["number"]: Inhalt(p["number"], True, True, p["title"]) for p in prs}
    inhalte |= der_karten
    return karten, inhalte, offene_prs_aus(prs)


def schreibe(gh, aenderungen: list[Aenderung], projekt_id: str, feld_id: str, optionen: dict[str, str]) -> int:
    """Schreibt die Aenderungen einzeln; Rueckgabe: Zahl der gescheiterten."""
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


def plane_einzeln(leser: Leser, projekt_id: str, nummer: int, spalte: str) -> list[Aenderung]:
    """Liest nur das eine Issue oder den einen PR mit seinen Karten, nicht das Board."""
    inhalt = leser.frage(FRAGE_EINE, owner=BESITZER, repo=REPO.split("/")[1], nr=nummer)
    inhalt = inhalt["repository"]["issueOrPullRequest"]
    if inhalt is None:
        raise Abbruch(f"#{nummer} gibt es nicht.")
    karte = next((k for k in inhalt["projectItems"]["nodes"] if k["project"]["id"] == projekt_id), None)
    von = (karte.get("status") or {}).get("name") if karte else None
    if von == spalte:
        return []
    return [Aenderung(nummer, inhalt.get("title", ""), von, spalte, "--setze", karte["id"] if karte else None,
                      inhalt["__typename"] == "PullRequest")]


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

    leser = Leser(gh)
    try:
        projekt_id, feld_id, optionen = lies_projekt(leser)
        meldungen: list[Meldung] = []
        if nummer is not None:
            aenderungen = plane_einzeln(leser, projekt_id, nummer, spalte)
            if not aenderungen:
                print(f"#{nummer} steht schon in {spalte}.")
        else:
            karten, inhalte, offene_prs = lies_stand(leser)
            aenderungen, meldungen = plane(karten, inhalte, offene_prs, heute or date.today())
            termine = sum(1 for k in karten if k.beginn or k.faellig)
            print(f"Gelesen: {len(karten)} Karten ({termine} mit Termin), {len(offene_prs)} offene PRs.")
        print(f"GraphQL-Kosten des Lesens: {leser.punkte} Punkte.")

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
        gescheitert = schreibe(gh, aenderungen, projekt_id, feld_id, optionen)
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
