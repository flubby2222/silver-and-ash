"""Teleporter-Übergang, Probe (#1808): filmt heute, Fassung A und Fassung B und baut Film, Bogen, GIFs und Messwerte.

Braucht den Probe-Einbau (vorher `git apply --ignore-whitespace design/proben/effekte/teleporter-uebergang-1808/probe.patch`),
dotnet, ffmpeg und Python (nur Standardbibliothek). Das Spiel läuft nur in Debug und mit --hidden; nichts wird hörbar
abgespielt, der Ton wird offline untergemischt.

    python design/proben/effekte/teleporter-uebergang-1808/erzeugen.py <Arbeitsordner unter tmp/> [--nur-film] [--behalten]

Ergebnisse landen neben diesem Skript in ergebnis/, die Einzelbilder werden am Ende gelöscht.
"""
import os
import re
import shutil
import subprocess
import sys

HIER = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HIER, "..", "..", "..", ".."))
ERGEBNIS = os.path.join(HIER, "ergebnis")
VARIANTEN = ("heute", "a", "b")
NAMEN = {"heute": "Heute", "a": "Fassung A - durch den Spiegel gehen", "b": "Fassung B - die Scheibe zieht durch"}
REISE = 241         # Bild mit diesem Index ist das erste nach dem Reise-Tick (Bild 0 liegt vor dem ersten Tick)
DAUER = 45          # Ticks des Übergangs
FPS = 60
LAUTSTAERKE = 0.631  # SoundBoard.SoundVolume, für beide Teleporter-Klänge
SCHRIFT = "fontfile='C\\:/Windows/Fonts/segoeuib.ttf':fontcolor=0xEBE6F0:box=1:boxcolor=0x100B14E0:boxborderw=8"


def lauf(befehl, **mehr):
    ergebnis = subprocess.run(befehl, cwd=REPO, capture_output=True, text=True, encoding="utf-8", errors="replace", **mehr)
    if ergebnis.returncode != 0:
        sys.exit(f"Fehlgeschlagen ({ergebnis.returncode}): {' '.join(befehl)}\n{ergebnis.stdout[-2000:]}\n{ergebnis.stderr[-2000:]}")
    return ergebnis


def ffmpeg(*argumente):
    return lauf(["ffmpeg", "-v", "error", "-y", *argumente])


def aufnehmen(arbeit):
    lauf(["dotnet", "build", "src/SilverAndAsh.Game", "-m:2", "-nodeReuse:false", "-v", "q", "--nologo"],
         env=dict(os.environ, UseSharedCompilation="false"))
    exe = os.path.join(REPO, "src", "SilverAndAsh.Game", "bin", "Debug", "net10.0", "SilverAndAsh.Game.dll")
    log = []
    for variante in VARIANTEN:
        ziel = os.path.join(arbeit, variante)
        shutil.rmtree(ziel, ignore_errors=True)
        umgebung = dict(os.environ, SILVERANDASH_PASSAGE=variante, SILVERANDASH_PASSAGE_LOG="1")
        # --hidden: nie ein sichtbares Fenster, kein Klang.
        ausgabe = lauf(["dotnet", exe, "--clip", "probe-teleport", "--hidden", "--out", ziel], env=umgebung, timeout=900)
        log += [z for z in ausgabe.stdout.splitlines() if z.startswith("PASSAGE")]
    with open(os.path.join(ERGEBNIS, "passage.txt"), "w", encoding="utf-8") as datei:
        datei.write("\n".join(log) + "\n")


def folge(arbeit, variante):
    return os.path.join(arbeit, variante, "probe-teleport", "frame-%04d.png")


def marke(text, x="(w-tw)/2", y="24", groesse=30):
    return f"drawtext={SCHRIFT}:fontsize={groesse}:x={x}:y={y}:text='{text}'"


def ton(start_ms, laenge):
    """Die beiden vorhandenen Klänge, beide ab dem Reise-Tick, wie im Spiel."""
    wege = [os.path.join(REPO, "assets", "audio", f"teleporter-{n}.wav") for n in ("abreise", "ankunft")]
    teile = [f"[{i + 1}]adelay={start_ms}:all=1,volume={LAUTSTAERKE}[s{i}]" for i in range(2)]
    misch = f"[s0][s1]amix=inputs=2:normalize=0,apad,atrim=0:{laenge:.4f}[a]"
    return [a for w in wege for a in ("-i", w)], ";".join(teile + [misch])


def abschnitt(arbeit, variante, ziel, von, bis, text, faktor=1):
    """Ein Filmstück aus den Bildern von..bis; faktor > 1 ist Zeitlupe (ohne Ton)."""
    anzahl = bis - von
    laenge = anzahl * faktor / FPS
    bild = ["-framerate", f"{FPS}/{faktor}", "-start_number", str(von), "-i", folge(arbeit, variante)]
    vf = f"[0]trim=end_frame={anzahl},fps={FPS},{marke(text)}[v]"
    if faktor == 1:
        eingaben, af = ton(round((REISE - von) * 1000 / FPS), laenge)
    else:
        eingaben = ["-f", "lavfi", "-i", "anullsrc=r=44100:cl=mono"]
        af = f"[1]atrim=0:{laenge:.4f}[a]"
    ffmpeg(*bild, *eingaben, "-filter_complex", f"{vf};{af}", "-map", "[v]", "-map", "[a]",
           "-c:v", "libx264", "-crf", "17", "-preset", "medium", "-pix_fmt", "yuv420p",
           "-c:a", "aac", "-b:a", "160k", "-ar", "44100", "-ac", "1", "-t", f"{laenge:.4f}", ziel)


