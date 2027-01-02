"""Pruefung fuer core_vergleich.py (Issue #1496).

Ein kleines Wegwerf-Repository unter tmp/ spielt das Spiel: eine Regel in src/SilverAndAsh.Core/regel.txt und ein
Attrappen-Bot, der sie ausgibt. Bauen und Bot werden durch Python ersetzt; das Werkzeug selbst laeuft als eigener
Prozess, wie beim Aufruf von Hand (Exitcodes, Abbruch). Die Klasse EchterBauTests baut zusaetzlich mit dotnet ein
winziges Core (rund eine halbe Minute).

Aufruf: python tools/core_vergleich.tests.py            alles
        python tools/core_vergleich.tests.py -k Ablauf  nur ein Teil
"""

import ctypes
import os
import re
import signal
import subprocess
import sys
import tempfile
import textwrap
import time
import unittest
from pathlib import Path

WERKZEUG = Path(__file__).resolve().parent
sys.path.insert(0, str(WERKZEUG))
sys.dont_write_bytecode = True
import core_vergleich as v  # noqa: E402

TMP = WERKZEUG.parent / "tmp"

# Ersetzt Bauen und Bot-Aufruf; alles andere ist das echte Werkzeug.
ATTRAPPE = """
import os, pathlib, sys
sys.dont_write_bytecode = True
sys.path.insert(0, {werkzeug!r})
import core_vergleich as v

# Die PID des Vergleichs selbst (nicht des Prozesses, der ihn ueberwacht).
if os.environ.get(v.ARBEITER) and os.environ.get("MERKE_ARBEITER"):
    pathlib.Path(os.environ["MERKE_ARBEITER"]).write_text(str(os.getpid()))

def baue_bot(gruppe, arbeit, seite, name):
    # Ein "Bau": scheitert wie dotnet, wenn die Regel nicht "uebersetzt".
    skript = ("import pathlib,sys; r = pathlib.Path('src/SilverAndAsh.Core/regel.txt').read_text(); "
              "sys.exit(print('Regel.cs(1,1): error CS1002: ; expected') or 1) if 'kaputt' in r else None")
    v.fuehre_bau_aus(gruppe, arbeit, [sys.executable, "-c", skript], seite, arbeit / f"bau-{{name}}.txt", name)

def bot_kommando(seite, auftrag, waffe, zusatz=()):
    return [sys.executable, str(seite / "tools" / "SilverAndAsh.BotRun" / "bot.py"), auftrag.modus,
            str(auftrag.von), str(auftrag.bis), str(seite), *zusatz]

v.baue_bot, v.bot_kommando = baue_bot, bot_kommando
v.AUSGABE_MAX = 100_000
sys.exit(v.main())
"""

# Der Bot: je Seed eine Zeile aus Regel und Balancing. Verhalten fuer die Fehlerfaelle ueber die Regel.
BOT = r"""
import os, pathlib, re, sys, time
modus, von, bis, stand = sys.argv[1], int(sys.argv[2]), int(sys.argv[3]), pathlib.Path(sys.argv[4])
regel = (stand / "src/SilverAndAsh.Core/regel.txt").read_text().strip()
balance = (stand / "assets/balance.json").read_text()
leben = re.search(r'"leben": (\d+)', balance)[1]
if "schlaf" in regel:
    merk = os.environ.get("MERKE_PID")
    if merk:
        pathlib.Path(merk, str(os.getpid())).write_text("")
    time.sleep(120)
if "geschwaetzig" in regel:
    print("x" * 200_000, file=sys.stderr, flush=True)
    time.sleep(60)
if "ausnahme" in regel:
    print(f"FINDING [{modus}] seed {von}: {modus} threw InvalidOperationException: kaputt")
for extra in sys.argv[5:]:
    print(f"zusatz {extra} {regel}")
for seed in range(von, bis + 1):
    print(f"  {modus}: level {seed:06d} {regel if seed != 3 else regel + leben}: 1")
print(f"pfad {stand}")
if "mittendrin" not in regel:
    print(f"SUMMARY mode {modus}, seeds {von}..{bis}: 0 finding(s)")
if "ausnahme" in regel:
    sys.exit(1)
if "exit2" in regel:
    print("The bot itself failed", file=sys.stderr)
    sys.exit(2)
"""


