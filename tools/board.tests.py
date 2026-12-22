"""Pruefung fuer board.py ohne Netz (Issue #308): Regeln, abgeschnittene Listen und die Vorschau-Regel.

gh wird durch eine Attrappe ersetzt, die jeden Aufruf mitschreibt und feste Antworten gibt.

Aufruf: python tools/board.tests.py
"""

import contextlib
import io
import json
import subprocess
import sys
import unittest
from datetime import date, timedelta
from pathlib import Path
from unittest import mock

sys.path.insert(0, str(Path(__file__).parent))
import board as b  # noqa: E402

HEUTE = date(2026, 12, 22)
GESTERN = HEUTE - timedelta(days=1)
MORGEN = HEUTE + timedelta(days=1)


def karte(nummer, spalte, beginn=None, faellig=None):
    return b.Karte(nummer, f"item{nummer}", spalte, f"Titel {nummer}", beginn, faellig)


def issue(nummer, offen=True):
    return b.Inhalt(nummer, False, offen, f"Titel {nummer}")


def pr(nummer, offen=True):
    return b.Inhalt(nummer, True, offen, f"Titel {nummer}")


def plane(karten, inhalte, offene_prs=None):
    aenderungen, meldungen = b.plane(karten, {i.nummer: i for i in inhalte}, offene_prs or {}, HEUTE)
    return {a.nummer: a.nach for a in aenderungen}, {m.nummer: m.text for m in meldungen}


class RegelTests(unittest.TestCase):
    def test_closed_issues_and_prs_go_to_fertig_from_every_column(self):
        karten = [karte(n, spalte) for n, spalte in enumerate((*b.SPALTEN, None), start=1)]
        karten.append(karte(20, b.REVIEW))
        ziele, meldungen = plane(karten, [issue(n, offen=False) for n in range(1, 8)] + [pr(20, offen=False)])
        self.assertEqual({1: b.FERTIG, 2: b.FERTIG, 3: b.FERTIG, 4: b.FERTIG, 5: b.FERTIG, 7: b.FERTIG,
                          20: b.FERTIG}, ziele)
        self.assertEqual({}, meldungen)

    def test_an_open_pr_moves_its_issue_to_review_even_from_in_arbeit(self):
        karten = [karte(1, b.ARBEIT), karte(2, b.BACKLOG), karte(3, b.REVIEW)]
        ziele, meldungen = plane(karten, [issue(1), issue(2), issue(3), pr(9)], {9: {1, 2, 3}})
        self.assertEqual({1: b.REVIEW, 2: b.REVIEW}, ziele)
        self.assertEqual({}, meldungen)

    def test_in_arbeit_stays_without_a_pr_even_with_a_started_period(self):
        ziele, meldungen = plane([karte(1, b.ARBEIT, GESTERN, MORGEN)], [issue(1)])
        self.assertEqual(({}, {}), (ziele, meldungen))

    def test_a_started_period_moves_from_termin_anfangen_to_deadline(self):
        karten = [karte(1, b.TERMIN, HEUTE, MORGEN), karte(2, b.TERMIN, MORGEN, MORGEN),
                  karte(3, b.TERMIN, None, GESTERN), karte(4, b.TERMIN, None, MORGEN),
                  karte(5, b.TERMIN, GESTERN, None), karte(6, b.TERMIN)]
        ziele, meldungen = plane(karten, [issue(n) for n in range(1, 7)])
        self.assertEqual({1: b.DEADLINE, 3: b.DEADLINE, 5: b.DEADLINE}, ziele)
        self.assertEqual([6], list(meldungen))

    def test_review_without_an_open_pr_is_only_reported(self):
        ziele, meldungen = plane([karte(1, b.REVIEW)], [issue(1), pr(9)], {9: {2}})
        self.assertNotIn(1, ziele)
        self.assertIn("kein offener PR", meldungen[1])

    def test_open_issues_in_fertig_or_dated_backlog_are_only_reported(self):
        ziele, meldungen = plane([karte(1, b.FERTIG), karte(2, b.BACKLOG, MORGEN)], [issue(1), issue(2)])
        self.assertEqual({}, ziele)
        self.assertEqual([1, 2], sorted(meldungen))

    def test_missing_open_issues_are_added(self):
        aenderungen, _ = b.plane([], {1: issue(1), 2: issue(2), 3: issue(3, offen=False), 9: pr(9)}, {9: {2}}, HEUTE)
        self.assertEqual([(1, b.BACKLOG, None), (2, b.REVIEW, None)],
                         [(a.nummer, a.nach, a.item_id) for a in aenderungen])

    def test_a_card_without_a_column_is_sorted_by_its_dates(self):
        karten = [karte(1, None), karte(2, None, MORGEN, MORGEN), karte(3, None, GESTERN, MORGEN)]
        ziele, _ = plane(karten, [issue(1), issue(2), issue(3)])
        self.assertEqual({1: b.BACKLOG, 2: b.TERMIN, 3: b.DEADLINE}, ziele)

    def test_only_an_open_pr_without_issue_gets_its_own_card(self):
        ziele, _ = plane([], [pr(8), pr(9), pr(10, offen=False), issue(1)], {8: set(), 9: {1}})
        self.assertEqual({8: b.REVIEW, 1: b.REVIEW}, ziele)

    def test_an_open_pr_card_without_issue_goes_to_review_and_one_with_issue_stays(self):
        karten = [karte(8, b.ARBEIT), karte(9, b.BACKLOG), karte(1, b.REVIEW)]
        ziele, meldungen = plane(karten, [pr(8), pr(9), issue(1)], {8: set(), 9: {1}})
        self.assertEqual({8: b.REVIEW}, ziele)
        self.assertEqual({}, meldungen)

    def test_a_card_with_unknown_content_stays_and_is_reported(self):
        ziele, meldungen = plane([karte(1, b.BACKLOG)], [])
        self.assertEqual({}, ziele)
        self.assertIn("unbekannt", meldungen[1])

    def test_a_second_run_after_applying_changes_nothing(self):
        karten = [karte(1, b.TERMIN, GESTERN), karte(2, b.ARBEIT), karte(3, None, GESTERN), karte(4, b.BACKLOG)]
        inhalte = {i.nummer: i for i in (issue(1), issue(2), issue(3), issue(4, offen=False), issue(5), pr(8), pr(9))}
        offene_prs = {8: set(), 9: {2}}
        aenderungen, _ = b.plane(karten, inhalte, offene_prs, HEUTE)
        nachher = {k.nummer: k for k in karten}
        for a in aenderungen:
            alt = nachher.get(a.nummer, b.Karte(a.nummer, "neu", None))
            nachher[a.nummer] = b.Karte(a.nummer, alt.item_id, a.nach, alt.titel, alt.beginn, alt.faellig)
        self.assertEqual(6, len(aenderungen))
        self.assertEqual([], b.plane(list(nachher.values()), inhalte, offene_prs, HEUTE)[0])


