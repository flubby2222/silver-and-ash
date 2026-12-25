"""Pruefung fuer board.py ohne Netz (Issue #308): Regeln, abgeschnittene Listen und die Vorschau-Regel.

gh wird durch eine Attrappe ersetzt, die jeden Aufruf mitschreibt und feste Antworten gibt.

Aufruf: python tools/board.tests.py
"""

import contextlib
import io
import json
import re
import subprocess
import sys
import tempfile
import unittest
from datetime import date, timedelta
from pathlib import Path
from unittest import mock

sys.path.insert(0, str(Path(__file__).parent))
import board as b  # noqa: E402

HEUTE = date(2026, 12, 22)
GESTERN = HEUTE - timedelta(days=1)
MORGEN = HEUTE + timedelta(days=1)
# Arbeitsordner fuer Probe-Dateien: tmp/ dieses Worktrees statt C:.
ARBEITSORDNER = Path(__file__).resolve().parent.parent / "tmp"
ARBEITSORDNER.mkdir(exist_ok=True)


def karte(nummer, spalte, faellig=None):
    return b.Karte(nummer, f"item{nummer}", spalte, f"Titel {nummer}", faellig)


def issue(nummer, offen=True):
    return b.Inhalt(nummer, False, offen, f"Titel {nummer}")


def pr(nummer, offen=True):
    return b.Inhalt(nummer, True, offen, f"Titel {nummer}")


def plane(karten, inhalte, offene_prs=None):
    aenderungen, meldungen = b.plane(karten, {i.nummer: i for i in inhalte}, offene_prs or {})
    return {a.nummer: a.nach for a in aenderungen}, {m.nummer: m.text for m in meldungen}


class RegelTests(unittest.TestCase):
    def test_closed_issues_and_prs_go_to_fertig_from_every_column(self):
        karten = [karte(n, spalte) for n, spalte in enumerate((*b.SPALTEN, None), start=1)]
        karten.append(karte(20, b.PRUEFUNG))
        ziele, meldungen = plane(karten, [issue(n, offen=False) for n in range(1, 8)] + [pr(20, offen=False)])
        # Nummer 6 steht schon in Fertig.
        self.assertEqual({n: b.FERTIG for n in (1, 2, 3, 4, 5, 7, 20)}, ziele)
        self.assertEqual({}, meldungen)

    def test_an_open_pr_moves_its_issue_to_pruefung_but_not_out_of_wartet(self):
        karten = [karte(1, b.ARBEIT), karte(2, b.BACKLOG), karte(3, b.PRUEFUNG), karte(4, b.WARTET),
                  karte(5, b.NAECHSTES)]
        ziele, meldungen = plane(karten, [issue(n) for n in range(1, 6)] + [pr(9)], {9: {1, 2, 3, 4, 5}})
        self.assertEqual({1: b.PRUEFUNG, 2: b.PRUEFUNG, 5: b.PRUEFUNG}, ziele)
        self.assertEqual({}, meldungen)

    def test_no_date_moves_a_card(self):
        karten = [karte(n, spalte, faellig) for n, (spalte, faellig) in
                  enumerate(((s, d) for s in (b.BACKLOG, b.NAECHSTES, b.ARBEIT, b.WARTET)
                             for d in (GESTERN, HEUTE, MORGEN, None)), start=1)]
        ziele, meldungen = plane(karten, [issue(k.nummer) for k in karten])
        self.assertEqual(({}, {}), (ziele, meldungen))

    def test_pruefung_without_an_open_pr_is_only_reported(self):
        ziele, meldungen = plane([karte(1, b.PRUEFUNG)], [issue(1), pr(9)], {9: {2}})
        self.assertNotIn(1, ziele)
        self.assertIn("kein offener PR", meldungen[1])

    def test_an_open_issue_in_fertig_is_only_reported(self):
        ziele, meldungen = plane([karte(1, b.FERTIG)], [issue(1)])
        self.assertEqual({}, ziele)
        self.assertEqual([1], list(meldungen))

    def test_missing_open_issues_are_added(self):
        aenderungen, _ = b.plane([], {1: issue(1), 2: issue(2), 3: issue(3, offen=False), 9: pr(9)}, {9: {2}})
        self.assertEqual([(1, b.BACKLOG, None), (2, b.PRUEFUNG, None)],
                         [(a.nummer, a.nach, a.item_id) for a in aenderungen])

    def test_a_card_without_a_column_goes_to_backlog_even_with_a_date(self):
        ziele, _ = plane([karte(1, None), karte(2, None, GESTERN)], [issue(1), issue(2)])
        self.assertEqual({1: b.BACKLOG, 2: b.BACKLOG}, ziele)

    def test_only_an_open_pr_without_issue_gets_its_own_card(self):
        ziele, _ = plane([], [pr(8), pr(9), pr(10, offen=False), issue(1)], {8: set(), 9: {1}})
        self.assertEqual({8: b.PRUEFUNG, 1: b.PRUEFUNG}, ziele)

    def test_an_open_pr_card_without_issue_goes_to_pruefung_and_one_with_issue_stays(self):
        karten = [karte(8, b.ARBEIT), karte(9, b.BACKLOG), karte(1, b.PRUEFUNG), karte(10, b.WARTET)]
        ziele, meldungen = plane(karten, [pr(8), pr(9), issue(1), pr(10)], {8: set(), 9: {1}, 10: set()})
        self.assertEqual({8: b.PRUEFUNG}, ziele)
        self.assertEqual({}, meldungen)

    def test_a_card_with_unknown_content_stays_and_is_reported(self):
        ziele, meldungen = plane([karte(1, b.BACKLOG)], [])
        self.assertEqual({}, ziele)
        self.assertIn("unbekannt", meldungen[1])

    def test_a_second_run_after_applying_changes_nothing(self):
        karten = [karte(1, b.PRUEFUNG, GESTERN), karte(2, b.ARBEIT), karte(3, None, GESTERN), karte(4, b.BACKLOG)]
        inhalte = {i.nummer: i for i in (issue(1), issue(2), issue(3), issue(4, offen=False), issue(5), pr(8), pr(9))}
        offene_prs = {8: set(), 9: {2}}
        aenderungen, _ = b.plane(karten, inhalte, offene_prs)
        nachher = {k.nummer: k for k in karten}
        for a in aenderungen:
            alt = nachher.get(a.nummer, b.Karte(a.nummer, "neu", None))
            nachher[a.nummer] = b.Karte(a.nummer, alt.item_id, a.nach, alt.titel, alt.faellig)
        self.assertEqual(5, len(aenderungen))
        self.assertEqual([], b.plane(list(nachher.values()), inhalte, offene_prs)[0])