def git(repo, *args):
    subprocess.run(["git", "-C", str(repo), "-c", "user.name=test", "-c", "user.email=test@example.invalid", *args],
                   check=True, capture_output=True)


def schreibe(datei, text):
    datei.parent.mkdir(parents=True, exist_ok=True)
    datei.write_text(text, "utf-8")


class MitRepo(unittest.TestCase):
    def setUp(self):
        TMP.mkdir(exist_ok=True)
        ordner = tempfile.TemporaryDirectory(prefix="vergleich-test-", dir=TMP, ignore_cleanup_errors=True)
        self.addCleanup(self.raeume, ordner)
        self.wurzel = Path(ordner.name).resolve()
        self.repo = self.wurzel / "repo"
        schreibe(self.repo / "src/SilverAndAsh.Core/regel.txt", "alt\n")
        schreibe(self.repo / "tools/SilverAndAsh.BotRun/bot.py", BOT)
        schreibe(self.repo / "assets/rooms/raum.txt", "###\n")
        schreibe(self.repo / "assets/balance.json", '// Werte\n{\n  "player": {\n    "leben": 100 // HP\n  }\n}\n')
        schreibe(self.repo / ".gitignore", "tmp/\n")
        git(self.repo, "init", "-q", "-b", "main")
        git(self.repo, "add", "-A")
        git(self.repo, "commit", "-q", "-m", "erster Stand")
        self.attrappe = self.wurzel / "attrappe.py"
        schreibe(self.attrappe, ATTRAPPE.format(werkzeug=str(WERKZEUG)))

    def raeume(self, ordner):
        v._loesche(Path(ordner.name))
        ordner.cleanup()

    def regel(self, text):
        schreibe(self.repo / "src/SilverAndAsh.Core/regel.txt", text + "\n")

    def commit(self, text):
        git(self.repo, "add", "-A")
        git(self.repo, "commit", "-q", "-m", text)

    def kommando(self, *args):
        return [sys.executable, str(self.attrappe), "--alt", "main", "--repo", str(self.repo), *args]

    def lauf(self, *args, ordner=None, **env):
        ergebnis = subprocess.run(self.kommando(*args), capture_output=True, encoding="utf-8", timeout=120,
                                  cwd=ordner or self.repo, env={**os.environ, **env})
        return ergebnis.returncode, ergebnis.stdout + ergebnis.stderr

    def reste(self):
        basis = self.repo / v.ARBEIT
        return sorted(p.name for p in basis.glob("lauf-*")) if basis.exists() else []


