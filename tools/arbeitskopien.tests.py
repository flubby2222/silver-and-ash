"""Pruefung fuer arbeitskopien.py mit einem Wegwerf-Repository unter tmp/t (Issue #1703). Kein Netz, das eigene
Projekt wird nicht angefasst.

Aufruf: python tools/arbeitskopien.tests.py
AK_SKRIPT=<Datei> prueft eine andere Fassung des Werkzeugs (Gegenprobe: eine Pruefung in einer Kopie ausbauen,
ein Fall muss rot werden).
"""

import contextlib
import importlib.util
import io
import os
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
        self.datei(pfad / "neu.txt")
        self.git("add", "neu.txt", cwd=pfad)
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

    def test_eine_fremde_git_datei_bleibt(self):
        eins, zwei = self.kopie("agent-eins"), self.kopie("agent-zwei")
        (eins / ".git").unlink()  # git hides this file; Windows does not open a hidden file for writing
        (eins / ".git").write_bytes((zwei / ".git").read_bytes())
        self.assertEqual("Verwaltung von git unklar", self.gruende()["agent-eins"])


class Entfernen(Basis):
    def stehen_lassen(self):
        """The four cases of the issue plus a protected one; returns their folders."""
        unversioniert = self.kopie("agent-neu")
        self.datei(unversioniert / "notiz.txt")
        los = self.kopie("agent-los", branch=False)
        self.eigener_commit(los)
        gesperrt = self.kopie("agent-zu")
        self.git("worktree", "lock", str(gesperrt))
        return [unversioniert, los, gesperrt, self.kopie("agent-frisch", alt=False), self.kopie("leitung-1")]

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

        code, text = self.lauf("--entfernen")

        self.assertEqual(0, code, text)
        self.assertIn("Entfernt: 1, Fehler: 0", text)
        self.assertFalse(fertig.exists())
        for pfad in bleiben:
            self.assertTrue((pfad / "a.txt").is_file(), pfad)
        self.assertIn("zweig/agent-fertig", self.git("branch", "--list", "zweig/*"))
        entfernen = [a for a in befehle if a[:2] == ("worktree", "remove")]
        self.assertEqual(1, len(entfernen))
        self.assertFalse(any(a in ("--force", "-f") for a in entfernen[0]))
        zeilen = [z.split("\t") for z in self.protokoll().splitlines()]
        self.assertEqual(["beginnt", "weg"], [z[1] for z in zeilen])
        self.assertEqual("refs/heads/zweig/agent-fertig", zeilen[0][3])

    def test_prueft_direkt_vor_dem_entfernen_noch_einmal(self):
        spaeter_datei, spaeter_zu, spaeter_los = (self.kopie(n) for n in ("agent-datei", "agent-zu", "agent-los"))
        umfeld = ak.Umfeld(str(self.repo))
        fertig, _ = ak.liste(umfeld)
        self.assertEqual(3, len(fertig))
        self.datei(spaeter_datei / "tmp" / "bild.png")
        self.git("worktree", "lock", str(spaeter_zu))
        self.git("checkout", "-q", "--detach", cwd=spaeter_los)
        self.eigener_commit(spaeter_los)

        weg, fehler = ak.entferne(fertig, str(self.repo), 48, (), str(self.repo / "tmp" / "arbeitskopien.log"),
                                  melde=lambda zeile: None)

        self.assertEqual(([], 0), (weg, fehler))
        for pfad in (spaeter_datei, spaeter_zu, spaeter_los):
            self.assertTrue(pfad.is_dir(), pfad)
        protokoll = self.protokoll()
        self.assertEqual(3, protokoll.count("\tbleibt\t"))
        self.assertNotIn("beginnt", protokoll)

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

        code, text = self.lauf("--entfernen")

        self.assertEqual(0, code, text)
        self.assertIn("enthält eine Verknüpfung", text)
        self.assertTrue(pfad.is_dir())
        self.assertTrue((ziel / "bleibt.txt").is_file())

    def test_hoechstens_begrenzt(self):
        self.kopie("agent-1"), self.kopie("agent-2")
        code, text = self.lauf("--entfernen", "--hoechstens", "1")
        self.assertEqual(0, code, text)
        self.assertIn("Entfernt: 1,", text)
        self.assertEqual(1, len(list((self.repo / ".claude" / "worktrees").iterdir())))

    def test_ein_fehler_beim_entfernen_wird_gemeldet(self):
        self.kopie("agent-1")
        echt = ak.git

        def git(ordner, *args, **rest):
            if args[:2] == ("worktree", "remove"):
                raise ak.GitFehler("git worktree: kaputt")
            return echt(ordner, *args, **rest)

        ak.git = git
        self.addCleanup(setattr, ak, "git", echt)
        code, text = self.lauf("--entfernen")
        self.assertEqual(1, code)
        self.assertIn("Entfernt: 0, Fehler: 1", text)
        self.assertIn("FEHLER", self.protokoll())

    def test_nur_zahlen_nennt_keine_namen_und_pfade(self):
        self.kopie("agent-geheim")
        self.datei(self.kopie("agent-offen") / "notiz.txt")
        code, text = self.lauf("--nur-zahlen", "--groessen")
        self.assertEqual(0, code)
        self.assertIn("Fertige Arbeitskopien: 1 ", text)
        self.assertIn("Platz der fertigen Arbeitskopien: 0,0 GB", text)
        for wort in ("geheim", "offen", "zweig", "repo", str(self.basis)):
            self.assertNotIn(wort, text)

    def test_groesse_zaehlt_die_bytes(self):
        pfad = self.kopie("agent-dick")
        vorher = ak.groesse(str(pfad))
        (pfad / "bin").mkdir()
        (pfad / "bin" / "x").write_bytes(b"x" * 5000)
        self.assertEqual(vorher + 5000, ak.groesse(str(pfad)))

    def test_falsche_aufrufe(self):
        for argumente in (["--alter", "0"], ["--alter", "nan"], ["--hoechstens", "0"]):
            with self.assertRaises(SystemExit, msg=argumente), contextlib.redirect_stderr(io.StringIO()):
                ak.aufruf(argumente)
        aus = io.StringIO()
        with contextlib.redirect_stdout(aus):
            self.assertEqual(2, ak.main(["--repo", str(self.basis)]))
        self.assertIn("Abbruch", aus.getvalue())


if __name__ == "__main__":
    unittest.main()