def eintrag(nummer, spalte, typ="Issue", repo=b.REPO, stand="OPEN", faellig=None):
    """Eine Karte, wie FRAGE_KARTEN sie liefert."""
    inhalt = {"__typename": typ, "number": nummer, "title": f"Titel {nummer}", "repository": {"nameWithOwner": repo}}
    inhalt["prState" if typ == "PullRequest" else "state"] = stand
    return {"id": f"item{nummer}", "status": {"name": spalte} if spalte else None,
            "faellig": {"date": faellig} if faellig else None,
            "content": inhalt}


def offener_pr(nummer, *schliesst, repo=b.REPO):
    refs = [{"number": n, "repository": {"nameWithOwner": repo}} for n in schliesst]
    return {"number": nummer, "title": f"Titel {nummer}",
            "closingIssuesReferences": {"totalCount": len(refs), "nodes": refs}}


def feldliste():
    optionen = [{"name": s, "id": f"opt {s}"} for s in b.SPALTEN]
    return {"fields": [{"name": "Status", "id": "feld", "options": optionen},
                       {"name": "Fällig", "id": "faellig"}]}


FRAGEN = {b.FRAGE_PROJEKT: "projekt", b.FRAGE_ISSUES: "issues", b.FRAGE_PRS: "prs", b.FRAGE_KARTEN: "board",
          b.FRAGE_EINE: "eine"}


def variablen(argumente):
    """Die Variablen eines `gh api graphql`-Aufrufs, ohne die Abfrage selbst."""
    paare = [(argumente[i], argumente[i + 1].split("=", 1)) for i in range(2, len(argumente), 2)]
    return {name: (schalter, wert) for schalter, (name, wert) in paare if name != "query"}


class GhAttrappe:
    """Board: #1 geschlossen in Backlog; #2 offen und fehlt; PR #8 offen ohne Issue und fehlt."""

    def __init__(self, scheitert_bei=None, board=None, issues=None, prs=None, je_seite=100, gesamt=None, eine=None):
        self.aufrufe = []
        self.scheitert_bei = scheitert_bei
        self.listen = {"board": [eintrag(1, b.BACKLOG, stand="CLOSED")] if board is None else board,
                       "issues": [{"number": 2, "title": "Titel 2"}] if issues is None else issues,
                       "prs": [offener_pr(8)] if prs is None else prs}
        self.je_seite = je_seite
        self.gesamt = gesamt or {}  # Liste -> totalCount, wenn er von der Laenge abweicht
        self.eine = eine

    def __call__(self, argumente):
        self.aufrufe.append(argumente)
        befehl = tuple(argumente[:2])
        if befehl == ("project", "item-edit"):
            if self.scheitert_bei in argumente:
                raise b.Abbruch("kaputt")
            return ""
        if befehl == ("project", "item-add"):
            return json.dumps({"id": "neu " + argumente[argumente.index("--url") + 1].rsplit("/", 2)[1]})
        if befehl == ("api", "graphql"):
            return json.dumps({"data": {"rateLimit": {"cost": 1}, **self.antwort(argumente)}})
        raise AssertionError(f"unerwarteter Aufruf: {argumente}")

    def antwort(self, argumente):
        art = FRAGEN[argumente[3].removeprefix("query=")]
        if art == "projekt":
            projekt = {"id": "projekt", "fields": {"nodes": feldliste()["fields"]}}
            return {"user": {"projectV2": projekt}}
        if art == "eine":
            return {"repository": {"issueOrPullRequest": self.eine or self.einzeln(variablen(argumente)["nr"][1])}}
        ab = int(variablen(argumente).get("cursor", ("", "0"))[1])
        bis = ab + self.je_seite
        liste = self.listen[art]
        seite = {"totalCount": self.gesamt.get(art, len(liste)), "nodes": liste[ab:bis],
                 "pageInfo": {"hasNextPage": bis < len(liste), "endCursor": str(bis)}}
        if art == "board":
            return {"user": {"projectV2": {"seite": seite}}}
        return {"repository": {"seite": seite}}

    def einzeln(self, nummer):
        """#1 hat seine Karte im Backlog, #1389 ist ein PR ohne Karte."""
        if nummer == "1389":
            return {"__typename": "PullRequest", "title": "Neu", "projectItems": {"nodes": []}}
        karte_ = eintrag(1, b.BACKLOG)
        return {"__typename": "Issue", "title": "Titel 1",
                "projectItems": {"nodes": [{**karte_, "project": {"id": "projekt"}}]}}

    def gefragt(self):
        return [FRAGEN[a[3].removeprefix("query=")] for a in self.aufrufe if a[:2] == ["api", "graphql"]]

    def schreibend(self):
        return [a for a in self.aufrufe if a[:2] in (["project", "item-add"], ["project", "item-edit"])]

    def bearbeitet(self):
        """(Item-ID, Options-ID) je item-edit."""
        return [(a[a.index("--id") + 1], a[a.index("--single-select-option-id") + 1])
                for a in self.aufrufe if a[:2] == ["project", "item-edit"]]


def stand(gh):
    return b.lies_stand(b.Leser(gh))


