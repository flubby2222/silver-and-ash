"""Lists finished working copies (git worktrees) that hold nothing of their own, and removes them only when the human
released that list (issue #1703).

    python tools/arbeitskopien.py                 nur auflisten (etwa eine Minute bei 400 Kopien)
    python tools/arbeitskopien.py --groessen      dazu den Platz je fertiger Kopie messen
    python tools/arbeitskopien.py --nur-zahlen    nur Zahlen, ohne Namen und Pfade (fuer das QC-Protokoll)
    python tools/arbeitskopien.py --entfernen N   die Kopien der Liste N entfernen, nur mit Freigabe des Menschen

The list is written to tmp/loesch-listen/N.txt of the main folder; N follows from its content. Only the message
'Entfernen N' of the human releases it (tools/loesch-sperre.ps1: once, 24 hours). There is no switch around that.

    --alter STUNDEN      so lange muss eine Kopie unbenutzt sein (Vorgabe 48, mindestens 1)
    --schuetzen MUSTER   weiterer geschuetzter Ordnername (mehrfach), etwa --schuetzen "grafik-*"
    --protokoll DATEI    Protokoll des Entfernens (Vorgabe: tmp/arbeitskopien.log im Hauptordner)
    --repo ORDNER        anderes Repository (Vorgabe: das dieses Skripts)

A copy is finished only if every check in check() passes; in doubt it stays. Before removing, each copy is checked
again, and one whose branch or commit differs from the list stays. Removal is 'git worktree remove' without --force,
so all branches stay. A removal that breaks off can leave half a folder: the run says what is left and stops there.
Exit 0 = done, 1 = a removal broke off, 2 = bad call, no repository or no release.
Test: python tools/arbeitskopien.tests.py
"""

import argparse
import datetime
import fnmatch
import hashlib
import os
import re
import shutil
import subprocess
import sys
import time
from collections import Counter
from concurrent.futures import ThreadPoolExecutor

# Folders that are never touched, matched against every folder name below .claude/.
GESCHUETZT = ("codex-*", "leitung-*", "spielbar-*")
ALTER_STUNDEN = 48
# What git may ignore in a finished copy: these folders, and this one file.
ERLAUBTE_ORDNER = ("bin", "obj", "__pycache__")
ERLAUBTE_DATEI = ".claude/settings.local.json"
BAUORDNER = ("bin", "obj")
# bin/<configuration>/<framework>/<file>: a build overwrites files without changing the date of the folder above.
BAU_TIEFE = 3
# A merge, rebase or the like that has not ended: its state lies in the git folder of the copy only.
VORGAENGE = ("MERGE_HEAD", "CHERRY_PICK_HEAD", "REVERT_HEAD", "BISECT_LOG", "rebase-merge", "rebase-apply", "sequencer")
FAEDEN = 8
# Where the lists lie, below the main folder.
LISTEN = ("tmp", "loesch-listen")
# The gate that knows whether the human released a list; it lies next to this script and cannot be chosen.
SPERRE = os.path.join(os.path.dirname(os.path.abspath(__file__)), "loesch-sperre.ps1")


class GitFehler(Exception):
    pass


def git(ordner, *args, timeout=300):
    """Runs git in ordner and returns (stdout, stderr); raises GitFehler on an error or after timeout seconds."""
    # Inside hooks these point every call somewhere else.
    env = {k: v for k, v in os.environ.items()
           if k not in ("GIT_DIR", "GIT_WORK_TREE", "GIT_INDEX_FILE", "GIT_COMMON_DIR")}
    befehl = ["git", "-C", ordner, "-c", "core.longpaths=true", "-c", "core.quotepath=off", *args]
    try:
        lauf = subprocess.run(befehl, capture_output=True, env=env, timeout=timeout)
    except (OSError, subprocess.TimeoutExpired) as fehler:
        raise GitFehler(f"git {args[0]}: {type(fehler).__name__}") from fehler
    aus, err = (b.decode("utf-8", "replace") for b in (lauf.stdout, lauf.stderr))
    if lauf.returncode:
        raise GitFehler(f"git {args[0]}: {err.strip()[:200]}")
    return aus, err


