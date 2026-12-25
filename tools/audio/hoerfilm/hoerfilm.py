#!/usr/bin/env python3
"""Hoerprobe als Film mit Spielbild: aufnehmen, mischen, beschriften, Gleichlauf pruefen, messen, als Vorlage ablegen.

Als Bibliothek aus dem film.py einer Probe benutzt (Beispiel: design/proben/audio/schuss-1565/film.py).

- aufnehmen(szenen, ziel): baut den Startup-Hook (StartupHook.cs) und faehrt die Clip-Szenen mit verborgenem Fenster
  (kein Ton, 60 Bilder je Sekunde). Voraussetzung: dotnet build (Debug) ist gelaufen.
  Bilder nach <ziel>/<szene>/, Klang-Ereignisse des Spiels nach <ziel>/<szene>.txt.
- Film: Tafeln und Szenen aneinander; jeder Ton sitzt auf dem Tick, an dem das Spiel ihn abspielt (SoundCues),
  mit Lautstaerke x 0,7 (SoundBoard.MasterVolume). Neue Klaenge ersetzen Dateien oder werden auf Ticks gelegt.
- Film.gleichlauf(): misst im fertigen mp4 nach, wo jeder neue Klang wirklich einsetzt (Kreuzkorrelation) und in
  welchem Bild sich das Spielbild an der genannten Stelle aendert.
- messwerte(): Laenge, Spitze, Mittel, lautestes 100-ms-Fenster, Baender, Spektrogramm je Datei.
- vorlage(): Kopie nach D:/Game/vorlagen/offen/<issue>-<thema>/ mit INFO.md.
"""
import math
import os
import re
import shutil
import subprocess
import wave
from array import array
from pathlib import Path

REPO = Path(__file__).resolve().parents[3]
HIER = Path(__file__).resolve().parent
SR, FPS, SPT, MASTER = 44100, 60, 735, 0.7
B, H, KOPF = 960, 540, 110
FONT = r"C\:/Windows/Fonts/arialbd.ttf"
WEISS, GRAU, BLAU, ROT, GOLD = "white", "0xc0bcc8", "0x9fc4ff", "0xff9f9f", "0xffd070"
VORLAGEN = Path("D:/Game/vorlagen/offen")


def _ffmpeg(*args, **kw):
    return subprocess.run(["ffmpeg", "-hide_banner", "-nostdin", *args], capture_output=True, check=True, timeout=600, **kw)


# --- Aufnehmen --------------------------------------------------------------------------------------------------

def aufnehmen(szenen, ziel):
    """Nimmt die Szenen auf, falls noch keine Bilder da sind (ziel loeschen erzwingt eine neue Aufnahme)."""
    ziel = Path(ziel)
    fehlen = [s for s in szenen if not (ziel / f"{s}.txt").exists() or not (ziel / s).is_dir()]
    if not fehlen:
        return
    hook = ziel / "hook"
    (ziel / "hookbuild").mkdir(parents=True, exist_ok=True)
    for name in ("StartupHook.cs", "hoerfilm.csproj"):
        shutil.copy(HIER / name, ziel / "hookbuild" / name)
    env = dict(os.environ, UseSharedCompilation="false")
    core = REPO / "src" / "SilverAndAsh.Core" / "bin" / "Debug" / "net10.0" / "SilverAndAsh.Core.dll"
    r = subprocess.run(["dotnet", "build", str(ziel / "hookbuild" / "hoerfilm.csproj"), "-m:2", "-nodeReuse:false",
                        f"-p:CoreDll={core}", "-o", str(hook)], env=env, capture_output=True, text=True,
                       encoding="utf-8", errors="replace", timeout=600)
    if r.returncode:
        raise SystemExit("Hook-Bau gescheitert:\n" + r.stdout[-3000:])
    env["DOTNET_STARTUP_HOOKS"] = str(hook / "Hoerfilm.dll")
    exe = REPO / "src" / "SilverAndAsh.Game" / "bin" / "Debug" / "net10.0" / "SilverAndAsh.Game.exe"
    for szene in fehlen:
        shutil.rmtree(ziel / szene, ignore_errors=True)
        r = subprocess.run([str(exe), "--clip", szene, "--hidden", "--window", f"{B}x{H}", "--out", str(ziel)],
                           env=env, capture_output=True, text=True, encoding="utf-8", errors="replace", timeout=900)
        bilder = len(list((ziel / szene).glob("frame-*.png")))
        if r.returncode or not bilder:
            raise SystemExit(f"Aufnahme {szene} gescheitert:\n" + (r.stdout + r.stderr)[-3000:])
        zeilen = [z for z in r.stdout.splitlines() if z.startswith(("EV ", "CUE "))]
        (ziel / f"{szene}.txt").write_text("\n".join(zeilen) + "\n", encoding="utf-8")
        print(f"{szene}: {bilder} Bilder, {len(zeilen)} Zeilen")