class AuswertungTests(unittest.TestCase):
    def test_dates_and_column_are_read_and_foreign_cards_skipped(self):
        karten, inhalte = b.karten_aus([
            eintrag(1, b.NAECHSTES, faellig="2026-12-30"),
            eintrag(2, b.BACKLOG, repo="jemand/anders"),
            {"id": "x", "status": {"name": b.BACKLOG}, "content": {"__typename": "DraftIssue", "title": "Entwurf"}},
            {"id": "y", "status": None, "content": None},
        ])
        self.assertEqual([b.Karte(1, "item1", b.NAECHSTES, "Titel 1", date(2026, 12, 30))], karten)
        self.assertEqual([1], list(inhalte))

    def test_merged_and_closed_cards_count_as_not_open(self):
        _, inhalte = b.karten_aus([eintrag(1, None, stand="CLOSED"),
                                   eintrag(2, None, typ="PullRequest", stand="MERGED"),
                                   eintrag(3, None, typ="PullRequest"), eintrag(4, None)])
        self.assertEqual([False, False, True, True], [inhalte[n].offen for n in (1, 2, 3, 4)])
        self.assertEqual([False, True, True, False], [inhalte[n].ist_pr for n in (1, 2, 3, 4)])

    def test_only_issues_of_this_repository_count_as_closed_by_a_pr(self):
        pr_ = offener_pr(9, 1)
        pr_["closingIssuesReferences"]["nodes"].append({"number": 2, "repository": {"nameWithOwner": "x/anderes"}})
        pr_["closingIssuesReferences"]["totalCount"] = 2
        self.assertEqual({9: {1}}, b.offene_prs_aus([pr_]))

    def test_a_truncated_list_of_closed_issues_of_a_pr_is_an_abort(self):
        pr_ = offener_pr(9, 1)
        pr_["closingIssuesReferences"]["totalCount"] = 2
        with self.assertRaisesRegex(b.Abbruch, "nur 1 von 2"):
            b.offene_prs_aus([pr_])

    def test_every_list_is_read_over_all_pages(self):
        gh = GhAttrappe(board=[eintrag(n, b.BACKLOG) for n in (1, 2, 3)],
                        issues=[{"number": n, "title": ""} for n in (1, 2, 3, 4, 5)],
                        prs=[offener_pr(n) for n in (7, 8, 9)], je_seite=2)
        leser = b.Leser(gh)
        karten, inhalte, offene_prs = b.lies_stand(leser)
        self.assertEqual([1, 2, 3], [k.nummer for k in karten])
        self.assertEqual({1, 2, 3, 4, 5, 7, 8, 9}, set(inhalte))
        self.assertEqual({7, 8, 9}, set(offene_prs))
        self.assertEqual(["issues"] * 3 + ["prs"] * 2 + ["board"] * 2, gh.gefragt())
        self.assertEqual(7, leser.punkte)
        self.assertEqual(("-f", "2"), variablen(gh.aufrufe[1])["cursor"])

    def test_every_truncated_list_is_an_abort(self):
        for liste in ("board", "issues", "prs"):
            with self.subTest(liste), self.assertRaisesRegex(b.Abbruch, "nur 1 von 2"):
                stand(GhAttrappe(gesamt={liste: 2}))

    def test_a_list_beyond_the_limit_is_an_abort(self):
        with mock.patch.object(b, "LIMIT", 2), self.assertRaisesRegex(b.Abbruch, "nur 2 von 3"):
            stand(GhAttrappe(issues=[{"number": n, "title": ""} for n in (1, 2, 3)], je_seite=2))

    def test_the_cards_are_read_after_the_open_issues_and_prs(self):
        # Sonst gaelte eine Karte, die dazwischen angelegt wurde, als fehlend und bekaeme eine neue Spalte.
        gh = GhAttrappe()
        stand(gh)
        self.assertEqual(["issues", "prs", "board"], gh.gefragt())

    def test_the_list_queries_ask_for_open_ones_only(self):
        # Die Attrappe filtert nicht; ohne diesen Filter kaemen geschlossene Issues neu aufs Board.
        self.assertIn("issues(states: OPEN", b.FRAGE_ISSUES)
        self.assertIn("pullRequests(states: OPEN", b.FRAGE_PRS)

    def test_a_missing_column_is_an_abort(self):
        antwort = feldliste()
        antwort["fields"][0]["options"].pop()
        with self.assertRaisesRegex(b.Abbruch, "Fertig"):
            b.statusfeld_aus(antwort)

    def test_a_missing_date_field_is_an_abort(self):
        antwort = feldliste()
        antwort["fields"].pop()
        with self.assertRaisesRegex(b.Abbruch, "Fällig"):
            b.statusfeld_aus(antwort)


def prozess(code=0, stdout="", stderr=""):
    return subprocess.CompletedProcess([], code, stdout, stderr)


class GhAufrufTests(unittest.TestCase):
    """Der echte rufe_gh; ersetzt ist nur subprocess.run."""

    def test_a_successful_call_returns_the_output(self):
        with mock.patch.object(b.subprocess, "run", return_value=prozess(stdout="ja")) as run:
            self.assertEqual("ja", b.rufe_gh(["api", "graphql"]))
        self.assertEqual(["gh", "api", "graphql"], run.call_args.args[0])
        self.assertEqual("utf-8", run.call_args.kwargs["encoding"])

    def test_a_failed_call_is_an_abort_with_the_message_of_gh(self):
        with mock.patch.object(b.subprocess, "run", return_value=prozess(1, "halb", "missing scope\n")):
            with self.assertRaisesRegex(b.Abbruch, "gh api graphql: missing scope"):
                b.rufe_gh(["api", "graphql"])

    def test_a_missing_or_hanging_gh_is_an_abort(self):
        for fehler in (FileNotFoundError("gh fehlt"), subprocess.TimeoutExpired("gh", 600)):
            with self.subTest(fehler=type(fehler).__name__):
                with mock.patch.object(b.subprocess, "run", side_effect=fehler):
                    with self.assertRaises(b.Abbruch):
                        b.rufe_gh(["api", "graphql"])

    def test_a_failing_gh_write_is_not_reported_as_written(self):
        attrappe = GhAttrappe()

        def run(befehl, **_):
            if befehl[1:3] == ["project", "item-edit"]:
                return prozess(1, stderr="keine Rechte")
            return prozess(stdout=attrappe(befehl[1:]))

        with mock.patch.object(b.subprocess, "run", side_effect=run):
            code, ausgabe = lauf(b.rufe_gh, "--anwenden")
        self.assertEqual(1, code)
        self.assertNotIn("  geschrieben:", ausgabe)
        self.assertEqual(3, ausgabe.count("GESCHEITERT"))
        self.assertIn("keine Rechte", ausgabe)

    def test_an_unreadable_or_incomplete_answer_is_an_abort_without_writing(self):
        antworten = {"kein JSON": "<html>", "Fehlerliste": json.dumps({"data": {"x": 1}, "errors": ["nein"]}),
                     "ohne Daten": json.dumps({"message": "Bad credentials"})}
        for name, text in antworten.items():
            with self.subTest(name):
                aufrufe = []
                code, ausgabe = lauf(lambda a, t=text: aufrufe.append(a) or t, "--anwenden")
                self.assertEqual(2, code)
                self.assertIn("Abbruch: ", ausgabe)
                self.assertEqual(1, len(aufrufe))

    def test_a_read_error_at_any_step_stops_before_writing(self):
        for stelle in ("projekt", "issues", "prs", "board"):
            with self.subTest(stelle):
                attrappe = GhAttrappe()

                def gh(argumente, stelle=stelle, attrappe=attrappe):
                    if argumente[:2] == ["api", "graphql"] and FRAGEN[argumente[3][6:]] == stelle:
                        raise b.Abbruch("Netz weg")
                    return attrappe(argumente)

                code, ausgabe = lauf(gh, "--anwenden")
                self.assertEqual(2, code)
                self.assertEqual([], attrappe.schreibend())
                self.assertIn("Netz weg", ausgabe)


