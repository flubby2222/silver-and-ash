"""Pruefung fuer arbeitskopien.py und die Freigabe (loesch-sperre.ps1) mit einem Wegwerf-Repository und einem
erfundenen Benutzerordner mit eigenem Gespraechsverlauf unter tmp/t (Issue #1703). Kein Netz; das eigene Projekt, die
echten Freigaben und die echten Verlaeufe werden nicht angefasst.

Aufruf: python tools/arbeitskopien.tests.py
AK_SKRIPT=<Datei> prueft eine andere Fassung des Werkzeugs (Gegenprobe: eine Pruefung in einer Kopie ausbauen,
ein Fall muss rot werden).
"""

import contextlib
import datetime
import hashlib
import importlib.util
import io
import json
import os
import re
import shutil
import stat
import subprocess
import sys
import time
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).parent))
import arbeitsordner  # noqa: E402  (temp files go to tmp/t of this worktree)

_skript = os.environ.get("AK_SKRIPT") or str(Path(__file__).parent / "arbeitskopien.py")
_spec = importlib.util.spec_from_file_location("arbeitskopien", _skript)
ak = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(ak)

ALT = "2020-01-01T12:00:00"
SITZUNG = "11111111-2222-3333-4444-555555555555"
LIB = Path(_skript).resolve().parent / "loesch-sperre.lib.ps1"


def schreibbar_entfernen(pfad):
    def nochmal(funktion, ziel, _):
        os.chmod(ziel, stat.S_IWRITE)
        funktion(ziel)

    shutil.rmtree(pfad, onerror=nochmal)


def alt_machen(ordner):
    alt = time.mktime((2020, 1, 1, 12, 0, 0, 0, 0, -1))
    for wurzel, ordnernamen, dateien in os.walk(ordner, topdown=False):
        for name in dateien + ordnernamen:
            os.utime(os.path.join(wurzel, name), (alt, alt))
    os.utime(ordner, (alt, alt))


class Basis(unittest.TestCase):
    def setUp(self):
        self.basis = Path(arbeitsordner.neu("ak-test-"))
        self.addCleanup(schreibbar_entfernen, self.basis)
        leer = self.basis / "gitconfig"
        leer.write_text("", encoding="ascii")
        vorher = dict(os.environ)
        self.addCleanup(lambda: (os.environ.clear(), os.environ.update(vorher)))
        os.environ.update(GIT_CONFIG_GLOBAL=str(leer), GIT_CONFIG_NOSYSTEM="1",
                          GIT_AUTHOR_NAME="test", GIT_AUTHOR_EMAIL="test@test.invalid",
                          GIT_COMMITTER_NAME="test", GIT_COMMITTER_EMAIL="test@test.invalid")
        self.repo = self.basis / "repo"
        self.repo.mkdir()
        self.git("init", "-q", "-b", "main", ".")
        self.datei(self.repo / ".gitignore", "bin/\nobj/\n__pycache__/\ntmp/\n*.log\n.claude/settings.local.json\n")
        self.datei(self.repo / "a.txt", "a\n")
        self.datei(self.repo / ".claude" / "settings.json", "{}\n")
        # Folders with tracked files, as in the project: git then names the ignored folders inside them one by one.
        self.datei(self.repo / "src" / "a.cs")
        self.datei(self.repo / "tools" / "a.py")
        self.git("add", ".gitignore", "a.txt", ".claude/settings.json", "src/a.cs", "tools/a.py")
        self.git("commit", "-q", "-m", "start")

    def git(self, *args, cwd=None, alt=True):
        env = dict(os.environ)
        if alt:
            env["GIT_COMMITTER_DATE"] = ALT
        lauf = subprocess.run(["git", "-C", str(cwd or self.repo), *args], capture_output=True, env=env, timeout=120)
        self.assertEqual(0, lauf.returncode, f"git {args}: {lauf.stderr.decode('utf-8', 'replace')}")
        return lauf.stdout.decode("utf-8", "replace").strip()

    @staticmethod
    def datei(pfad, text="x\n"):
        pfad.parent.mkdir(parents=True, exist_ok=True)
        pfad.write_text(text, encoding="utf-8", newline="\n")

    def kopie(self, name, branch=True, alt=True, ort=".claude/worktrees"):
        pfad = self.repo / ort / name if ort else self.basis / name
        art = ["-b", "zweig/" + name] if branch else ["--detach"]
        self.git("worktree", "add", "-q", *art, str(pfad), "main", alt=alt)
        return pfad

    def eigener_commit(self, pfad):
        # Named after the copy: equal content, message and date would give the same commit in two copies.
        name = f"neu-{pfad.name}.txt"
        self.datei(pfad / name)
        self.git("add", name, cwd=pfad)
        self.git("commit", "-q", "-m", "eigen", cwd=pfad)

    def gruende(self, alter=48, schuetzen=()):
        """Name of the folder -> reason why it stays (None: finished)."""
        umfeld = ak.Umfeld(str(self.repo), alter, schuetzen)
        umfeld.liste_erreichbar()
        return {os.path.basename(k["worktree"]): ak.pruefe(k, umfeld) for k in umfeld.alle[1:]}

    def lauf(self, *argumente):
        aus = io.StringIO()
        with contextlib.redirect_stdout(aus):
            code = ak.main(["--repo", str(self.repo), *argumente])
        return code, aus.getvalue()

    def protokoll(self):
        pfad = self.repo / "tmp" / "arbeitskopien.log"
        return pfad.read_text(encoding="utf-8") if pfad.exists() else ""