def protokoll(ziel, szene):
    """(Ereignisse [(tick, name)], Klaenge [(tick, art, datei, lautstaerke, seite, stopp)]) einer Aufnahme."""
    ev, cues = [], []
    for z in (Path(ziel) / f"{szene}.txt").read_text(encoding="utf-8").split("\n"):
        t = z.split()
        if not t:
            continue
        if t[0] == "EV":
            ev.append((int(t[1]), t[2]))
        else:
            cues.append((int(t[1]), t[2], t[3], float(t[4]), float(t[5]), t[6] == "1"))
    return ev, cues


def ticks(ziel, szene, ereignis):
    return [t for t, n in protokoll(ziel, szene)[0] if n == ereignis]


# --- Ton ----------------------------------------------------------------------------------------------------------

def lese(pfad):
    with wave.open(str(pfad), "rb") as w:
        assert (w.getframerate(), w.getnchannels(), w.getsampwidth()) == (SR, 1, 2), pfad
        return [v / 32768 for v in array("h", w.readframes(w.getnframes()))]


def asset(name):
    return lese(REPO / "assets" / "audio" / name)


def dekodiere_ton(pfad, extra=()):
    """Beliebige Tondatei als Mono-Liste (44,1 kHz)."""
    roh = _ffmpeg("-v", "error", "-i", str(pfad), *extra, "-ac", "1", "-ar", str(SR), "-f", "s16le", "-").stdout
    return [v / 32768 for v in array("h", roh)]


# --- Film -----------------------------------------------------------------------------------------------------------

