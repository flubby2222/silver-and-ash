"""Vergleicht Core und Bot-Laeufe zweier Staende: verhaelt sich das Spiel noch genauso? (Issue #1496)

Aufruf, aus dem Repository-Ordner:
  python tools/core_vergleich.py                        origin/main gegen den Arbeitsstand, kurze Modus-Auswahl
  python tools/core_vergleich.py --modi alle            alle Modi des Bots
  python tools/core_vergleich.py --neu <commit>         zwei Commits, ohne Checkout
  python tools/core_vergleich.py --modi furnished --seeds 1..3000 -- --walk 12
                                                        hinter -- stehen eigene Schalter des Bots
  python tools/core_vergleich.py --frage tools/core_vergleich_beispiel.cs -- 1 50
                                                        eigene Einzelfragen an beide Core.dll

Exitcode 0: gleich; 1: Unterschied; 2: Fehler, Absturz oder Abbruch, keine Aussage.
Arbeitsdateien liegen nur unter tmp/vergleich/ des Arbeitsordners, aus dem das Werkzeug aufgerufen wird.
Beschreibung: docs/bot-und-gegenprobe.md, Abschnitt "Alt gegen neu vergleichen".
Pruefung: python tools/core_vergleich.tests.py
"""

import argparse
import ctypes
import json
import os
import re
import shutil
import signal
import stat
import subprocess
import sys
import tarfile
import time
import uuid
from dataclasses import dataclass
from pathlib import Path

GLEICH, UNTERSCHIED, FEHLER = 0, 1, 2
# Der Vergleich laeuft in einem eigenen Prozess (siehe ueberwache). Dessen Codes sind absichtlich keine, die ein
# Beender setzt: Nur sie werden zu "gleich", "Unterschied" und --help; alles andere heisst FEHLER.
INTERN = {40: GLEICH, 41: UNTERSCHIED, 42: 0}
ARBEITER = "CORE_VERGLEICH_ARBEITER"

# Arbeitsordner unter dem Repository, aus dem das Werkzeug aufgerufen wird. tmp/ steht in der .gitignore.
ARBEIT = Path("tmp") / "vergleich"
BERICHT = "bericht.txt"
# Grenzen, damit ein Lauf nie die Platte fuellt.
BERICHT_MAX = 200_000
AUSGABE_MAX = 100_000_000
BERICHT_ZEILEN = 40
KONSOLE_UNTERSCHIEDE = 5
ZEILE_MAX = 200
BAU_ZEITLIMIT = 600

BOT_PROJEKT = "tools/SilverAndAsh.BotRun/SilverAndAsh.BotRun.csproj"
CORE_PROJEKT = "src/SilverAndAsh.Core/SilverAndAsh.Core.csproj"
BALANCE = "assets/balance.json"

# Modus -> (Seeds, Seeds je Prozess). Ein Modus, der hier fehlt, laeuft mit MODUS_SONST.
# Ein kleiner Block gibt eine genaue Seed-Angabe, ein grosser spart Prozess-Starts.
MODI = {
    "fight": ((1, 6), 1),
    "prints": ((1, 200), 25),
    "boss": ((1, 6), 1),
    "death": ((1, 6), 1),
    "knives": ((1, 6), 1),
    "furnished": ((1, 600), 200),
    "hunt": ((1, 24), 6),
    "run": ((1, 2), 1),
    "arena": ((1, 6), 1),
    "slam": ((1, 6), 1),
    "bat": ((1, 6), 1),
    "stuck": ((1, 6), 1),
    "gorm": ((1, 1), 1),
    "seeds": ((1, 200), 50),
}
MODUS_SONST = ((1, 6), 1)
# Diese Modi geben Gemessenes aus (Zeiten, Pausen, grosse Zaehler) und bemerken auch kleine Aenderungen dort, wo sie
# hinkommen. Die uebrigen zaehlen nur Ereignisse oder vergleichen Ebenen. Beleg: docs/bot-und-gegenprobe.md.
FEIN = ("fight", "run", "stuck", "knives", "gorm")
# Ohne --modi: Modus -> eigene Seeds (None: die aus MODI). "fight" nur mit einem Seed (aber jeder Waffe), er ist
# bei weitem der teuerste Modus. Gemessene Zeiten: docs/bot-und-gegenprobe.md.
STANDARD = {"fight": (1, 1), "prints": None, "boss": None, "death": None, "furnished": None, "hunt": None}


class Fehler(Exception):
    """Es gibt keine Aussage: Bau gescheitert, Lauf abgebrochen, falscher Aufruf.

    'einzelheiten' (Zeilen) stehen nur im Bericht, nicht auf der Konsole.
    """

    def __init__(self, meldung, einzelheiten=()):
        super().__init__(meldung)
        self.einzelheiten = list(einzelheiten)


# ---------------------------------------------------------------- Git und Staende

def git(repo, *args, binaer=False):
    ergebnis = subprocess.run(["git", "-C", str(repo), *args], capture_output=True)
    if ergebnis.returncode != 0:
        meldung = ergebnis.stderr.decode("utf-8", "replace").strip()
        raise Fehler(f"git {' '.join(args[:3])} ...: {meldung or ergebnis.returncode}")
    return ergebnis.stdout if binaer else ergebnis.stdout.decode("utf-8", "replace").strip()


def aufloesen(repo, ref):
    return git(repo, "rev-parse", "--verify", "--end-of-options", f"{ref}^{{commit}}")