class AblaufTests(MitRepo):
    def test_same_state_is_equal_and_leaves_no_work_folder(self):
        code, text = self.lauf("--modi", "boss,prints", "--seeds", "1..30")
        self.assertEqual(v.GLEICH, code, text)
        self.assertIn("gleich: 60 Laeufe (Modus x Seed: boss 30, prints 30)", text)
        self.assertIn("derselbe Code", text)
        self.assertEqual([], self.reste())
        self.assertEqual("", subprocess.run(["git", "-C", str(self.repo), "status", "--porcelain"],
                                            capture_output=True, text=True).stdout)
        self.assertEqual(1, len(subprocess.run(["git", "-C", str(self.repo), "worktree", "list"],
                                               capture_output=True, text=True).stdout.splitlines()))

    def test_equal_says_so_when_no_fine_mode_ran(self):
        code, text = self.lauf("--modi", "boss,prints", "--seeds", "1")
        self.assertEqual(v.GLEICH, code, text)
        self.assertIn("Nur grobe Modi gelaufen", text)
        code, text = self.lauf("--modi", "boss,fight", "--seeds", "1")
        self.assertEqual(v.GLEICH, code, text)
        self.assertNotIn("Nur grobe Modi", text)

    def test_changed_rule_on_disk_is_reported_with_seed_and_line(self):
        self.regel("neu")
        code, text = self.lauf("--modi", "boss", "--seeds", "1..2")
        self.assertEqual(v.UNTERSCHIED, code, text)
        self.assertIn("UNTERSCHIED in 2 von 2 Auftraegen", text)
        self.assertIn("boss seed 1, Zeile 1", text)
        self.assertIn("alt:   boss: level 000001 alt: 1", text)
        self.assertIn("neu:   boss: level 000001 neu: 1", text)
        self.assertIn("boss seed 2", (self.repo / v.ARBEIT / v.BERICHT).read_text("utf-8"))
        self.assertEqual([], self.reste())

    def test_a_prints_block_names_the_seed_of_the_line(self):
        # Nur Seed 3 haengt an balance.json (siehe BOT): --setze aendert genau seine Zeile.
        code, text = self.lauf("--modi", "prints", "--seeds", "1..30", "--setze", "player.leben=5")
        self.assertEqual(v.UNTERSCHIED, code, text)
        self.assertIn("prints seed 3, Zeile 3", text)
        self.assertIn("assets 1", text)
        self.assertIn('"leben": 100', (self.repo / "assets/balance.json").read_text("utf-8"))

    def test_two_commits_without_a_checkout(self):
        self.regel("neu")
        self.commit("neue Regel")
        git(self.repo, "branch", "-q", "neuer-stand")
        git(self.repo, "reset", "-q", "--soft", "HEAD~1")
        git(self.repo, "checkout", "-q", "HEAD", "--", ".")
        code, text = self.lauf("--neu", "neuer-stand", "--modi", "boss", "--seeds", "1")
        self.assertEqual(v.UNTERSCHIED, code, text)
        code, text = self.lauf("--neu", "main", "--modi", "boss", "--seeds", "1")
        self.assertEqual(v.GLEICH, code, text)

    def test_merge_base_leaves_out_what_only_main_has(self):
        git(self.repo, "update-ref", "refs/remotes/origin/main", "HEAD")
        git(self.repo, "checkout", "-q", "-b", "zweig")
        git(self.repo, "checkout", "-q", "main")
        self.regel("main-ist-weiter")
        self.commit("main geht weiter")
        git(self.repo, "update-ref", "refs/remotes/origin/main", "HEAD")
        git(self.repo, "checkout", "-q", "zweig")
        code, text = self.lauf("--alt", "origin/main", "--modi", "boss", "--seeds", "1")
        self.assertEqual(v.UNTERSCHIED, code, text)
        self.assertIn("1 Commit(s), die der neue Stand nicht hat", text)
        code, text = self.lauf("--alt", "merge-base", "--modi", "boss", "--seeds", "1")
        self.assertEqual(v.GLEICH, code, text)
        self.assertNotIn("die der neue Stand nicht hat", text)

    def test_failed_build_is_an_error_and_never_equal(self):
        for stand in ("nur neu", "beide"):
            with self.subTest(stand):
                self.regel("kaputt")
                if stand == "beide":
                    self.commit("kaputt")
                code, text = self.lauf("--modi", "boss")
                self.assertEqual(v.FEHLER, code, text)
                self.assertIn("error CS1002", text)
                self.assertNotIn("gleich:", text)
                self.assertIn("error CS1002", (self.repo / v.ARBEIT / v.BERICHT).read_text("utf-8"))
                self.assertEqual([], self.reste())

    def test_a_bot_that_fails_on_both_sides_is_an_error(self):
        self.regel("exit2")
        self.commit("Bot scheitert")
        code, text = self.lauf("--modi", "boss")
        self.assertEqual(v.FEHLER, code, text)
        self.assertIn("Exitcode 2", text)
        self.assertNotIn("gleich:", text)
        self.assertEqual([], self.reste())

    def test_a_bot_that_stops_halfway_is_an_error(self):
        self.regel("mittendrin")
        self.commit("kein Ende")
        code, text = self.lauf("--modi", "boss")
        self.assertEqual(v.FEHLER, code, text)
        self.assertIn("keine vollstaendige Ausgabe", text)

    def test_a_hanging_run_is_ended_after_the_time_limit(self):
        self.regel("schlaf")
        start = time.monotonic()
        code, text = self.lauf("--modi", "boss", "--zeitlimit", "2")
        self.assertEqual(v.FEHLER, code, text)
        self.assertIn("nicht fertig", text)
        self.assertLess(time.monotonic() - start, 60)
        self.assertEqual([], self.reste())

    def test_a_run_that_floods_its_output_is_stopped(self):
        self.regel("geschwaetzig")
        start = time.monotonic()
        code, text = self.lauf("--modi", "boss", "--seeds", "1")
        self.assertEqual(v.FEHLER, code, text)
        self.assertIn("Ausgabe ueber", text)
        self.assertLess(time.monotonic() - start, 55)
        self.assertEqual([], self.reste())

    def test_an_exception_of_the_game_is_a_crashed_run(self):
        for stand in ("nur neu", "beide"):
            with self.subTest(stand):
                self.regel("ausnahme")
                if stand == "beide":
                    self.commit("wirft")
                code, text = self.lauf("--modi", "boss", "--seeds", "1")
                self.assertEqual(v.FEHLER, code, text)
                self.assertIn("threw InvalidOperationException", text)
                self.assertNotIn("gleich:", text)
                self.assertNotIn("UNTERSCHIED", text)
                self.assertEqual([], self.reste())

    def test_switches_behind_the_dashes_reach_the_bot_of_both_sides(self):
        self.regel("neu")
        code, text = self.lauf("--modi", "boss", "--seeds", "1", "--", "--walk", "12")
        self.assertEqual(v.UNTERSCHIED, code, text)
        bericht = (self.repo / v.ARBEIT / v.BERICHT).read_text("utf-8")
        self.assertIn("alt: zusatz --walk alt", bericht)
        self.assertIn("neu: zusatz 12 neu", bericht)

    def test_the_work_folder_belongs_to_the_caller_not_to_the_compared_folder(self):
        aufrufer = self.wurzel / "aufrufer"
        aufrufer.mkdir()
        git(aufrufer, "init", "-q")
        self.regel("neu")
        code, text = self.lauf("--repo", str(self.repo), "--modi", "boss", "--seeds", "1", ordner=aufrufer)
        self.assertEqual(v.UNTERSCHIED, code, text)
        self.assertTrue((aufrufer / v.ARBEIT / v.BERICHT).is_file(), text)
        self.assertFalse((self.repo / "tmp").exists())

    def test_a_mode_one_bot_does_not_know_is_refused_before_building(self):
        datei = self.repo / "tools/SilverAndAsh.BotRun/BotModes.cs"
        schreibe(datei, 'new("boss", x)\n')
        self.commit("Bot nur mit boss")
        schreibe(datei, 'new("boss", x)\nnew("neuermodus", y)\n')
        code, text = self.lauf("--modi", "boss,neuermodus", "--seeds", "1")
        self.assertEqual(v.FEHLER, code, text)
        self.assertIn("Der Bot des Stands 'alt' kennt den Modus neuermodus nicht", text)
        self.assertNotIn("gebaut in", text)
        code, text = self.lauf("--modi", "boss,neuermodus", "--seeds", "1", "--bot", "neu")
        self.assertEqual(v.GLEICH, code, text)

    def test_all_modes_of_a_commit_are_read_from_that_commit(self):
        datei = self.repo / "tools/SilverAndAsh.BotRun/BotModes.cs"
        schreibe(datei, 'new("ausdemcommit", x)\n')
        self.commit("neuer Modus")
        schreibe(datei, 'new("vonderplatte", x)\n')
        self.assertEqual("ausdemcommit", v.alle_modi(self.repo, v.aufloesen(self.repo, "HEAD"))[-1])
        self.assertEqual("vonderplatte", v.alle_modi(self.repo)[-1])
        self.assertEqual(list(v.MODI), v.alle_modi(self.repo, v.aufloesen(self.repo, "HEAD~1")))

    def test_help_ends_with_zero(self):
        code, text = self.lauf("--help")
        self.assertEqual(v.GLEICH, code, text)
        self.assertIn("--modi", text)

    def test_wrong_calls_end_with_the_error_code(self):
        for args in (["--modi", "all"], ["--seeds", "6..1"], ["--prozesse", "0"], ["--gibt-es-nicht"],
                     ["--setze", "player.nichts=1"], ["--alt", "gibt-es-nicht"], ["--", "--seeds", "1..2"],
                     ["--", "--repo", "x"], ["--modi", "boss", "--waffe", "whip"]):
            with self.subTest(args):
                code, text = self.lauf(*args)
                self.assertEqual(v.FEHLER, code, text)
                self.assertNotIn("gleich:", text)