def normal(pfad):
    return os.path.normcase(os.path.realpath(pfad))


def inside(pfad, ordner):
    """pfad is ordner or lies below it (both already normal())."""
    return pfad == ordner or pfad.startswith(ordner + os.sep)


def worktrees(repo):
    """All working copies of the repository; the first one is the main one."""
    liste, kopie = [], {}
    for feld in git(repo, "worktree", "list", "--porcelain", "-z")[0].split("\0"):
        if not feld:
            if kopie:
                liste.append(kopie)
            kopie = {}
            continue
        name, _, wert = feld.partition(" ")
        kopie[name] = wert
    return liste


class Umfeld:
    """What all checks of one run share."""

    def __init__(self, repo, alter_stunden=ALTER_STUNDEN, schuetzen=()):
        self.alle = worktrees(repo)
        self.haupt = self.alle[0]["worktree"]
        self.bereich = normal(os.path.join(self.haupt, ".claude"))
        gemeinsam = git(self.haupt, "rev-parse", "--path-format=absolute", "--git-common-dir")[0].strip()
        self.verwaltung = normal(os.path.join(gemeinsam, "worktrees"))
        self.grenze = time.time() - alter_stunden * 3600
        self.schuetzen = (*GESCHUETZT, *schuetzen)
        # The copy this script runs in and the current folder are in use.
        self.hier = [normal(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))), normal(os.getcwd())]
        self.erreichbar = None

    def liste_erreichbar(self):
        """All commits of branches, tags and GitHub (remote-tracking branches), once for the whole list."""
        self.erreichbar = set(git(self.haupt, "rev-list", "--branches", "--tags", "--remotes")[0].split())

    def steht_anderswo(self, commit):
        if self.erreichbar is not None:
            return commit in self.erreichbar
        return bool(git(self.haupt, "for-each-ref", "--count=1", "--contains", commit,
                        "refs/heads", "refs/tags", "refs/remotes")[0].strip())


def verwaltung_von(pfad, umfeld):
    """The git folder of a copy, or None if '.git' and that folder do not point at each other."""
    try:
        with open(os.path.join(pfad, ".git"), encoding="utf-8") as datei:
            zeile = datei.read().strip()
        if not zeile.startswith("gitdir:"):
            return None
        ordner = os.path.join(pfad, zeile[len("gitdir:"):].strip())
        with open(os.path.join(ordner, "gitdir"), encoding="utf-8") as datei:
            zurueck = datei.read().strip()
    except (OSError, UnicodeError):
        return None
    if os.path.dirname(normal(ordner)) != umfeld.verwaltung:
        return None
    if normal(os.path.join(ordner, zurueck)) != normal(os.path.join(pfad, ".git")):
        return None
    return ordner


def letzter_eintrag(verwaltung):
    """Time of the last entry in logs/HEAD (commit, checkout, merge, creation); None if unknown."""
    try:
        with open(os.path.join(verwaltung, "logs", "HEAD"), "rb") as datei:
            datei.seek(0, os.SEEK_END)
            datei.seek(max(0, datei.tell() - 65536))
            zeilen = datei.read().decode("utf-8", "replace").splitlines()
        return float(zeilen[-1].split("\t")[0].split()[-2])
    except (OSError, IndexError, ValueError):
        return None


def status(pfad):
    """(own changes, ignored paths). Own changes are modified, staged and untracked entries."""
    aus, err = git(pfad, "--no-optional-locks", "status", "--porcelain", "-z", "--ignored",
                   "--untracked-files=normal", "--ignore-submodules=none", "--no-renames")
    if any(wort in err for wort in ("could not", "denied", "too long")):
        raise GitFehler("git status unvollständig")
    eintraege = [e for e in aus.split("\0") if e]
    return ([e[3:] for e in eintraege if not e.startswith("!! ")],
            [e[3:] for e in eintraege if e.startswith("!! ")])