def gehoert_dazu(pfad):
    """Was Bot und Pruefprogramm von einem Stand brauchen: Core, die Bot-Projekte, Raeume, Level, Modelle und Balancing.

    Die Modelle gehoeren dazu, weil ein Raum mit *.fittings nur mit seinen Modellen in assets/models/ laedt.
    """
    if pfad.startswith(("src/SilverAndAsh.Core/", "assets/rooms/", "assets/levels/", "assets/models/")):
        return True
    teile = pfad.split("/")
    if len(teile) > 2 and teile[0] == "tools" and teile[1].startswith("SilverAndAsh."):
        return True
    if len(teile) == 2 and teile[0] == "assets" and pfad.endswith(".json"):
        return True
    return pfad in ("Directory.Build.props", "global.json", ".editorconfig")


def exportiere_commit(repo, sha, ziel):
    """Der Stand eines Commits als Ordner (git archive), ohne Worktree."""
    namen = git(repo, "ls-tree", "-r", "--name-only", "-z", sha, binaer=True).decode("utf-8").split("\0")
    dateien = [n for n in namen if n and gehoert_dazu(n)]
    if not any(n.startswith("src/SilverAndAsh.Core/") for n in dateien):
        raise Fehler(f"Im Commit {sha[:8]} gibt es kein src/SilverAndAsh.Core.")
    ordner = sorted({"/".join(n.split("/")[:2]) if "/" in n else n for n in dateien})
    ziel.mkdir(parents=True)
    archiv = ziel.parent / f"{ziel.name}.tar"
    git(repo, "archive", "--format=tar", "-o", str(archiv), sha, "--", *ordner)
    with tarfile.open(archiv) as tar:
        tar.extractall(ziel, members=[m for m in tar.getmembers() if m.isfile() and gehoert_dazu(m.name)],
                       filter="data")
    archiv.unlink()


def exportiere_arbeitsstand(repo, ziel):
    """Der Stand auf der Platte (auch ungespeicherte und neue Dateien, ohne ignorierte)."""
    roh = git(repo, "ls-files", "-z", "--cached", "--others", "--exclude-standard", binaer=True)
    kopiert = 0
    for name in roh.decode("utf-8").split("\0"):
        quelle = repo / name
        # Eine geloeschte, noch nicht committete Datei steht im Index, aber nicht auf der Platte.
        if not name or not gehoert_dazu(name) or not quelle.is_file():
            continue
        (ziel / name).parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(quelle, ziel / name)
        kopiert += 1
    if kopiert == 0:
        raise Fehler(f"Unter {repo} liegt kein Stand des Spiels.")


def dateien_unter(wurzel, praefix):
    basis = wurzel / praefix
    if basis.is_file():
        return {praefix: basis.read_bytes().replace(b"\r\n", b"\n")}
    return {
        p.relative_to(wurzel).as_posix(): p.read_bytes().replace(b"\r\n", b"\n")
        for p in basis.rglob("*")
        if p.is_file() and not {"bin", "obj"} & set(p.relative_to(wurzel).parts)
    }


def quellen_unterschiede(alt, neu):
    """Wie viele Dateien je Bereich verschieden sind (vor dem Bauen gezaehlt)."""
    ergebnis = {}
    for name, praefixe in (("Core", ("src/SilverAndAsh.Core",)), ("assets", ("assets",)), ("Bot", ("tools",))):
        a, n = {}, {}
        for praefix in praefixe:
            a.update(dateien_unter(alt, praefix))
            n.update(dateien_unter(neu, praefix))
        ergebnis[name] = sum(1 for schluessel in a.keys() | n.keys() if a.get(schluessel) != n.get(schluessel))
    return ergebnis


# ---------------------------------------------------------------- balance.json aendern

_TOKEN = re.compile(r'//[^\n]*|/\*.*?\*/|"(?:\\.|[^"\\])*"|[{}\[\]:,]|[^\s{}\[\]:,/"]+|\s+', re.S)


def setze_wert(text, schluessel, wert):
    """Ersetzt in JSON mit Kommentaren den Wert zu "a.b.c"; alles andere bleibt Zeichen fuer Zeichen."""
    try:
        json.loads(wert)
    except ValueError:
        raise Fehler(f"--setze {schluessel}: '{wert}' ist kein JSON-Wert.") from None
    ziel = schluessel.split(".")
    pfad, klammern, name, erwartet_wert = [], [], None, False
    for treffer in _TOKEN.finditer(text):
        token = treffer.group()
        if token.isspace() or token.startswith(("//", "/*")):
            continue
        if erwartet_wert:
            erwartet_wert = False
            if pfad + [name] == ziel:
                if token in "{[":
                    raise Fehler(f"--setze {schluessel}: Das ist kein einzelner Wert, sondern ein Block.")
                return text[:treffer.start()] + wert + text[treffer.end():]
        if token in "{[":
            klammern.append(name is not None)
            if name is not None:
                pfad.append(name)
            name = None
        elif token in "}]":
            if klammern and klammern.pop():
                pfad.pop()
            name = None
        elif token == ":":
            erwartet_wert = True
        elif token == ",":
            name = None
        elif token.startswith('"') and name is None:
            name = token[1:-1]
    raise Fehler(f"--setze {schluessel}: Diesen Namen gibt es in {BALANCE} nicht.")


def wende_setze_an(seite, angaben):
    datei = seite / BALANCE
    text = datei.read_bytes().decode("utf-8-sig")
    for angabe in angaben:
        schluessel, trenner, wert = angabe.partition("=")
        if not trenner or not schluessel or not wert:
            raise Fehler(f"--setze erwartet name=wert, nicht '{angabe}'.")
        text = setze_wert(text, schluessel.strip(), wert.strip())
    datei.write_bytes(text.encode("utf-8"))


# ---------------------------------------------------------------- Prozesse und Arbeitsordner