def lebt(pid):
    """Laeuft der Prozess noch? (os.kill(pid, 0) wuerde ihn unter Windows beenden.)"""
    griff = ctypes.windll.kernel32.OpenProcess(0x00100000, False, pid)  # SYNCHRONIZE
    if not griff:
        return False
    try:
        return ctypes.windll.kernel32.WaitForSingleObject(griff, 0) == 0x102  # WAIT_TIMEOUT
    finally:
        ctypes.windll.kernel32.CloseHandle(griff)


def beende(pid, code):
    """Hart beenden wie Task-Manager oder taskkill /F. (os.kill schickt fuer 0 und 1 unter Windows nur Strg+C.)"""
    kernel = ctypes.windll.kernel32
    griff = kernel.OpenProcess(0x0001, False, pid)  # PROCESS_TERMINATE
    if not griff or not kernel.TerminateProcess(griff, code):
        raise OSError(f"Prozess {pid} liess sich nicht beenden")
    kernel.CloseHandle(griff)


@unittest.skipUnless(os.name == "nt", "Job-Objekt und Ctrl+Break gibt es nur unter Windows")
class AbbruchTests(MitRepo):
    def starte_haengenden_lauf(self):
        self.regel("schlaf")
        self.arbeiter = self.wurzel / "arbeiter"
        self.merk = self.wurzel / "pids"
        self.merk.mkdir()
        log = open(self.wurzel / "lauf.txt", "wb")
        self.addCleanup(log.close)
        kind = subprocess.Popen(self.kommando("--modi", "boss"), stdout=log, stderr=log,
                                creationflags=subprocess.CREATE_NEW_PROCESS_GROUP, cwd=self.repo,
                                env={**os.environ, "MERKE_PID": str(self.merk),
                                     "MERKE_ARBEITER": str(self.arbeiter)})
        self.addCleanup(lambda: kind.poll() is None and kind.kill())
        # Die Laeufe des alten Stands enden sofort, die des neuen haengen.
        frist = time.monotonic() + 60
        while len(list(self.merk.iterdir())) < 1:
            self.assertIsNone(kind.poll(), (self.wurzel / "lauf.txt").read_text("utf-8", "replace"))
            self.assertLess(time.monotonic(), frist, "kein Lauf gestartet")
            time.sleep(0.1)
        time.sleep(0.5)
        return kind, [int(p.name) for p in self.merk.iterdir()]

    def warte_bis_tot(self, pids):
        frist = time.monotonic() + 15
        while any(lebt(p) for p in pids):
            self.assertLess(time.monotonic(), frist, "Kindprozesse laufen weiter")
            time.sleep(0.1)

    def test_ctrl_break_stops_the_runs_and_removes_the_work_folder(self):
        kind, pids = self.starte_haengenden_lauf()
        self.assertTrue(all(lebt(p) for p in pids))
        self.assertNotEqual([], self.reste())
        kind.send_signal(signal.CTRL_BREAK_EVENT)
        self.assertEqual(v.FEHLER, kind.wait(timeout=60))
        self.warte_bis_tot(pids)
        self.assertEqual([], self.reste())
        self.assertIn("ABGEBROCHEN", (self.wurzel / "lauf.txt").read_text("utf-8", "replace"))

    def test_a_hard_killed_comparison_is_an_error_not_a_difference(self):
        # Wer einen Prozess hart beendet, setzt dessen Code: taskkill und Task-Manager 1, also "Unterschied".
        for beender in (1, 0):
            with self.subTest(beender=beender):
                kind, pids = self.starte_haengenden_lauf()
                beende(int(self.arbeiter.read_text()), beender)
                self.assertEqual(v.FEHLER, kind.wait(timeout=60))
                self.warte_bis_tot(pids)
                text = (self.wurzel / "lauf.txt").read_text("utf-8", "replace")
                self.assertIn("von aussen beendet", text)
                self.assertNotIn("gleich:", text)
                self.assertNotIn("UNTERSCHIED", text)

                self.regel("alt")
                code, text = self.lauf("--modi", "boss")
                self.assertEqual(v.GLEICH, code, text)
                self.assertIn("Reste eines abgebrochenen Laufs entfernt", text)
                self.assertEqual([], self.reste())
                for datei in (*self.merk.iterdir(), self.arbeiter):
                    datei.unlink()
                self.merk.rmdir()

    def test_after_a_hard_kill_no_child_survives_and_the_next_run_cleans_up(self):
        kind, pids = self.starte_haengenden_lauf()
        fremd = self.repo / v.ARBEIT / "lauf-fremd"  # ohne Sperrdatei: nicht vom Werkzeug
        schreibe(fremd / "bild.txt", "behalten")
        arbeiter = int(self.arbeiter.read_text())
        kind.kill()  # den Ueberwacher: sein Job-Objekt nimmt den Vergleich und die Bots mit
        kind.wait(timeout=30)
        self.warte_bis_tot([*pids, arbeiter])
        self.assertEqual(3, len(self.reste()))  # Ordner und Sperrdatei des Toten, der fremde Ordner

        self.regel("alt")
        code, text = self.lauf("--modi", "boss")
        self.assertEqual(v.GLEICH, code, text)
        self.assertIn("Reste eines abgebrochenen Laufs entfernt", text)
        self.assertEqual(["lauf-fremd"], self.reste())
        self.assertEqual("behalten", (fremd / "bild.txt").read_text("utf-8"))

    def test_a_running_call_is_not_cleaned_up_by_a_second_one(self):
        kind, _ = self.starte_haengenden_lauf()
        vorher = self.reste()
        arbeit = next(p for p in (self.repo / v.ARBEIT).glob("lauf-*") if p.is_dir())
        self.regel("alt")
        code, text = self.lauf("--modi", "boss")
        self.assertEqual(v.GLEICH, code, text)
        self.assertEqual(vorher, self.reste())
        self.assertNotIn("Reste eines abgebrochenen", text)
        self.assertTrue((arbeit / "alt/src/SilverAndAsh.Core/regel.txt").is_file(), "Dateien des laufenden Aufrufs fehlen")
        kind.send_signal(signal.CTRL_BREAK_EVENT)
        kind.wait(timeout=60)


