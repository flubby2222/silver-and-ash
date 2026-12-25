"""Zieht das Kanban-Board (GitHub-Projekt 1 von flubby2222) nach (Issue #308, Spalten seit #1642).

Aufruf:
  python tools/board.py                                        Vorschau aller Aenderungen
  python tools/board.py --anwenden                             dieselben Aenderungen schreiben
  python tools/board.py --setze 1389 "In Arbeit"               Vorschau fuer eine Karte
  python tools/board.py --setze 1389 "In Arbeit" --anwenden    eine Karte setzen

  python tools/board.py --pruefen                              Widersprueche melden (Exitcode 3)

Fuer die Hooks (.claude/hooks/board.ps1): --sitzung, --vorlage, --pr, --geschlossen, --wartet.
Ohne --anwenden liest das Skript nur. Es aendert nie ein Datum und loescht nie eine Karte; kein Datum
verschiebt eine Karte.
Gelesen wird mit eigenen, schmalen GraphQL-Abfragen (`gh project item-list` kostet rund 100 Punkte je Seite).
Exitcode 0: fertig; 1: mindestens ein Schreiben gescheitert; 2: Abbruch, nichts geschrieben;
3: --pruefen hat etwas gefunden.
Die Regeln stehen in docs/changelog-und-listen.md, Abschnitt "Board nachziehen".
"""

import argparse
import json
import re
import subprocess
import sys
import time
from dataclasses import dataclass
from datetime import date
from pathlib import Path

BESITZER = "flubby2222"
PROJEKT = "1"
REPO = "flubby2222/silver-and-ash"
# Obergrenze je Liste. Wird sie erreicht, bricht das Skript ab, statt mit einem Teil zu rechnen.
LIMIT = 5000

BACKLOG = "Backlog"
NAECHSTES = "Als Nächstes"
ARBEIT = "In Arbeit"
WARTET = "Wartet auf dich"
PRUEFUNG = "Prüfung"
FERTIG = "Fertig"
SPALTEN = (BACKLOG, NAECHSTES, ARBEIT, WARTET, PRUEFUNG, FERTIG)

STATUSFELD = "Status"
FELD_FAELLIG = "Fällig"

# Zwischenspeicher der Antworten fuer die Hooks (nur mit --cache), in Sekunden.
CACHE_DAUER = 180
# Laengste Zeile, die ein Hook ausgibt.
ZEILE_MAX = 300
FRAGE_AN_DIE_LEITUNG = " Ist das eine Antwort darauf? Dann am Issue eintragen und Karte weitersetzen."


class Abbruch(Exception):
    """Etwas fehlt oder ist unvollstaendig; weiterrechnen waere falsch."""

    def __init__(self, text: str, ausgabe: str = ""):
        super().__init__(text)
        self.ausgabe = ausgabe  # was gh trotz Fehler geantwortet hat


@dataclass(frozen=True)
class Karte:
    nummer: int
    item_id: str
    spalte: str | None
    titel: str = ""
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

def ziel_fuer(karte: Karte, inhalt: Inhalt, prs_zum_issue: list[int], pr_ohne_issue: bool) -> tuple[str | None, str]:
    """(Zielspalte, Grund). Ohne Zielspalte bleibt die Karte stehen; dann ist ein Grund eine Meldung.

    Kein Datum verschiebt eine Karte. "Wartet auf dich" bleibt, bis die Leitung sie loest.
    """
    if not inhalt.offen:
        return FERTIG, "PR gemergt oder geschlossen" if inhalt.ist_pr else "Issue geschlossen"

    if karte.spalte == WARTET:
        return None, ""

    if inhalt.ist_pr:
        if pr_ohne_issue:
            return PRUEFUNG, "offener PR ohne Issue"
        return None, ""

    if prs_zum_issue:
        return PRUEFUNG, "offener PR " + ", ".join(f"#{n}" for n in prs_zum_issue) + " schliesst das Issue"

    if karte.spalte is None:
        return BACKLOG, "ohne Spalte"
    if karte.spalte == PRUEFUNG:
        return None, "steht in Prüfung, aber kein offener PR zeigt darauf"
    if karte.spalte == FERTIG:
        return None, "steht in Fertig, das Issue ist aber offen"
    return None, ""