def erlaubt(ignoriert):
    if ignoriert == ERLAUBTE_DATEI:
        return True
    return ignoriert.endswith("/") and ignoriert.rstrip("/").split("/")[-1] in ERLAUBTE_ORDNER


def benutzt_seit(ordner, grenze, tiefe=BAU_TIEFE):
    """Something in the build folder, at most tiefe levels down, is newer than grenze. Unreadable counts as newer."""
    try:
        if os.stat(ordner).st_mtime > grenze:
            return True
        with os.scandir(ordner) as eintraege:
            for eintrag in eintraege:
                if eintrag.stat(follow_symlinks=False).st_mtime > grenze:
                    return True
                if (tiefe > 1 and eintrag.is_dir(follow_symlinks=False) and not ist_verknuepfung(eintrag.path)
                        and benutzt_seit(eintrag.path, grenze, tiefe - 1)):
                    return True
    except OSError:
        return True
    return False


def ist_verknuepfung(pfad):
    """A symbolic link or a junction."""
    try:
        angaben = os.lstat(pfad)
    except OSError:
        return True
    return os.path.islink(pfad) or bool(getattr(angaben, "st_file_attributes", 0) & 0x400)


def baum(pfad):
    """All entries below pfad; links and junctions are yielded but not followed. Raises OSError."""
    offen = [pfad]
    while offen:
        with os.scandir(offen.pop()) as eintraege:
            for eintrag in eintraege:
                angaben = eintrag.stat(follow_symlinks=False)
                verknuepft = eintrag.is_symlink() or bool(getattr(angaben, "st_file_attributes", 0) & 0x400)
                ordner = not verknuepft and eintrag.is_dir(follow_symlinks=False)
                if ordner:
                    offen.append(eintrag.path)
                yield eintrag, angaben, verknuepft, ordner


def eigenes_repository(ordner):
    """A git repository of its own, with '.git' or bare, somewhere below ordner. Raises OSError."""
    for eintrag, _, _, ist_ordner in baum(ordner):
        if eintrag.name.lower() == ".git":
            return True
        if ist_ordner and eintrag.name == "objects" and os.path.isfile(os.path.join(os.path.dirname(eintrag.path), "HEAD")):
            return True
    return False


def check(kopie, umfeld):
    """Why this copy stays, or None if it is finished. The cheap checks come first."""
    pfad = normal(kopie["worktree"])
    if pfad == normal(umfeld.haupt) or "bare" in kopie:
        return "Hauptordner"
    if not inside(pfad, umfeld.bereich) or pfad == umfeld.bereich:
        return "liegt nicht unter .claude/"
    teile = os.path.relpath(pfad, umfeld.bereich).split(os.sep)
    if any(fnmatch.fnmatch(teil, muster) for teil in teile for muster in umfeld.schuetzen):
        return "geschützter Ordner"
    if any(inside(hier, pfad) for hier in umfeld.hier):
        return "läuft gerade hier"
    if "locked" in kopie:
        return "gesperrt"
    if not os.path.isdir(kopie["worktree"]):
        return "Ordner fehlt"
    verwaltung = verwaltung_von(kopie["worktree"], umfeld)
    if verwaltung is None:
        return "Verwaltung von git unklar"
    if os.path.exists(os.path.join(verwaltung, "locked")):
        return "gesperrt"
    if any(os.path.exists(os.path.join(verwaltung, name)) for name in VORGAENGE):
        return "Merge, Rebase oder Ähnliches nicht beendet"
    if not umfeld.steht_anderswo(kopie.get("HEAD", "")):
        return "Commit nur hier (in keinem Branch, Tag oder auf GitHub)"
    zuletzt = letzter_eintrag(verwaltung)
    if zuletzt is None:
        return "letzte Benutzung unbekannt"
    if zuletzt > umfeld.grenze:
        return "frisch benutzt"
    if any(inside(normal(andere["worktree"]), pfad) and normal(andere["worktree"]) != pfad for andere in umfeld.alle):
        return "enthält eine andere Arbeitskopie"
    eigene, ignoriert = status(kopie["worktree"])
    if eigene:
        return "geänderte oder unversionierte Dateien"
    if not all(erlaubt(eintrag) for eintrag in ignoriert):
        return "eigene ignorierte Dateien (tmp, Bilder …)"
    for eintrag in ignoriert:
        ordner = eintrag.rstrip("/")
        if ordner.split("/")[-1] in BAUORDNER and benutzt_seit(os.path.join(kopie["worktree"], ordner), umfeld.grenze):
            return "frisch benutzt"
    # Its commits exist nowhere else, and git does not look into ignored folders.
    for eintrag in ignoriert:
        if eintrag.endswith("/") and eigenes_repository(os.path.join(kopie["worktree"], eintrag.rstrip("/"))):
            return "eigenes Git-Repository in einem Bauordner"
    return None