class Pruefungen(Basis):
    def test_eine_saubere_alte_kopie_ist_fertig_auch_mit_bauordnern_und_einstellungen(self):
        pfad = self.kopie("agent-sauber")
        self.datei(pfad / "src" / "bin" / "Debug" / "net10.0" / "x.dll")
        self.datei(pfad / "src" / "obj" / "x.cache")
        self.datei(pfad / "tools" / "__pycache__" / "x.pyc")
        self.datei(pfad / ".claude" / "settings.local.json", "{}")
        alt_machen(pfad / "src")
        self.assertEqual({"agent-sauber": None}, self.gruende())

    def test_unversionierte_geaenderte_und_vorgemerkte_dateien_bleiben(self):
        self.datei(self.kopie("agent-neu") / "notiz.txt")
        self.datei(self.kopie("agent-geaendert") / "a.txt", "anders\n")
        vorgemerkt = self.kopie("agent-vorgemerkt")
        self.datei(vorgemerkt / "b.txt")
        self.git("add", "b.txt", cwd=vorgemerkt)
        self.assertEqual({"geänderte oder unversionierte Dateien"}, set(self.gruende().values()))

    def test_eigene_ignorierte_dateien_bleiben(self):
        self.datei(self.kopie("agent-tmp") / "tmp" / "bild.png")
        self.datei(self.kopie("agent-log") / "suite.log")
        self.datei(self.kopie("agent-ordner") / "src" / "tmp" / "t" / "x")
        self.assertEqual({"eigene ignorierte Dateien (tmp, Bilder …)"}, set(self.gruende().values()))

    def test_eine_datei_namens_bin_ist_kein_bauordner(self):
        pfad = self.kopie("agent-datei")
        self.datei(self.repo / ".git" / "info" / "exclude", "obj\n")
        self.datei(pfad / "src" / "obj", "meine Notizen\n")
        self.assertEqual("eigene ignorierte Dateien (tmp, Bilder …)", self.gruende()["agent-datei"])

    def test_ein_eigener_commit_ohne_branch_bleibt(self):
        self.eigener_commit(self.kopie("agent-los", branch=False))
        self.assertEqual("Commit nur hier (in keinem Branch, Tag oder auf GitHub)", self.gruende()["agent-los"])

    def test_commit_in_branch_tag_oder_auf_github_ist_gedeckt(self):
        self.eigener_commit(self.kopie("agent-branch"))
        for name, ref in (("agent-tag", "refs/tags/stand"), ("agent-github", "refs/remotes/origin/stand")):
            pfad = self.kopie(name, branch=False)
            self.datei(pfad / (name + ".txt"))
            self.git("add", name + ".txt", cwd=pfad)
            self.git("commit", "-q", "-m", name, cwd=pfad)
            self.git("update-ref", ref, self.git("rev-parse", "HEAD", cwd=pfad))
        self.assertEqual({None}, set(self.gruende().values()))

    def test_eine_gesperrte_kopie_bleibt(self):
        self.git("worktree", "lock", str(self.kopie("agent-zu")))
        self.assertEqual("gesperrt", self.gruende()["agent-zu"])

    def test_frisch_benutzt_bleibt(self):
        self.kopie("agent-frisch", alt=False)
        gebaut = self.kopie("agent-gebaut")
        self.datei(gebaut / "src" / "bin" / "Debug" / "net10.0" / "x.dll")
        alt_machen(gebaut / "src")
        os.utime(gebaut / "src" / "bin" / "Debug" / "net10.0" / "x.dll")
        self.assertEqual({"agent-frisch": "frisch benutzt", "agent-gebaut": "frisch benutzt"}, self.gruende())

    def test_die_zeit_ist_einstellbar(self):
        self.kopie("agent-alt")
        stunden = (time.time() - time.mktime((2020, 1, 1, 12, 0, 0, 0, 0, -1))) / 3600
        self.assertIsNone(self.gruende(alter=stunden - 24)["agent-alt"])
        self.assertEqual("frisch benutzt", self.gruende(alter=stunden + 24)["agent-alt"])

    def test_die_zeit_der_git_verwaltung_zaehlt_nicht(self):
        # git rewrites those files for all copies at once; all of them are new here.
        self.kopie("agent-alt")
        for datei in (self.repo / ".git" / "worktrees" / "agent-alt").rglob("*"):
            os.utime(datei)
        self.assertIsNone(self.gruende()["agent-alt"])

    def test_ohne_eintrag_im_reflog_bleibt_die_kopie(self):
        self.kopie("agent-leer")
        (self.repo / ".git" / "worktrees" / "agent-leer" / "logs" / "HEAD").write_text("", encoding="ascii")
        self.assertEqual("letzte Benutzung unbekannt", self.gruende()["agent-leer"])

    def test_ein_offener_merge_bleibt(self):
        self.kopie("agent-merge")
        (self.repo / ".git" / "worktrees" / "agent-merge" / "MERGE_HEAD").write_text(
            self.git("rev-parse", "main") + "\n", encoding="ascii")
        self.assertEqual("Merge, Rebase oder Ähnliches nicht beendet", self.gruende()["agent-merge"])

    def test_geschuetzte_ordner_bleiben(self):
        for name in ("codex-1", "leitung-release", "spielbar-main", "grafik-7", "agent-frei"):
            self.kopie(name)
        gruende = self.gruende(schuetzen=["grafik-*"])
        self.assertIsNone(gruende.pop("agent-frei"))
        self.assertEqual({"geschützter Ordner"}, set(gruende.values()))
        self.assertEqual(4, len(gruende))

    def test_ausserhalb_von_claude_bleibt(self):
        self.kopie("fremd", ort=None)
        self.assertEqual("liegt nicht unter .claude/", self.gruende()["fremd"])

    def test_eine_kopie_mit_einer_anderen_darin_bleibt(self):
        aussen = self.kopie("agent-aussen")
        self.kopie("innen", ort=".claude/worktrees/agent-aussen/bin")
        alt_machen(aussen / "bin")
        self.assertEqual("enthält eine andere Arbeitskopie", self.gruende()["agent-aussen"])

    def test_ein_eigenes_repository_im_bauordner_bleibt(self):
        mit_git = self.kopie("agent-klon")
        self.git("init", "-q", str(mit_git / "src" / "obj" / "klon"))
        self.git("commit", "-q", "--allow-empty", "-m", "nur hier", cwd=mit_git / "src" / "obj" / "klon")
        bloss = self.kopie("agent-bloss")
        self.git("init", "-q", "--bare", str(bloss / "tools" / "bin" / "ablage.git"))
        alt_machen(mit_git / "src")
        alt_machen(bloss / "tools")
        self.assertEqual({"eigenes Git-Repository in einem Bauordner"}, set(self.gruende().values()))

    def test_eine_fremde_git_datei_bleibt(self):
        eins, zwei = self.kopie("agent-eins"), self.kopie("agent-zwei")
        (eins / ".git").unlink()  # git hides this file; Windows does not open a hidden file for writing
        (eins / ".git").write_bytes((zwei / ".git").read_bytes())
        self.assertEqual("Verwaltung von git unklar", self.gruende()["agent-eins"])