def film(arbeit):
    stuecke = []
    for i, variante in enumerate(VARIANTEN):
        stueck = os.path.join(arbeit, f"teil-{i}.mp4")
        abschnitt(arbeit, variante, stueck, REISE - 60, REISE + 75, NAMEN[variante])
        stuecke.append(stueck)
    for i, variante in enumerate(("a", "b")):
        stueck = os.path.join(arbeit, f"zeitlupe-{i}.mp4")
        abschnitt(arbeit, variante, stueck, REISE - 4, REISE + DAUER + 6, f"Fassung {variante.upper()} - Zeitlupe 1/4, ohne Ton", 4)
        stuecke.append(stueck)
    liste = os.path.join(arbeit, "liste.txt")
    with open(liste, "w", encoding="utf-8") as datei:
        datei.write("".join(f"file '{s.replace(os.sep, '/')}'\n" for s in stuecke))
    ffmpeg("-f", "concat", "-safe", "0", "-i", liste, "-c", "copy", "-movflags", "+faststart",
           os.path.join(ERGEBNIS, "teleporter-uebergang-film.mp4"))


def bogen(arbeit):
    """12 Bilder je Fassung: das letzte davor, dann über die 45 Ticks."""
    ticks = [-1, 0, 4, 9, 14, 18, 23, 28, 33, 38, 42, 45]
    for variante in VARIANTEN:
        eingaben, teile = [], []
        for i, tick in enumerate(ticks):
            eingaben += ["-i", folge(arbeit, variante) % (REISE + tick)]
            text = "davor" if tick < 0 else f"Tick {tick}"
            teile.append(f"[{i}]scale=427:240:flags=neighbor,{marke(text, '6', '6', 16)}[v{i}]")
        reihen = [f"{''.join(f'[v{r * 4 + s}]' for s in range(4))}hstack=4[r{r}]" for r in range(3)]
        ganz = f"[r0][r1][r2]vstack=3,pad=iw:ih+44:0:44:color=0x100B14,{marke(NAMEN[variante], '10', '6', 22)}"
        ffmpeg(*eingaben, "-filter_complex", ";".join(teile + reihen + [ganz]), "-frames:v", "1",
               os.path.join(ERGEBNIS, f"bogen-{variante}.png"))


def gifs(arbeit):
    """Je Fassung eine Sekunde um den Übergang, 30 Bilder je Sekunde."""
    for variante in VARIANTEN:
        ffmpeg("-framerate", str(FPS), "-start_number", str(REISE - 8), "-i", folge(arbeit, variante), "-filter_complex",
               "[0]trim=end_frame=60,fps=30,scale=640:360:flags=neighbor,split[x][y];[x]palettegen=stats_mode=full[p];"
               "[y][p]paletteuse=dither=none", "-loop", "0", os.path.join(ERGEBNIS, f"uebergang-{variante}.gif"))


def messen(arbeit):
    """Mittlere Helligkeit (Y, 0-255) je Bild: vor der Reise, im Übergang, danach, und der größte Sprung."""
    zeilen = []
    for variante in VARIANTEN:
        ergebnis = lauf(["ffmpeg", "-v", "info", "-framerate", str(FPS), "-i", folge(arbeit, variante), "-vf",
                         "format=rgb24,format=gray,signalstats,metadata=print", "-f", "null", "-"])
        werte = [float(x) for x in re.findall(r"signalstats\.YAVG=([0-9.]+)", ergebnis.stderr)]
        fenster = werte[REISE:REISE + DAUER]
        spruenge = [abs(werte[i] - werte[i - 1]) for i in range(REISE, REISE + DAUER + 1)]
        zeilen.append(f"{variante}: davor {werte[REISE - 1]:.1f}; Übergang {min(fenster):.1f} bis {max(fenster):.1f}; "
                      f"danach {werte[REISE + DAUER + 5]:.1f}; größter Sprung zwischen zwei Bildern {max(spruenge):.1f}; Bilder {len(werte)}")
    with open(os.path.join(ERGEBNIS, "helligkeit.txt"), "w", encoding="utf-8") as datei:
        datei.write("\n".join(zeilen) + "\n")
    print("\n".join(zeilen))


def main():
    if len(sys.argv) < 2:
        sys.exit(__doc__)
    arbeit = os.path.abspath(sys.argv[1])
    os.makedirs(arbeit, exist_ok=True)
    os.makedirs(ERGEBNIS, exist_ok=True)
    if "--nur-film" not in sys.argv:
        aufnehmen(arbeit)
    film(arbeit)
    bogen(arbeit)
    gifs(arbeit)
    messen(arbeit)
    if "--behalten" not in sys.argv:
        for variante in VARIANTEN:
            shutil.rmtree(os.path.join(arbeit, variante), ignore_errors=True)
        for name in os.listdir(arbeit):
            if name.endswith(".mp4") or name == "liste.txt":
                os.remove(os.path.join(arbeit, name))


if __name__ == "__main__":
    main()