def pruefe(kopie, umfeld):
    try:
        return check(kopie, umfeld)
    except GitFehler as fehler:
        return f"nicht prüfbar ({fehler})"
    except OSError:
        return "nicht prüfbar (Dateifehler)"


def liste(umfeld):
    """(finished copies, Counter of the reasons why the others stay)."""
    umfeld.liste_erreichbar()
    kopien = umfeld.alle[1:]
    with ThreadPoolExecutor(FAEDEN) as faeden:
        gruende = list(faeden.map(lambda kopie: pruefe(kopie, umfeld), kopien))
    fertig = [kopie for kopie, grund in zip(kopien, gruende) if grund is None]
    # Errors differ in their text; count them as one reason.
    bleiben = Counter(g.split(" (git ")[0] if g.startswith("nicht prüfbar") else g for g in gruende if g)
    return fertig, bleiben


def groesse(pfad):
    """Bytes of the files below pfad, links not followed; what cannot be read counts as nothing."""
    summe = 0
    try:
        for _, angaben, verknuepft, ordner in baum(pfad):
            if not ordner and not verknuepft:
                summe += angaben.st_size
    except OSError:
        pass
    return summe


def vor_dem_entfernen(pfad, umfeld_neu):
    """Checks a copy again with a fresh look at everything. Returns (copy, None) or (None, reason).
    The walk through the whole tree comes first, so that the other checks are as close to removing as they can."""
    treffer = [k for k in umfeld_neu.alle if normal(k["worktree"]) == normal(pfad)]
    if len(treffer) != 1:
        return None, "nicht mehr angemeldet"
    # Removing must never leave the copy through a link. A missing folder is for the checks to report.
    if os.path.isdir(pfad):
        if ist_verknuepfung(pfad):
            return None, "ist eine Verknüpfung"
        try:
            if any(verknuepft for _, _, verknuepft, _ in baum(pfad)):
                return None, "enthält eine Verknüpfung"
        except OSError:
            return None, "nicht prüfbar (Dateifehler)"
    grund = pruefe(treffer[0], umfeld_neu)
    return (None, grund) if grund else (treffer[0], None)


def letzter_blick(pfad, branch, head):
    """The last question right before removing: has the copy changed since its check? The reason, or None.
    git worktree remove sees neither ignored files nor a commit that is on no branch."""
    try:
        eigene, ignoriert = status(pfad)
        stand = git(pfad, "rev-parse", "HEAD", "--symbolic-full-name", "HEAD")[0].split()
    except GitFehler as ausnahme:
        return f"nicht prüfbar ({ausnahme})"
    if eigene or not all(erlaubt(eintrag) for eintrag in ignoriert):
        return "während der Prüfung geändert (Dateien)"
    # The second word is 'HEAD' for a copy without a branch.
    if stand != [head, "HEAD" if branch == "-" else branch]:
        return "während der Prüfung geändert (Branch oder Commit)"
    return None


