#!/usr/bin/env python3
"""Wie laut ist jede Klanggruppe im Spielmix (Issue #1582)? Liest die Zuordnung aus SoundPack.cs und misst jede Datei.

    python tools/audio/spielmix.py                       Stand im Repository
    python tools/audio/spielmix.py --ordner <neu>        Dateien aus <neu> ersetzen gleichnamige aus assets/audio
    python tools/audio/spielmix.py --boss 2.0            anderer Faktor der Bossmusik (sonst aus balance.json)
    python tools/audio/spielmix.py --rest 1              anderer Faktor fuer alles ausser Gorm, Truhe und Bossmusik
                                                         (sonst SoundBoard.RestVolume aus SoundCues.cs, Issue #1582)

Wert = lauteste 400 ms (LUFS momentary, K-gewichtet) bzw. bei Musik zusaetzlich die Lautheit ueber das ganze Stueck,
jeweils mit dem Faktor des Spiels (Datei x Lautstaerke x 0,7 Master). Entfernung und Richtung (Hearing) sind nicht
eingerechnet: es gilt ein Klang direkt beim Spieler. Spitze = Abtastspitze der Datei x Faktor (ueber 0 dBFS
schneidet die Ausgabe ab).
"""
import os as _os, sys as _sys; _sys.path.append(_os.path.join(_os.path.dirname(_os.path.abspath(__file__)), ".."))
import arbeitsordner  # noqa: E402,F401  temporary files go to tmp/t of this worktree (#1563)
import argparse
import math
import re
import statistics
import subprocess
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
AUDIO = REPO / "assets" / "audio"
MASTER = 0.7
MUSIK = {"Titel": ("musik-hauptmenue.ogg", 0.8), "Katakomben": ("musik-katakomben.ogg", 1.0), "Kampf-Schicht": ("musik-kampf.ogg", 1.0),
         "Händler": ("musik-haendler.ogg", 1.0), "Vorraum": ("musik-boss.ogg", 1.0), "Bosskampf": ("musik-boss-r43.ogg", None)}
GRUPPEN = [  # (Gruppe, Muster der SoundKind-Namen); die erste passende gewinnt
    ("Gorm", r"^Gorm"), ("Truhe: Enthüllung", r"^ChestReveal|^PieceUnlocked"), ("Schuss/Nachladen", r"Shot$|^Pistol|Reload|KnifeThrow"),
    ("Waffe: Hieb/Schwung/Aufladen", r"Swing|Blade|Charge|Strike|Lash|Chop|Pull"), ("Treffer (eigene Waffe)", r"Hit$|Hurt|Impact|HeadHit"),
    ("Gegner: Ghul/Fledermaus", r"^Ghoul|^Bat"), ("Spieler: Schritt/Sprung/Schmerz", r"Step|Jump|Land|Dash|Player"),
    ("Aufheben/Level", r"Taken|Level|SkillPoint|PickedUp"),
]
VORDERGRUND = ("Gorm", "Truhe: Enthüllung")  # Gruppen mit SoundBoard.ForegroundVolume (1); der Rest mit RestVolume


_GEMESSEN = {}


def momentan(pfad):
    """(lauteste 400 ms in LUFS, Lautheit ueber alles in LUFS, Spitze dBFS), je Datei nur einmal gemessen."""
    if str(pfad) not in _GEMESSEN:
        r = subprocess.run(["ffmpeg", "-hide_banner", "-nostdin", "-nostats", "-v", "info", "-i", str(pfad), "-af",
                            "volumedetect,apad=pad_dur=0.4,ebur128=metadata=1,ametadata=mode=print:key=lavfi.r128.M:file=-",
                            "-f", "null", "-"], capture_output=True, text=True, encoding="utf-8", errors="replace", timeout=900)
        werte = [float(m) for m in re.findall(r"lavfi\.r128\.M=(-?[\d.]+)", r.stdout)]
        gesamt = float(re.findall(r"I:\s+(-?[\d.]+) LUFS", r.stderr)[-1])
        spitze = float(re.search(r"max_volume: (-?[\d.]+)", r.stderr).group(1))
        _GEMESSEN[str(pfad)] = (max(werte), gesamt, spitze)
    return _GEMESSEN[str(pfad)]


