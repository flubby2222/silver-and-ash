# Trailer für die Shopseite: Konzept und Drehbuch (Issue #958)

Stand 2026-12-23. Dazu gehört ein stummer Probeschnitt unter [design/proben/steam/trailer-958/](../../design/proben/steam/trailer-958/). Er ist eine Arbeitsgrundlage und nicht der Trailer, der auf Steam kommt.

## Was Steam vorgibt (gelesen am 2026-12-23)

### Trailer – [Trailer](https://partner.steamgames.com/doc/store/trailer)

| Punkt | Vorgabe |
|---|---|
| Auflösung | bis 1920 × 1080; 16:9 bevorzugt, 4:3 möglich |
| Bildrate | 30 / 29,97 oder 60 / 59,94 Bilder je Sekunde |
| Format | .mp4, .mov oder .wmv; H.264 mit AAC bevorzugt |
| Datenrate | hoch, ab 5000 kbit/s |
| Ton | Stereo, 44,1 oder 48 kHz |
| Länge | keine Unter- oder Obergrenze genannt |
| Inhalt des ersten Trailers | überwiegend Spielszenen, mit HUD; der Eindruck entsteht in weniger als zehn Sekunden; viele sehen ihn ohne Ton |
| Reihenfolge auf der Seite | die ersten beiden Trailer stehen vor den Screenshots |
| Mikrotrailer | Steam baut selbst 6 Sekunden aus sechs Ausschnitten von je 1 Sekunde des ersten Videos |
| Vorschaubild | eigenes Bild 1920 × 1080 (JPG/PNG) möglich, muss ein Bild aus dem Video sein |
| Einordnung | Kategorien *General/Cinematic*, *Teaser*, *Gameplay*, *Interview* |

Während Steam ein Video umwandelt, lässt sich das Spiel nicht veröffentlichen; also nicht am letzten Tag hochladen.

### Animierte Bilder – [Grafiken der Shopseite](https://partner.steamgames.com/doc/store/page/assets), [Beschreibung](https://partner.steamgames.com/doc/store/page/description), [Regeln für Grafiken](https://partner.steamgames.com/doc/store/assets/rules)

- Formate PNG, JPG, GIF, WEBP, MP4, WEBM; höchstens 12 Sekunden; empfohlene Breite 1170 Pixel (bis 4096); Videos in BT.709; Alternativtext.
- Gezeigt werden sie nur in „About This Game“ und in Sonderankündigungen, nicht in Capsules oder der Bibliothek.
- Unter 5 MB je Bild, Screenshots und GIFs zusammen unter 15 MB.
- Text in Bildern muss je Sprache vorliegen. Keine Links, keine nachgemachte Steam-Oberfläche.
- **Auf Capsules stehen nur Bild, Name und Untertitel.** Ein Datum gehört also nie auf eine Capsule, nur in die Beschreibung, in Ankündigungen oder nach außen (Discord, soziale Netze).

## Aufbau

Die ersten Sekunden sind Spiel, kein Logo. Die eine Aussage: **Klinge in der linken, Schusswaffe in der rechten Hand, und wer beides verschränkt, trifft kritisch.** Danach Gegner, Beute, Boss, am Ende der Name. Kein Datum im Trailer, damit er nicht veraltet.

31,6 Sekunden, 14 Szenen. Alles, was sie zeigen, gibt es heute im Spiel; „vorher“ nennt nur, was die Endaufnahme zusätzlich braucht. Das Bild je Szene steht im [Szenenblatt](../../design/proben/steam/trailer-958/szenenblatt.png).