def reste(pfad, haupt):
    """What a removal that broke off has left of a copy, in words."""
    if not os.path.lexists(pfad):
        da = "der Ordner ist weg"
    else:
        try:
            namen = sorted(os.listdir(pfad))
            dateien = sum(1 for _, _, _, ordner in baum(pfad) if not ordner)
            oben = ", ".join(namen[:8]) + (" …" if len(namen) > 8 else "")
            da = f"noch da: {dateien} Dateien, oben im Ordner: {oben}" if namen else "der Ordner ist noch da und leer"
        except OSError:
            da = "der Ordner ist noch da, aber nicht lesbar"
    try:
        angemeldet = any(normal(kopie["worktree"]) == normal(pfad) for kopie in worktrees(haupt))
        bei_git = "bei git noch angemeldet" if angemeldet else "bei git nicht mehr angemeldet"
    except GitFehler:
        bei_git = "Anmeldung bei git unbekannt"
    return f"{da} ({bei_git})"


def nummer(text):
    """The number of a list, from its content; the same as Get-ListNumber in tools/loesch-sperre.lib.ps1."""
    return str(int(hashlib.sha256(text.encode("utf-8")).hexdigest()[:12], 16) % 90_000_000 + 10_000_000)


def listenpfad(haupt, zahl):
    return os.path.join(haupt, *LISTEN, zahl + ".txt")


def relativ(pfad, haupt):
    return os.path.relpath(pfad, haupt).replace(os.sep, "/")


def schreibe_liste(umfeld, fertig, alter_stunden, schuetzen):
    """Writes the list of the finished copies with what it was made with; returns its number."""
    zeilen = sorted("\t".join((relativ(k["worktree"], umfeld.haupt), k.get("branch", "-"), k["HEAD"])) for k in fertig)
    text = "\n".join([f"alter\t{alter_stunden:g}", *(f"schuetzen\t{m}" for m in schuetzen), *zeilen]) + "\n"
    zahl = nummer(text)
    pfad = listenpfad(umfeld.haupt, zahl)
    os.makedirs(os.path.dirname(pfad), exist_ok=True)
    with open(pfad, "wb") as datei:
        datei.write(text.encode("utf-8"))
    return zahl


class Abbruch(Exception):
    """Nothing is removed."""


def lies_liste(haupt, zahl):
    """(age in hours, extra protected patterns, entries) of list zahl; only if its content still gives that number."""
    try:
        with open(listenpfad(haupt, zahl), "rb") as datei:
            text = datei.read().decode("utf-8")
    except (OSError, UnicodeError) as fehler:
        raise Abbruch(f"Es gibt keine Liste {zahl}. Erst auflisten.") from fehler
    if nummer(text) != zahl:
        raise Abbruch(f"Die Liste {zahl} wurde nach dem Schreiben geändert.")
    felder = [zeile.split("\t") for zeile in text.split("\n") if zeile]
    alter = float(felder[0][1])
    if not alter >= 1:
        raise Abbruch("Die Liste nennt ein Alter unter einer Stunde.")
    schuetzen = [f[1] for f in felder[1:] if f[0] == "schuetzen"]
    return alter, schuetzen, [tuple(f) for f in felder[1:] if len(f) == 3]


def verbrauche_freigabe(haupt, zahl):
    """Asks the gate; it accepts a release of the human once. Raises Abbruch unless the answer is clearly yes."""
    powershell = os.path.join(os.environ.get("SystemRoot", r"C:\Windows"), "System32", "WindowsPowerShell", "v1.0",
                              "powershell.exe")
    befehl = [powershell, "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", SPERRE, "-Nummer", zahl,
              "-Repository", haupt]
    try:
        lauf = subprocess.run(befehl, capture_output=True, timeout=600)
    except (OSError, subprocess.TimeoutExpired) as fehler:
        raise Abbruch(f"Die Freigabe ist nicht prüfbar ({type(fehler).__name__}).") from fehler
    antwort = lauf.stdout.decode("utf-8", "replace").strip()
    # Exit code 0 alone is not enough: a script that broke off can have it too.
    if lauf.returncode != 0 or f"Loesch-Sperre: {zahl} ist frei." not in antwort.splitlines():
        raise Abbruch(antwort[:400] or "Die Freigabe ist nicht prüfbar (keine Antwort).")