class Film:
    def __init__(self, ziel_mp4, arbeit):
        self.ziel = Path(ziel_mp4)
        self.arbeit = Path(arbeit)
        self.teile = []      # (Anzahl Bilder, Erzeuger der rgb24-Bilder)
        self.n = 0
        self.ton = []        # (Startsample, Samples, links, rechts)
        self.texte = []      # (Text, Groesse, x, y, Farbe, von, bis)
        self.lampen = []     # (von, bis)
        self.neue = []       # (Name, Startsample, Samples, Bildnummer des Ereignisses)
        self.marken = []     # (Name, von s, bis s)

    def text(self, t, groesse, x, y, farbe, von, bis):
        self.texte.append((t, groesse, x, y, farbe, von, bis))

    def _teil(self, anzahl, erzeuger):
        a = self.n
        self.teile.append((anzahl, erzeuger))
        self.n += anzahl
        return a

    def tafel(self, sek, zeilen):
        """zeilen: [(Text, Groesse, Farbe)] mittig auf dunklem Grund."""
        anzahl = round(sek * FPS)
        a = self._teil(anzahl, lambda: (bytes((28, 22, 34)) * (B * H) for _ in range(anzahl)))
        for i, (t, groesse, farbe) in enumerate(zeilen):
            self.text(t, groesse, "(w-tw)/2", KOPF + 100 + 58 * i, farbe, a, a + anzahl - 1)

    def standbild(self, aufnahme, szene, nr, sek, titel, unter, farbe=WEISS, *, name=None):
        """Bild Nummer nr der Aufnahme steht sek Sekunden still (einen Klang allein hoeren); gibt das erste Bild zurueck."""
        muster = str(Path(aufnahme) / szene / "frame-%04d.png")
        anzahl = round(sek * FPS)

        def bilder():
            roh = subprocess.run(["ffmpeg", "-v", "error", "-nostdin", "-start_number", str(nr), "-i", muster, "-frames:v", "1",
                                  "-f", "rawvideo", "-pix_fmt", "rgb24", "-"], capture_output=True, check=True, timeout=600).stdout
            assert len(roh) == B * H * 3, (szene, "Bild fehlt")
            for _ in range(anzahl):
                yield roh

        a = self._teil(anzahl, bilder)
        self.text(titel, 36, "20", 14, farbe, a, a + anzahl - 1)
        self.text(unter, 21, "20", 68, "0xd8d0c0", a, a + anzahl - 1)
        self.marken.append((name or titel, a / FPS, (a + anzahl) / FPS))
        return a

    def lege(self, sample, x, lautstaerke=1.0, seite=0.0, stimme=None):
        """stimme: Dateiname - wie im Spiel hat jede Datei nur eine Stimme, ein neuer Start schneidet den alten ab."""
        g = lautstaerke * MASTER
        if stimme is not None:
            self.ton = [(s, y[:max(0, sample - s)] if k == stimme and s <= sample else y, gl, gr, k)
                        for s, y, gl, gr, k in self.ton]
        self.ton.append((sample, x, g * (1.0 - max(0.0, seite)), g * (1.0 - max(0.0, -seite)), stimme))

    def szene(self, aufnahme, szene, titel, unter, farbe=WEISS, *, name=None, ersetzt=None, auf_ticks=None,
              von=0, bis=None, stumm=(), spaeter=None, extra_text=()):
        """Spielt eine Aufnahme ab.

        ersetzt: {Dateiname: Samples} - diese Dateien des Spiels klingen neu (Lampe 'NEU').
        auf_ticks: [(tick, Samples)] - neue Klaenge, die das Spiel noch nicht hat (Lampe 'NEU').
        von/bis: Ausschnitt in Ticks. stumm: Dateien, die nicht klingen sollen.
        spaeter: {Dateiname: Ticks} - diese Datei setzt so viele Ticks spaeter ein (Folgeklang nach einem laengeren neuen).
        ersetzt darf auch eine Liste von Fassungen je Datei haben ([[..], [..]]): sie wechseln der Reihe nach.
        extra_text: [(Text, Groesse, x, y, Farbe, tick_von, tick_bis)].
        """
        ordner = Path(aufnahme) / szene
        alle = sorted(ordner.glob("frame-*.png"))
        bis = len(alle) - 1 if bis is None else min(bis, len(alle) - 1)
        erstes, letztes = von, bis
        muster = str(ordner / "frame-%04d.png")

        def bilder():
            p = subprocess.Popen(["ffmpeg", "-v", "error", "-nostdin", "-framerate", str(FPS), "-start_number", str(erstes),
                                  "-i", muster, "-frames:v", str(letztes - erstes + 1), "-f", "rawvideo", "-pix_fmt", "rgb24", "-"],
                                 stdout=subprocess.PIPE)
            for _ in range(letztes - erstes + 1):
                d = p.stdout.read(B * H * 3)
                assert len(d) == B * H * 3, (szene, "Bild fehlt")
                yield d
            p.stdout.close()
            p.wait()

        anzahl = letztes - erstes + 1
        a = self._teil(anzahl, bilder)
        ende = a + anzahl - 1
        self.text(titel, 36, "20", 14, farbe, a, ende)
        self.text(unter, 21, "20", 68, "0xd8d0c0", a, ende)
        _, cues = protokoll(aufnahme, szene)
        ersetzt = ersetzt or {}
        cache = {}
        zaehler = {}
        for tick, art, datei, laut, seite, stopp in cues:
            nr = a + tick + 1 - erstes + (spaeter or {}).get(datei, 0)      # Bild k+1 zeigt das Ergebnis von Tick k
            if stopp or not (a <= nr <= ende) or datei in stumm:
                continue
            if datei in ersetzt:
                x, k = ersetzt[datei], 0
                if isinstance(x[0], list):
                    k = zaehler.get(datei, 0) % len(x)
                    zaehler[datei] = zaehler.get(datei, 0) + 1
                    x = x[k]
                self.neu(f"{name or titel}: {datei}", nr, x, laut, seite, stimme=f"{datei}#{k}")
            else:
                if datei not in cache:
                    cache[datei] = asset(datei)
                self.lege(nr * SPT, cache[datei], laut, seite, stimme=datei)
        for tick, x in auf_ticks or []:
            nr = a + tick + 1 - erstes
            if a <= nr <= ende:
                self.neu(f"{name or titel} (Tick {tick})", nr, x)
        for t, groesse, x, y, f, tv, tb in extra_text:
            self.text(t, groesse, x, y, f, max(a, a + tv - erstes), min(ende, a + tb - erstes))
        self.marken.append((name or titel, a / FPS, (ende + 1) / FPS))
        return a

    def neu(self, name, bildnr, x, lautstaerke=1.0, seite=0.0, stimme=None):
        self.lege(bildnr * SPT, x, lautstaerke, seite, stimme)
        self.lampen.append((bildnr, bildnr + max(20, len(x) // SPT)))
        self.neue.append((name, bildnr * SPT, x, bildnr))

    # --- schreiben ---

    def _mische(self):
        laenge = self.n * SPT
        l = array("d", bytes(8 * laenge))
        r = array("d", bytes(8 * laenge))
        for start, x, gl, gr, _ in self.ton:
            ende = min(laenge, start + len(x))
            for i in range(start, ende):
                v = x[i - start]
                l[i] += v * gl
                r[i] += v * gr
        spitze = max(max(map(abs, l)), max(map(abs, r)))
        self.spitze_db = 20 * math.log10(spitze + 1e-12)
        if spitze > 0.999:
            print(f"ACHTUNG: Tonspur uebersteuert ({self.spitze_db:+.1f} dBFS) - hart begrenzt wie im Spiel")
        roh = array("h", bytes(4 * laenge))
        for i in range(laenge):
            roh[2 * i] = round(max(-1.0, min(1.0, l[i])) * 32767)
            roh[2 * i + 1] = round(max(-1.0, min(1.0, r[i])) * 32767)
        with wave.open(str(self.arbeit / "ton.wav"), "wb") as w:
            w.setparams((2, 2, SR, 0, "NONE", ""))
            w.writeframes(roh.tobytes())

    def schreiben(self, crf=26):
        self.arbeit.mkdir(parents=True, exist_ok=True)
        self._mische()
        filt = [f"pad={B}:{H + KOPF}:0:{KOPF}:color=0x1c1622"]
        for i, (t, groesse, x, y, farbe, a, b) in enumerate(self.texte):
            (self.arbeit / f"t{i}.txt").write_text(t, encoding="utf-8")
            rand = ":borderw=3:bordercolor=black" if isinstance(y, int) and y > KOPF else ""
            filt.append(f"drawtext=fontfile='{FONT}':textfile=t{i}.txt:expansion=none:fontcolor={farbe}:fontsize={groesse}:"
                        f"x={x}:y={y}{rand}:enable='between(n,{a},{b})'")
        if self.lampen:
            wann = "+".join(f"between(n,{a},{b})" for a, b in self.lampen)
            (self.arbeit / "lampe.txt").write_text("NEUER KLANG", encoding="utf-8")
            filt.append(f"drawbox=x={B - 208}:y=16:w=196:h=40:color=0xe0a020:t=fill:enable='{wann}'")
            filt.append(f"drawtext=fontfile='{FONT}':textfile=lampe.txt:fontcolor=black:fontsize=23:x={B - 189}:y=25:enable='{wann}'")
        filt.append("format=yuv420p")
        (self.arbeit / "filter.txt").write_text("[0:v]" + ",".join(filt) + "[v]", encoding="utf-8")
        self.ziel.parent.mkdir(parents=True, exist_ok=True)
        p = subprocess.Popen(["ffmpeg", "-y", "-v", "error", "-f", "rawvideo", "-pix_fmt", "rgb24", "-s", f"{B}x{H}",
                              "-framerate", str(FPS), "-i", "-", "-i", "ton.wav", "-/filter_complex", "filter.txt",
                              "-map", "[v]", "-map", "1:a", "-c:v", "libx264", "-preset", "veryfast", "-crf", str(crf),
                              "-threads", "4", "-pix_fmt", "yuv420p", "-c:a", "aac", "-b:a", "192k", "-movflags",
                              "+faststart", str(self.ziel.resolve())], stdin=subprocess.PIPE, cwd=self.arbeit)
        for _, erzeuger in self.teile:
            for bild in erzeuger():
                p.stdin.write(bild)
        p.stdin.close()
        assert p.wait() == 0

    # --- Gleichlauf im fertigen Film ---

    def gleichlauf(self, ausschnitt=None, hoechstens=40):
        """Fuer jeden neuen Klang: Versatz Ton (ms) gegen das Bild des Ereignisses, gemessen im fertigen mp4.

        ausschnitt (x, y, b, h) im Spielbild: zusaetzlich das erste Bild im Fenster +-4 Bilder um das Ereignis, in dem
        sich dort deutlich etwas aendert (ab 35 % der groessten Aenderung; 0 = Bild und Ereignis fallen zusammen).
        """
        roh = _ffmpeg("-v", "error", "-i", str(self.ziel), "-ac", "1", "-ar", str(SR), "-f", "s16le", "-").stdout
        # Verglichen werden die Spruenge von Wert zu Wert (hebt den Anschlag hervor): bei lang klingenden Toenen traf der
        # Vergleich der Werte selbst sonst eine spaetere Schwingung.
        spur = [v / 32768 for v in array("h", roh)]
        spur = [b - a for a, b in zip(spur, spur[1:])]
        erg = []
        for name, start, x, bildnr in self.neue[:hoechstens]:
            naechster = min((s for _, s, _, _ in self.neue if s > start), default=start + 2205)
            stueck = [b - a for a, b in zip(x, x[1:max(441, min(2205, naechster - start)) + 1])]
            beste, wo = -1e9, 0
            for d in range(-1764, 1765):      # jeder Abtastwert: in Achterschritten traf er hohe Toene nicht
                a = start + d
                if a < 0 or a + len(stueck) > len(spur):
                    continue
                c = sum(spur[a + i] * stueck[i] for i in range(0, len(stueck), 2))
                if c > beste:
                    beste, wo = c, d
            versatz_bild = None
            if ausschnitt:
                versatz_bild = self._bildwechsel(bildnr, ausschnitt)
            erg.append((name, start / SR, wo / SR * 1000.0, versatz_bild))
        return erg

    def _bildwechsel(self, bildnr, ausschnitt):
        x, y, b, h = ausschnitt
        erst = max(0, bildnr - 5)
        # Auswahl nach Bildnummer (ein Zeitsprung mit -ss lag um ein Bild daneben).
        roh = _ffmpeg("-v", "error", "-i", str(self.ziel), "-vf",
                      f"select='between(n,{erst},{erst + 9})',crop={b}:{h}:{x}:{y + KOPF},format=gray", "-fps_mode", "passthrough",
                      "-frames:v", "10", "-f", "rawvideo", "-").stdout
        bilder = [roh[i:i + b * h] for i in range(0, len(roh) - b * h + 1, b * h)]
        aenderung = [sum(abs(p - q) for p, q in zip(u[::3], v[::3])) for u, v in zip(bilder, bilder[1:])]
        k = next(i for i, v in enumerate(aenderung) if v >= 0.35 * max(aenderung))
        return erst + 1 + k - bildnr


def gleichlauf_tabelle(erg):
    z = ["| neuer Klang | bei s | Ton gegen Sollzeit ms | erster Bildwechsel gegen Soll (Bilder) |", "|---|---|---|---|"]
    z += [f"| {n} | {t:.2f} | {v:+.1f} | {'-' if b is None else f'{b:+d}'} |" for n, t, v, b in erg]
    return "\n".join(z)


# --- Messen --------------------------------------------------------------------------------------------------------

def _db(v):
    return 20 * math.log10(v + 1e-12)


def pegel(x):
    """(Spitze dBFS, RMS dBFS, RMS im lautesten 100-ms-Fenster dBFS)."""
    w = min(len(x), SR // 10)
    q = [v * v for v in x]
    lauf = sum(q[:w])
    top = lauf
    for i in range(w, len(q)):
        lauf += q[i] - q[i - w]
        top = max(top, lauf)
    return _db(max(map(abs, x))), 10 * math.log10(sum(q) / len(q) + 1e-12), 10 * math.log10(top / w + 1e-12)


def _mittel(pfad, filterkette):
    r = subprocess.run(["ffmpeg", "-hide_banner", "-nostdin", "-i", str(pfad), "-af", filterkette + ",volumedetect", "-f", "null", "-"],
                       capture_output=True, text=True, encoding="utf-8", errors="replace", timeout=120).stderr
    return float(re.search(r"mean_volume: ([-\d.]+)", r).group(1))


def baender(pfad):
    """Anteil unter 300 Hz, 300-3000 Hz, ueber 3000 Hz in dB unter/ueber dem Gesamtpegel (24 dB je Oktave)."""
    ganz = _mittel(pfad, "anull")
    return tuple(_mittel(pfad, f) - ganz for f in (
        "lowpass=f=300,lowpass=f=300", "highpass=f=300,highpass=f=300,lowpass=f=3000,lowpass=f=3000",
        "highpass=f=3000,highpass=f=3000"))


def messwerte(ordner, dateien):
    """Markdown-Tabelle; Spektrogramme nach <ordner>/spektrogramme/."""
    ordner = Path(ordner)
    (ordner / "spektrogramme").mkdir(exist_ok=True)
    z = ["| Datei | Länge s | Spitze dBFS | RMS dBFS | lautestes 100 ms | <300 Hz | 0,3–3 kHz | >3 kHz | bis −40 dB s | letzte 50 ms dBFS |",
         "|---|---|---|---|---|---|---|---|---|---|"]
    bilder = []
    for pfad in dateien:
        pfad = Path(pfad)
        x = lese(pfad)
        spitze, rms, l100 = pegel(x)
        tief, mitte, hoch = baender(pfad)
        env = [max(map(abs, x[i:i + 441])) for i in range(0, len(x), 441)]
        top = max(env)
        kurz = (max(i for i, v in enumerate(env) if v > top * 0.01) + 1) * 0.01
        ende = _db(max(map(abs, x[-SR // 20:])))
        z.append(f"| `{pfad.name}` | {len(x) / SR:.2f} | {spitze:.1f} | {rms:.1f} | {l100:.1f} | {tief:+.1f} | {mitte:+.1f} | "
                 f"{hoch:+.1f} | {kurz:.2f} | {max(-120.0, ende):.0f} |")
        bild = ordner / "spektrogramme" / f"{pfad.stem}.png"
        _ffmpeg("-v", "error", "-y", "-i", str(pfad), "-lavfi", "showspectrumpic=s=600x300:scale=log:stop=10000", str(bild))
        bilder.append(f"**{pfad.stem}**\n\n![{pfad.stem}](spektrogramme/{pfad.stem}.png)")
    return "\n".join(z) + "\n\n" + "\n\n".join(bilder) + "\n"


# --- Vorlage fuer den Menschen (#1598) ------------------------------------------------------------------------------

def vorlage(issue_thema, dateien, info):
    """Kopiert die Dateien nach D:/Game/vorlagen/offen/<issue-nr>-<thema>/ und schreibt dort INFO.md.

    info: Markdown-Text mit Frage, Fassungen, Schwaechen, Issue; Branch, gepushter Commit und Datum werden angehaengt.
    Erst nach dem Push aufrufen, damit der Commit stimmt.
    """
    import datetime

    def git(*a):
        return subprocess.run(["git", "-C", str(REPO), *a], capture_output=True, text=True, check=True, timeout=30).stdout.strip()

    ziel = VORLAGEN / issue_thema
    ziel.mkdir(parents=True, exist_ok=True)
    for d in dateien:
        shutil.copy2(d, ziel / Path(d).name)
    branch = git("rev-parse", "--abbrev-ref", "HEAD")
    commit = git("rev-parse", "--short=10", f"origin/{branch}")
    (ziel / "INFO.md").write_text(
        info.rstrip() + f"\n\nBranch: `{branch}`, gepushter Commit: `{commit}`, Stand {datetime.date.today().isoformat()}.\n",
        encoding="utf-8", newline="\n")
    print(f"Vorlage: {ziel}")
