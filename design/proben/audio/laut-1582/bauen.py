#!/usr/bin/env python3
"""Hoerprobe #1582: Bossmusik, Gorms Geraeusche und Truhen-Enthuellung lauter - zwei Vorschlaege.

    python design/proben/audio/laut-1582/bauen.py          Dateien nach tmp/laut/<a|b>/, mix.md mit den Messwerten

Lauter wird nur die Datei (Verstaerkung, dahinter ein Begrenzer mit Vorausschau: Spitze bleibt unter der Decke),
kein neuer Klang und keine neue Komposition. Die Dateien sind aus assets/audio abgeleitet und jederzeit neu
erzeugbar, deshalb liegen sie in tmp/ und nicht im Repository.
"""
import subprocess
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
REPO = HERE.parents[3]
sys.path.insert(0, str(REPO / "tools" / "audio"))
import spielmix  # noqa: E402

AUDIO = REPO / "assets" / "audio"
ZIEL = REPO / "tmp" / "laut"

# boss/truhe: Verstaerkung in dB; gorm: so viel lauter soll jede Datei werden (Verstaerkung wird gesucht, weil der
# Begrenzer bei Dateien mit Spitze am Anschlag einen Teil schluckt); "rest" wird im Spiel ueber den Faktor leiser.
VORSCHLAG = {
    "a": {"boss": 5.0, "gorm": 7.0, "truhe": 10.0, "rest": 0.0},
    "b": {"boss": 3.0, "gorm": 5.0, "truhe": 7.0, "rest": -4.0},
}
HOECHSTENS = 14.0   # mehr Verstaerkung in den Begrenzer macht aus einem Schlag ein Brett
DECKE = {"boss": -8.5, "gorm": -3.5, "truhe": -1.5}   # Spitze der Datei in dBFS; Boss spielt mit x 1,39 - tiefer als noetig, damit die Summe nicht uebersteuert


def laute(quelle, ziel, db, decke, codec):
    kette = f"volume={db}dB,alimiter=limit={10 ** (decke / 20):.4f}:attack=3:release=80:level=false:latency=true"
    subprocess.run(["ffmpeg", "-hide_banner", "-nostdin", "-v", "error", "-y", "-i", str(quelle), "-af", kette, "-ar", "44100",
                    *codec, str(ziel)], check=True, timeout=600)


def um(quelle, ziel, mehr, decke, codec):
    """Verstaerkung in Schritten suchen, bis die Datei um `mehr` dB lauter ist (oder HOECHSTENS erreicht)."""
    vorher = spielmix.momentan(quelle)[0]
    db = mehr
    while True:
        laute(quelle, ziel, db, decke, codec)
        spielmix._GEMESSEN.pop(str(ziel), None)
        if spielmix.momentan(ziel)[0] - vorher >= mehr - 0.3 or db >= HOECHSTENS:
            return db
        db = min(HOECHSTENS, db + 1.0)


def dateien():
    """{Gruppe: [Dateinamen]} der drei lauteren Gruppen."""
    return {
        "gorm": sorted(p.name for p in AUDIO.glob("p1-gorm-*.wav")),
        "truhe": sorted(p.name for p in AUDIO.glob("kiste-enthuellung-*.wav")) + ["kiste-freigeschaltet.wav"],
        "boss": ["musik-boss-r43.ogg"],
    }


def main():
    for name, werte in VORSCHLAG.items():
        ordner = ZIEL / name
        ordner.mkdir(parents=True, exist_ok=True)
        for gruppe, liste in dateien().items():
            codec = ["-c:a", "libvorbis", "-q:a", "6"] if gruppe == "boss" else ["-c:a", "pcm_s16le", "-ac", "1"]
            for d in liste:
                if gruppe == "gorm":
                    um(AUDIO / d, ordner / d, werte[gruppe], DECKE[gruppe], codec)
                else:
                    laute(AUDIO / d, ordner / d, werte[gruppe], DECKE[gruppe], codec)
    teile = ["# Lautheit im Spielmix (tools/audio/spielmix.py, direkt beim Spieler, Master 0,7)\n",
             "## Heute\n", spielmix.tabelle(*spielmix.messen(rest=1.0))]
    for name, werte in VORSCHLAG.items():
        rest = {g: werte["rest"] for g, _ in spielmix.GRUPPEN if g not in ("Gorm", "Truhe: Enthüllung")}
        rest["Welt und Menü"] = werte["rest"]
        rest.update({m: werte["rest"] for m in spielmix.MUSIK if m != "Bosskampf"})
        teile += [f"\n## Vorschlag {name.upper()} (Dateien: Boss +{werte['boss']:.0f} dB, Gorm je Datei bis +{werte['gorm']:.0f} dB lauter, "
                  f"Truhe +{werte['truhe']:.0f} dB; alles andere {werte['rest']:.0f} dB)\n",
                  spielmix.tabelle(*spielmix.messen(ZIEL / name, db=rest, rest=1.0))]
    (HERE / "mix.md").write_text("\n".join(teile) + "\n", encoding="utf-8", newline="\n")


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    main()