class MitVerlauf(Basis):
    """The throwaway repository plus an invented user folder whose transcripts the gate reads."""

    def setUp(self):
        super().setUp()
        heim = self.basis / "home"
        (heim / "AppData" / "Local").mkdir(parents=True)  # else PowerShell puts its cache into the current folder
        self.verlauf = heim / ".claude" / "projects" / "D--Game" / (SITZUNG + ".jsonl")
        self.datei(self.verlauf, '{"type":"system"}\n')
        os.environ["USERPROFILE"] = str(heim)
        # The gate asks Windows for the user folder, not USERPROFILE. So the tool gets a copy of the gate whose library
        # names the invented folder; no option of the tool or of the gate leads there.
        ordner = self.basis / "sperre"
        ordner.mkdir()
        for name in ("loesch-sperre.ps1", "loesch-sperre.lib.ps1", "design-sperre.lib.ps1", "pr-nachziehen.lib.ps1"):
            shutil.copy(LIB.parent / name, ordner / name)
        with open(ordner / "design-sperre.lib.ps1", "a", encoding="ascii") as datei:
            datei.write(f"\nfunction Get-UserFolder {{ return '{heim}' }}\n")
        self.lib = ordner / "loesch-sperre.lib.ps1"
        self.addCleanup(setattr, ak, "SPERRE", ak.SPERRE)
        ak.SPERRE = str(ordner / "loesch-sperre.ps1")
        self.freigaben = self.repo / ".claude" / "loesch-freigaben.jsonl"
        # A release file inside the repository must not make copies or the main folder dirty.
        self.datei(self.repo / ".git" / "info" / "exclude", ".claude/loesch-freigaben.jsonl\n")
        self.hook = self.repo / ".claude" / "hooks" / "loesch-freigabe.ps1"
        self.einstellungen = self.repo / ".claude" / "settings.json"
        self.hook_einbauen()

    BEFEHL = ('powershell -NoProfile -ExecutionPolicy Bypass -File '
              '"$CLAUDE_PROJECT_DIR/.claude/hooks/loesch-freigabe.ps1"')

    def hook_einbauen(self, datei=True, ereignis="UserPromptSubmit", befehl=BEFEHL, art="command", mehr=None):
        """The hook of the main folder as the gate wants to find it: its file, and its entry in the settings."""
        if datei:
            self.datei(self.hook, "# hook\n")
        elif self.hook.exists():
            self.hook.unlink()
        hooks = {ereignis: [{"hooks": [{"type": art, "command": befehl}]}]} if ereignis else {}
        self.datei(self.einstellungen, json.dumps({"hooks": hooks, **(mehr or {})}))

    def liste_schreiben(self, *argumente):
        code, text = self.lauf(*argumente)
        self.assertEqual(0, code, text)
        treffer = re.search(r"Liste ([0-9]{8}) geschrieben", text)
        self.assertIsNotNone(treffer, text)
        return treffer.group(1)

    def powershell(self, befehl):
        lauf = subprocess.run(["powershell", "-NoProfile", "-ExecutionPolicy", "Bypass", "-Command", befehl],
                              capture_output=True, timeout=300)
        return lauf.stdout.decode("utf-8", "replace") + lauf.stderr.decode("utf-8", "replace")

    def eintragen(self, zahl):
        """What the hook does when the message arrives (the real function)."""
        return self.powershell(f". '{self.lib}'; Add-Release '{zahl}' '{SITZUNG}' '{self.repo}'")

    def nachricht(self, text, art="human", vor_stunden=0.0, anhaengen=True):
        """The entry the app writes into the transcript."""
        zeit = datetime.datetime.now(datetime.timezone.utc) - datetime.timedelta(hours=vor_stunden)
        zeit = zeit.strftime("%Y-%m-%dT%H:%M:%S.%f")[:-3] + "Z"
        inhalt = {"role": "user", "content": text}
        eintrag = {"type": "user", "timestamp": zeit, "origin": {"kind": "human"}, "message": inhalt}
        if art == "queued":
            eintrag = {"type": "attachment", "timestamp": zeit,
                       "attachment": {"type": "queued_command", "prompt": text, "origin": {"kind": "human"}}}
        elif art in ("agent", "peer", "task-notification"):
            eintrag["origin"] = {"kind": art}
        elif art == "ohne Herkunft":
            del eintrag["origin"]
        elif art == "Hook-Text":
            eintrag["isMeta"] = True
        elif art == "Unterauftrag":
            eintrag["isSidechain"] = True
        elif art == "Werkzeug-Antwort":
            inhalt["content"] = [{"type": "tool_result", "content": text}]
        alt = self.verlauf.read_text(encoding="utf-8") if anhaengen else '{"type":"system"}\n'
        self.datei(self.verlauf, alt + json.dumps(eintrag) + "\n")

    def freigeben(self, zahl):
        """The human sends the message: the hook records it, then the transcript has it."""
        antwort = self.eintragen(zahl)
        self.assertIn("recorded: list", antwort)
        self.nachricht(f"Entfernen {zahl}")

    def von_hand(self, zahl, vor_stunden=0.0):
        """A record written without the hook."""
        liste = (self.repo / "tmp" / "loesch-listen" / (zahl + ".txt")).read_bytes()
        zeit = datetime.datetime.now(datetime.timezone.utc) - datetime.timedelta(hours=vor_stunden)
        eintrag = {"nummer": zahl, "sha256": hashlib.sha256(liste).hexdigest(),
                   "time": zeit.strftime("%Y-%m-%dT%H:%M:%SZ"), "session": SITZUNG, "position": 0}
        self.datei(self.freigaben, json.dumps(eintrag) + "\n")

    def abgelehnt(self, zahl, grund, *bleiben):
        code, text = self.lauf("--entfernen", zahl)
        self.assertEqual(2, code, text)
        self.assertIn("Abbruch, nichts entfernt", text)
        self.assertIn(grund, text)
        for pfad in bleiben:
            self.assertTrue((pfad / "a.txt").is_file(), pfad)