def entferne(repo, zahl, schuetzen, protokoll, melde=print):
    """Removes the copies of list zahl one by one, after the gate accepted the release of the human for it, and stops
    at the first removal that breaks off. Returns (removed paths, failed count, entries of the list).
    This is the only place that removes."""
    haupt = worktrees(repo)[0]["worktree"]
    alter_stunden, gelistet, eintraege = lies_liste(haupt, zahl)
    os.makedirs(os.path.dirname(os.path.abspath(protokoll)), exist_ok=True)
    weg, fehler = [], 0
    with open(protokoll, "a", encoding="utf-8", newline="\n") as datei:

        def notiere(*felder):
            datei.write("\t".join((datetime.datetime.now().isoformat(timespec="seconds"), *felder)) + "\n")
            datei.flush()

        verbrauche_freigabe(haupt, zahl)
        notiere("freigabe", zahl, f"{len(eintraege)} Kopien")
        for stelle, (ordner, branch, head) in enumerate(eintraege):
            pfad = os.path.join(haupt, *ordner.split("/"))
            try:
                umfeld = Umfeld(repo, alter_stunden, [*gelistet, *schuetzen])
                kopie, grund = vor_dem_entfernen(pfad, umfeld)
            except GitFehler as ausnahme:
                kopie, grund = None, f"nicht prüfbar ({ausnahme})"
            if not grund and (kopie.get("branch", "-"), kopie["HEAD"]) != (branch, head):
                grund = "seit der Liste geändert (Branch oder Commit)"
            # Nothing that takes time may come between this look and the removal.
            grund = grund or letzter_blick(kopie["worktree"], branch, head)
            if grund:
                notiere("bleibt", ordner, grund)
                melde(f"bleibt    {ordner}  {grund}")
                continue
            notiere("beginnt", ordner, branch, head)
            try:
                git(umfeld.haupt, "worktree", "remove", kopie["worktree"], timeout=900)
            except GitFehler as ausnahme:
                fehler += 1
                geblieben = reste(pfad, haupt)
                offen = len(eintraege) - stelle - 1
                notiere("FEHLER", ordner, " ".join(str(ausnahme).split()), geblieben)
                notiere("abgebrochen", zahl, f"{offen} Kopien nicht angefasst")
                melde(f"Fehler    {ordner}  {ausnahme}")
                melde(f"          Entfernen abgebrochen, {geblieben}. Der Ordner kann halb gelöscht sein: "
                      "bitte von Hand ansehen.")
                melde(f"          Die übrigen {offen} Kopien der Liste wurden nicht angefasst.")
                break
            notiere("weg", ordner)
            melde(f"entfernt  {ordner}")
            weg.append(ordner)
    return weg, fehler, len(eintraege)


def gb(bytes_):
    return f"{bytes_ / (1 << 30):.1f}".replace(".", ",") + " GB"


def bericht(umfeld, fertig, bleiben, alter_stunden, groessen, nur_zahlen):
    """The lines of the list. With nur_zahlen no name and no path appears."""
    zeilen = [f"Fertige Arbeitskopien: {len(fertig)} (nichts Eigenes, seit {alter_stunden:g} h unbenutzt)"]
    if groessen:
        with ThreadPoolExecutor(FAEDEN) as faeden:
            bytes_je = list(faeden.map(lambda k: groesse(k["worktree"]), fertig))
        zeilen.append(f"Platz der fertigen Arbeitskopien: {gb(sum(bytes_je))}")
    else:
        bytes_je = [None] * len(fertig)
        zeilen.append("Platz der fertigen Arbeitskopien: nicht gemessen (--groessen)")
    if not nur_zahlen:
        for kopie, bytes_ in zip(fertig, bytes_je):
            verwaltung = verwaltung_von(kopie["worktree"], umfeld)
            zuletzt = verwaltung and letzter_eintrag(verwaltung)
            tag = datetime.datetime.fromtimestamp(zuletzt).strftime("%Y-%m-%d %H:%M") if zuletzt else "?"
            platz = f"{gb(bytes_):>9}  " if bytes_ is not None else ""
            ordner = relativ(kopie["worktree"], umfeld.haupt)
            branch = kopie.get("branch", "").replace("refs/heads/", "") or "ohne Branch"
            zeilen.append(f"  {tag}  {platz}{ordner}  {branch}")
    zeilen.append(f"Bleiben stehen: {sum(bleiben.values())}")
    zeilen += [f"  {anzahl:4}  {grund}" for grund, anzahl in bleiben.most_common()]
    try:
        platte = shutil.disk_usage(umfeld.haupt)
        zeilen.append(f"Frei auf dem Laufwerk des Projekts: {gb(platte.free)} von {gb(platte.total)}")
    except OSError:
        zeilen.append("Frei auf dem Laufwerk des Projekts: nicht messbar")
    return zeilen