class Prozessgruppe:
    """Alle Kindprozesse (auch ihre Kinder) enden, sobald dieses Werkzeug endet - auch wenn es hart beendet wird.

    Unter Windows ueber ein Job-Objekt. Sonst bleibt nur das Beenden der eigenen Kinder.
    """

    def __init__(self):
        self.job = None
        self.kinder = []
        if os.name != "nt":
            return
        from ctypes import wintypes

        class Grenzen(ctypes.Structure):
            _fields_ = [("zeit1", ctypes.c_int64), ("zeit2", ctypes.c_int64), ("flags", wintypes.DWORD),
                        ("min", ctypes.c_size_t), ("max", ctypes.c_size_t), ("aktiv", wintypes.DWORD),
                        ("kerne", ctypes.c_size_t), ("prio", wintypes.DWORD), ("klasse", wintypes.DWORD)]

        class Erweitert(ctypes.Structure):
            _fields_ = [("grenzen", Grenzen), ("io", ctypes.c_uint64 * 6), ("speicher", ctypes.c_size_t * 4)]

        k = ctypes.WinDLL("kernel32", use_last_error=True)
        k.CreateJobObjectW.restype = wintypes.HANDLE
        k.CreateJobObjectW.argtypes = [ctypes.c_void_p, wintypes.LPCWSTR]
        k.SetInformationJobObject.argtypes = [wintypes.HANDLE, ctypes.c_int, ctypes.c_void_p, wintypes.DWORD]
        k.AssignProcessToJobObject.argtypes = [wintypes.HANDLE, wintypes.HANDLE]
        k.TerminateJobObject.argtypes = [wintypes.HANDLE, wintypes.UINT]
        self.kernel = k
        self.job = k.CreateJobObjectW(None, None)
        info = Erweitert()
        info.grenzen.flags = 0x2000  # JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE
        if self.job:
            k.SetInformationJobObject(self.job, 9, ctypes.byref(info), ctypes.sizeof(info))

    def starte(self, kommando, **optionen):
        kind = subprocess.Popen(kommando, stdin=subprocess.DEVNULL, **optionen)
        if self.job:
            self.kernel.AssignProcessToJobObject(self.job, int(kind._handle))
        self.kinder.append(kind)
        return kind

    def beende_alle(self):
        if self.job:
            self.kernel.TerminateJobObject(self.job, 1)
        for kind in self.kinder:
            if kind.poll() is None:
                kind.kill()
        for kind in self.kinder:
            try:
                kind.wait(timeout=10)
            except subprocess.TimeoutExpired:
                pass


def _sperre(datei):
    """Die geoeffnete, gesperrte Datei, oder None, wenn ein anderer Lauf sie haelt."""
    try:
        griff = os.open(datei, os.O_RDWR | os.O_CREAT)
    except OSError:
        return None
    try:
        if os.name == "nt":
            import msvcrt
            msvcrt.locking(griff, msvcrt.LK_NBLCK, 1)
        else:
            import fcntl
            fcntl.flock(griff, fcntl.LOCK_EX | fcntl.LOCK_NB)
    except OSError:
        os.close(griff)
        return None
    return griff


def _loesche(ordner):
    def schreibschutz_weg(funktion, pfad, _):
        os.chmod(pfad, stat.S_IWRITE)
        funktion(pfad)

    # Ein gerade beendeter Prozess (oder der Virenscanner) haelt eine Datei noch kurz fest.
    for versuch in range(20):
        if not ordner.exists():
            return True
        try:
            shutil.rmtree(ordner, onexc=schreibschutz_weg)
        except OSError:
            time.sleep(0.25 * min(versuch + 1, 4))
    return not ordner.exists()


def _entferne_sperrdatei(datei):
    try:
        datei.unlink(missing_ok=True)
    except OSError:
        pass  # ein zweiter Aufruf prueft sie gerade; der naechste Lauf raeumt sie weg


class Arbeitsordner:
    """tmp/vergleich/lauf-xxxx mit einer Sperrdatei daneben.

    Die Sperre haelt, solange der Lauf lebt. Liegt eine Sperrdatei ohne Sperre da, wurde ein frueherer Lauf hart
    beendet: Sein Ordner wird entfernt. Ohne Sperrdatei wird nie etwas geloescht.
    """

    def __init__(self, repo):
        self.basis = repo / ARBEIT
        self.pfad = None
        self.griff = None

    def __enter__(self):
        self.basis.mkdir(parents=True, exist_ok=True)
        self.raeume_reste_auf()
        while self.griff is None:
            name = f"lauf-{uuid.uuid4().hex[:6]}"
            self.sperrdatei = self.basis / f"{name}.lock"
            self.griff = _sperre(self.sperrdatei)
        self.pfad = self.basis / name
        self.pfad.mkdir()
        return self.pfad

    def __exit__(self, *_):
        if _loesche(self.pfad):
            os.close(self.griff)
            _entferne_sperrdatei(self.sperrdatei)
        else:
            os.close(self.griff)
            print(f"Hinweis: {self.pfad} liess sich nicht entfernen; der naechste Lauf versucht es wieder.")

    def raeume_reste_auf(self):
        for sperrdatei in self.basis.glob("lauf-*.lock"):
            griff = _sperre(sperrdatei)
            if griff is None:
                continue
            weg = _loesche(sperrdatei.with_suffix(""))
            os.close(griff)
            if weg:
                _entferne_sperrdatei(sperrdatei)
                print(f"Reste eines abgebrochenen Laufs entfernt: {sperrdatei.stem}")


def umgebung(arbeit, **zusatz):
    """TEMP zeigt in den Arbeitsordner: nichts landet auf C:."""
    temp = arbeit / "temp"
    temp.mkdir(exist_ok=True)
    return {**os.environ, "TMP": str(temp), "TEMP": str(temp), "TMPDIR": str(temp), "DOTNET_NOLOGO": "1",
            "UseSharedCompilation": "false", "MSBUILDDISABLENODEREUSE": "1",
            "DOTNET_CLI_TELEMETRY_OPTOUT": "1", "DOTNET_CLI_UI_LANGUAGE": "en", **zusatz}