class Freigabe(MitVerlauf):
    def test_auflisten_schreibt_die_liste_mit_ihrer_nummer(self):
        fertig = self.kopie("agent-fertig")
        zahl = self.liste_schreiben()
        liste = (self.repo / "tmp" / "loesch-listen" / (zahl + ".txt")).read_text(encoding="utf-8")
        self.assertIn(".claude/worktrees/agent-fertig\trefs/heads/zweig/agent-fertig\t", liste)
        self.assertEqual(zahl, ak.nummer(liste))
        self.assertEqual(zahl, self.liste_schreiben())
        self.kopie("agent-zweite")
        self.assertNotEqual(zahl, self.liste_schreiben())
        self.assertTrue(fertig.is_dir())
        self.assertFalse(self.freigaben.exists())

    def test_ohne_freigabe_wird_nichts_entfernt(self):
        fertig = self.kopie("agent-fertig")
        self.abgelehnt("12345678", "Es gibt keine Liste 12345678", fertig)
        zahl = self.liste_schreiben()
        self.abgelehnt(zahl, "Es gibt keine Freigabe", fertig)
        # The human wrote it, but nothing recorded it.
        self.nachricht(f"Entfernen {zahl}")
        self.abgelehnt(zahl, "Es gibt keine Freigabe", fertig)

    def test_nur_die_nachricht_des_menschen_allein_gibt_frei(self):
        fertig = self.kopie("agent-fertig")
        zahl = self.liste_schreiben()
        self.eintragen(zahl)
        satz = f"Entfernen {zahl}"
        faelle = [("> " + satz, "human"), (satz + " bitte", "human"), ("Bitte " + satz, "human"),
                  (f"Soll ich `{satz}` schicken?", "human"), (satz + "\nund noch etwas", "human"),
                  ("Entfernen 87654321", "human"), (f"Abnahme {zahl}", "human"), (satz, "agent"), (satz, "peer"),
                  (satz, "task-notification"), (satz, "ohne Herkunft"), (satz, "Hook-Text"), (satz, "Unterauftrag"),
                  (satz, "Werkzeug-Antwort")]
        for text, art in faelle:
            with self.subTest(text=text, art=art):
                self.nachricht(text, art, anhaengen=False)
                self.abgelehnt(zahl, "keine Nachricht des Menschen", fertig)
        self.nachricht(f"<system-reminder>x</system-reminder>\n {satz}. ", "queued", anhaengen=False)
        code, text = self.lauf("--entfernen", zahl)
        self.assertEqual(0, code, text)
        self.assertIn("Entfernt: 1 von 1", text)
        self.assertFalse(fertig.exists())

    def test_ohne_eingebauten_hook_gibt_auch_eintrag_und_nachricht_nicht_frei(self):
        # The way around of the review to #1703: record written by hand, invented user folder, no hook anywhere.
        fertig = self.kopie("agent-fertig")
        zahl = self.liste_schreiben()
        self.von_hand(zahl)
        self.nachricht(f"Entfernen {zahl}")
        faelle = [("ohne beides", False, None), ("Hook ohne Eintrag", True, None),
                  ("Eintrag ohne Hook", False, "UserPromptSubmit"), ("nur die Sperre vor Werkzeugen", True, "PreToolUse")]
        for name, datei, ereignis in faelle:
            with self.subTest(name):
                self.hook_einbauen(datei, ereignis)
                self.abgelehnt(zahl, "Freigabe-Hook", fertig)
        with self.subTest("Einstellungen nicht lesbar"):
            self.hook_einbauen()
            self.datei(self.einstellungen, '{"hooks": {"UserPromptSubmit": [ loesch-freigabe.ps1')
            self.abgelehnt(zahl, "Freigabe-Hook", fertig)
        with self.subTest("beides da"):
            self.hook_einbauen()
            code, text = self.lauf("--entfernen", zahl)
            self.assertEqual(0, code, text)
            self.assertFalse(fertig.exists())

    def test_ein_verlauf_unter_umgebogenem_userprofile_zaehlt_nicht(self):
        fertig = self.kopie("agent-fertig")
        zahl = self.liste_schreiben()
        self.freigeben(zahl)
        probe = ak.SPERRE
        # The real gate of this folder: USERPROFILE points to the invented transcript, it does not look there.
        ak.SPERRE = str(LIB.parent / "loesch-sperre.ps1")
        self.abgelehnt(zahl, "keine Nachricht des Menschen", fertig)
        ak.SPERRE = probe
        code, text = self.lauf("--entfernen", zahl)
        self.assertEqual(0, code, text)
        self.assertFalse(fertig.exists())

    def test_nur_der_genaue_befehl_des_hooks_zaehlt(self):
        fertig = self.kopie("agent-fertig")
        zahl = self.liste_schreiben()
        self.freigeben(zahl)
        befehl = self.BEFEHL
        falsch = ["# " + befehl, "echo " + befehl, befehl + " -Tor", befehl + " # aus", befehl + "; exit 0",
                  befehl.replace("loesch-freigabe.ps1", "loesch-freigabe.ps1.bak"),
                  befehl.replace("hooks/loesch", "hooks/alt-loesch"), "rem loesch-freigabe.ps1"]
        for text in falsch:
            with self.subTest(text):
                self.hook_einbauen(befehl=text)
                self.abgelehnt(zahl, "Freigabe-Hook", fertig)
        with self.subTest("kein Befehl, sondern ein Auftrag"):
            self.hook_einbauen(art="prompt")
            self.abgelehnt(zahl, "Freigabe-Hook", fertig)
        self.hook_einbauen()
        code, text = self.lauf("--entfernen", zahl)
        self.assertEqual(0, code, text)
        self.assertFalse(fertig.exists())

    def test_abgeschaltete_hooks_geben_nichts_frei(self):
        fertig = self.kopie("agent-fertig")
        zahl = self.liste_schreiben()
        self.freigeben(zahl)
        lokal = self.repo / ".claude" / "settings.local.json"
        with self.subTest("settings.json"):
            self.hook_einbauen(mehr={"disableAllHooks": True})
            self.abgelehnt(zahl, "Freigabe-Hook", fertig)
        self.hook_einbauen()
        for name, inhalt in (("settings.local.json", '{"disableAllHooks": true}'), ("nicht lesbar", '{"disable')):
            with self.subTest(name):
                self.datei(lokal, inhalt)
                self.abgelehnt(zahl, "Freigabe-Hook", fertig)
        self.datei(lokal, '{"disableAllHooks": false, "permissions": {"allow": []}}')
        code, text = self.lauf("--entfernen", zahl)
        self.assertEqual(0, code, text)
        self.assertFalse(fertig.exists())

    def test_eine_freigabe_gilt_einmal(self):
        fertig = self.kopie("agent-fertig")
        zahl = self.liste_schreiben()
        self.freigeben(zahl)
        self.git("worktree", "lock", str(fertig))
        code, text = self.lauf("--entfernen", zahl)
        self.assertEqual(0, code, text)
        self.assertIn("Entfernt: 0 von 1", text)
        self.git("worktree", "unlock", str(fertig))
        self.abgelehnt(zahl, "schon verbraucht", fertig)
        # A new message of the human releases the same list again.
        time.sleep(1.1)
        self.freigeben(zahl)
        code, text = self.lauf("--entfernen", zahl)
        self.assertEqual(0, code, text)
        self.assertFalse(fertig.exists())

    def test_eine_freigabe_gilt_24_stunden(self):
        fertig = self.kopie("agent-fertig")
        zahl = self.liste_schreiben()
        self.von_hand(zahl, vor_stunden=25)
        self.nachricht(f"Entfernen {zahl}", vor_stunden=25)
        self.abgelehnt(zahl, "abgelaufen", fertig)
        # A young record does not make an old message young.
        self.von_hand(zahl)
        self.abgelehnt(zahl, "keine Nachricht des Menschen", fertig)
        self.von_hand(zahl, vor_stunden=23)
        self.nachricht(f"Entfernen {zahl}", vor_stunden=23, anhaengen=False)
        code, text = self.lauf("--entfernen", zahl)
        self.assertEqual(0, code, text)
        self.assertFalse(fertig.exists())

    def test_eine_geaenderte_liste_ist_nicht_freigegeben(self):
        fertig, andere = self.kopie("agent-fertig"), self.kopie("agent-andere")
        self.git("worktree", "lock", str(andere))
        zahl = self.liste_schreiben()
        self.freigeben(zahl)
        liste = self.repo / "tmp" / "loesch-listen" / (zahl + ".txt")
        vorher = liste.read_bytes()
        head = self.git("rev-parse", "main")
        liste.write_bytes(vorher + f".claude/worktrees/agent-andere\trefs/heads/zweig/agent-andere\t{head}\n".encode())
        self.git("worktree", "unlock", str(andere))
        self.abgelehnt(zahl, "nach dem Schreiben geändert", fertig, andere)
        self.assertIn("changed", self.eintragen(zahl))
        # The state changed: the new list has another number, and the release does not carry over.
        liste.write_bytes(vorher)
        neu = self.liste_schreiben()
        self.assertNotEqual(zahl, neu)
        self.abgelehnt(neu, "Es gibt keine Freigabe", fertig, andere)

    def test_was_nicht_lesbar_ist_entfernt_nichts(self):
        fertig = self.kopie("agent-fertig")
        zahl = self.liste_schreiben()
        self.freigeben(zahl)
        verlauf = self.verlauf.read_bytes()
        self.verlauf.unlink()
        self.abgelehnt(zahl, "keine Nachricht des Menschen", fertig)
        self.assertIn("no transcript", self.eintragen(zahl))
        self.verlauf.write_bytes(verlauf)
        record = self.freigaben.read_bytes()
        self.freigaben.write_bytes(record + b'{"verbraucht":\n')
        self.abgelehnt(zahl, "nicht lesbar", fertig)
        self.freigaben.write_bytes(record)
        # A gate that fails, or that does not say yes in so many words, is a no.
        echt = ak.SPERRE
        self.addCleanup(setattr, ak, "SPERRE", echt)
        for name, inhalt in (("fehlt.ps1", None), ("stumm.ps1", "exit 0"),
                             ("nein.ps1", f"'Loesch-Sperre: {zahl} ist frei.'; exit 1")):
            with self.subTest(sperre=name):
                ak.SPERRE = str(self.basis / name)
                if inhalt:
                    self.datei(self.basis / name, inhalt)
                self.abgelehnt(zahl, "Abbruch", fertig)

    def test_auch_der_aufruf_der_funktion_braucht_die_freigabe(self):
        fertig = self.kopie("agent-fertig")
        zahl = self.liste_schreiben()
        with self.assertRaises(ak.Abbruch):
            ak.entferne(str(self.repo), zahl, (), str(self.repo / "tmp" / "arbeitskopien.log"))
        self.assertTrue(fertig.is_dir())

    def test_ohne_eintrag_fuer_eine_liste_die_es_nicht_gibt(self):
        self.assertIn("there is no list", self.eintragen("12345678"))
        self.assertFalse(self.freigaben.exists())