class EinzelteileTests(unittest.TestCase):
    JSON = ('// Kopf "a": 1\n{\n  "a": 1, // eins\n  "b": { "a": 2.5, "liste": [1, {"a": 3}], /* "a": 9 */ '
            '"t": "a: {" },\n  "c": true,\n}\n')

    def test_set_changes_only_the_named_value(self):
        self.assertEqual(self.JSON.replace('"a": 1,', '"a": 7,'), v.setze_wert(self.JSON, "a", "7"))
        self.assertEqual(self.JSON.replace('"a": 2.5', '"a": 0'), v.setze_wert(self.JSON, "b.a", "0"))
        self.assertEqual(self.JSON.replace("true", "false"), v.setze_wert(self.JSON, "c", "false"))

    def test_set_refuses_what_it_cannot_change(self):
        for schluessel, wert in (("b.x", "1"), ("x", "1"), ("b", "1"), ("b.liste", "1"), ("a", "zwei")):
            with self.subTest(schluessel=schluessel, wert=wert), self.assertRaises(v.Fehler):
                v.setze_wert(self.JSON, schluessel, wert)

    def test_long_runs_are_split_into_jobs(self):
        namen = [a.name for a in v.plane_auftraege(["prints", "boss", "neuermodus"], (1, 30))]
        self.assertEqual(["prints seeds 1..25", "prints seeds 26..30"], namen[:2])
        self.assertEqual(2 + 30 + 30, len(namen))
        self.assertEqual("neuermodus seed 30", namen[-1])

    def test_only_what_is_needed_is_exported(self):
        for pfad in ("src/SilverAndAsh.Core/World/Level.cs", "tools/SilverAndAsh.BotRun/Program.cs",
                     "assets/rooms/start/a.txt", "assets/balance.json", "Directory.Build.props",
                     "assets/rooms/boss/a.fittings", "assets/models/a.glb", "assets/levels/test.txt"):
            self.assertTrue(v.gehoert_dazu(pfad), pfad)
        for pfad in ("assets/audio/a.wav", "tools/board.py", "src/SilverAndAsh.Game/Program.cs",
                     "tests/x.cs", "tmp/vergleich/lauf-1/alt/assets/balance.json"):
            self.assertFalse(v.gehoert_dazu(pfad), pfad)

    def test_every_mode_of_the_bot_has_its_seeds(self):
        datei = WERKZEUG / "SilverAndAsh.BotRun" / "BotModes.cs"
        genannt = re.findall(r'new\("([a-z]+)",', datei.read_text("utf-8-sig"))
        self.assertIn("arena", genannt)
        self.assertEqual([], [m for m in genannt if m not in v.MODI], "neuer Bot-Modus: in MODI eintragen")
        self.assertEqual([], [m for m in v.MODI if m not in genannt], "in MODI, aber nicht mehr im Bot")

    def test_all_modes_include_one_the_table_does_not_know_yet(self):
        TMP.mkdir(exist_ok=True)
        with tempfile.TemporaryDirectory(prefix="vergleich-test-", dir=TMP) as ordner:
            schreibe(Path(ordner) / "tools/SilverAndAsh.BotRun/BotModes.cs", 'new("boss", x), new("neuermodus", y)')
            modi = v.alle_modi(Path(ordner))
        self.assertEqual([*v.MODI, "neuermodus"], modi)

    def test_without_modes_fight_plays_one_seed_and_the_rest_their_own(self):
        auftraege = v.plane_auftraege(list(v.STANDARD), None, v.STANDARD)
        self.assertEqual(["fight seed 1"], [a.name for a in auftraege if a.modus == "fight"])
        self.assertEqual(200, sum(a.seeds for a in auftraege if a.modus == "prints"))
        self.assertEqual(7, v.plane_auftraege(["fight"], (7, 7), v.STANDARD)[0].von)
        self.assertEqual(6, len(v.plane_auftraege(["fight"])))

    def test_stderr_and_the_exit_code_are_compared_too(self):
        TMP.mkdir(exist_ok=True)
        with tempfile.TemporaryDirectory(prefix="vergleich-test-", dir=TMP) as ordner:
            def lauf(seite, fehler, code):
                aus = Path(ordner) / f"{seite}.txt"
                schreibe(aus, "gleiche Ausgabe\n")
                schreibe(aus.with_suffix(".err"), fehler)
                return v.Lauf(seite, "boss seed 1", [], Path(ordner) / seite, aus, (0, 1), None, code)

            self.assertIsNone(v.vergleiche(lauf("alt", "warnung\n", 0), lauf("neu", "warnung\n", 0)))
            abweichung = v.vergleiche(lauf("alt", "warnung\n", 0), lauf("neu", "andere\n", 0))
            self.assertEqual([(2, "stderr: warnung", "stderr: andere")], abweichung.zeilen)
            abweichung = v.vergleiche(lauf("alt", "", 0), lauf("neu", "", 1))
            self.assertEqual([(2, "Exitcode 0", "Exitcode 1")], abweichung.zeilen)

    def test_a_long_line_shows_the_place_that_differs(self):
        zeile = "a" * 300 + "X" + "b" * 300
        self.assertIn("X", v.kuerze(zeile, 300))
        self.assertLessEqual(len(v.kuerze(zeile, 300)), v.ZEILE_MAX + 6)

    def test_the_report_stays_small(self):
        TMP.mkdir(exist_ok=True)
        with tempfile.TemporaryDirectory(prefix="vergleich-test-", dir=TMP) as ordner:
            datei = Path(ordner) / "bericht.txt"
            viele = [v.Abweichung(f"prints seed {i}", 40, [(n, "a" * 900, "b" * 900) for n in range(40)])
                     for i in range(100)]
            v.schreibe_bericht(datei, ["Kopf"], viele)
            self.assertLessEqual(datei.stat().st_size, v.BERICHT_MAX + 20)
            self.assertTrue(datei.read_text("utf-8").endswith("... gekuerzt\n"))


