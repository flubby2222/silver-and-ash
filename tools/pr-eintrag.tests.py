"""Pruefung fuer pr-eintrag.py mit erfundenen Listen in einem Wegwerf-Ordner unter tmp/t (Issue #1724).
Kein Netz; die echten Listen werden nicht angefasst.

Aufruf: python tools/pr-eintrag.tests.py
PE_SKRIPT=<Datei> prueft eine andere Fassung des Werkzeugs (Gegenprobe: eine Pruefung in einer Kopie ausbauen,
ein Fall muss rot werden).
"""
import os
import stat
import subprocess
import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).parent))
import arbeitsordner  # noqa: E402  (temp files go to tmp/t of this worktree)

SKRIPT = os.environ.get("PE_SKRIPT") or str(Path(__file__).parent / "pr-eintrag.py")

CHANGELOG = """# Changelog

## [Unveröffentlicht]

### Hinzugefügt
- neu (#1)

### Behoben
- alter Fehler (#2)

## [0.1.0] – 2026-01-01

### Behoben
- ganz alt
"""

LISTE = """# Liste

| Nr | Änderung | Urteil |
|---|---|---|
| 10 | zehn | offen |
| 11 | elf | offen |

## Erledigt

| Nr | Änderung | Urteil |
|---|---|---|
| 3 | drei | passt |
"""