def lauf(gh, *argumente):
    ausgabe = io.StringIO()
    with contextlib.redirect_stdout(ausgabe), contextlib.redirect_stderr(ausgabe):
        try:
            code = b.main(list(argumente), gh=gh, heute=HEUTE)
        except SystemExit as ende:
            code = ende.code
    return code, ausgabe.getvalue()


class BefehlTests(unittest.TestCase):
    def test_the_default_run_is_a_preview_that_writes_nothing(self):
        gh = GhAttrappe()
        code, ausgabe = lauf(gh)
        self.assertEqual(0, code)
        self.assertEqual([], gh.schreibend())
        self.assertIn("Geplante Aenderungen: 3", ausgabe)
        self.assertIn("nichts geschrieben", ausgabe)

    def test_anwenden_writes_every_planned_change(self):
        gh = GhAttrappe()
        code, _ = lauf(gh, "--anwenden")
        self.assertEqual(0, code)
        self.assertEqual([("item1", "opt Fertig"), ("neu issues", "opt Backlog"), ("neu pull", "opt Prüfung")],
                         gh.bearbeitet())

    def test_no_command_ever_deletes_or_writes_a_date(self):
        gh = GhAttrappe()
        lauf(gh, "--anwenden")
        verboten = {"item-delete", "item-archive", "--date", "--clear", "delete"}
        self.assertEqual(set(), verboten & {teil for aufruf in gh.aufrufe for teil in aufruf})

    def test_an_abbreviated_switch_does_not_write(self):
        gh = GhAttrappe()
        code, _ = lauf(gh, "--anwend")
        self.assertEqual(2, code)
        self.assertEqual([], gh.aufrufe)

    def test_a_failed_write_gives_exit_1_and_the_rest_is_written(self):
        gh = GhAttrappe(scheitert_bei="item1")
        code, ausgabe = lauf(gh, "--anwenden")
        self.assertEqual(1, code)
        self.assertEqual(3, len(gh.bearbeitet()))
        self.assertIn("GESCHEITERT: #1", ausgabe)

    def test_a_truncated_board_stops_before_writing(self):
        gh = GhAttrappe(gesamt={"board": 2})
        code, ausgabe = lauf(gh, "--anwenden")
        self.assertEqual(2, code)
        self.assertEqual([], gh.schreibend())
        self.assertIn("Abbruch", ausgabe)

    def test_the_write_calls_carry_exactly_these_arguments(self):
        gh = GhAttrappe(board=[], prs=[])
        lauf(gh, "--anwenden")
        self.assertEqual(
            [["project", "item-add", "1", "--owner", "flubby2222",
              "--url", "https://github.com/flubby2222/silver-and-ash/issues/2", "--format", "json"],
             ["project", "item-edit", "--id", "neu issues", "--project-id", "projekt", "--field-id", "feld",
              "--single-select-option-id", "opt Backlog"]],
            gh.schreibend())

    def test_setze_reads_only_the_one_item_and_not_the_board(self):
        gh = GhAttrappe()
        lauf(gh, "--setze", "1", "In Arbeit")
        self.assertEqual(["projekt", "eine"], gh.gefragt())
        self.assertEqual(("-F", "1"), variablen(gh.aufrufe[1])["nr"])

    def test_setze_takes_the_card_of_this_project(self):
        fremd = {**eintrag(1, b.ARBEIT), "id": "fremd", "project": {"id": "anderes"}}
        eigen = {**eintrag(1, b.BACKLOG), "project": {"id": "projekt"}}
        gh = GhAttrappe(eine={"__typename": "Issue", "title": "T", "projectItems": {"nodes": [fremd, eigen]}})
        lauf(gh, "--setze", "1", "In Arbeit", "--anwenden")
        self.assertEqual([("item1", "opt In Arbeit")], gh.bearbeitet())

    def test_setze_is_a_preview_without_anwenden(self):
        gh = GhAttrappe()
        code, ausgabe = lauf(gh, "--setze", "1", "in arbeit")
        self.assertEqual(0, code)
        self.assertEqual([], gh.schreibend())
        self.assertIn("-> In Arbeit", ausgabe)

    def test_setze_writes_only_the_one_card(self):
        gh = GhAttrappe()
        code, _ = lauf(gh, "--setze", "1", "In Arbeit", "--anwenden")
        self.assertEqual(0, code)
        self.assertEqual([("item1", "opt In Arbeit")], gh.bearbeitet())

    def test_setze_adds_a_missing_card_first(self):
        gh = GhAttrappe()
        lauf(gh, "--setze", "#1389", "In Arbeit", "--anwenden")
        self.assertEqual(["item-add", "item-edit"], [a[1] for a in gh.schreibend()])
        self.assertIn("https://github.com/flubby2222/silver-and-ash/pull/1389", gh.schreibend()[0])

    def test_setze_on_the_current_column_writes_nothing(self):
        gh = GhAttrappe()
        _, ausgabe = lauf(gh, "--setze", "1", "Backlog", "--anwenden")
        self.assertEqual([], gh.schreibend())
        self.assertIn("#1 steht schon in Backlog.", ausgabe)

    def test_setze_rejects_an_unknown_column_before_calling_gh(self):
        gh = GhAttrappe()
        code, ausgabe = lauf(gh, "--setze", "1", "Erledigt", "--anwenden")
        self.assertEqual(2, code)
        self.assertEqual([], gh.aufrufe)
        self.assertIn("unbekannte Spalte", ausgabe)


def projekt_spalte(spalte, nummer=1):
    karten = [] if spalte is None else [{"project": {"number": nummer}, "status": {"name": spalte}}]
    return {"projectItems": {"nodes": karten}}


