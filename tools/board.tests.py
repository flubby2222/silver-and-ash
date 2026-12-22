"""Pruefung fuer board.py ohne Netz (Issue #308): Regeln, abgeschnittene Listen und die Vorschau-Regel.

gh wird durch eine Attrappe ersetzt, die jeden Aufruf mitschreibt und feste Antworten gibt.

Aufruf: python tools/board.tests.py
"""

import contextlib
import io
import json
import sys
import unittest
from datetime import date, timedelta
from pathlib import Path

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


def eintrag(nummer, spalte, typ="Issue", repo=b.REPO, **felder):
    inhalt = {"type": typ, "number": nummer, "repository": repo, "title": f"Titel {nummer}"}
    return {"id": f"item{nummer}", "status": spalte, "content": inhalt, **felder}


class AuswertungTests(unittest.TestCase):
    def test_dates_and_column_are_read_and_foreign_cards_skipped(self):
        antwort = {"totalCount": 3, "items": [
            eintrag(1, b.TERMIN, beginn="2026-12-01", fällig="2026-12-30"),
            eintrag(2, b.BACKLOG, repo="jemand/anders"),
            {"id": "x", "status": b.BACKLOG, "content": {"type": "DraftIssue", "title": "Entwurf"}},
        ]}
        self.assertEqual([b.Karte(1, "item1", b.TERMIN, "Titel 1", date(2026, 12, 1), date(2026, 12, 30))],
                         b.karten_aus(antwort))

    def test_a_truncated_board_list_is_an_abort(self):
        with self.assertRaisesRegex(b.Abbruch, "nur 1 von 2"):
            b.karten_aus({"totalCount": 2, "items": [eintrag(1, b.BACKLOG)]})

    def test_a_list_at_the_limit_is_an_abort(self):
        liste = [{"number": 1, "state": "OPEN"}, {"number": 2, "state": "OPEN"}]
        with self.assertRaises(b.Abbruch):
            b.inhalte_aus(liste, [], limit=2)
        with self.assertRaises(b.Abbruch):
            b.inhalte_aus([], liste, limit=2)
        with self.assertRaises(b.Abbruch):
            b.offene_prs_aus(liste, limit=2)
        self.assertEqual(2, len(b.inhalte_aus(liste, [], limit=3)))

    def test_merged_and_closed_count_as_not_open(self):
        inhalte = b.inhalte_aus([{"number": 1, "state": "CLOSED"}],
                                [{"number": 2, "state": "MERGED"}, {"number": 3, "state": "OPEN"}])
        self.assertEqual([False, False, True], [inhalte[n].offen for n in (1, 2, 3)])

    def test_only_issues_of_this_repository_count_as_closed_by_a_pr(self):
        def ref(nummer, name):
            return {"number": nummer, "repository": {"name": name, "owner": {"login": "flubby2222"}}}

        antwort = [{"number": 9, "closingIssuesReferences": [ref(1, "silver-and-ash"), ref(2, "anderes")]}]
        self.assertEqual({9: {1}}, b.offene_prs_aus(antwort))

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


def feldliste():
    optionen = [{"name": s, "id": f"opt {s}"} for s in b.SPALTEN]
    return {"fields": [{"name": "Status", "id": "feld", "options": optionen},
                       {"name": "Beginn", "id": "beginn"}, {"name": "Fällig", "id": "faellig"}]}


class GhAttrappe:
    """Board: #1 geschlossen in Backlog; #2 offen und fehlt; PR #8 offen ohne Issue und fehlt."""

    def __init__(self, scheitert_bei=None, board=None):
        self.aufrufe = []
        self.scheitert_bei = scheitert_bei
        self.board = board or {"totalCount": 1, "items": [eintrag(1, b.BACKLOG)]}

    def __call__(self, argumente):
        self.aufrufe.append(argumente)
        befehl = tuple(argumente[:2])
        if befehl == ("project", "item-edit"):
            if self.scheitert_bei in argumente:
                raise b.Abbruch("kaputt")
            return ""
        if befehl == ("project", "item-add"):
            return json.dumps({"id": "neu " + argumente[argumente.index("--url") + 1].rsplit("/", 2)[1]})
        if befehl == ("project", "field-list"):
            return json.dumps(feldliste())
        if befehl == ("project", "item-list"):
            return json.dumps(self.board)
        if befehl == ("project", "view"):
            return json.dumps({"id": "projekt"})
        if befehl == ("issue", "list"):
            return json.dumps([{"number": 1, "state": "CLOSED"}, {"number": 2, "state": "OPEN"}])
        if befehl == ("pr", "list"):
            if "open" in argumente:
                return json.dumps([{"number": 8, "closingIssuesReferences": []}])
            return json.dumps([{"number": 8, "state": "OPEN"}])
        if argumente[0] == "api":
            return json.dumps({"title": "Neu", "pull_request": {}})
        raise AssertionError(f"unerwarteter Aufruf: {argumente}")

    def schreibend(self):
        return [a for a in self.aufrufe if a[:2] in (["project", "item-add"], ["project", "item-edit"])]

    def bearbeitet(self):
        """(Item-ID, Options-ID) je item-edit."""
        return [(a[a.index("--id") + 1], a[a.index("--single-select-option-id") + 1])
                for a in self.aufrufe if a[:2] == ["project", "item-edit"]]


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
        gh = GhAttrappe(board={"totalCount": 2, "items": [eintrag(1, b.BACKLOG)]})
        code, ausgabe = lauf(gh, "--anwenden")
        self.assertEqual(2, code)
        self.assertEqual([], gh.schreibend())
        self.assertIn("Abbruch", ausgabe)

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
