"""Issue #1591: film of two Gorm fights (phase 1 section of bars 9-16, then of bars 9-12) with clock, health, section."""
import os
import subprocess
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[4]
HIER = REPO / "tmp" / "film"
sys.path.insert(0, str(HIER / "tools" / "audio" / "hoerfilm"))
import hoerfilm as hf  # noqa: E402

hf.REPO = REPO  # the copy of the tool lies in tmp/, the sounds of the game do not

JEDER = 4  # the hook records a picture every 4th tick (15 per second)
BAR = 120  # ticks of a bar of the boss piece
# Ticks after the boss piece began: the threshold (below 0: never) and the end of the recording. Version 1: the threshold
# falls 6.5 bars into the second round of the section, so the riser starts from its middle (after bar 12) again at bar 9.
FASSUNGEN = {
    "f1": dict(schwelle=26 * BAR - 90, ende=35 * BAR + 60, teile=8,
               titel="Fassung 1: Takte 9–16 (16 s), eingebaut",
               unter="Phase 1 wechselt: Schleife 12 s, Part 16 s. Dann fällt Gorm mitten im Part auf 67 %."),
    "f2": dict(schwelle=-1, ende=19 * BAR, teile=4,
               titel="Fassung 2: Takte 9–12 (8 s), Vergleich",
               unter="Nicht eingebaut: nur vor dem großen Anschwellen. Schleife 12 s, Part 8 s."),
}


def aufnehmen():
    for name, fassung in FASSUNGEN.items():
        game = HIER / name / "game"
        auf = HIER / name / "aufnahme"
        auf.mkdir(exist_ok=True)
        if (auf / "musik.txt").exists():
            continue
        binaer = game / "src" / "SilverAndAsh.Game" / "bin" / "Debug" / "net10.0"
        env = dict(os.environ, DOTNET_STARTUP_HOOKS=str(HIER / name / "hook-bin" / "Kampf.dll"),
                   KAMPF_AUDIO=str(game / "assets" / "audio"), KAMPF_RAW=str(auf / "musik.raw"),
                   KAMPF_SCHWELLE=str(fassung["schwelle"]), KAMPF_ENDE=str(fassung["ende"]))
        r = subprocess.run([str(binaer / "SilverAndAsh.Game.exe"), "--clip", "hf-kampf", "--hidden", "--window",
                            f"{hf.B}x{hf.H}", "--out", str(auf)], env=env, capture_output=True, text=True, encoding="utf-8",
                           errors="replace", timeout=3400)
        zeilen = r.stdout.splitlines()
        if r.returncode or not any((auf / "hf-kampf").glob("frame-*.png")):
            raise SystemExit("Aufnahme gescheitert:\n" + (r.stdout[-3000:] + r.stderr[-3000:]))
        (auf / "hf-kampf.txt").write_text("\n".join(z for z in zeilen if z.startswith("CUE ")) + "\n", encoding="utf-8")
        (auf / "plan.txt").write_text("\n".join(z for z in zeilen if z.startswith(("MUS-START", "PLAN "))) + "\n",
                                      encoding="utf-8")
        # hoerfilm wants one picture per tick: hard links, no extra disk space. Backwards, so no source is overwritten.
        ordner = auf / "hf-kampf"
        for j, bild in reversed(list(enumerate(sorted(ordner.glob("frame-*.png"))))):
            erstes = ordner / f"frame-{JEDER * j:04d}.png"
            os.replace(bild, erstes)
            for k in range(1, JEDER):
                os.link(erstes, ordner / f"frame-{JEDER * j + k:04d}.png")
        (auf / "musik.txt").write_text("\n".join(z for z in zeilen if z.startswith("MUS ")) + "\n", encoding="utf-8")
        print(name, "aufgenommen")


def zeilen_von(name):
    """[(tick, hp, phase, abschnitt, stueck, takt, lautstaerke, ticks_seit_stueckbeginn)]"""
    text = (HIER / name / "aufnahme" / "musik.txt").read_text(encoding="utf-8")
    return [(int(t[1]), t[2], t[3], t[4], t[5], int(t[6]), float(t[7]), int(t[8]))
            for t in (z.split() for z in text.split("\n")) if t]


