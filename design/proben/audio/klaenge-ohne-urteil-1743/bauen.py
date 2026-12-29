#!/usr/bin/env python3
"""Hoerprobe #1743: die Klaenge im Spiel, zu denen noch kein Urteil vorliegt - zwei Filme und je Klang eine Datei.

    python design/proben/audio/klaenge-ohne-urteil-1743/bauen.py --ziel <Vorlagen-Ordner>

An den Klaengen aendert sich nichts. Zuordnung aus SoundPack.cs, Faktoren aus SoundCues.cs und balance.json
(tools/audio/spielmix.py), Abstaende wie im Spiel (balance.json). Film aus tools/audio/spielton_film.py: je Nummer
erst allein, dann mit der Musik, die im Spiel dabei laeuft (Katakomben; bei Gorm die Bossmusik, Phase 2).
Pegel = Datei x SoundBoard.VolumeOf x MasterVolume, alle Regler auf 100 %, Klang direkt beim Spieler (bis 2 m).
Braucht ffmpeg im PATH.
"""
import argparse
import contextlib
import datetime
import io
import json
import math
import re
import subprocess
import sys
import wave
from array import array
from pathlib import Path

REPO = Path(__file__).resolve().parents[4]
sys.path.insert(0, str(REPO / "tools" / "audio"))
import spielmix  # noqa: E402  (also redirects temporary files to tmp/t of this worktree)
import spielton_film  # noqa: E402

SR = spielton_film.SR
AUDIO = REPO / "assets" / "audio"


def nacheinander(stuecke, abstand):
    """[(t, Datei)] mit festem Abstand."""
    return [(i * abstand, datei) for i, datei in enumerate(stuecke)]


def p1(*namen):
    return [f"p1-{name}.wav" for name in namen]