class Eintrag(unittest.TestCase):
    def setUp(self):
        self.ordner = Path(arbeitsordner.neu("pr-eintrag-"))
        (self.ordner / "docs").mkdir()
        self.schreiben(CHANGELOG, LISTE)

    def schreiben(self, changelog, liste, ende="\n"):
        (self.ordner / "CHANGELOG.md").write_bytes(changelog.replace("\n", ende).encode("utf-8"))
        (self.ordner / "docs/spieltest-liste.md").write_bytes(liste.replace("\n", ende).encode("utf-8"))

    def stand(self):
        return ((self.ordner / "CHANGELOG.md").read_bytes(), (self.ordner / "docs/spieltest-liste.md").read_bytes())

    def aufruf(self, zeilen, *mehr, abschnitt="Behoben", nach="10"):
        datei = self.ordner / "zeilen.md"
        datei.write_text("\n".join(zeilen) + "\n", encoding="utf-8")
        befehl = [sys.executable, "-X", "utf8", SKRIPT, "--ordner", str(self.ordner),
                  "--abschnitt", abschnitt, "--zeilen", str(datei), "--nach", nach, *mehr]
        return subprocess.run(befehl, capture_output=True, encoding="utf-8", errors="replace")

    def abgelehnt(self, ergebnis, vorher, *woerter, code=1):
        self.assertEqual(ergebnis.returncode, code, ergebnis.stdout + ergebnis.stderr)
        for wort in woerter:
            self.assertIn(wort, ergebnis.stdout + ergebnis.stderr)
        self.assertEqual(self.stand(), vorher, "es wurde doch geschrieben")

    def test_traegt_beide_zeilen_ein(self):
        r = self.aufruf(["- Fehler weg: Tür ging nicht auf (#5)", "", "| 12 | Tür | offen |", "| 13 | Tor | offen |"])
        self.assertEqual(r.returncode, 0, r.stdout + r.stderr)
        changelog, liste = (b.decode("utf-8") for b in self.stand())
        self.assertIn("### Behoben\n- Fehler weg: Tür ging nicht auf (#5)\n- alter Fehler (#2)", changelog)
        self.assertEqual(changelog.count("Tür ging"), 1)
        self.assertIn("| 10 | zehn | offen |\n| 12 | Tür | offen |\n| 13 | Tor | offen |\n| 11 | elf | offen |", liste)
        self.assertNotIn("\r", changelog + liste)

    def test_crlf_bleibt_crlf(self):
        self.schreiben(CHANGELOG, LISTE, "\r\n")
        r = self.aufruf(["- x (#5)", "| 12 | x | offen |"])
        self.assertEqual(r.returncode, 0, r.stdout + r.stderr)
        for datei in self.stand():
            self.assertEqual(datei.count(b"\n"), datei.count(b"\r\n"))

    def test_leerer_abschnitt_und_abschnitt_eines_releases(self):
        self.schreiben(CHANGELOG.replace("### Behoben\n- alter Fehler (#2)\n", "### Behoben\n", 1), LISTE)
        r = self.aufruf(["- x (#5)", "| 12 | x | offen |"])
        self.assertEqual(r.returncode, 0, r.stdout + r.stderr)
        self.assertIn("### Behoben\n- x (#5)\n\n## [0.1.0]", self.stand()[0].decode("utf-8"))

    def test_anker_fehlt(self):
        vorher = self.stand()
        self.abgelehnt(self.aufruf(["- x (#5)", "| 12 | x | offen |"], nach="99"), vorher, "Anker-Nummer 99", "steht nicht", "11")

    def test_nummer_schon_vergeben_auch_unter_erledigt(self):
        vorher = self.stand()
        self.abgelehnt(self.aufruf(["- x (#5)", "| 11 | x | offen |"]), vorher, "Nummer doppelt: 11", "12")
        self.abgelehnt(self.aufruf(["- x (#5)", "| 3 | x | offen |"]), vorher, "Nummer doppelt: 3")

    def test_nummer_zweimal_in_den_neuen_zeilen(self):
        vorher = self.stand()
        self.abgelehnt(self.aufruf(["- x (#5)", "| 12 | x | offen |", "| 12 | y | offen |"]), vorher, "Nummer doppelt: 12")

    def test_anker_doppelt_in_der_liste(self):
        self.schreiben(CHANGELOG, LISTE.replace("| 11 | elf | offen |", "| 10 | elf | offen |"))
        vorher = self.stand()
        self.abgelehnt(self.aufruf(["- x (#5)", "| 12 | x | offen |"]), vorher, "2-mal")

    def test_falsche_spaltenzahl(self):
        vorher = self.stand()
        self.abgelehnt(self.aufruf(["- x (#5)", "| 12 | x |"]), vorher, "Spalten")

    def test_abschnitt_fehlt_unter_unveroeffentlicht(self):
        vorher = self.stand()
        self.abgelehnt(self.aufruf(["- x (#5)", "| 12 | x | offen |"], abschnitt="Geändert"), vorher, "Geändert", "Behoben")

    def test_zweiter_lauf_traegt_nicht_noch_einmal_ein(self):
        self.assertEqual(self.aufruf(["- x (#5)", "| 12 | x | offen |"]).returncode, 0)
        vorher = self.stand()
        self.abgelehnt(self.aufruf(["- x (#5)", "| 13 | x | offen |"]), vorher, "steht schon")

    def test_ohne_listenzeile_oder_ohne_changelog_zeile(self):
        vorher = self.stand()
        self.abgelehnt(self.aufruf(["- x (#5)"]), vorher, "Erwartet")
        self.abgelehnt(self.aufruf(["| 12 | x | offen |", "| 13 | x | offen |"]), vorher, "Erwartet")
        self.abgelehnt(self.aufruf(["- x (#5)", "lose Zeile"]), vorher, "Keine Zeile")

    def test_konfliktmarken(self):
        self.schreiben(CHANGELOG + "<<<<<<< HEAD\n", LISTE)
        vorher = self.stand()
        self.abgelehnt(self.aufruf(["- x (#5)", "| 12 | x | offen |"]), vorher, "Konfliktmarken")

    def test_eine_datei_nicht_beschreibbar(self):
        for name in ("docs/spieltest-liste.md", "CHANGELOG.md"):
            vorher = self.stand()
            os.chmod(self.ordner / name, stat.S_IREAD)
            try:
                self.abgelehnt(self.aufruf(["- x (#5)", "| 12 | x | offen |"]), vorher, "Schreiben fehlgeschlagen")
            finally:
                os.chmod(self.ordner / name, stat.S_IREAD | stat.S_IWRITE)

    def test_unbekannter_schalter(self):
        vorher = self.stand()
        self.abgelehnt(self.aufruf(["- x (#5)", "| 12 | x | offen |"], "--whatif"), vorher, "--whatif", code=2)
        self.abgelehnt(self.aufruf(["- x (#5)", "| 12 | x | offen |"], "--ord", "."), vorher, "--ord", code=2)


if __name__ == "__main__":
    unittest.main()