def pr_stand(nummer, spalte=None, *issues):
    """Ein offener PR, wie frage_stand ihn liefert; issues: (Nummer, Spalte[, Stand[, Repo]])."""
    refs = []
    for eintrag_ in issues:
        n, sp = eintrag_[:2]
        stand_ = eintrag_[2] if len(eintrag_) > 2 else "OPEN"
        repo = eintrag_[3] if len(eintrag_) > 3 else b.REPO
        refs.append({"number": n, "state": stand_, "repository": {"nameWithOwner": repo}, **projekt_spalte(sp)})
    return {"number": nummer, "title": f"Titel {nummer}", **projekt_spalte(spalte),
            "closingIssuesReferences": {"totalCount": len(refs), "nodes": refs}}


class PruefAttrappe:
    """gh fuer frage_stand: Karten der gefragten Spalten, offene PRs und Vorlagen-Issues."""

    def __init__(self, karten=(), prs=(), vorlagen=None, je_seite=100):
        self.karten, self.prs, self.vorlagen = list(karten), list(prs), vorlagen or {}
        self.je_seite = je_seite
        self.aufrufe = []

    def __call__(self, argumente):
        self.aufrufe.append(argumente)
        werte = {n: w for n, (_, w) in variablen(argumente).items()}
        ab = int(werte.get("cursor", "0"))
        bis = ab + self.je_seite
        seite = {"totalCount": len(self.karten), "nodes": self.karten[ab:bis],
                 "pageInfo": {"hasNextPage": bis < len(self.karten), "endCursor": str(bis)}}
        repo = {"pullRequests": {"totalCount": len(self.prs), "nodes": self.prs}}
        repo.update({f"v{n}": w for n, w in self.vorlagen.items()})
        return json.dumps({"data": {"rateLimit": {"cost": 1}, "user": {"projectV2": {"seite": seite}},
                                    "repository": repo}})


def funde(karten=(), prs=(), ordner=None, vorlagen=None, nur=True, **kw):
    gh = PruefAttrappe(karten, prs, vorlagen)
    ergebnis = b.pruefen(gh, b.Cache(None), ordner or {}, HEUTE, nur, False)
    return [s for s, _ in ergebnis]


def vorlage_issue(spalte, stand_="OPEN"):
    return {"__typename": "Issue", "state": stand_, "title": "T", **projekt_spalte(spalte)}


