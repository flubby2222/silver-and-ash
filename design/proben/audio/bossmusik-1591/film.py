"""Issue #1591: film of one whole Gorm fight in v0.14.0 with time, Gorm's phase and the music section."""
import os
import subprocess
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[4]
HIER = REPO / "tmp" / "film"
GAME = HIER / "game"
sys.path.insert(0, str(GAME / "tools" / "audio" / "hoerfilm"))
import hoerfilm as hf  # noqa: E402

AUF = HIER / "aufnahme"
BIN = GAME / "src" / "SilverAndAsh.Game" / "bin" / "Debug" / "net10.0"
JEDER = 4  # the hook records a picture every 4th tick (15 per second); a full 60 took more than an hour


def aufnehmen():
    env = dict(os.environ, DOTNET_STARTUP_HOOKS=str(HIER / "hook-bin" / "Kampf.dll"),
               KAMPF_AUDIO=str(GAME / "assets" / "audio"), KAMPF_RAW=str(HIER / "musik.raw"))
    AUF.mkdir(exist_ok=True)
    r = subprocess.run([str(BIN / "SilverAndAsh.Game.exe"), "--clip", "hf-kampf", "--hidden", "--window", f"{hf.B}x{hf.H}",
                        "--out", str(AUF)], env=env, capture_output=True, text=True, encoding="utf-8", errors="replace",
                       timeout=3000)
    zeilen = r.stdout.splitlines()
    (AUF / "hf-kampf.txt").write_text("\n".join(z for z in zeilen if z.startswith("CUE ")) + "\n", encoding="utf-8")
    (AUF / "musik.txt").write_text("\n".join(z for z in zeilen if z.startswith("MUS ")) + "\n", encoding="utf-8")
    (AUF / "plan.txt").write_text("\n".join(z for z in zeilen if z.startswith(("MUS-START", "PLAN "))) + "\n", encoding="utf-8")
    if r.returncode or not any((AUF / "hf-kampf").glob("frame-*.png")):
        raise SystemExit("Aufnahme gescheitert:\n" + (r.stdout[-3000:] + r.stderr[-3000:]))
    # hoerfilm wants one picture per tick: hard links, no extra disk space. Backwards, so no source is overwritten.
    ordner = AUF / "hf-kampf"
    for j, bild in reversed(list(enumerate(sorted(ordner.glob("frame-*.png"))))):
        erstes = ordner / f"frame-{JEDER * j:04d}.png"
        os.replace(bild, erstes)
        for k in range(1, JEDER):
            os.link(erstes, ordner / f"frame-{JEDER * j + k:04d}.png")


NAMEN = {(1, 2): "Phase-1-Auftakt", (3, 8): "Phase-1-Schleife", (9, 16): "Riser", (17, 24): "Drop",
         (25, 32): "Takte 25–32 (Percussion, auch Phase 2)", (33, 34): "Outro"}


def abschnitt(stueck, takt):
    if stueck != "BossFight":
        return stueck
    return next((n for (a, b), n in NAMEN.items() if a <= takt <= b), "?")


def film():
    mus = [z.split() for z in (AUF / "musik.txt").read_text(encoding="utf-8").split("\n") if z]
    f = hf.Film(HIER / "stumm.mp4", HIER / "arbeit")
    n = len(list((AUF / "hf-kampf").glob("frame-*.png")))
    texte = []
    for s in range(n // 60 + 1):
        texte.append((f"{s // 60}:{s % 60:02d}", 34, hf.B - 110, 14, hf.GOLD, s * 60, min(n - 1, s * 60 + 59)))
    letzte, seit = None, 0
    for i, m in enumerate(mus + [None]):
        jetzt = None if m is None else (m[2], m[3], m[5], int(m[6]))
        if jetzt is None or (letzte is not None and jetzt != letzte):
            hp, phase, stueck, takt = letzte
            von, bis = seit + 1, i
            texte.append((f"Gorm {hp} % Leben, Phase {phase}", 24, 20, hf.H + hf.KOPF - 70, hf.ROT if phase == "2" else hf.WEISS, von, bis))
            texte.append((f"Es klingt: {abschnitt(stueck, takt)}" + (f", Takt {takt} von 34" if stueck == "BossFight" else ""),
                          24, 20, hf.H + hf.KOPF - 38, hf.BLAU, von, bis))
            seit = i
        letzte = jetzt
    f.szene(AUF, "hf-kampf", "Gorm: ein ganzer Kampf in v0.14.0", "Musik und Geräusche wie im Spiel, Gorms Leben nach Plan gesenkt",
            extra_text=texte)
    f.schreiben(crf=28)
    ziel = HIER / "kampf-v0.14.0.mp4"
    subprocess.run(["ffmpeg", "-y", "-v", "error", "-nostdin", "-i", str(HIER / "stumm.mp4"), "-f", "f32le", "-ar", "44100",
                    "-ac", "2", "-i", str(HIER / "musik.raw"), "-filter_complex",
                    "[1:a]adelay=735S|735S,volume=0.7[m];[0:a][m]amix=inputs=2:duration=first:normalize=0[a]",
                    "-map", "0:v", "-map", "[a]", "-c:v", "copy", "-c:a", "aac", "-b:a", "192k", "-movflags", "+faststart",
                    str(ziel)], check=True, timeout=900)
    print(ziel, ziel.stat().st_size)


if __name__ == "__main__":
    for schritt in sys.argv[1:]:
        {"aufnehmen": aufnehmen, "film": film}[schritt]()