# ---------------------------------------------------------------- Bauen

def baue(gruppe, arbeit, seite, projekt, ziel, name):
    """dotnet build in Release; ein Fehler nennt die ersten Fehlerzeilen."""
    protokoll = arbeit / f"bau-{name}.txt"
    kommando = ["dotnet", "build", str(seite / projekt), "-c", "Release", "-o", str(ziel), "-m:2",
                "--disable-build-servers", "-v", "q"]
    fuehre_bau_aus(gruppe, arbeit, kommando, seite, protokoll, name)


def fuehre_bau_aus(gruppe, arbeit, kommando, ordner, protokoll, name):
    with open(protokoll, "wb") as ausgabe:
        kind = gruppe.starte(kommando, cwd=ordner, stdout=ausgabe, stderr=subprocess.STDOUT, env=umgebung(arbeit))
        try:
            code = kind.wait(timeout=BAU_ZEITLIMIT)
        except subprocess.TimeoutExpired:
            gruppe.beende_alle()
            raise Fehler(f"Bau {name}: nach {BAU_ZEITLIMIT} s nicht fertig.") from None
    if code != 0:
        zeilen = protokoll.read_text("utf-8", "replace").splitlines()
        fehler = list(dict.fromkeys(z.strip() for z in zeilen if ": error" in z)) or zeilen[-10:]
        kurz = [kuerze(z.replace(str(ordner) + os.sep, ""), 0, 300) for z in fehler[:5]]
        raise Fehler("\n".join([f"Bau {name} gescheitert (Exitcode {code}):", *kurz]), [*fehler[:100], "", *zeilen[-50:]])


# ---------------------------------------------------------------- Laeufe

@dataclass(frozen=True)
class Auftrag:
    name: str
    modus: str
    von: int
    bis: int

    @property
    def seeds(self):
        return self.bis - self.von + 1


def seed_bereich(text):
    treffer = re.fullmatch(r"(\d+)(?:(?:\.\.|-)(\d+))?", text)
    if not treffer:
        raise Fehler(f"--seeds erwartet 7 oder 1..6, nicht '{text}'.")
    von, bis = int(treffer[1]), int(treffer[2] or treffer[1])
    if bis < von or bis - von >= 100_000:
        raise Fehler(f"--seeds {text}: leerer oder viel zu grosser Bereich.")
    return von, bis


def plane_auftraege(modi, seeds=None, eigene=None):
    auftraege = []
    for modus in modi:
        if not re.fullmatch(r"[a-z]+", modus) or modus == "all":
            raise Fehler(f"Unbekannter Modus '{modus}' (mehrere mit Komma, alle mit 'alle').")
        standard, block = MODI.get(modus, MODUS_SONST)
        von, bis = seeds or (eigene or {}).get(modus) or standard
        for start in range(von, bis + 1, block):
            ende = min(start + block - 1, bis)
            name = f"{modus} seed {start}" if start == ende else f"{modus} seeds {start}..{ende}"
            auftraege.append(Auftrag(name, modus, start, ende))
    return auftraege


BOT_MODI = Path(BOT_PROJEKT).parent / "BotModes.cs"


def genannte_modi(text):
    return re.findall(r'new\("([a-z]+)",', text)


def bot_modi(ordner):
    """Die Modi, die der Bot unter 'ordner' laut BotModes.cs kennt; leer, wenn die Datei fehlt."""
    datei = ordner / BOT_MODI
    return genannte_modi(datei.read_text("utf-8-sig")) if datei.is_file() else []


def alle_modi(repo, sha=None):
    """Die Tabelle MODI und dazu jeder Modus, den der neue Stand (Commit 'sha', sonst die Platte) sonst noch nennt."""
    if sha is None:
        genannt = bot_modi(repo)
    else:
        pfad = BOT_MODI.as_posix()
        genannt = genannte_modi(git(repo, "show", f"{sha}:{pfad}")) if git(repo, "ls-tree", sha, "--", pfad) else []
    return [*MODI, *(m for m in genannt if m not in MODI)]


def pruefe_modi(seiten, auftraege):
    """Vor dem Bauen: Kennt jeder Bot jeden gewaehlten Modus? Sonst scheiterte erst sein Lauf, womoeglich spaet."""
    for name, seite in seiten.items():
        kennt = bot_modi(seite)
        fehlt = [m for m in dict.fromkeys(a.modus for a in auftraege) if kennt and m not in kennt]
        if fehlt:
            raise Fehler(f"Der Bot des Stands '{name}' kennt den Modus {', '.join(fehlt)} nicht "
                         f"(er kennt: {', '.join(kennt)}).")


def bot_kommando(seite, auftrag, waffe, zusatz=()):
    kommando = ["dotnet", str(seite.parent / f"{seite.name}-bin" / "SilverAndAsh.BotRun.dll"), auftrag.modus,
                "--seeds", f"{auftrag.von}..{auftrag.bis}", "--repo", str(seite)]
    if waffe and auftrag.modus == "fight":
        kommando += ["--weapon", waffe]
    return [*kommando, *zusatz]


@dataclass
class Lauf:
    seite: str
    auftrag: str
    kommando: list
    ordner: Path
    ausgabe: Path
    codes: tuple  # Exitcodes, die ein Ergebnis sind
    marke: str | None  # Zeilenanfang, ohne den der Lauf nicht zu Ende kam
    code: int = -1
    dauer: float = 0.0