# Teil -> [(Kurzname fuer die Datei, Name im Bild, wann im Spiel, [(t, Datei)])]. Abstaende: balance.json (Pistole 0,7 s,
# geweiht doppelt so schnell, Klinge 0,4 s Pause), Player.StepsPerSecond 2, Bat.FlapInterval 0,4 s, Gorm 2 m je
# Schritt bei 2,5 m/s. Spielarten: nie zweimal hintereinander dieselbe (SoundCues.NextVariant).
SPIELER = [
    ("schritte", "Schritte", "beim Gehen, zwei je Sekunde, links und rechts im Wechsel",
     nacheinander(p1("schritt-l1", "schritt-r1", "schritt-l2", "schritt-r2", "schritt-l3", "schritt-r3"), 0.5)),
    ("pistole", "Pistolenschuss", "drei Schüsse im Abstand der Pistole",
     nacheinander(p1("schuss-1", "schuss-2", "schuss-3"), 0.7)),
    ("pistole-geweiht", "Geweihter Schuss", "mit Weihmunition: doppelt so schnell",
     nacheinander(p1("schuss-geweiht-1", "schuss-geweiht-2", "schuss-geweiht-1", "schuss-geweiht-2"), 0.35)),
    ("nachladen-anfang", "Nachladen, Anfang", "beim Drücken von R (Pistole, Gewehr, Donnerbüchse)",
     nacheinander(p1("nachladen-start", "nachladen-start"), 1.0)),
    ("nachladen-fertig", "Nachladen, fertig", "wenn die Waffe wieder geladen ist",
     nacheinander(p1("nachladen-bereit", "nachladen-bereit"), 1.0)),
    ("klinge-schwung", "Klinge, Schwung", "Schlag ins Leere",
     nacheinander(p1("schwung-1", "schwung-2", "schwung-1"), 0.5)),
    ("klinge-treffer", "Klinge, Treffer", "Klinge trifft einen Gegner",
     nacheinander(p1("treffer-1", "treffer-2", "treffer-3"), 0.5)),
    ("sprung", "Sprung", "beim Absprung", nacheinander(p1("sprung", "sprung"), 1.0)),
    ("landung", "Landung", "nach einem Sprung oder Fall ab 0,6 m", nacheinander(p1("landung", "landung"), 1.0)),
    ("dash", "Dash und Ausweichen", "Shift, in der Luft wie am Boden", nacheinander(p1("dash", "dash"), 1.0)),
    ("schmerz", "Schmerz", "der Spieler wird getroffen", nacheinander(p1("schmerz", "schmerz"), 1.0)),
    ("tuer", "Tür öffnen", "eine gewöhnliche Tür", [(0.0, "p1-tuer-oeffnen.wav")]),
    ("kiste", "Kiste öffnen", "beim Öffnen, vor dem (abgenommenen) Klang der Enthüllung",
     [(0.0, "p1-kiste-oeffnen.wav")]),
    ("phiole", "Aufheben, Blutphiole", "Phiole aufgehoben", [(0.0, "p1-aufheben-phiole.wav")]),
    ("weihmunition", "Aufheben, Weihmunition", "Weihmunition aufgehoben", [(0.0, "p1-aufheben-weihmunition.wav")]),
    ("schluessel", "Aufheben, Schlüssel", "Schlüssel aufgehoben", [(0.0, "p1-aufheben-schluessel.wav")]),
    ("ausruestung", "Aufheben, Ausrüstung", "Stück mit F genommen (jede Stufe)",
     [(0.0, "p1-aufheben-ausruestung.wav")]),
    ("menue-klick", "Menüklick", "Auswahl im Menü wechselt", nacheinander(p1(*["menue-klick"] * 4), 0.3)),
    ("weihe-ende", "Ende der Weihe", "die Wirkung der Weihmunition läuft ab", [(0.0, "p1-weihe-ende.wav")]),
]
GEGNER = [
    ("ghul-entdeckt-2", "Ghul entdeckt dich, 2. Spielart", "nur diese; die 1. ist seit 19.11. angenommen",
     [(0.0, "p1-ghul-entdecken-2.wav")]),
    ("ghul-stirbt-2", "Ghul stirbt, 2. Spielart", "nur diese; die 1. ist seit 19.11. angenommen",
     [(0.0, "p1-ghul-sterben-2.wav")]),
    ("fledermaus-flattern-2", "Fledermaus, Flügelschlag 2. Spielart", "nur diese; die 1. ist seit 19.11. angenommen",
     nacheinander(p1(*["fledermaus-flattern-2"] * 3), 0.8)),
    ("gorm-schritt", "Gorm, Schritte", "beim Gehen, beide Spielarten im Wechsel",
     nacheinander(p1("gorm-schritt-1", "gorm-schritt-2", "gorm-schritt-1", "gorm-schritt-2"), 0.8)),
    ("gorm-ankuendigung-schwung", "Gorm, Ankündigung Kettenschwung", "er lässt die Kette kreisen",
     [(0.0, "p1-gorm-ankuendigung-schwung.wav")]),
    ("gorm-ankuendigung-wurf", "Gorm, Ankündigung Hakenwurf", "vor dem Wurf", [(0.0, "p1-gorm-ankuendigung-wurf.wav")]),
    ("gorm-aufschlag", "Gorm, Aufschlag", "Keule auf den Boden, auch Sturmlauf gegen Wand",
     [(0.0, "p1-gorm-aufschlag.wav")]),
    ("gorm-kette", "Gorm, Kettenschwung", "die Kette schlägt herum", [(0.0, "p1-gorm-kette.wav")]),
    ("gorm-haken-wurf", "Gorm, Haken fliegt", "beim Wurf", [(0.0, "p1-gorm-haken-wurf.wav")]),
    ("gorm-haken-treffer", "Gorm, Haken trifft", "der Haken trifft den Spieler",
     [(0.0, "p1-gorm-haken-treffer.wav")]),
    ("gorm-treffer-2", "Gorm getroffen, 2. Spielart", "am Körper; die 1. ist seit 19.11. angenommen",
     nacheinander(p1("gorm-treffer-2", "gorm-treffer-2"), 1.0)),
    ("gorm-treffer-kopf", "Gorm am Kopf getroffen", "kritischer Treffer",
     nacheinander(p1("gorm-treffer-kopf", "gorm-treffer-kopf"), 1.0)),
]
# Abgenommene Dateien, die seit #1475 und #1737 auch anderswo klingen - "vorlaeufig" (SoundCues.cs, Audio Bible).
VORLAEUFIG = [
    ("stroh-treffer", "Strohbett getroffen (vorläufig)", "Klang vom Zerfallen; als Treffer noch nie gehört",
     nacheinander([f"bruch-stroh-{i}.wav" for i in (1, 2, 3)], 1.0)),
    ("tisch-dash", "Dash gegen den Tisch (vorläufig)", "kleines Holz knackt, der Tisch bleibt stehen",
     nacheinander([f"bruch-holz-klein-{i}.wav" for i in (1, 2)], 1.0)),
]
TEILE = [("film-1-spieler.mp4", "Teil 1: Spieler und Bedienung", "0x2f3f5c", SPIELER),
         ("film-2-gegner.mp4", "Teil 2: Gegner und zwei vorläufige Verwendungen", "0x5c2f33", GEGNER + VORLAEUFIG)]