class PruefTests(unittest.TestCase):
    """--pruefen: jeder Fall einmal schlagend und einmal still."""

    def test_pruefung_without_an_open_pr(self):
        self.assertEqual(["ohne1"], funde([eintrag(1, b.PRUEFUNG)]))
        self.assertEqual([], funde([eintrag(1, b.PRUEFUNG)], [pr_stand(9, None, (1, b.PRUEFUNG))]))
        self.assertEqual([], funde([eintrag(9, b.PRUEFUNG, typ="PullRequest")], [pr_stand(9, b.PRUEFUNG)]))

    def test_an_open_pr_needs_pruefung_or_wartet_for_its_issue(self):
        for spalte in (b.ARBEIT, b.BACKLOG, None):
            self.assertEqual(["pr1"], funde(prs=[pr_stand(9, None, (1, spalte))]), spalte)
        for spalte in (b.PRUEFUNG, b.WARTET):
            self.assertEqual([], funde(prs=[pr_stand(9, None, (1, spalte))]), spalte)

    def test_a_pr_without_open_issue_of_this_repository_needs_the_card_itself(self):
        for issues in ((), ((1, b.ARBEIT, "OPEN", "x/anderes"),)):
            self.assertEqual(["pr9"], funde(prs=[pr_stand(9, b.ARBEIT, *issues)]), issues)
            self.assertEqual([], funde(prs=[pr_stand(9, b.PRUEFUNG, *issues)]), issues)

    def test_an_open_pr_to_a_closed_issue_does_not_block(self):
        for spalte in (b.FERTIG, None):
            self.assertEqual([], funde(prs=[pr_stand(9, None, (1, spalte, "CLOSED"))]), spalte)
        self.assertEqual(["pr2"], funde(prs=[pr_stand(9, None, (1, b.FERTIG, "CLOSED"), (2, b.ARBEIT))]))

    def test_a_card_of_another_project_does_not_count(self):
        pr_ = pr_stand(9, None)
        pr_["projectItems"] = projekt_spalte(b.PRUEFUNG, nummer=2)["projectItems"]
        self.assertEqual(["pr9"], funde(prs=[pr_]))

    def test_a_folder_without_card_in_wartet_is_reported_but_does_not_block(self):
        ordner = {5: "5-thema"}
        for stand_ in (vorlage_issue(b.ARBEIT), vorlage_issue(None), vorlage_issue(b.PRUEFUNG)):
            self.assertEqual(["ordner5"], funde(ordner=ordner, vorlagen={5: stand_}, nur=False), stand_)
            self.assertEqual([], funde(ordner=ordner, vorlagen={5: stand_}), stand_)
        self.assertEqual([], funde(ordner=ordner, vorlagen={5: vorlage_issue(b.WARTET)}, nur=False))

    def test_folders_of_closed_or_unknown_numbers_are_hints_and_do_not_block(self):
        ordner = {5: "5-zu", 6: "6-pr", 7: "7-weg", 20261225000: "20261225000-notizen"}
        vorlagen = {5: vorlage_issue(b.FERTIG, "CLOSED"), 6: {"__typename": "PullRequest"}, 7: None}
        self.assertEqual([], funde(ordner=ordner, vorlagen=vorlagen))
        self.assertEqual(["erledigt5", "unbekannt6", "unbekannt7", "unbekannt20261225000"],
                         funde(ordner=ordner, vorlagen=vorlagen, nur=False))
        texte = dict(b.ordner_hinweise(ordner, vorlagen))
        self.assertIn("vorlegen oder nach dem Urteil löschen", texte["erledigt5"])
        self.assertNotIn(20261225000, [n for n in ordner if f"number: {n})" in b.frage_stand([5])])

    def test_an_unknown_folder_number_is_skipped_and_the_rest_is_checked(self):
        """GitHub antwortet mit NOT_FOUND und gh endet mit 1."""
        gh = GitHub({10: ("OPEN", b.PRUEFUNG)})
        ergebnis = b.pruefen(gh, b.Cache(None), {999999: "999999-x", 20261225000: "d"}, HEUTE, False, False)
        self.assertEqual(["ohne10", "unbekannt999999", "unbekannt20261225000"], [s for s, _ in ergebnis])
        self.assertNotIn("20261225000", gh.abfragen[-1])

    def test_another_graphql_error_stays_an_abort(self):
        def gh(_):
            raise b.Abbruch("kaputt", json.dumps({"data": {"x": 1}, "errors": [{"type": "RATE_LIMITED"}]}))

        with self.assertRaisesRegex(b.Abbruch, "kaputt"):
            b.pruefen(gh, b.Cache(None), {}, HEUTE, True, False)

    def test_a_card_in_wartet_with_a_closed_issue(self):
        self.assertEqual(["zu1"], funde([eintrag(1, b.WARTET, stand="CLOSED")]))
        self.assertEqual([], funde([eintrag(1, b.WARTET)]))

    def test_overdue_cards_only_without_nur_widersprueche(self):
        karten = [eintrag(1, b.ARBEIT, faellig="2026-12-21"), eintrag(2, b.NAECHSTES, faellig="2026-12-21"),
                  eintrag(3, b.ARBEIT, faellig="2026-12-22"), eintrag(4, b.BACKLOG, faellig="2026-12-01"),
                  eintrag(5, b.WARTET, faellig="2026-12-01")]
        self.assertEqual(["faellig1", "faellig2"], funde(karten, nur=False))
        self.assertEqual([], funde(karten))

    def test_the_query_asks_only_for_the_needed_columns_and_folders(self):
        gh = PruefAttrappe(vorlagen={5: vorlage_issue(b.WARTET)})
        b.pruefen(gh, b.Cache(None), {5: "5-x"}, HEUTE, True, False)
        self.assertEqual(1, len(gh.aufrufe))
        self.assertNotIn("v5:", gh.aufrufe[0][3])  # Der Stop-Hook fragt die Ordner nicht ab.
        self.assertEqual('status:"Prüfung","Wartet auf dich"', variablen(gh.aufrufe[0])["filter"][1])
        b.pruefen(gh, b.Cache(None), {5: "5-x"}, HEUTE, False, False)  # nur --pruefen fragt die Ordner ab
        self.assertIn("v5: issueOrPullRequest(number: 5)", gh.aufrufe[1][3])

    def test_all_pages_of_the_filtered_cards_are_read(self):
        gh = PruefAttrappe([eintrag(n, b.PRUEFUNG) for n in (1, 2, 3)], je_seite=2)
        self.assertEqual(3, len(b.pruefen(gh, b.Cache(None), {}, HEUTE, True, False)))
        self.assertEqual(2, len(gh.aufrufe))

    def test_a_cached_clean_answer_is_reused_and_a_cached_finding_is_read_again(self):
        with tempfile.TemporaryDirectory(dir=ARBEITSORDNER) as ordner:
            cache = b.Cache(ordner)
            sauber = PruefAttrappe()
            for _ in range(2):
                self.assertEqual([], b.pruefen(sauber, cache, {}, HEUTE, True, False))
            self.assertEqual(1, len(sauber.aufrufe))
            cache.leere()
            gh = PruefAttrappe([eintrag(1, b.PRUEFUNG)])
            self.assertEqual(1, len(b.pruefen(gh, cache, {}, HEUTE, True, False)))
            gh.karten = []  # inzwischen geloest: der Zwischenspeicher darf nicht mehr blockieren
            self.assertEqual([], b.pruefen(gh, cache, {}, HEUTE, True, False))
            self.assertEqual(2, len(gh.aufrufe))

    def test_frisch_ignores_the_cache(self):
        with tempfile.TemporaryDirectory(dir=ARBEITSORDNER) as ordner:
            gh = PruefAttrappe()
            for _ in range(2):
                b.pruefen(gh, b.Cache(ordner), {}, HEUTE, True, True)
            self.assertEqual(2, len(gh.aufrufe))

    def test_folders_are_read_by_their_leading_number(self):
        with tempfile.TemporaryDirectory(dir=ARBEITSORDNER) as ordner:
            for name in ("17-a", "17-b", "3-x", "ohne-nummer"):
                (Path(ordner) / name).mkdir()
            (Path(ordner) / "4-datei").write_text("x")
            self.assertEqual({3: "3-x", 17: "17-a"}, b.vorlagen_ordner(Path(ordner)))
        self.assertEqual({}, b.vorlagen_ordner(Path(ordner) / "weg"))

    def test_the_command_gives_3_with_findings_and_0_without(self):
        code, ausgabe = lauf(PruefAttrappe([eintrag(1, b.PRUEFUNG)]), "--pruefen", "--kurz", "--vorlagen", "weg")
        self.assertEqual((3, "ohne1\t#1: in Prüfung ohne offenen PR\n"), (code, ausgabe))
        self.assertEqual((0, ""), lauf(PruefAttrappe(), "--pruefen", "--kurz", "--vorlagen", "weg"))

    def test_the_waiting_line_names_the_cards_within_300_characters(self):
        gh = PruefAttrappe([eintrag(n, b.WARTET) for n in (2, 1)])
        self.assertEqual((0, f"Wartet auf dich: #1 Titel 1; #2 Titel 2.{b.FRAGE_AN_DIE_LEITUNG}\n"),
                         lauf(gh, "--wartet"))
        viele = PruefAttrappe([eintrag(n, b.WARTET) for n in range(1, 40)])
        _, zeile_ = lauf(viele, "--wartet")
        self.assertLessEqual(len(zeile_.rstrip("\n")), b.ZEILE_MAX)
        self.assertTrue(zeile_.rstrip("\n").endswith(b.FRAGE_AN_DIE_LEITUNG))
        self.assertEqual((0, ""), lauf(PruefAttrappe(), "--wartet"))
        lang = b.kurz([f"#{n} {'x' * 40}" for n in range(20)], "Wartet auf dich: ")
        self.assertLessEqual(len(lang), b.ZEILE_MAX)
        self.assertRegex(lang, r"; \+\d+ weitere$")