| Sekunden | Szene (Clip) | Inhalt | Stand | Vorher für die Endaufnahme |
|---|---|---|---|---|
| 0,0–3,4 | Kombo (`combo`) | Ghule kommen näher, Pistole und Silberklinge im Wechsel, roter Blitz beim kritischen Treffer | vorhanden | Raumlicht (#1409, #1446), Ghule (#1456) |
| 3,4–4,9 | Axt (`axe`) | Schlag mit der Axt, dazu die Pistole | vorhanden | wie oben |
| 4,9–6,7 | Peitsche (`whip`) | Peitschenschlag auf Abstand | vorhanden | wie oben |
| 6,7–7,8 | Donnerbüchse (`blunderbuss`) | ein Schuss | vorhanden | Bot nachladen lassen, sonst steht „Reload [R]“ im Bild |
| 7,8–9,8 | Büchse (`horde`) | Schuss aus der Büchse, ein Ghul brennt | vorhanden | Raumlicht |
| 9,8–11,6 | Starke Ghule (`horde-b`) | zweite Horde | vorhanden | Ghule (#1456) |
| 11,6–13,2 | Fledermäuse (`bats`) | Angriff aus der Luft | vorhanden | Raumlicht; vor dem dunklen Gang sind sie klein schwer zu sehen |
| 13,2–15,2 | Überzahl (`strong`) | mehrere starke Ghule auf einmal | vorhanden | Requisiten (#1443, #1465, #1473) |
| 15,2–17,5 | Gruftwächter (`warden`) | er steigt aus dem Boden und kommt näher | vorhanden | Requisiten, Raumlicht; ein Angriff des Wächters sollte zu sehen sein |
| 17,5–21,7 | Truhe (`chest`) | die Strahlen steigen durch die Seltenheiten bis Rot (Vampiric) | vorhanden | Schatzraum mit Requisiten |
| 21,7–23,0 | Stufenaufstieg (`levelup`) | Auswahlfenster über dem Kampf | vorhanden | — |
| 23,0–25,4 | Bosstor (`portal`) | das Tor öffnet sich, dahinter Gorm | vorhanden | Gorm schaut beim Öffnen zur Seite; er sollte sich zum Spieler drehen |
| 25,4–28,6 | Gorm (`gorm-near`) | Ausholen, Bodenschlag, Treffer mit rotem Blitz | vorhanden | Licht im Bossraum |
| 28,6–31,6 | Name | abgenommene animierte Hauptcapsule mit „Silver & Ash“ | vorhanden | Ton (#907) |

## Was vor der Endaufnahme besser sein muss

Alle Szenen zeigen nur, was es heute im Spiel gibt. Gedreht werden kann also sofort; schöner wird es durch:

| Was | Issue | Wirkung im Trailer |
|---|---|---|
| Raumlicht und Kerzen | #1409, #1446 | Die Gänge sind gleichmäßig dunkel; Lichtinseln geben Tiefe und machen kleine Ansichten lesbar. Größter Gewinn. |
| Requisiten (Pakete 1 bis 3) | #1443, #1465, #1473 | Die Kämpfe spielen in leeren Steingängen, die sich kaum unterscheiden. |
| Überholte Ghule | #1456 | Die Ghule sind in fast jeder Szene das Hauptmotiv. |
| Texturen mit Übergängen, Erdraum | #1413, #1416 | Mehr unterscheidbare Orte. |
| Ton und Musik | #907 | Der Probeschnitt ist stumm. Für Steam braucht der Trailer Ton, den der Mensch per Hörprobe abnimmt. |

Die endgültige Aufnahme sollte deshalb erst nach Raumlicht und Requisiten laufen. Spätestens zur öffentlichen Shopseite (26. April 2027, [ADR 0013](../entscheidungen/0013-steam-fahrplan-demo-und-1-0.md)) muss sie stehen.

## Aufnahme und Schnitt wiederholen

Ein Schnittwerkzeug von außen ist **nicht nötig**: Das vorhandene `ffmpeg` schneidet, hängt aneinander und kodiert, die Schrift kommt aus `tools/steam/schrift.py`. Auch die Tonspur ließe sich mit `ffmpeg` darunterlegen.

```sh
dotnet build -c Debug src/SilverAndAsh.Game
export BLENDER="<Pfad zu blender.exe>"
python tools/steam/trailer.py film            # alle Clips, ohne Fenster und ohne Ton, etwa 20 Minuten
python tools/steam/trailer.py blatt combo 10  # Bildfolge eines Clips ansehen
python tools/steam/trailer.py schnitt         # probeschnitt.mp4 und szenenblatt.png
python tools/steam/trailer.py gifs            # die zwei GIF-Entwürfe
```

- Die Szenen `trailer-*` liegen in `SteamTrailerScenes.cs` auf dem Branch `chore/trailer-probe-958`, im Commit „NICHT FÜR MAIN“. Sie lassen einen Bot spielen; jede Aufnahme ist aus Seed und Simulation wiederholbar.
- Schnittliste, Endkarte und GIF-Zeilen stehen als Tabellen in `tools/steam/trailer.py`.
- Probeschnitt in 1280 × 720; für Steam mit `TRAILER_FENSTER=1920x1080` neu filmen und in `trailer.py` die Qualität (`CRF`) so wählen, dass mindestens 5000 kbit/s herauskommen.

## Die zwei GIF-Entwürfe

Beide zeigen die abgenommene animierte Hauptcapsule (Schleife 12 s) mit einem Schriftband darunter. 616 × 416, 10 Bilder je Sekunde, je 2,4 MB.

| Datei | Zeile | Herkunft des Datums |
|---|---|---|
| `gif-demo.gif` | FREE DEMO - MID-MAY 2027 | ADR 0013: Demo öffentlich Mitte Mai 2027 |
| `gif-release.gif` | FULL RELEASE - DATE TBA | **Platzhalter**: 1.0 hat keinen Termin |

Für den Upload in „About This Game“ empfiehlt Steam 1170 Pixel Breite. Als GIF wird die Hauptcapsule dann rund 7,5 MB groß und reißt die 5-MB-Grenze; dafür also MP4 oder WEBM nehmen.

## Offene Fragen an den Menschen

1. Datum des Vollspiels: bleibt „TBA“, oder entfällt das zweite Bild, bis es einen Termin gibt?
2. Soll die Demo-Zeile „Mid-May 2027“ heißen, obwohl sie an der Schwelle vom 26. April hängt (ADR 0013)? Ein öffentliches Datum lässt sich schlecht zurücknehmen.
3. Darf der Trailer eine kurze Schriftzeile zur Kombo bekommen (etwa „BLADE + PISTOL = CRITICAL“)? Ohne Ton und ohne Text ist der rote Blitz leicht für einen gewöhnlichen Treffer zu halten.