def fuehre_aus(gruppe, arbeit, laeufe, prozesse, zeitlimit):
    """Startet die Laeufe, hoechstens 'prozesse' zugleich. Der erste Fehler bricht alle ab."""
    wartend, offen = list(laeufe), {}
    env = {lauf.seite: umgebung(arbeit, VERGLEICH_SEITE=lauf.seite) for lauf in laeufe}
    while wartend or offen:
        while wartend and len(offen) < prozesse:
            lauf = wartend.pop(0)
            aus = open(lauf.ausgabe, "wb")
            fehler = open(lauf.ausgabe.with_suffix(".err"), "wb")
            kind = gruppe.starte(lauf.kommando, cwd=lauf.ordner, stdout=aus, stderr=fehler, env=env[lauf.seite])
            aus.close()
            fehler.close()
            offen[kind] = (lauf, time.monotonic())
        time.sleep(0.05)
        for kind, (lauf, start) in list(offen.items()):
            if any(d.stat().st_size > AUSGABE_MAX for d in (lauf.ausgabe, lauf.ausgabe.with_suffix(".err"))):
                raise Fehler(f"{lauf.auftrag} ({lauf.seite}): Ausgabe ueber {AUSGABE_MAX // 1_000_000} MB.")
            if kind.poll() is None:
                if time.monotonic() - start > zeitlimit:
                    raise Fehler(f"{lauf.auftrag} ({lauf.seite}): nach {zeitlimit} s nicht fertig (--zeitlimit).")
                continue
            del offen[kind]
            lauf.code = kind.returncode
            lauf.dauer = time.monotonic() - start
            pruefe_lauf(lauf)


# So meldet der Bot eine Ausnahme aus dem Spiel: Er faengt sie, der Rest des Szenarios ist aber nie gespielt worden.
AUSNAHME = re.compile(r"^FINDING \[[^\]]+\] .*\bthrew \w*Exception: ")


def pruefe_lauf(lauf):
    """Ein Lauf, der nicht bis zum Ende kam, darf nie als Ergebnis gelten."""
    text = lauf.ausgabe.read_text("utf-8", "replace")
    ausnahmen = [z for z in text.splitlines() if AUSNAHME.match(z)] if lauf.marke else []
    if ausnahmen:
        raise Fehler("\n".join([f"{lauf.auftrag} ({lauf.seite}): Das Spiel hat im Lauf eine Ausnahme geworfen.",
                                *(kuerze(z, 0, 300) for z in ausnahmen[:5])]), ausnahmen[:50])
    if lauf.code in lauf.codes and text.strip() and (lauf.marke is None or re.search(f"(?m)^{lauf.marke}", text)):
        return
    fehler = lauf.ausgabe.with_suffix(".err").read_text("utf-8", "replace")
    schluss = [kuerze(z.strip(), 0, 300) for z in (fehler.strip() or text.strip()).splitlines() if z.strip()][:5]
    grund = f"Exitcode {lauf.code}" if lauf.code not in lauf.codes else "keine vollstaendige Ausgabe"
    raise Fehler("\n".join([f"{lauf.auftrag} ({lauf.seite}): {grund}.", *schluss]),
                 [*fehler.splitlines()[-50:], "", *text.splitlines()[-50:]])


# ---------------------------------------------------------------- Vergleichen

@dataclass
class Abweichung:
    auftrag: str
    anzahl: int
    zeilen: list  # (Zeilennummer, alt, neu), hoechstens BERICHT_ZEILEN


def zeilen_von(lauf):
    """Die Ausgabe eines Laufs, ohne das, was sich nur aus dem Ordner des Stands ergibt."""
    ordner = (str(lauf.ordner), lauf.ordner.as_posix())
    for datei, praefix in ((lauf.ausgabe, ""), (lauf.ausgabe.with_suffix(".err"), "stderr: ")):
        with open(datei, encoding="utf-8", errors="replace", newline="\n") as quelle:
            for zeile in quelle:
                zeile = zeile.rstrip("\r\n")
                for pfad in ordner:
                    zeile = zeile.replace(pfad, "<stand>")
                yield praefix + zeile
    yield f"Exitcode {lauf.code}"


def vergleiche(alt, neu):
    from itertools import zip_longest

    anzahl, zeilen = 0, []
    for nummer, (a, n) in enumerate(zip_longest(zeilen_von(alt), zeilen_von(neu), fillvalue="<fehlt>"), 1):
        if a != n:
            anzahl += 1
            if len(zeilen) < BERICHT_ZEILEN:
                zeilen.append((nummer, a, n))
    return Abweichung(alt.auftrag, anzahl, zeilen) if anzahl else None


def stelle(auftrag, zeile):
    """Die Zeile eines Bot-Modus mit mehreren Seeds (prints) nennt ihren Seed selbst."""
    treffer = re.match(r"\s*(prints): \w+\s+(\d{6}) ", zeile)
    return f"{treffer[1]} seed {int(treffer[2])}" if treffer else auftrag