def wert(muster, pfad):
    return float(re.search(muster, pfad.read_text(encoding="utf-8")).group(1))


def schreibe(pfad, x):
    with wave.open(str(pfad), "wb") as w:
        w.setparams((1, 2, SR, 0, "NONE", ""))
        w.writeframes(array("h", (max(-32767, min(32767, round(v * 32767))) for v in x)).tobytes())


def mische(einsaetze, pegel, gelesen):
    """Die Folge eines Klangs im Spielpegel als eine Spur."""
    ende = max(t + len(gelesen[d]) / SR for t, d in einsaetze)
    x = [0.0] * math.ceil(ende * SR)
    for t, datei in einsaetze:
        ab = round(t * SR)
        for i, v in enumerate(gelesen[datei][:len(x) - ab]):
            x[ab + i] += v * pegel
    return x


class Musik:
    """Liefert fortlaufend Stuecke einer Musik-Schleife mit weichen Raendern."""

    def __init__(self, datei, pegel, ab=0.0, bis=None, ordner=None):
        alles = spielton_film.lese(AUDIO / datei, ordner)
        self.x = alles[int(ab * SR): int(bis * SR) if bis else len(alles)]
        self.pegel, self.pos = pegel, 0

    def stueck(self, dauer, ein=0.2, aus=0.35):
        n = round(dauer * SR)
        y = [self.x[(self.pos + i) % len(self.x)] * self.pegel for i in range(n)]
        self.pos = (self.pos + n) % len(self.x)
        for i in range(round(ein * SR)):
            y[i] *= i / (ein * SR)
        for i in range(round(aus * SR)):
            y[n - 1 - i] *= i / (aus * SR)
        return y