def plane(karten: list[Karte], inhalte: dict[int, Inhalt], offene_prs: dict[int, set[int]]) -> tuple[list[Aenderung], list[Meldung]]:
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
        ziel, grund = ziel_fuer(karte, inhalt, prs_je_issue.get(karte.nummer, []), ohne_issue)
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
            ziel, grund = PRUEFUNG, "offener PR ohne Issue fehlt auf dem Board"
        else:
            ziel, grund = ziel_fuer(Karte(nummer, "", None), inhalt, prs_je_issue.get(nummer, []), False)
            grund = grund if ziel == PRUEFUNG else "offenes Issue fehlt auf dem Board"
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
                            _datum(k.get("faellig"))))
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
    fehlt = [n for n in (STATUSFELD, FELD_FAELLIG) if n not in felder]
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
    ... on Issue { title state ''' + _KARTEN_DES_INHALTS + ''' }
    ... on PullRequest { title ''' + _KARTEN_DES_INHALTS + ''' }
  } }
}'''


FRAGE_PR = '''
query($owner: String!, $repo: String!, $nr: Int!) {
  rateLimit { cost }
  repository(owner: $owner, name: $repo) { pullRequest(number: $nr) {
    state
    closingIssuesReferences(first: 20) { totalCount nodes { number state repository { nameWithOwner } } }
  } }
}'''

# Fuer --pruefen und die Hooks: nur die Karten der gefragten Spalten (Filter des Projekts), die offenen PRs
# mit den Spalten ihrer Issues und je Vorlagen-Ordner das Issue. Alles in einer Abfrage.
_SPALTE_DER_KARTEN = '''projectItems(first: 3) { nodes { project { number }
  status: fieldValueByName(name: "''' + STATUSFELD + '''") { ... on ProjectV2ItemFieldSingleSelectValue { name } } } }'''


def frage_stand(vorlagen: list[int]) -> str:
    ordner = "".join(f'v{n}: issueOrPullRequest(number: {n}) {{ __typename '
                     f'... on Issue {{ state title {_SPALTE_DER_KARTEN} }} }}\n' for n in vorlagen)
    return '''