def zuordnung():
    text = (REPO / "src" / "SilverAndAsh.Core" / "Audio" / "SoundPack.cs").read_text(encoding="utf-8")
    pack = {}
    for m in re.finditer(r"\[SoundKind\.(\w+)\]\s*=\s*\[([^\]]*)\]", text):
        dateien = re.findall(r'"([^"]+\.(?:wav|ogg))"', m.group(2))
        if dateien:
            pack[m.group(1)] = dateien      # der letzte Eintrag (Paket 1) gewinnt
    return pack


def gruppe(art):
    return next((name for name, muster in GRUPPEN if re.search(muster, art)), "Welt und Menü")


def boss_faktor():
    text = (REPO / "assets" / "balance.json").read_text(encoding="utf-8")
    return float(re.search(r'"bossVolume":\s*([\d.]+)', text).group(1))


def rest_faktor():
    text = (REPO / "src" / "SilverAndAsh.Core" / "Audio" / "SoundCues.cs").read_text(encoding="utf-8")
    return float(re.search(r"const float RestVolume = ([\d.]+)f;", text).group(1))


def messen(ordner=None, boss=None, db=None, rest=None):
    """(Zeilen je Datei [(gruppe, datei, lufs, spitze)], Musik {name: (I, M, spitze)}) mit den Faktoren des Spiels.

    db: {Gruppe oder Musikname: zusaetzliche Verstaerkung in dB} fuer Vorschlaege, die nur den Faktor aendern."""
    db = db or {}
    boss = boss_faktor() if boss is None else boss
    rest = rest_faktor() if rest is None else rest
    pfad = lambda d: Path(ordner) / d if ordner and (Path(ordner) / d).exists() else AUDIO / d
    gain = lambda v: 20 * math.log10(v * MASTER)
    zeilen, gesehen = [], set()
    for art, dateien in zuordnung().items():
        for d in dateien:
            if d in gesehen or not (AUDIO / d).exists():
                continue
            gesehen.add(d)
            m, _, spitze = momentan(pfad(d))
            plus = gain(1.0 if gruppe(art) in VORDERGRUND else rest) + db.get(gruppe(art), 0.0)
            zeilen.append((gruppe(art), d, m + plus, spitze + plus))
    musik = {}
    for name, (d, v) in MUSIK.items():
        m, i, spitze = momentan(pfad(d))
        g = gain(v * rest if v is not None else boss) + db.get(name, 0.0)
        musik[name] = (i + g, m + g, spitze + g)
    return zeilen, musik


def tabelle(zeilen, musik):
    z = ["| Gruppe | Dateien | Median lauteste 400 ms (LUFS) | von | bis | höchste Spitze dBFS |", "|---|---|---|---|---|---|"]
    for g in dict.fromkeys(z_[0] for z_ in sorted(zeilen)):
        w = [z_[2] for z_ in zeilen if z_[0] == g]
        z.append(f"| {g} | {len(w)} | {statistics.median(w):.1f} | {min(w):.1f} | {max(w):.1f} | "
                 f"{max(z_[3] for z_ in zeilen if z_[0] == g):.1f} |")
    z += ["", "| Musik | Lautheit ganzes Stück (LUFS) | lauteste 400 ms | Spitze dBFS |", "|---|---|---|---|"]
    z += [f"| {n} | {i:.1f} | {m:.1f} | {p:.1f} |" for n, (i, m, p) in musik.items()]
    return "\n".join(z)


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    a = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    a.add_argument("--ordner")
    a.add_argument("--boss", type=float)
    a.add_argument("--rest", type=float)
    a.add_argument("--dateien", action="store_true", help="auch jede Datei einzeln")
    o = a.parse_args()
    zeilen, musik = messen(o.ordner, o.boss, rest=o.rest)
    print(tabelle(zeilen, musik))
    if o.dateien:
        for g, d, m, p in sorted(zeilen):
            print(f"{g:32} {d:40} {m:7.1f} {p:6.1f}")