def eintrag(nummer, spalte, typ="Issue", repo=b.REPO, stand="OPEN", beginn=None, faellig=None):
    """Eine Karte, wie FRAGE_KARTEN sie liefert."""
    inhalt = {"__typename": typ, "number": nummer, "title": f"Titel {nummer}", "repository": {"nameWithOwner": repo}}
    inhalt["prState" if typ == "PullRequest" else "state"] = stand
    return {"id": f"item{nummer}", "status": {"name": spalte} if spalte else None,
            "beginn": {"date": beginn} if beginn else None, "faellig": {"date": faellig} if faellig else None,
            "content": inhalt}


def offener_pr(nummer, *schliesst, repo=b.REPO):
    refs = [{"number": n, "repository": {"nameWithOwner": repo}} for n in schliesst]
    return {"number": nummer, "title": f"Titel {nummer}",
            "closingIssuesReferences": {"totalCount": len(refs), "nodes": refs}}


def feldliste():
    optionen = [{"name": s, "id": f"opt {s}"} for s in b.SPALTEN]
    return {"fields": [{"name": "Status", "id": "feld", "options": optionen},
                       {"name": "Beginn", "id": "beginn"}, {"name": "Fällig", "id": "faellig"}]}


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
            eintrag(1, b.TERMIN, beginn="2026-12-01", faellig="2026-12-30"),
            eintrag(2, b.BACKLOG, repo="jemand/anders"),
            {"id": "x", "status": {"name": b.BACKLOG}, "content": {"__typename": "DraftIssue", "title": "Entwurf"}},
            {"id": "y", "status": None, "content": None},
        ])
        self.assertEqual([b.Karte(1, "item1", b.TERMIN, "Titel 1", date(2026, 12, 1), date(2026, 12, 30))], karten)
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
        self.assertEqual([("item1", "opt Fertig"), ("neu issues", "opt Backlog"), ("neu pull", "opt Review")],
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


if __name__ == "__main__":
    unittest.main()