def kuerze(zeile, spalte=0, breite=ZEILE_MAX):
    """Ein Ausschnitt, in dem die Stelle 'spalte' sichtbar ist."""
    if len(zeile) <= breite:
        return zeile
    start = max(0, min(spalte - breite // 3, len(zeile) - breite))
    return ("..." if start else "") + zeile[start:start + breite] + ("..." if start + breite < len(zeile) else "")


def beschreibe(abweichung):
    nummer, alt, neu = abweichung.zeilen[0]
    spalte = len(os.path.commonprefix([alt, neu]))
    weitere = f" ({abweichung.anzahl} Zeilen verschieden)" if abweichung.anzahl > 1 else ""
    return [f"  {stelle(abweichung.auftrag, alt if alt != '<fehlt>' else neu)}, Zeile {nummer}{weitere}:",
            f"    alt: {kuerze(alt, spalte)}", f"    neu: {kuerze(neu, spalte)}"]


def schreibe_bericht(datei, kopf, abweichungen):
    zeilen = list(kopf)
    for abweichung in abweichungen:
        zeilen.append("")
        zeilen.append(f"== {abweichung.auftrag}: {abweichung.anzahl} Zeile(n) verschieden")
        for nummer, alt, neu in abweichung.zeilen:
            spalte = len(os.path.commonprefix([alt, neu]))
            zeilen += [f"Zeile {nummer}", f"  alt: {kuerze(alt, spalte, 1000)}", f"  neu: {kuerze(neu, spalte, 1000)}"]
        if abweichung.anzahl > len(abweichung.zeilen):
            zeilen.append(f"... {abweichung.anzahl - len(abweichung.zeilen)} weitere")
    inhalt = ("\n".join(zeilen) + "\n").encode("utf-8")
    if len(inhalt) > BERICHT_MAX:
        inhalt = inhalt[:BERICHT_MAX].rsplit(b"\n", 1)[0] + b"\n... gekuerzt\n"
    datei.parent.mkdir(parents=True, exist_ok=True)
    datei.write_bytes(inhalt)


# ---------------------------------------------------------------- Ablauf

PRUEF_PROJEKT = """<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <!-- Unter diesem Namen darf das Programm auch lesen, was Core fuer sich behaelt (internal). -->
    <AssemblyName>SilverAndAsh.Core.Tests</AssemblyName>
    <TreatWarningsAsErrors>false</TreatWarningsAsErrors>
    <EnforceCodeStyleInBuild>false</EnforceCodeStyleInBuild>
  </PropertyGroup>
  <ItemGroup>
    <Reference Include="SilverAndAsh.Core">
      <HintPath>{dll}</HintPath>
    </Reference>
  </ItemGroup>
</Project>
"""


def baue_frage(gruppe, arbeit, seite, programm, name):
    """Core dieses Stands bauen, dann das Pruefprogramm gegen genau diese Core.dll."""
    core = seite.parent / f"{seite.name}-core"
    baue(gruppe, arbeit, seite, CORE_PROJEKT, core, f"{name} (Core)")
    projekt = seite / "vergleich-frage"
    projekt.mkdir()
    wurzel = programm if programm.is_dir() else programm.parent
    for quelle in sorted(programm.rglob("*.cs")) if programm.is_dir() else [programm]:
        ziel_datei = projekt / quelle.relative_to(wurzel)
        if not {"bin", "obj"} & set(quelle.relative_to(wurzel).parts):
            ziel_datei.parent.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(quelle, ziel_datei)
    (projekt / "Frage.csproj").write_text(PRUEF_PROJEKT.format(dll=core / "SilverAndAsh.Core.dll"), "utf-8")
    baue(gruppe, arbeit, seite, "vergleich-frage/Frage.csproj", seite.parent / f"{seite.name}-bin",
         f"{name} (Pruefprogramm)")


def baue_bot(gruppe, arbeit, seite, name):
    baue(gruppe, arbeit, seite, BOT_PROJEKT, seite.parent / f"{seite.name}-bin", name)


def angaben(argv):
    p = argparse.ArgumentParser(prog="core_vergleich.py", allow_abbrev=False,
                                description="Core und Bot-Laeufe zweier Staende vergleichen (Issue #1496).",
                                epilog="Exitcode 0: gleich; 1: Unterschied; 2: Fehler, keine Aussage. "
                                       "Argumente hinter -- gehen an das Pruefprogramm (--frage), sonst an den Bot.")
    p.add_argument("--alt", default="origin/main", help="Commit oder Branch; 'merge-base' nimmt den gemeinsamen Stand "
                                                        "mit origin/main (Standard: origin/main)")
    p.add_argument("--neu", help="Commit oder Branch (Standard: der Arbeitsstand auf der Platte)")
    p.add_argument("--repo", help="Ordner mit dem Arbeitsstand (Standard: der aktuelle)")
    p.add_argument("--modi", help=f"Bot-Modi mit Komma oder 'alle' (Standard: {','.join(STANDARD)}; fight nur mit Seed 1)")
    p.add_argument("--seeds", help="Seeds fuer alle Modi, z. B. 1..20 (Standard je Modus)")
    p.add_argument("--waffe", help="nur diese Waffe im Modus fight (Standard: alle)")
    p.add_argument("--prozesse", type=int, default=min(2, os.cpu_count() or 1),
                   help="Laeufe nebeneinander (Standard: 2)")
    p.add_argument("--bot", choices=("eigen", "alt", "neu"), default="eigen",
                   help="eigen: jeder Stand mit seinem Bot; alt/neu: beide mit dem Bot dieses Stands")
    p.add_argument("--setze", action="append", default=[], metavar="name=wert",
                   help="Wert in balance.json nur im neuen Stand (in der Kopie) aendern, z. B. ghoul.speed=4")
    p.add_argument("--frage", metavar="PROGRAMM", help="C#-Datei oder Ordner: Einzelfragen an beide Core.dll")
    p.add_argument("--bericht", help=f"Datei fuer die Einzelheiten (Standard: {ARBEIT.as_posix()}/{BERICHT})")
    p.add_argument("--zeitlimit", type=int, default=900, help="Sekunden je Lauf (Standard: 900)")
    rest = []
    if "--" in argv:
        rest = argv[argv.index("--") + 1:]
        argv = argv[:argv.index("--")]
    a = p.parse_args(argv)
    a.rest = rest
    return a


def aufrufender_ordner(repo):
    """Der Arbeitsordner (Worktree), aus dem das Werkzeug aufgerufen wurde; ausserhalb eines Repositorys: 'repo'."""
    try:
        return Path(git(".", "rev-parse", "--show-toplevel")).resolve()
    except Fehler:
        return repo


def vergleich(a):
    repo = Path(git(a.repo or ".", "rev-parse", "--show-toplevel")).resolve()
    if a.prozesse < 1 or a.zeitlimit < 1:
        raise Fehler("--prozesse und --zeitlimit muessen mindestens 1 sein.")
    if not a.frage and any(x in ("--seeds", "--repo") for x in a.rest):
        raise Fehler("--seeds und --repo stehen vor --, nicht dahinter: Das Werkzeug setzt sie selbst je Lauf.")
    programm = Path(a.frage).resolve() if a.frage else None
    if programm and not (programm.is_file() or (programm.is_dir() and any(programm.rglob("*.cs")))):
        raise Fehler(f"--frage: keine C#-Datei unter {a.frage}.")
    if programm and (a.modi or a.seeds or a.waffe or a.bot != "eigen"):
        raise Fehler("--modi, --seeds, --waffe und --bot gelten fuer Bot-Laeufe, nicht fuer --frage.")
    neu_sha = aufloesen(repo, a.neu) if a.neu else None
    modi = alle_modi(repo, neu_sha) if a.modi == "alle" else [m for m in (a.modi or ",".join(STANDARD)).split(",") if m]
    if a.waffe and "fight" not in modi:
        raise Fehler("--waffe gilt nur fuer den Modus fight, der nicht in --modi steht.")
    seeds = seed_bereich(a.seeds) if a.seeds else None
    auftraege = [] if programm else plane_auftraege(modi, seeds, None if a.modi else STANDARD)
    if not programm and not auftraege:
        raise Fehler("Keine Laeufe: --modi ist leer.")

    stand_neu = neu_sha or aufloesen(repo, "HEAD")
    if a.alt == "merge-base":
        alt_sha = git(repo, "merge-base", "origin/main", stand_neu)
    else:
        alt_sha = aufloesen(repo, a.alt)
    neu_name = f"{a.neu} ({neu_sha[:8]})" if a.neu else f"Arbeitsstand ({stand_neu[:8]} und was auf der Platte liegt)"
    kopf = [f"alt: {a.alt} ({alt_sha[:8]})", f"neu: {neu_name}"]
    if a.setze:
        kopf.append(f"nur im neuen Stand gesetzt: {', '.join(a.setze)}")
    print("\n".join(kopf))
    voraus = int(git(repo, "rev-list", "--count", f"{stand_neu}..{alt_sha}"))
    if voraus:  # schon vor dem Bauen: Wer das nicht will, bricht jetzt ab statt nach Minuten.
        print(f"Hinweis: '{a.alt}' hat {voraus} Commit(s), die der neue Stand nicht hat (--alt merge-base).")

    ort = aufrufender_ordner(repo)
    bericht = Path(a.bericht).resolve() if a.bericht else ort / ARBEIT / BERICHT
    bericht.unlink(missing_ok=True)
    gruppe = Prozessgruppe()
    with Arbeitsordner(ort) as arbeit:
        try:
            return _vergleich_in(a, repo, arbeit, gruppe, alt_sha, neu_sha, programm, auftraege, kopf, voraus, bericht)
        except Fehler as fehler:
            schreibe_bericht(bericht, [*kopf, "", "FEHLER, keine Aussage", str(fehler), "", *fehler.einzelheiten], [])
            if fehler.einzelheiten:
                print(f"Einzelheiten: {bericht}")
            raise
        finally:
            # Erst wenn kein Kind mehr lebt, laesst sich der Ordner entfernen.
            gruppe.beende_alle()


def _vergleich_in(a, repo, arbeit, gruppe, alt_sha, neu_sha, programm, auftraege, kopf, voraus, bericht):
    seiten = {"alt": arbeit / "alt", "neu": arbeit / "neu"}
    exportiere_commit(repo, alt_sha, seiten["alt"])
    if neu_sha:
        exportiere_commit(repo, neu_sha, seiten["neu"])
    else:
        exportiere_arbeitsstand(repo, seiten["neu"])
    if a.setze:
        wende_setze_an(seiten["neu"], a.setze)
    zahlen = quellen_unterschiede(seiten["alt"], seiten["neu"])
    print("verschiedene Dateien: " + ", ".join(f"{k} {v}" for k, v in zahlen.items()))
    if not any(zahlen.values()):
        print("Hinweis: Core, assets und Bot sind in beiden Staenden identisch - verglichen wird derselbe Code.")
    if zahlen["Bot"] and a.bot == "eigen" and not programm:
        print("Hinweis: Auch der Bot ist verschieden; Unterschiede koennen von ihm kommen (--bot alt oder neu).")
    if a.bot != "eigen":
        quelle, ziel = (seiten["alt"], seiten["neu"]) if a.bot == "alt" else (seiten["neu"], seiten["alt"])
        bot = Path(BOT_PROJEKT).parent
        shutil.rmtree(ziel / bot, ignore_errors=True)
        shutil.copytree(quelle / bot, ziel / bot)
    if not programm:
        pruefe_modi(seiten, auftraege)

    start = time.monotonic()
    for name, seite in seiten.items():
        if programm:
            baue_frage(gruppe, arbeit, seite, programm, name)
        else:
            baue_bot(gruppe, arbeit, seite, name)
    print(f"gebaut in {time.monotonic() - start:.0f} s")

    aus = arbeit / "aus"
    aus.mkdir()
    paare = []
    if programm:
        namen = [("frage", None)]
    else:
        namen = [(auftrag.name, auftrag) for auftrag in auftraege]
    for nummer, (name, auftrag) in enumerate(namen):
        paar = []
        for seitenname, seite in seiten.items():
            if programm:
                kommando = ["dotnet", str(seite.parent / f"{seite.name}-bin" / "SilverAndAsh.Core.Tests.dll"), *a.rest]
                codes, marke = (0,), None
            else:
                kommando = bot_kommando(seite, auftrag, a.waffe, a.rest)
                codes, marke = (0, 1), "SUMMARY mode "
            paar.append(Lauf(seitenname, name, kommando, seite, aus / f"{seitenname}-{nummer:04d}.txt", codes, marke))
        paare.append(paar)

    start = time.monotonic()
    fuehre_aus(gruppe, arbeit, [lauf for paar in paare for lauf in paar], a.prozesse, a.zeitlimit)
    dauer = time.monotonic() - start

    abweichungen = [x for x in (vergleiche(alt, neu) for alt, neu in paare) if x]
    if programm:
        with open(paare[0][0].ausgabe, "rb") as ausgabe:
            umfang = f"{sum(1 for _ in ausgabe)} Zeilen des Pruefprogramms"
    else:
        je_modus = {}
        for auftrag in auftraege:
            je_modus[auftrag.modus] = je_modus.get(auftrag.modus, 0) + auftrag.seeds
        umfang = (f"{sum(je_modus.values())} Laeufe (Modus x Seed: "
                  + ", ".join(f"{m} {n}" for m, n in je_modus.items()) + ")")
    befunde = [alt.auftrag for alt, neu in paare if not programm and alt.code == 1 and neu.code == 1]
    print(f"gelaufen in {dauer:.0f} s")
    if not programm:
        zeiten = {}
        for paar, auftrag in zip(paare, auftraege):
            zeiten[auftrag.modus] = zeiten.get(auftrag.modus, 0) + sum(lauf.dauer for lauf in paar)
        print("Zeit je Modus in s (alle Prozesse beider Staende zusammen): "
              + ", ".join(f"{m} {s:.0f}" for m, s in zeiten.items()))
    zusatz = [f"Hinweis: Beide Staende melden Befunde des Bots (FINDING) in {len(befunde)} Auftraegen: "
              + ", ".join(befunde[:KONSOLE_UNTERSCHIEDE]) + (", ..." if len(befunde) > KONSOLE_UNTERSCHIEDE else "")
              ] if befunde else []

    if not abweichungen:
        ergebnis = [f"gleich: {umfang}", *zusatz]
        if not programm and not set(FEIN) & {auftrag.modus for auftrag in auftraege}:
            ergebnis.append(f"Hinweis: Nur grobe Modi gelaufen - auch eine geaenderte Regel kann hier 'gleich' ergeben. "
                            f"Fein messen: {', '.join(FEIN)}; sonst eigene Fragen (--frage).")
        schreibe_bericht(bericht, [*kopf, "", *ergebnis], [])
        print("\n".join(ergebnis))
        return GLEICH

    ergebnis = [f"UNTERSCHIED in {len(abweichungen)} von {len(paare)} Auftraegen; verglichen: {umfang}", *zusatz]
    if voraus:
        ergebnis.append(f"Hinweis: '{a.alt}' hat {voraus} Commit(s), die der neue Stand nicht hat - Unterschiede "
                        "koennen daher kommen (--alt merge-base).")
    schreibe_bericht(bericht, [*kopf, "", *ergebnis], abweichungen)
    print("\n".join(ergebnis))
    for abweichung in abweichungen[:KONSOLE_UNTERSCHIEDE]:
        print("\n".join(beschreibe(abweichung)))
    if len(abweichungen) > KONSOLE_UNTERSCHIEDE:
        print(f"  ... und {len(abweichungen) - KONSOLE_UNTERSCHIEDE} weitere Auftraege")
    print(f"Einzelheiten: {bericht}")
    return UNTERSCHIED


def _abbruch(*_):
    raise KeyboardInterrupt


def ueberwache(argv):
    """Startet den Vergleich als eigenen Prozess und uebersetzt dessen Code.

    Wird er hart beendet (Task-Manager, taskkill, Stop-Process), setzt der Beender den Exitcode, oft 1 - und 1 heisst
    "Unterschied". Dieser Prozess macht daraus FEHLER. Wird er selbst hart beendet, faellt mit ihm das Job-Objekt und
    alles darunter; seinen Exitcode bestimmt dann allein der Beender.
    """
    # Strg+C und Strg+Break gehen an beide Prozesse: Der Vergleich raeumt auf, dieser wartet darauf.
    for name in ("SIGINT", "SIGTERM", "SIGBREAK"):
        if hasattr(signal, name):
            signal.signal(getattr(signal, name), lambda *_: None)
    gruppe = Prozessgruppe()
    code = gruppe.starte([sys.executable, sys.argv[0], *argv], env={**os.environ, ARBEITER: "1"}).wait()
    if code in INTERN:
        return INTERN[code]
    if code != FEHLER:
        print(f"FEHLER, keine Aussage: Der Vergleich wurde von aussen beendet oder ist abgestuerzt (Code {code}).",
              file=sys.stderr)
    return FEHLER


def main(argv=None):
    argv = list(sys.argv[1:] if argv is None else argv)
    if os.environ.pop(ARBEITER, None) is None:
        return ueberwache(argv)
    for strom in (sys.stdout, sys.stderr):
        if hasattr(strom, "reconfigure"):
            strom.reconfigure(encoding="utf-8", errors="replace", line_buffering=True)
    for name in ("SIGTERM", "SIGBREAK"):
        if hasattr(signal, name):
            signal.signal(getattr(signal, name), _abbruch)
    # Ohne dieses Netz endete Python bei einem eigenen Fehler mit 1 - und 1 heisst "Unterschied".
    try:
        code = vergleich(angaben(argv))
        return next(intern for intern, aussen in INTERN.items() if aussen == code)
    except Fehler as fehler:
        print(f"FEHLER, keine Aussage: {fehler}", file=sys.stderr)
    except KeyboardInterrupt:
        print("ABGEBROCHEN, keine Aussage.", file=sys.stderr)
    except SystemExit as ende:  # argparse: --help (0) oder falscher Aufruf (2)
        return 42 if ende.code == 0 else FEHLER
    except BaseException:
        import traceback
        traceback.print_exc(limit=5)
        print("FEHLER im Werkzeug, keine Aussage.", file=sys.stderr)
    return FEHLER


if __name__ == "__main__":
    sys.exit(main())