class EreignisTests(unittest.TestCase):
    """--sitzung, --vorlage, --geschlossen und --pr setzen Karten."""

    def attrappe(self, spalte, stand_="OPEN", typ="Issue"):
        karte_ = {"id": "item1", "status": {"name": spalte}, "project": {"id": "projekt"}}
        return GhAttrappe(eine={"__typename": typ, "title": "T", "state": stand_,
                                "projectItems": {"nodes": [karte_]}})

    def gesetzt(self, gh, *argumente):
        code, _ = lauf(gh, *argumente, "--anwenden")
        self.assertEqual(0, code)
        return [o for _, o in gh.bearbeitet()]

    def test_a_session_start_sets_in_arbeit_only_from_backlog_or_als_naechstes(self):
        for spalte in (b.BACKLOG, b.NAECHSTES):
            self.assertEqual(["opt In Arbeit"], self.gesetzt(self.attrappe(spalte), "--sitzung", "1"), spalte)
        for spalte in (b.WARTET, b.PRUEFUNG, b.FERTIG, b.ARBEIT):
            self.assertEqual([], self.gesetzt(self.attrappe(spalte), "--sitzung", "1"), spalte)
        self.assertEqual([], self.gesetzt(self.attrappe(b.BACKLOG, "CLOSED"), "--sitzung", "1"))
        self.assertEqual([], self.gesetzt(self.attrappe(b.BACKLOG, "OPEN", "PullRequest"), "--sitzung", "1"))

    def test_a_new_folder_sets_wartet_for_an_open_issue(self):
        self.assertEqual(["opt Wartet auf dich"], self.gesetzt(self.attrappe(b.ARBEIT), "--vorlage", "1"))
        self.assertEqual([], self.gesetzt(self.attrappe(b.ARBEIT, "CLOSED"), "--vorlage", "1"))

    def test_closing_sets_fertig_only_when_the_issue_is_closed(self):
        self.assertEqual(["opt Fertig"], self.gesetzt(self.attrappe(b.WARTET, "CLOSED"), "--geschlossen", "1"))
        self.assertEqual([], self.gesetzt(self.attrappe(b.WARTET), "--geschlossen", "1"))

    def test_an_event_is_a_preview_without_anwenden(self):
        gh = self.attrappe(b.BACKLOG)
        lauf(gh, "--sitzung", "1")
        self.assertEqual([], gh.schreibend())

    def pr_gh(self, stand_, spalte, *refs):
        gh = self.attrappe(spalte)
        refs_ = [{"number": n, "state": "OPEN", "repository": {"nameWithOwner": b.REPO}} for n in refs]
        antwort = gh.antwort

        def mit_pr(argumente):
            if argumente[3].removeprefix("query=") == b.FRAGE_PR:
                return {"repository": {"pullRequest": {"state": stand_, "closingIssuesReferences":
                                                      {"totalCount": len(refs_), "nodes": refs_}}}}
            return antwort(argumente)

        gh.antwort = mit_pr
        return gh

    def test_a_pr_moves_its_issue_to_pruefung_or_after_the_merge_to_fertig(self):
        self.assertEqual(["opt Prüfung"], self.gesetzt(self.pr_gh("OPEN", b.ARBEIT, 1), "--pr", "9"))
        self.assertEqual([], self.gesetzt(self.pr_gh("OPEN", b.WARTET, 1), "--pr", "9"))
        self.assertEqual(["opt Fertig"], self.gesetzt(self.pr_gh("MERGED", b.WARTET, 1), "--pr", "9"))
        self.assertEqual([], self.gesetzt(self.pr_gh("CLOSED", b.PRUEFUNG, 1), "--pr", "9"))

    def test_a_write_empties_the_cache(self):
        with tempfile.TemporaryDirectory(dir=ARBEITSORDNER) as ordner:
            (Path(ordner) / "board-wartet.json").write_text("[]")
            self.gesetzt(self.attrappe(b.BACKLOG), "--sitzung", "1", "--cache", ordner)
            self.assertEqual([], list(Path(ordner).glob("board-*.json")))


class GitHub:
    """Nachgestelltes GitHub mit Zustand: Issues (Stand, Spalte), PRs (Stand, Issues, Spalte); Karten lassen
    sich setzen. Beantwortet alle Abfragen der Ereignisse und von --pruefen."""

    def __init__(self, issues, prs=None):
        self.issues = {n: list(w) for n, w in issues.items()}
        self.prs = {n: list(w) for n, w in (prs or {}).items()}  # [Stand, [Issues], Spalte]
        self.abfragen = []

    def spalte(self, nummer):
        return self.issues[nummer][1] if nummer in self.issues else self.prs[nummer][2]

    def _karten(self, nummer):
        spalte = self.spalte(nummer)
        knoten = [] if spalte is None else [{"id": f"item{nummer}", "project": {"id": "projekt", "number": 1},
                                             "status": {"name": spalte}}]
        return {"projectItems": {"nodes": knoten}}

    def _inhalt(self, nummer):
        if nummer in self.issues:
            return {"__typename": "Issue", "title": "T", "state": self.issues[nummer][0], **self._karten(nummer)}
        return {"__typename": "PullRequest", "title": "T", **self._karten(nummer)}

    def _refs(self, nummer):
        refs = [{"number": i, "state": self.issues[i][0], "repository": {"nameWithOwner": b.REPO},
                 **self._karten(i)} for i in self.prs[nummer][1]]
        return {"totalCount": len(refs), "nodes": refs}

    def __call__(self, argumente):
        if tuple(argumente[:2]) == ("project", "item-add"):
            return json.dumps({"id": "item" + argumente[argumente.index("--url") + 1].rsplit("/", 1)[1]})
        if tuple(argumente[:2]) == ("project", "item-edit"):
            nummer = int(argumente[argumente.index("--id") + 1].removeprefix("item"))
            spalte = argumente[argumente.index("--single-select-option-id") + 1].removeprefix("opt ")
            (self.issues[nummer] if nummer in self.issues else self.prs[nummer])[-1] = spalte
            return ""
        abfrage = argumente[3].removeprefix("query=")
        self.abfragen.append(abfrage)
        werte = {n: w for n, (_, w) in variablen(argumente).items()}
        fehlend = []
        if abfrage == b.FRAGE_PROJEKT:
            daten = {"user": {"projectV2": {"id": "projekt", "fields": {"nodes": feldliste()["fields"]}}}}
        elif abfrage == b.FRAGE_EINE:
            nummer = int(werte["nr"])
            bekannt = nummer in self.issues or nummer in self.prs
            daten = {"repository": {"issueOrPullRequest": self._inhalt(nummer) if bekannt else None}}
            if not bekannt:
                fehlend.append({"type": "NOT_FOUND", "path": ["repository", "issueOrPullRequest"]})
        elif abfrage == b.FRAGE_PR:
            nummer = int(werte["nr"])
            daten = {"repository": {"pullRequest": {"state": self.prs[nummer][0],
                                                    "closingIssuesReferences": self._refs(nummer)}}}
        else:
            karten = [eintrag(n, self.spalte(n), stand=self.issues[n][0]) for n in self.issues if self.spalte(n)]
            karten += [eintrag(n, w[2], typ="PullRequest", stand=w[0]) for n, w in self.prs.items() if w[2]]
            prs = [{"number": n, "title": "T", **self._karten(n), "closingIssuesReferences": self._refs(n)}
                   for n, w in self.prs.items() if w[0] == "OPEN"]
            repo = {"pullRequests": {"totalCount": len(prs), "nodes": prs}}
            for name in re.findall(r"v(\d+): issueOrPullRequest", abfrage):
                nummer = int(name)
                bekannt = nummer in self.issues or nummer in self.prs
                repo[f"v{name}"] = self._inhalt(nummer) if bekannt else None
                if not bekannt:
                    fehlend.append({"type": "NOT_FOUND", "path": ["repository", f"v{name}"]})
            seite = {"totalCount": len(karten), "nodes": karten,
                     "pageInfo": {"hasNextPage": False, "endCursor": "1"}}
            daten = {"user": {"projectV2": {"seite": seite}}, "repository": repo}
        antwort = {"data": {"rateLimit": {"cost": 1}, **daten}}
        if fehlend:
            raise b.Abbruch("gh api graphql: nicht gefunden", json.dumps({**antwort, "errors": fehlend}))
        return json.dumps(antwort)