query($login: String!, $nr: Int!, $owner: String!, $repo: String!, $filter: String!, $cursor: String) {
  rateLimit { cost }
  user(login: $login) { projectV2(number: $nr) {
    seite: items(first: 100, after: $cursor, query: $filter) {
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
  repository(owner: $owner, name: $repo) {
    pullRequests(states: OPEN, first: 40) {
      totalCount
      nodes { number title ''' + _SPALTE_DER_KARTEN + '''
        closingIssuesReferences(first: 10) { totalCount nodes {
          number state repository { nameWithOwner } ''' + _SPALTE_DER_KARTEN + ''' } } }
    }
    ''' + ordner + '''
  }
}'''


# ---------------------------------------------------------------- Pruefen (ohne gh)

def _spalte_im_projekt(knoten: dict) -> str | None:
    for karte in (knoten.get("projectItems") or {}).get("nodes", []):
        if str(karte["project"]["number"]) == PROJEKT:
            return (karte.get("status") or {}).get("name")
    return None


def widersprueche(karten: list[Karte], inhalte: dict[int, Inhalt], prs: list[dict]) -> list[tuple[str, str]]:
    """(Schluessel, Text) je Widerspruch zwischen Board und offenen PRs; nur diese blockiert der Stop-Hook.

    Ein PR, der nur geschlossene Issues nennt, ist keiner: Deren Karten bleiben in Fertig.
    karten/inhalte: die Karten der gefragten Spalten; prs: offene PRs wie in frage_stand.
    """
    funde: list[tuple[str, str]] = []
    mit_pr: set[int] = set()
    for pr in prs:
        refs = [i for i in pr["closingIssuesReferences"]["nodes"] if _dieses_repo(i)]
        issues = [i for i in refs if i["state"] == "OPEN"]
        mit_pr.add(pr["number"])
        mit_pr.update(i["number"] for i in issues)
        ziele = [(i["number"], _spalte_im_projekt(i)) for i in issues]
        if not refs:
            ziele = [(pr["number"], _spalte_im_projekt(pr))]
        for nummer, spalte in ziele:
            if spalte not in (PRUEFUNG, WARTET):
                funde.append((f"pr{nummer}", f"#{nummer}: offener PR #{pr['number']}, Karte nicht in Prüfung"))

    for karte in karten:
        offen = inhalte[karte.nummer].offen
        if karte.spalte == PRUEFUNG and karte.nummer not in mit_pr:
            funde.append((f"ohne{karte.nummer}", f"#{karte.nummer}: in Prüfung ohne offenen PR"))
        if karte.spalte == WARTET and not offen:
            funde.append((f"zu{karte.nummer}", f"#{karte.nummer}: wartet auf dich, ist aber zu"))
    return funde


def _ist_issue(stand: dict | None) -> bool:
    return bool(stand) and stand.get("__typename") == "Issue"


def ordner_hinweise(ordner: dict[int, str], vorlagen: dict[int, dict | None]) -> list[tuple[str, str]]:
    """Was an vorlagen/offen nicht stimmt. Nur --pruefen meldet es: Ob die Leitung in diesem Zug etwas vorgelegt
    hat oder ein Ordner eine Altlast ist, laesst sich nicht sicher erkennen; neue Ordner setzt der Hook selbst.

    ordner: Issue-Nummer -> Ordnername; vorlagen: Issue-Nummer -> Antwort zur Nummer (None: gibt es nicht).
    """
    hinweise = []
    for nummer, name in sorted(ordner.items()):
        stand = vorlagen.get(nummer)
        if not _ist_issue(stand):
            hinweise.append((f"unbekannt{nummer}", f"#{nummer}: vorlagen/offen/{name} gehört zu keinem Issue"))
        elif stand["state"] != "OPEN":
            hinweise.append((f"erledigt{nummer}", f"#{nummer}: Issue ist zu, vorlagen/offen/{name} "
                                                  "vorlegen oder nach dem Urteil löschen"))
        elif _spalte_im_projekt(stand) != WARTET:
            hinweise.append((f"ordner{nummer}", f"#{nummer}: vorlagen/offen/{name} ohne Karte in Wartet auf dich"))
    return hinweise


def ueberfaellig(karten: list[Karte], heute: date) -> list[tuple[str, str]]:
    return [(f"faellig{k.nummer}", f"#{k.nummer}: {k.spalte}, Fällig {k.faellig:%d.%m.} überschritten")
            for k in karten if k.spalte in (ARBEIT, NAECHSTES) and k.faellig and k.faellig < heute]


def vorlagen_ordner(pfad: Path | None) -> dict[int, str]:
    """Issue-Nummer -> Name des Ordners vorlagen/offen/<nr>-<thema>."""
    if pfad is None or not pfad.is_dir():
        return {}
    ergebnis: dict[int, str] = {}
    for eintrag_ in sorted(pfad.iterdir()):
        treffer = re.match(r"(\d+)-", eintrag_.name)
        if eintrag_.is_dir() and treffer:
            ergebnis.setdefault(int(treffer[1]), eintrag_.name)
    return ergebnis


def kurz(texte: list[str], vorspann: str = "", grenze: int = ZEILE_MAX) -> str:
    """Eine Zeile mit hoechstens grenze Zeichen; was nicht passt, wird gezaehlt."""
    zeile_ = vorspann
    for i, text in enumerate(texte):
        neu = zeile_ + ("; " if i else "") + text
        rest = len(texte) - i - 1
        if len(neu) + (len(f"; +{rest} weitere") if rest else 0) > grenze:
            if i == 0:
                return neu[:grenze]
            return f"{zeile_}; +{len(texte) - i} weitere"
        zeile_ = neu
    return zeile_


# ---------------------------------------------------------------- gh

def rufe_gh(argumente: list[str], frist: float = 600) -> str:
    try:
        lauf = subprocess.run(["gh", *argumente], capture_output=True, encoding="utf-8", timeout=frist)
    except (OSError, subprocess.TimeoutExpired) as fehler:
        raise Abbruch(f"gh {' '.join(argumente[:2])}: {fehler}") from fehler
    if lauf.returncode != 0:
        raise Abbruch(f"gh {' '.join(argumente[:2])}: {lauf.stderr.strip()}", lauf.stdout)
    return lauf.stdout


def _json(gh, argumente: list[str]):
    ausgabe = gh(argumente)
    try:
        return json.loads(ausgabe)
    except ValueError as fehler:
        raise Abbruch(f"gh {' '.join(argumente[:2])}: keine lesbare JSON-Antwort") from fehler


def _nur_fehlende_nummern(antwort) -> dict | None:
    """Die Antwort, wenn ihr einziger Fehler Nummern sind, die es nicht gibt, sonst None."""
    try:
        antwort = json.loads(antwort) if isinstance(antwort, str) else antwort
        fehler = antwort["errors"]
        ok = all(f.get("type") == "NOT_FOUND" and len(f.get("path") or []) == 2 and f["path"][0] == "repository"
                 for f in fehler)
        return antwort if ok and fehler and antwort.get("data") else None
    except (ValueError, KeyError, TypeError, AttributeError):
        return None


class Leser:
    """Liest per `gh api graphql` und zaehlt die Punkte, die GitHub dafuer berechnet."""

    def __init__(self, gh):
        self.gh = gh
        self.punkte = 0

    def frage(self, abfrage: str, fehlend_erlaubt: bool = False, **variablen) -> dict:
        """fehlend_erlaubt: eine Nummer, die es nicht gibt, ist kein Abbruch; ihr Feld ist dann None."""
        argumente = ["api", "graphql", "-f", f"query={abfrage}"]
        for name, wert in variablen.items():
            # -F macht aus der Zahl eine GraphQL-Int, -f laesst Text Text.
            argumente += ["-F" if isinstance(wert, int) else "-f", f"{name}={wert}"]
        try:
            antwort = _json(self.gh, argumente)
        except Abbruch as fehler:
            antwort = _nur_fehlende_nummern(fehler.ausgabe) if fehlend_erlaubt else None
            if antwort is None:
                raise
        daten = antwort.get("data")
        if (antwort.get("errors") and not (fehlend_erlaubt and _nur_fehlende_nummern(antwort))) or not daten:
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


def lies_pruefstand(leser: Leser, spalten: tuple[str, ...], ordner: dict[int, str]):
    """(Karten, Inhalte, offene PRs, Antworten zu den Vorlagen-Ordnern) in moeglichst einer Abfrage."""
    filter_ = "status:" + ",".join(f'"{s}"' for s in spalten)
    # Eine Zahl, die keine GraphQL-Int ist (Datum im Ordnernamen), kann kein Issue sein.
    abfrage = frage_stand(sorted(n for n in ordner if n < 2 ** 31))
    variablen_ = {"login": BESITZER, "nr": int(PROJEKT), "owner": BESITZER, "repo": REPO.split("/")[1],
                  "filter": filter_}
    daten = leser.frage(abfrage, fehlend_erlaubt=True, **variablen_)
    repo = daten["repository"]
    prs = repo["pullRequests"]
    pruefe_vollstaendig("Offene Pull Requests", len(prs["nodes"]), prs["totalCount"])
    for pr in prs["nodes"]:
        refs = pr["closingIssuesReferences"]
        pruefe_vollstaendig(f"Issues zu PR #{pr['number']}", len(refs["nodes"]), refs["totalCount"])
    seite = daten["user"]["projectV2"]["seite"]
    knoten = list(seite["nodes"])
    while seite["pageInfo"]["hasNextPage"] and seite["nodes"] and len(knoten) < LIMIT:
        seite = leser.frage(abfrage, fehlend_erlaubt=True, **variablen_,
                            cursor=seite["pageInfo"]["endCursor"])["user"]["projectV2"]["seite"]
        knoten += seite["nodes"]
    pruefe_vollstaendig("Board", len(knoten), seite["totalCount"])
    karten, inhalte = karten_aus(knoten)
    karten = [k for k in karten if k.spalte in spalten]
    return karten, inhalte, prs["nodes"], {n: repo.get(f"v{n}") for n in ordner}


class Cache:
    """Antworten einer Abfrage fuer wenige Minuten; jedes Schreiben leert ihn."""

    def __init__(self, ordner: str | None, dauer: int = CACHE_DAUER):
        self.ordner = Path(ordner) if ordner else None
        self.dauer = dauer

    def hole(self, name: str, lade):
        """(Wert, aus dem Zwischenspeicher)."""
        datei = self.ordner / f"board-{name}.json" if self.ordner else None
        if datei and datei.is_file() and time.time() - datei.stat().st_mtime < self.dauer:
            try:
                return json.loads(datei.read_text(encoding="utf-8")), True
            except (OSError, ValueError):
                pass
        wert = lade()
        if datei:
            try:
                datei.parent.mkdir(parents=True, exist_ok=True)
                datei.write_text(json.dumps(wert), encoding="utf-8")
            except OSError:
                pass
        return wert, False

    def leere(self):
        if self.ordner and self.ordner.is_dir():
            for datei in self.ordner.glob("board-*.json"):
                datei.unlink(missing_ok=True)


def pruefen(gh, cache: Cache, ordner: dict[int, str], heute: date, nur_widersprueche: bool,
            frisch: bool) -> list[tuple[str, str]]:
    """Widersprueche aus dem Zwischenspeicher; findet er welche, wird vor dem Melden neu gelesen."""
    spalten = (PRUEFUNG, WARTET) if nur_widersprueche else (PRUEFUNG, WARTET, ARBEIT, NAECHSTES)
    if nur_widersprueche:
        ordner = {}
    name = f"pruefen-{len(spalten)}-" + "-".join(str(n) for n in sorted(ordner))

    def lade():
        karten, inhalte, prs, vorlagen = lies_pruefstand(Leser(gh), spalten, ordner)
        return {"karten": [[k.nummer, k.spalte, k.titel, k.faellig and k.faellig.isoformat()] for k in karten],
                "inhalte": [[i.nummer, i.ist_pr, i.offen, i.titel] for i in inhalte.values()],
                "prs": prs, "vorlagen": vorlagen}

    def werte(roh):
        karten = [Karte(n, "", s, t, f and date.fromisoformat(f)) for n, s, t, f in roh["karten"]]
        inhalte = {n: Inhalt(n, p, o, t) for n, p, o, t in roh["inhalte"]}
        vorlagen = {int(n): v for n, v in roh["vorlagen"].items()}
        funde = widersprueche(karten, inhalte, roh["prs"])
        if nur_widersprueche:
            return funde
        return funde + ordner_hinweise(ordner, vorlagen) + ueberfaellig(karten, heute)

    if frisch:
        cache.leere()
    roh, alt = cache.hole(name, lade)
    funde = werte(roh)
    if funde and alt:
        cache.leere()
        funde = werte(cache.hole(name, lade)[0])
    return funde


def wartende(gh, cache: Cache) -> list[str]:
    def lade():
        karten, _, _, _ = lies_pruefstand(Leser(gh), (WARTET,), {})
        return [[k.nummer, k.titel] for k in sorted(karten, key=lambda k: k.nummer)]

    return [f"#{n} {t[:40]}" for n, t in cache.hole("wartet", lade)[0]]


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


def plane_einzeln(leser: Leser, projekt_id: str, nummer: int, spalte: str, ausser: tuple[str, ...] = (),
                  nur_offenes_issue: bool = False) -> list[Aenderung]:
    """Liest nur das eine Issue oder den einen PR mit seinen Karten, nicht das Board."""
    inhalt = leser.frage(FRAGE_EINE, fehlend_erlaubt=nur_offenes_issue, owner=BESITZER, repo=REPO.split("/")[1],
                         nr=nummer)
    inhalt = inhalt["repository"]["issueOrPullRequest"]
    if inhalt is None and nur_offenes_issue:
        return []
    if inhalt is None:
        raise Abbruch(f"#{nummer} gibt es nicht.")
    if nur_offenes_issue and (inhalt["__typename"] != "Issue" or inhalt.get("state") != "OPEN"):
        return []
    karte = next((k for k in inhalt["projectItems"]["nodes"] if k["project"]["id"] == projekt_id), None)
    von = (karte.get("status") or {}).get("name") if karte else None
    if von == spalte or von in ausser:
        return []
    return [Aenderung(nummer, inhalt.get("title", ""), von, spalte, "--setze", karte["id"] if karte else None,
                      inhalt["__typename"] == "PullRequest")]


def plane_pr(leser: Leser, projekt_id: str, nummer: int) -> list[Aenderung]:
    """Nach gh pr create/merge: offen -> Prüfung (nicht aus "Wartet auf dich"), gemergt -> Fertig; je Issue,
    das der PR schliesst, ohne Issue fuer den PR selbst. Ein offener PR zu geschlossenen Issues setzt nichts."""
    pr = leser.frage(FRAGE_PR, owner=BESITZER, repo=REPO.split("/")[1], nr=nummer)["repository"]["pullRequest"]
    if pr is None:
        raise Abbruch(f"PR #{nummer} gibt es nicht.")
    refs = pr["closingIssuesReferences"]
    pruefe_vollstaendig(f"Issues zu PR #{nummer}", len(refs["nodes"]), refs["totalCount"])
    eigene = [r for r in refs["nodes"] if _dieses_repo(r)]
    ziele = [r["number"] for r in eigene] or [nummer]
    if pr["state"] == "OPEN":
        spalte, ausser = PRUEFUNG, (WARTET,)
        if eigene:
            ziele = [r["number"] for r in eigene if r["state"] == "OPEN"]
    elif pr["state"] == "MERGED":
        spalte, ausser = FERTIG, ()
    else:
        return []
    return [a for n in ziele for a in plane_einzeln(leser, projekt_id, n, spalte, ausser)]


# --sitzung, --vorlage, --geschlossen: (Zielspalte, ausser aus diesen Spalten, nur offenes Issue)
EREIGNISSE = {
    # Eine Sitzung holt nur aus Backlog und Als Nächstes: Nacharbeit laesst Prüfung stehen.
    "sitzung": (ARBEIT, (WARTET, PRUEFUNG, FERTIG), True),
    "vorlage": (WARTET, (), True),
    "geschlossen": (FERTIG, (), False),
}


def erstes_offenes_issue(leser: Leser, nummern: list[int]) -> int | None:
    """Die erste Nummer, die ein offenes Issue ist; Farbwerte, PRs und fremde Zahlen werden still uebergangen."""
    for nummer in nummern:
        if nummer >= 2 ** 31:
            continue
        antwort = leser.frage(FRAGE_EINE, fehlend_erlaubt=True, owner=BESITZER, repo=REPO.split("/")[1], nr=nummer)
        inhalt = antwort["repository"]["issueOrPullRequest"]
        if inhalt and inhalt["__typename"] == "Issue" and inhalt.get("state") == "OPEN":
            return nummer
    return None


def plane_ereignis(leser: Leser, projekt_id: str, ereignis: str, nummern: list[int]) -> list[Aenderung]:
    spalte, ausser, nur_offen = EREIGNISSE[ereignis]
    nummer = nummern[0]
    if ereignis == "sitzung" and len(nummern) > 1:
        nummer = erstes_offenes_issue(leser, nummern)
        if nummer is None:
            return []
    if ereignis == "geschlossen":
        inhalt = leser.frage(FRAGE_EINE, owner=BESITZER, repo=REPO.split("/")[1], nr=nummer)
        stand = inhalt["repository"]["issueOrPullRequest"]
        if stand is None or stand.get("state") != "CLOSED":
            return []
    return plane_einzeln(leser, projekt_id, nummer, spalte, ausser, nur_offen)


def main(argv: list[str] | None = None, gh=rufe_gh, heute: date | None = None) -> int:
    parser = argparse.ArgumentParser(description="Kanban-Board nachziehen (ohne --anwenden nur Vorschau).",
                                     allow_abbrev=False)
    parser.add_argument("--anwenden", action="store_true", help="die Aenderungen wirklich schreiben")
    aktion = parser.add_mutually_exclusive_group()
    aktion.add_argument("--setze", nargs=2, metavar=("NUMMER", "SPALTE"), help="eine Karte setzen")
    aktion.add_argument("--pruefen", action="store_true", help="Widersprueche melden")
    aktion.add_argument("--wartet", action="store_true", help="eine Zeile mit den Karten in 'Wartet auf dich'")
    aktion.add_argument("--pr", type=int, metavar="NUMMER", help="Karten nach gh pr create/merge setzen")
    for name in EREIGNISSE:
        aktion.add_argument(f"--{name}", type=int, nargs="+" if name == "sitzung" else 1, metavar="NUMMER",
                            help=f"Karte bei Ereignis '{name}' setzen")
    parser.add_argument("--nur-widersprueche", action="store_true", help="--pruefen ohne Fällig (Stop-Hook)")
    parser.add_argument("--kurz", action="store_true", help="--pruefen: je Fund 'Schluessel<Tab>Text' (Hooks)")
    parser.add_argument("--frisch", action="store_true", help="den Zwischenspeicher nicht benutzen")
    parser.add_argument("--vorlagen", help="Ordner vorlagen/offen (Vorgabe: neben tools/)")
    parser.add_argument("--cache", help="Ordner fuer den Zwischenspeicher")
    parser.add_argument("--frist", type=float, help="Zeitgrenze je gh-Aufruf in Sekunden")
    args = parser.parse_args(argv)
    if args.frist and gh is rufe_gh:
        gh = lambda argumente, f=args.frist: rufe_gh(argumente, f)

    nummer = spalte = None
    if args.setze:
        roh, name = args.setze
        if not roh.lstrip("#").isdecimal():
            parser.error(f"keine Nummer: {roh}")
        nummer = int(roh.lstrip("#"))
        spalte = next((s for s in SPALTEN if s.lower() == name.lower()), None)
        if spalte is None:
            parser.error(f"unbekannte Spalte '{name}'; es gibt: {', '.join(SPALTEN)}")
    ordner_pfad = Path(args.vorlagen) if args.vorlagen else Path(__file__).resolve().parent.parent / "vorlagen" / "offen"
    cache = Cache(args.cache)
    ereignis = next((n for n in EREIGNISSE if getattr(args, n) is not None), None)

    try:
        if args.pruefen:
            funde = pruefen(gh, cache, vorlagen_ordner(ordner_pfad), heute or date.today(),
                            args.nur_widersprueche, args.frisch)
            if args.kurz:
                for schluessel, text in funde:
                    print(f"{schluessel}\t{text}")
            else:
                print(f"Funde: {len(funde)}")
                for _, text in funde:
                    print(f"  {text}")
            return 3 if funde else 0
        if args.wartet:
            karten = wartende(gh, cache)
            if karten:
                zeile_ = kurz(karten, "Wartet auf dich: ", ZEILE_MAX - len(FRAGE_AN_DIE_LEITUNG) - 1)
                print(zeile_ + "." + FRAGE_AN_DIE_LEITUNG)
            return 0

        leser = Leser(gh)
        projekt_id, feld_id, optionen = lies_projekt(leser)
        meldungen: list[Meldung] = []
        if nummer is not None:
            aenderungen = plane_einzeln(leser, projekt_id, nummer, spalte)
            if not aenderungen:
                print(f"#{nummer} steht schon in {spalte}.")
        elif ereignis:
            aenderungen = plane_ereignis(leser, projekt_id, ereignis, getattr(args, ereignis))
        elif args.pr is not None:
            aenderungen = plane_pr(leser, projekt_id, args.pr)
        else:
            karten, inhalte, offene_prs = lies_stand(leser)
            aenderungen, meldungen = plane(karten, inhalte, offene_prs)
            print(f"Gelesen: {len(karten)} Karten, {len(offene_prs)} offene PRs.")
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
        if aenderungen:
            cache.leere()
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