def aufruf(argumente):
    parser = argparse.ArgumentParser(description="Fertige Arbeitskopien auflisten und auf Wunsch entfernen (#1703).")
    parser.add_argument("--entfernen", metavar="NUMMER", help="Liste NUMMER entfernen, nur mit Freigabe des Menschen")
    parser.add_argument("--alter", type=float, default=ALTER_STUNDEN, help="Stunden unbenutzt (Vorgabe 48)")
    parser.add_argument("--schuetzen", action="append", default=[], help="weiterer geschuetzter Ordnername (Muster)")
    parser.add_argument("--groessen", action="store_true", help="Platz je fertiger Kopie messen")
    parser.add_argument("--nur-zahlen", action="store_true", help="keine Namen und Pfade ausgeben")
    parser.add_argument("--protokoll", help="Protokoll des Entfernens")
    parser.add_argument("--repo", default=os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
    args = parser.parse_args(argumente)
    # 'not >=' also refuses 'nan', which would make every copy look unused.
    if not args.alter >= 1:
        parser.error("--alter muss mindestens 1 sein")
    if args.entfernen is not None and not re.fullmatch("[0-9]{8}", args.entfernen):
        parser.error("--entfernen braucht die achtstellige Nummer einer Liste")
    if any(c in muster for muster in args.schuetzen for c in "\t\r\n"):
        parser.error("--schuetzen: keine Tabulatoren oder Zeilenumbrueche")
    return args


def main(argumente=None):
    args = aufruf(argumente)
    try:
        sys.stdout.reconfigure(errors="replace")
    except AttributeError:
        pass
    try:
        if args.entfernen is None:
            return auflisten(args)
        protokoll = args.protokoll or os.path.join(worktrees(args.repo)[0]["worktree"], "tmp", "arbeitskopien.log")
        melde = (lambda zeile: None) if args.nur_zahlen else (lambda zeile: print(zeile, flush=True))
        weg, fehler, gelistet = entferne(args.repo, args.entfernen, args.schuetzen, protokoll, melde)
    except (GitFehler, Abbruch) as ausnahme:
        print(f"Abbruch, nichts entfernt: {ausnahme}")
        return 2
    print(f"Entfernt: {len(weg)} von {gelistet}, Fehler: {fehler}. Alle Branches sind erhalten.")
    if fehler:
        print("Nach dem Fehler wurde abgebrochen; Einzelheiten stehen im Protokoll.")
    if not args.nur_zahlen:
        print(f"Protokoll: {protokoll}")
    return 1 if fehler else 0


def auflisten(args):
    umfeld = Umfeld(args.repo, args.alter, args.schuetzen)
    fertig, bleiben = liste(umfeld)
    print("\n".join(bericht(umfeld, fertig, bleiben, args.alter, args.groessen, args.nur_zahlen)))
    print("Nichts entfernt.")
    if fertig and not args.nur_zahlen:
        try:
            zahl = schreibe_liste(umfeld, fertig, args.alter, args.schuetzen)
        except OSError as fehler:
            print(f"Keine Liste geschrieben ({type(fehler).__name__}).")
            return 2
        print(f"Liste {zahl} geschrieben. Entfernen gibt nur der Mensch frei, mit einer Nachricht im Chat, "
              f"die nur aus dem Wort Entfernen und der Nummer {zahl} besteht.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