class Entfernen(MitVerlauf):
    def stehen_lassen(self):
        """The four cases of the issue plus a protected one; returns their folders."""
        unversioniert = self.kopie("agent-neu")
        self.datei(unversioniert / "notiz.txt")
        los = self.kopie("agent-los", branch=False)
        self.eigener_commit(los)
        gesperrt = self.kopie("agent-zu")
        self.git("worktree", "lock", str(gesperrt))
        return [unversioniert, los, gesperrt, self.kopie("agent-frisch", alt=False), self.kopie("leitung-1")]

    def entfernen(self, *mehr):
        zahl = self.liste_schreiben()
        self.freigeben(zahl)
        return self.lauf("--entfernen", zahl, *mehr)

    def test_ohne_schalter_wird_nur_gelistet(self):
        fertig = self.kopie("agent-fertig")
        code, text = self.lauf()
        self.assertEqual(0, code)
        self.assertIn("Fertige Arbeitskopien: 1 ", text)
        self.assertIn(".claude/worktrees/agent-fertig", text)
        self.assertIn("nicht gemessen", text)
        self.assertIn("Nichts entfernt", text)
        self.assertTrue(fertig.is_dir())
        self.assertEqual("", self.protokoll())

    def test_entfernt_nur_die_fertige_behaelt_den_branch_und_schreibt_das_protokoll(self):
        bleiben = self.stehen_lassen()
        fertig = self.kopie("agent-fertig")
        self.datei(fertig / "bin" / "x.dll")
        alt_machen(fertig / "bin")
        befehle = []
        echt = ak.git
        ak.git = lambda ordner, *args, **rest: befehle.append(args) or echt(ordner, *args, **rest)
        self.addCleanup(setattr, ak, "git", echt)

        code, text = self.entfernen()

        self.assertEqual(0, code, text)
        self.assertIn("Entfernt: 1 von 1, Fehler: 0", text)
        self.assertFalse(fertig.exists())
        for pfad in bleiben:
            self.assertTrue((pfad / "a.txt").is_file(), pfad)
        self.assertIn("zweig/agent-fertig", self.git("branch", "--list", "zweig/*"))
        entfernen = [a for a in befehle if a[:2] == ("worktree", "remove")]
        self.assertEqual(1, len(entfernen))
        self.assertFalse(any(a in ("--force", "-f") for a in entfernen[0]))
        zeilen = [z.split("\t") for z in self.protokoll().splitlines()]
        self.assertEqual(["freigabe", "beginnt", "weg"], [z[1] for z in zeilen])
        self.assertEqual("refs/heads/zweig/agent-fertig", zeilen[1][3])

    def test_prueft_direkt_vor_dem_entfernen_noch_einmal(self):
        namen = ("agent-datei", "agent-zu", "agent-los", "agent-commit", "agent-branch")
        datei, zu, los, commit, zweig = (self.kopie(n) for n in namen)
        zahl = self.liste_schreiben()
        self.freigeben(zahl)
        self.datei(datei / "tmp" / "bild.png")
        self.git("worktree", "lock", str(zu))
        self.git("checkout", "-q", "--detach", cwd=los)
        self.eigener_commit(los)
        # Still finished, but no longer what was listed.
        self.eigener_commit(commit)
        self.git("checkout", "-q", "-b", "anderer", cwd=zweig)

        code, text = self.lauf("--entfernen", zahl)

        self.assertEqual(0, code, text)
        self.assertIn("Entfernt: 0 von 5", text)
        self.assertEqual(2, text.count("seit der Liste geändert"), text)
        for pfad in (datei, zu, los, commit, zweig):
            self.assertTrue(pfad.is_dir(), pfad)
        protokoll = self.protokoll()
        self.assertEqual(5, protokoll.count("\tbleibt\t"))
        self.assertNotIn("beginnt", protokoll)

    def test_was_sich_waehrend_der_pruefung_aendert_bleibt(self):
        datei, commit = self.kopie("agent-datei"), self.kopie("agent-commit", branch=False)
        zahl = self.liste_schreiben()
        self.freigeben(zahl)
        echt = ak.vor_dem_entfernen

        def danach(pfad, umfeld):
            ergebnis = echt(pfad, umfeld)
            if pfad.endswith("agent-datei"):
                self.datei(datei / "tmp" / "bild.png")
            else:
                self.eigener_commit(commit)
            return ergebnis

        ak.vor_dem_entfernen = danach
        self.addCleanup(setattr, ak, "vor_dem_entfernen", echt)

        code, text = self.lauf("--entfernen", zahl)

        self.assertEqual(0, code, text)
        self.assertIn("Entfernt: 0 von 2", text)
        self.assertIn("während der Prüfung geändert (Dateien)", text)
        self.assertIn("während der Prüfung geändert (Branch oder Commit)", text)
        self.assertTrue((datei / "tmp" / "bild.png").is_file())
        self.assertTrue((commit / "neu-agent-commit.txt").is_file())
        self.assertNotIn("beginnt", self.protokoll())

    def test_nach_einem_abgebrochenen_entfernen_ist_schluss(self):
        # A program holds a file open: git deletes what it can and gives up.
        kopien = [self.kopie(name) for name in ("agent-1", "agent-2")]
        for kopie in kopien:
            self.datei(kopie / "bin" / "x.dll")
            alt_machen(kopie / "bin")
        zahl = self.liste_schreiben()
        self.freigeben(zahl)
        with open(kopien[0] / "bin" / "x.dll", "rb"):
            code, text = self.lauf("--entfernen", zahl)

        self.assertEqual(1, code, text)
        self.assertIn("Entfernt: 0 von 2, Fehler: 1", text)
        self.assertIn("Fehler    .claude/worktrees/agent-1", text)
        self.assertRegex(text, r"Entfernen abgebrochen, noch da: \d+ Dateien, oben im Ordner: [^\n]*bin")
        self.assertIn("Die übrigen 1 Kopien der Liste wurden nicht angefasst", text)
        self.assertNotIn("agent-2", text)
        self.assertTrue((kopien[0] / "bin" / "x.dll").is_file())
        self.assertTrue((kopien[1] / "a.txt").is_file())
        protokoll = [z.split("\t") for z in self.protokoll().splitlines()]
        self.assertEqual(["freigabe", "beginnt", "FEHLER", "abgebrochen"], [z[1] for z in protokoll])
        self.assertIn("noch da", protokoll[2][4])

    def test_das_alter_der_liste_gilt_auch_beim_entfernen(self):
        frisch = self.kopie("agent-zwei-stunden", alt=False)
        head = self.git("rev-parse", "main")
        zeit = int(time.time()) - 2 * 3600
        (self.repo / ".git" / "worktrees" / "agent-zwei-stunden" / "logs" / "HEAD").write_text(
            f"{'0' * 40} {head} test <test@test.invalid> {zeit} +0000\tstart\n", encoding="ascii")
        zahl = self.liste_schreiben("--alter", "1")
        self.freigeben(zahl)
        code, text = self.lauf("--entfernen", zahl)
        self.assertEqual(0, code, text)
        self.assertFalse(frisch.exists())

    def test_eine_verknuepfung_bleibt_und_ihr_ziel_auch(self):
        ziel = self.basis / "wichtig"
        self.datei(ziel / "bleibt.txt")
        alt_machen(ziel)
        pfad = self.kopie("agent-link")
        (pfad / "bin").mkdir()
        if os.name == "nt":
            import _winapi
            _winapi.CreateJunction(str(ziel), str(pfad / "bin" / "weg"))
        else:
            os.symlink(ziel, pfad / "bin" / "weg", target_is_directory=True)
        os.utime(pfad / "bin", (0, 0))
        # The junction itself is new; the age check must not be what keeps the copy.
        echt = ak.benutzt_seit
        ak.benutzt_seit = lambda *args: False
        self.addCleanup(setattr, ak, "benutzt_seit", echt)

        code, text = self.entfernen()

        self.assertEqual(0, code, text)
        self.assertIn("enthält eine Verknüpfung", text)
        self.assertTrue(pfad.is_dir())
        self.assertTrue((ziel / "bleibt.txt").is_file())

    def test_ein_fehler_beim_entfernen_wird_gemeldet(self):
        self.kopie("agent-1")
        echt = ak.git

        def git(ordner, *args, **rest):
            if args[:2] == ("worktree", "remove"):
                raise ak.GitFehler("git worktree: kaputt")
            return echt(ordner, *args, **rest)

        ak.git = git
        self.addCleanup(setattr, ak, "git", echt)
        code, text = self.entfernen()
        self.assertEqual(1, code)
        self.assertIn("Entfernt: 0 von 1, Fehler: 1", text)
        self.assertIn("FEHLER", self.protokoll())

    def test_nur_zahlen_nennt_keine_namen_und_pfade_und_schreibt_keine_liste(self):
        self.kopie("agent-geheim")
        self.datei(self.kopie("agent-offen") / "notiz.txt")
        code, text = self.lauf("--nur-zahlen", "--groessen")
        self.assertEqual(0, code)
        self.assertIn("Fertige Arbeitskopien: 1 ", text)
        self.assertIn("Platz der fertigen Arbeitskopien: 0,0 GB", text)
        for wort in ("geheim", "offen", "zweig", "repo", "Liste", str(self.basis)):
            self.assertNotIn(wort, text)
        self.assertFalse((self.repo / "tmp" / "loesch-listen").exists())

    def test_groesse_zaehlt_die_bytes(self):
        pfad = self.kopie("agent-dick")
        vorher = ak.groesse(str(pfad))
        (pfad / "bin").mkdir()
        (pfad / "bin" / "x").write_bytes(b"x" * 5000)
        self.assertEqual(vorher + 5000, ak.groesse(str(pfad)))

    def test_falsche_aufrufe(self):
        for argumente in (["--alter", "0"], ["--alter", "nan"], ["--entfernen"], ["--entfernen", "123"],
                          ["--entfernen", "1234567a"], ["--schuetzen", "a\tb"]):
            with self.assertRaises(SystemExit, msg=argumente), contextlib.redirect_stderr(io.StringIO()):
                ak.aufruf(argumente)
        aus = io.StringIO()
        with contextlib.redirect_stdout(aus):
            self.assertEqual(2, ak.main(["--repo", str(self.basis)]))
        self.assertIn("Abbruch", aus.getvalue())


if __name__ == "__main__":
    unittest.main()