# Ein winziges Core mit einer Regel, fuer den echten Bau mit dotnet.
CSPROJ = """<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup>
  <ItemGroup><InternalsVisibleTo Include="SilverAndAsh.Core.Tests" /></ItemGroup>
</Project>
"""
REGEL = "internal static class Regel {{ internal static int Wert(int seed) => seed * {faktor}; }}\n"
FRAGE = textwrap.dedent("""
    for (var seed = 1; seed <= int.Parse(args[0]); seed++)
    {
        System.Console.WriteLine($"seed {seed}: {Regel.Wert(seed)} {System.IO.File.Exists("assets/balance.json")}");
    }
""")


class EchterBauTests(MitRepo):
    def test_two_core_dlls_answer_the_same_probe(self):
        core = self.repo / "src/SilverAndAsh.Core"
        schreibe(core / "SilverAndAsh.Core.csproj", CSPROJ)
        schreibe(core / "Regel.cs", REGEL.format(faktor=2))
        self.commit("winziges Core")
        frage = self.wurzel / "frage.cs"
        # Ein Ordner als Programm, mit zwei gleich benannten Dateien in verschiedenen Unterordnern.
        schreibe(self.wurzel / "fragen" / "frage.cs", FRAGE)
        schreibe(self.wurzel / "fragen" / "a" / "Hilfe.cs", "class HilfeA { }\n")
        schreibe(self.wurzel / "fragen" / "b" / "Hilfe.cs", "class HilfeB { static HilfeA? a = null; }\n")
        aufruf = [sys.executable, str(WERKZEUG / "core_vergleich.py"), "--alt", "main", "--repo", str(self.repo),
                  "--frage", str(frage.parent / "fragen"), "--", "5"]

        def lauf():
            ergebnis = subprocess.run(aufruf, capture_output=True, encoding="utf-8", timeout=600, cwd=self.repo)
            return ergebnis.returncode, ergebnis.stdout + ergebnis.stderr

        code, text = lauf()
        self.assertEqual(v.GLEICH, code, text)
        self.assertIn("gleich: 5 Zeilen des Pruefprogramms", text)

        schreibe(core / "Regel.cs", REGEL.format(faktor=3))
        code, text = lauf()
        self.assertEqual(v.UNTERSCHIED, code, text)
        self.assertIn("frage, Zeile 1", text)
        self.assertIn("neu: seed 1: 3 True", text)

        schreibe(core / "Regel.cs", "internal static class Regel {")
        code, text = lauf()
        self.assertEqual(v.FEHLER, code, text)
        self.assertIn("gescheitert", text)
        self.assertIn("error CS", text)
        self.assertEqual([], self.reste())


if __name__ == "__main__":
    unittest.main()