class VorlagenAblaufTests(unittest.TestCase):
    """Altlasten in vorlagen/offen blockieren nicht, neue Ordner setzt das Ereignis selbst."""

    ORDNER = {1569: "1569-a", 1629: "1629-b", 1551: "1551-c"}

    def altlasten(self):
        return GitHub({1569: ("CLOSED", b.FERTIG), 1629: ("OPEN", b.PRUEFUNG), 1551: ("OPEN", b.ARBEIT)},
                      {20: ("OPEN", [1629], None)})

    def test_old_folders_are_reported_and_do_not_block(self):
        gh = self.altlasten()
        self.assertEqual([], b.pruefen(gh, b.Cache(None), self.ORDNER, HEUTE, True, False))
        gemeldet = [s for s, _ in b.pruefen(gh, b.Cache(None), self.ORDNER, HEUTE, False, False)]
        self.assertEqual(["ordner1551", "erledigt1569", "ordner1629"], gemeldet)

    def test_a_new_folder_sets_the_card_and_nothing_is_left(self):
        gh = self.altlasten()
        self.assertEqual(0, lauf(gh, "--vorlage", "1551", "--anwenden")[0])
        self.assertEqual(b.WARTET, gh.spalte(1551))
        self.assertEqual([], b.pruefen(gh, b.Cache(None), self.ORDNER, HEUTE, True, False))
        self.assertNotIn("ordner1551", [s for s, _ in b.pruefen(gh, b.Cache(None), self.ORDNER, HEUTE, False, False)])


class AblaufTests(unittest.TestCase):
    """Je Ereignis der Hook-Tabelle: erst das Ereignis, dann --pruefen ohne Fund."""

    def ablauf(self, gh, *ereignis, ordner=None):
        code, ausgabe = lauf(gh, *ereignis, "--anwenden")
        self.assertEqual(0, code, ausgabe)
        self.assertEqual([], b.pruefen(gh, b.Cache(None), ordner or {}, HEUTE, True, False))

    def test_session_start_counts_only_an_open_issue(self):
        gh = GitHub({5: ("CLOSED", b.FERTIG), 10: ("OPEN", b.BACKLOG)}, {20: ("OPEN", [10], None)})
        code, ausgabe = lauf(gh, "--sitzung", "33111", "20", "5", "10", "--anwenden")
        self.assertEqual(0, code, ausgabe)
        self.assertEqual(b.ARBEIT, gh.spalte(10))
        code, ausgabe = lauf(gh, "--sitzung", "33111", "20", "--anwenden")
        self.assertEqual((0, True), (code, "Aenderungen: 0" in ausgabe), ausgabe)

    def test_session_start(self):
        gh = GitHub({10: ("OPEN", b.NAECHSTES)})
        self.ablauf(gh, "--sitzung", "10")
        self.assertEqual(b.ARBEIT, gh.spalte(10))

    def test_session_start_for_rework_keeps_pruefung(self):
        gh = GitHub({10: ("OPEN", b.PRUEFUNG)}, {20: ("OPEN", [10], None)})
        self.ablauf(gh, "--sitzung", "10")
        self.assertEqual(b.PRUEFUNG, gh.spalte(10))

    def test_new_folder(self):
        gh = GitHub({10: ("OPEN", b.ARBEIT)})
        self.ablauf(gh, "--vorlage", "10", ordner={10: "10-x"})
        self.assertEqual(b.WARTET, gh.spalte(10))

    def test_new_folder_with_unknown_number(self):
        gh = GitHub({})
        self.ablauf(gh, "--vorlage", "999999", ordner={999999: "999999-x"})

    def test_pr_create(self):
        gh = GitHub({10: ("OPEN", b.ARBEIT)}, {20: ("OPEN", [10], None)})
        self.ablauf(gh, "--pr", "20")
        self.assertEqual(b.PRUEFUNG, gh.spalte(10))

    def test_pr_create_without_issue(self):
        gh = GitHub({}, {20: ("OPEN", [], None)})
        self.ablauf(gh, "--pr", "20")
        self.assertEqual(b.PRUEFUNG, gh.spalte(20))

    def test_pr_create_for_a_closed_issue(self):
        gh = GitHub({10: ("CLOSED", b.FERTIG)}, {20: ("OPEN", [10], None)})
        self.ablauf(gh, "--pr", "20", ordner={10: "10-x"})
        self.assertEqual(b.FERTIG, gh.spalte(10))
        aenderungen, _ = b.plane([], {10: issue(10, offen=False), 20: pr(20)}, {20: {10}})
        self.assertEqual([], aenderungen)

    def test_pr_merge(self):
        gh = GitHub({10: ("CLOSED", b.PRUEFUNG)}, {20: ("MERGED", [10], None)})
        self.ablauf(gh, "--pr", "20", ordner={10: "10-x"})
        self.assertEqual(b.FERTIG, gh.spalte(10))

    def test_issue_close(self):
        gh = GitHub({10: ("CLOSED", b.WARTET)})
        self.ablauf(gh, "--geschlossen", "10", ordner={10: "10-x"})
        self.assertEqual(b.FERTIG, gh.spalte(10))


if __name__ == "__main__":
    unittest.main()