def anfang(mus):
    """The film of a version begins one second before the boss piece is wanted."""
    beginn = next(m[0] - m[7] for m in mus if m[7] >= 0)
    return max(0, beginn - 60)


def abschnittsname(abschnitt, teile):
    return {"phase1": "Phase-1-Auftakt (Takte 1–8)", "phase1-loop": "Phase-1-Schleife (Takte 3–8)",
            "percussion": f"Wechsel-Part (Takte 9–{8 + teile})", "riser": "Riser (Takte 9–16)",
            "drop": "Drop (Takte 17–24), Phase 2", "Catacombs": "Katakomben-Musik"}.get(abschnitt, abschnitt)


def film():
    f = hf.Film(HIER / "stumm.mp4", HIER / "arbeit")
    musik = bytearray()
    for name, fassung in FASSUNGEN.items():
        auf = HIER / name / "aufnahme"
        mus = zeilen_von(name)
        von = anfang(mus)
        bis = min(len(mus), len(list((auf / "hf-kampf").glob("frame-*.png")))) - 1
        texte, start = [], 0
        zustand = [(m[1], m[2], m[3], m[5] if m[4] == "BossFight" else 0) for m in mus[: bis + 1]]
        for i in range(1, len(zustand) + 1):
            if i < len(zustand) and zustand[i] == zustand[start]:
                continue
            hp, phase, abschnitt, takt = zustand[start]
            texte.append((f"Gorm {hp} % Leben · Phase {phase}", 28, 20, hf.H + hf.KOPF - 84,
                          hf.ROT if phase == "2" else hf.WEISS, start, i - 1))
            texte.append((f"Abschnitt: {abschnittsname(abschnitt, fassung['teile'])}" + (f" · Takt {takt}" if takt else ""),
                          28, 20, hf.H + hf.KOPF - 44, hf.BLAU, start, i - 1))
            start = i
        # A banner for two seconds after every seam where the file jumps.
        for i in range(1, len(zustand)):
            alt, neu = zustand[i - 1][3], zustand[i][3]
            if alt and neu and neu != alt and neu != alt + 1:
                wort = "Riser setzt neu ein" if zustand[i][2] == "riser" else "Sprung in der Datei"
                texte.append((f"NAHT: {wort}, Takt {alt} → Takt {neu}", 26, 20, hf.KOPF + 62, hf.GOLD, i, min(bis, i + 119)))
        # The clock runs through both versions.
        erstes = f.n
        for s in range((bis - von) // 60 + 1):
            a = s * 60
            zeit = erstes // 60 + s
            texte.append((f"{zeit // 60}:{zeit % 60:02d}", 34, hf.B - 110, 14, hf.GOLD, von + a, min(bis, von + a + 59)))
        f.szene(auf, "hf-kampf", fassung["titel"], fassung["unter"], von=von, bis=bis, extra_text=texte)
        # Picture k+1 shows the result of tick k: the music of the recording lies one tick (735 samples) later.
        roh = bytes(735 * 8) + (auf / "musik.raw").read_bytes()
        laenge = (bis - von + 1) * 735 * 8
        musik += roh[von * 735 * 8:][:laenge].ljust(laenge, b"\0")
    (HIER / "musik.raw").write_bytes(musik)
    f.schreiben(crf=28)
    ziel = HIER / "bossmusik-1591.mp4"
    subprocess.run(["ffmpeg", "-y", "-v", "error", "-nostdin", "-i", str(HIER / "stumm.mp4"), "-f", "f32le", "-ar", "44100",
                    "-ac", "2", "-i", str(HIER / "musik.raw"), "-filter_complex",
                    "[1:a]volume=0.7[m];[0:a][m]amix=inputs=2:duration=first:normalize=0[a]", "-map", "0:v", "-map", "[a]",
                    "-c:v", "copy", "-c:a", "aac", "-b:a", "192k", "-movflags", "+faststart", str(ziel)], check=True, timeout=900)
    print(ziel, ziel.stat().st_size, f.n / 60, "s")


if __name__ == "__main__":
    for schritt in sys.argv[1:]:
        {"aufnehmen": aufnehmen, "film": film}[schritt]()