def main():
    a = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    a.add_argument("--ziel", required=True)
    ziel = Path(a.parse_args().ziel).resolve()
    einzeln = ziel / "einzeln"
    einzeln.mkdir(parents=True, exist_ok=True)

    cues = REPO / "src" / "SilverAndAsh.Core" / "Audio" / "SoundCues.cs"
    master = wert(r"const float MasterVolume = ([\d.]+)f;", cues)
    rest = spielmix.rest_faktor()
    boss = spielmix.boss_faktor()

    # Nur Dateien, die das Spiel heute wirklich spielt (Klangpaket 1).
    im_spiel = {d for dateien in spielmix.zuordnung().values() for d in dateien}
    fehlt = sorted({d for _, _, _, teil in TEILE for e in teil for _, d in e[3]} - im_spiel)
    if fehlt:
        sys.exit(f"nicht (mehr) in SoundPack.cs: {fehlt}")

    ordner = spielton_film.arbeitsordner.neu("k1743-")
    gelesen = {}
    for _, _, _, teil in TEILE:
        for _, _, _, einsaetze in teil:
            for _, d in einsaetze:
                if d not in gelesen:
                    gelesen[d] = spielton_film.lese(AUDIO / d, ordner)
    katakomben = Musik("musik-katakomben.ogg", rest * master, ordner=ordner)       # CatacombsMusicVolume = RestVolume
    bossmusik = Musik("musik-boss-r43.ogg", boss * master, 48.0, 64.0, ordner=ordner)  # Takte 25-32 = Phase 2

    zeilen, meldungen, nr = [], [], 0
    for film, titel, farbe, teil in TEILE:
        abschnitte, anfang, marken = [], 0.0, []
        for kurz, name, wann, einsaetze in teil:
            nr += 1
            gorm = kurz.startswith("gorm-")
            pegel = (1.0 if gorm else rest) * master          # Gorm: SoundBoard.ForegroundVolume
            folge = einzeln / f"{nr:02d}-{kurz}.wav"
            schreibe(folge, mische(einsaetze, pegel, gelesen))
            dauer = max(t + len(gelesen[d]) / SR for t, d in einsaetze)
            mit = 0.4 + dauer + 0.7                            # Beginn der Musik
            musik = Path(ordner) / f"musik{nr:02d}.wav"
            schreibe(musik, (bossmusik if gorm else katakomben).stueck(dauer + 1.4))
            laenge = math.ceil((mit + dauer + 1.5) * 30) / 30
            abschnitte.append({
                "titel": f"{nr}   {name}", "unter": wann, "farbe": farbe,
                "laenge": laenge,
                "klaenge": [{"t": 0.4, "datei": str(folge), "pegel": 1.0, "name": f"{nr}  {name}  -  allein"},
                            {"t": mit, "datei": str(musik), "pegel": 1.0},
                            {"t": mit + 0.6, "datei": str(folge), "pegel": 1.0,
                             "name": f"{nr}  {name}  -  mit Musik"}]})
            marken.append((nr, name, anfang + 0.4, anfang + mit + 0.6))
            anfang += math.ceil(laenge * 30) / 30
            lauteste, _, spitze = spielmix.momentan(folge)
            zeilen.append((nr, name, film, folge.name, sorted({d for _, d in einsaetze}), lauteste, spitze))
        plan = Path(ordner) / f"{film}.json"
        plan.write_text(json.dumps({"fuss": f"#1743  {titel.split(':')[0]}  -  erst allein, dann mit Musik  -  Pegel wie im Spiel, Regler 100 %",
                                    "abschnitte": abschnitte}, ensure_ascii=False), encoding="utf-8")
        aus = io.StringIO()
        with contextlib.redirect_stdout(aus):
            spielton_film.main(plan, ziel / film)
        kopf = aus.getvalue().splitlines()[0]
        print(kopf)
        meldungen.append((film, titel, kopf.split(": ", 1)[1], marken))

    referenz, musik_lufs = [], {}
    for name, datei, faktor in (("Katakomben-Musik", "musik-katakomben.ogg", rest * master),
                                ("Bossmusik", "musik-boss-r43.ogg", boss * master)):
        _, ganz, _ = spielmix.momentan(AUDIO / datei)
        musik_lufs[name] = ganz + 20 * math.log10(faktor)
        referenz.append(f"{name} {ganz + 20 * math.log10(faktor):.1f} LUFS (ganzes Stück)")

    commit = subprocess.run(["git", "rev-parse", "--short=8", "HEAD"], cwd=REPO, capture_output=True, text=True,
                            check=True).stdout.strip()
    zeit = {n: (film, allein, mit) for film, _, _, marken in meldungen for n, _, allein, mit in marken}
    # Deutlich unter der Musik: lauteste 400 ms gegen das ganze Stueck, das dabei laeuft.
    leise = [str(n) for n, _, _, folge, _, lauteste, _ in zeilen
             if lauteste < musik_lufs["Bossmusik" if "-gorm-" in folge else "Katakomben-Musik"] - 8]
    mmss = lambda s: f"{int(s) // 60}:{int(s) % 60:02d}"
    z = ["# Klänge im Spiel ohne Urteil (#1743)", "",
         "**Frage:** Je Nummer: passt der Klang so, oder was soll anders sein?", "",
         f"Zweig `chore/klaenge-ohne-urteil-1743`, Commit `{commit}`, Stand {datetime.date.today():%d.%m.%Y}. Skript "
         "`design/proben/audio/klaenge-ohne-urteil-1743/bauen.py`. An den Klängen ist nichts geändert.", "",
         "## Filme"]
    z += [f"- `{film}` - {titel}, {laenge.split(', ')[0]}; {laenge.split(', ', 1)[1]}"
          for film, titel, laenge, _ in meldungen]
    z += ["- `einzeln/` - je Nummer eine Datei (die Folge wie im Film, Spielpegel, ohne Musik)", "",
          "Teil 1 ist die Liste des Issues (dazu Kiste öffnen). Teil 2 sind Gegner-Dateien, die in keiner Hörprobe "
          "waren (Hörprobe #392 vom 19.11. hatte nur je eine Fassung); Gorms Paket wurde am 25.12. nur als "
          "Lautstärke-Mischung abgenommen.",
          f"Die letzten zwei Nummern ({nr - 1} und {nr}) sind abgenommene Dateien an einer neuen Stelle, im Code "
          "und in der Audio Bible als vorläufig vermerkt.", "",
          "| Nr. | Klang | Film, allein / mit Musik | Einzeldatei | Datei im Spiel (`assets/audio/`) | "
          "lauteste 400 ms (LUFS) | Spitze (dBFS) |", "|---|---|---|---|---|---|---|"]
    for n, name, film, folge, dateien, lauteste, spitze in zeilen:
        _, allein, mit = zeit[n]
        z.append(f"| {n} | {name} | {film.split('-')[1]}: {mmss(allein)} / {mmss(mit)} | `einzeln/{folge}` | "
                 f"{', '.join(f'`{d}`' for d in dateien)} | {lauteste:.1f} | {spitze:.1f} |")
    z += ["", f"Zum Vergleich, im selben Spielpegel: {'; '.join(referenz)}. Gemessen, nicht gehört.", "",
          "## Schwächen und Grenzen",
          f"- Mehr als 8 dB unter der Musik gemessen, im Spielmix vielleicht schwer zu hören: Nr. {', '.join(leise)}.",
          "- Beide Filme zusammen dauern länger als zwei Minuten; jeder für sich bleibt darunter.",
          "- Pegel: Datei × 0,631 (Gorm × 1) × Master 0,7, alle Regler 100 %, Klang direkt beim Spieler. Im Spiel "
          "werden Klänge mit Ort ab 2 m leiser und kommen von der Seite.",
          "- Der Film ist mono. Bei Gorm läuft die Bossmusik (Phase 2) statt der Katakomben-Musik.",
          "- Menüklick: im Spiel läuft dabei die Titelmusik oder die gedämpfte Musik des Pausenmenüs.",
          "- Sturmlauf-Ankündigung (Brüllen) und abprallende Angriffe (Messer an Stein) nutzen angenommene Dateien.",
          "- Hörprobe 9 (17.11., „1b, 2a (kein Treffer), 2b (Treffer)“) galt den Skizzen der Palette, nicht diesen "
          "Dateien.",
          "- Weggelassen: die alten Dateien (`pistole.wav`, `schritt-*.wav`, `klinge-*.wav`, "
          "`ghul-ankuendigung.wav`), seit #1572 nicht mehr geladen; Armbrust-Skelett und Todesklang des "
          "Gruftwächters (PR #1776, abgenommen); alle übrigen Klänge haben ein eigenes Urteil."]
    (ziel / "INFO.md").write_text("\n".join(z) + "\n", encoding="utf-8")
    print(f"{ziel / 'INFO.md'}: {nr} Nummern")


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    main()
