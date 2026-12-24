# Bildprobe: Rückmeldung für die Combo (Issue #1017)

Drei Entwürfe für zwei Anlässe: **beide Hände** (Nah- und Fernkampf am selben Gegner, #1016) und **Mehrfach-Kill** (#1015, noch nicht gebaut). Nichts davon ist eingebaut.

| Entwurf | Beide Hände | Mehrfach-Kill | Wort |
|---|---|---|---|
| E1 *Zange und Kerben* | zwei Klauen schnappen um das Fadenkreuz zu | je Toter fällt ein Sargnagel, Strich darunter | keines |
| E2 *Siegel und Glocke* | genietete Raute mit Messer und Pistole, rechts neben dem Geschehen | schwingende Glocke mit der Zahl | `PINCER`, `TOLL` |
| E3 *Zeichen am Gegner* | über dem Lebensbalken kreuzen sich Klingenhieb (links) und Kugel (rechts) | aus jeder Leiche steigt ein Sarg, die Reihe ist die Zahl | keines |

**Empfehlung: E3.** Es steht beim getroffenen Gegner, lässt ihn und das Fadenkreuz frei, und die beiden Zeichen (gekreuzt gegen Reihe) sind ohne Lesen zu unterscheiden. Es kostet beim Einbau am meisten (siehe unten). Soll es billig sein: E1.

## Bilder

- `uebersicht.png` – alle drei Entwürfe im Spielbild (1920×1080, halbiert).
- `e1-folge.png`, `e2-folge.png`, `e3-folge.png` – Zeitfolge (Erscheinen, Stehen, Vergehen) mit Ticks.
- `e1-film-960x540.mp4` usw. – Film in Echtzeit, 60 Bilder je Sekunde: erst die Combo, dann der Mehrfach-Kill.
- `einzeln/` – Stand je Entwurf und Anlass in 1920×1080 und 960×540.

Die Spielbilder sind echte Kämpfe nach den Regeln des Spiels (Szenen aus `werkzeug/StartupHook.cs`: Pistole, dann Messer am starken Ghul; ein Schuss der Donnerbüchse auf drei Ghule). Nur die Meldung ist darübergelegt, gezeichnet auf der 480-Zeilen-Fläche des HUD und mit Punktfilter vergrößert.

```
dotnet build -m:3
sh design/proben/grafik/combo-hud-1017/aufnehmen.sh tmp/combo
"<Blender>/5.3/python/bin/python.exe" design/proben/grafik/combo-hud-1017/entwuerfe.py tmp/combo
```

## Zeiten (Ticks, 60 je Sekunde) und schnelle Wiederholung

| | Erscheinen | Stehen bis | Vergangen bei | Kommt die Meldung erneut |
|---|---|---|---|---|
| E1 beide | 0–9 | 30 | 42 | Klauen setzen außen neu an, nie zwei Paare |
| E1 mehrfach | ein Nagel je 5 Ticks, Strich ab 17 | 60 | 72 | die neue Reihe ersetzt die alte |
| E2 beide | 0–6 | 48 | 60 | Plakette bleibt, blitzt 4 Ticks leer auf, Standzeit neu |
| E2 mehrfach | 0–14 (Glocke schwingt bis 36) | 66 | 78 | Zahl wird ersetzt, Glocke schwingt neu |
| E3 beide | 0–8 | 28 | 48 | ein Zeichen zur Zeit, es springt zum neuen Gegner |
| E3 mehrfach | 0–24 | 50 | 68 | die neue Reihe ersetzt die alte |

Treffen beide Anlässe im selben Tick zusammen (Messerhieb tötet mehrere), laufen sie nebeneinander: In E1 und E3 liegen sie auf verschiedenen Höhen, in E2 müsste der Mehrfach-Kill Vorrang haben (gleicher Platz). Vergehen ist kein weiches Ausblenden: E1 und E2 verlieren Pixel im Raster, E3 verweht als Asche nach oben (nach unten fiel sie auf den Gegner).

## Verdeckung (gemessen am Bild, 1920×1080)

| Entwurf | Anlass | Anteil am Bildschirm | vom Gegner beim Stehen | höchstens |
|---|---|---|---|---|
| E1 | beide | 0,26 % | 5,7 % | 6,6 % |
| E1 | mehrfach | 0,27 % | 0 % | 0 % |
| E2 | beide | 0,69 % | 2,5 % | 9,2 % |
| E2 | mehrfach | 0,53 % | 0 % | 0,2 % |
| E3 | beide | 0,32 % | 0 % | 0 % |
| E3 | mehrfach | 0,28 % | 0 % | 2,8 % (Särge starten an den Leichen) |

Gegner = rot aufblitzender Ghul bzw. Leichen in der Bildmitte, grob nach Farbe maskiert. Fadenkreuz, Lebensbalken oben links, Boss-Rahmen und HUD-Leisten unten berührt kein Entwurf. Den Hinweis `Reload [R]` lassen E1 und E2 frei; in E3 fliegt beim Aufsteigen kurz ein Sarg darüber.

## Farben

Nur Silber (Stufen des HUD-Rahmens), Bein und Dunkel. Rot, Gold, warmes Licht und die Stufenfarben bleiben unberührt.

## Schwächen

- **E1:** Die Klauen liegen beim Nahkampf um Kopf und Schultern des Gegners – jedes Zeichen am Fadenkreuz tut das. Ohne Wort muss man sie einmal lernen; sie ähneln einer Trefferanzeige. Die Nägel sind in 960×540 klein und können vor dem Balken eines zweiten Gegners stehen.
- **E2:** Der Blick muss zur Seite, die Plakette ist die größte Fläche und kann einen zweiten Gegner rechts verdecken. Im Zeichen verdeckt die Pistole das Messer zum großen Teil.
- **E3:** Die aufsteigenden Särge kreuzen für ein paar Ticks den Gegner und den Hinweis unter dem Fadenkreuz. Das Zeichen für beide Hände kann über Status-Zeiten und Schadenszahlen über dem Balken liegen. Ist der Gegner sehr nah oder groß, wandert es nach oben; Gorm hat keinen Balken über dem Kopf.
- **Alle:** Beurteilt an einem Ghul in einer leeren Halle, nicht im Gedränge, nicht am Boss und nicht am laufenden Spiel.

## Hinweise für den Einbau

- **`Core` braucht neue Ereignisse** (Abnahmekriterium: Die Anzeige reagiert nur auf Ereignisse aus `Core`). Für beide Hände gibt es heute keins: `Combo` ist nur ein Merker am Treffer (`GameWorld.Combat.cs`, `Damage`); `GhoulHit(…, Critical)` unterscheidet Combo und Kopftreffer nicht. Vorschlag: `ComboStruck(PlayerId, TargetId)` dort, auch beim tödlichen Treffer. Für #1015: ein Ereignis mit `PlayerId`, Zahl und – für E3 – den Orten der Getöteten.
- Koop: Jeder sieht nur seine eigenen Ereignisse.
- Ein eigener Baustein wie `DamageFeedback` (Ereignis startet neu, Zeit in Ticks, steht in der Pause), gezeichnet auf der HUD-Fläche; hinter Menü und Inventar nicht zeigen (wie `WorldHintRules`).
- Die Zeichen als Sprites in den HUD-Atlas (`tools/hud/`), das Vergehen als zwei bis drei gerasterte Fassungen; die Vielecke in `entwuerfe.py` sind die Vorlage.
- **E3 in zwei Schritten möglich:** zuerst fest über dem Fadenkreuz (Mitte, etwa 90 Flächenpixel höher), dann am Gegner verankert wie die Lebensbalken (`EnemyLifeBar.Anchor`), bei Gorm und Gegnern außerhalb des Bildes zurück auf den festen Platz.
- Der Klang zur Meldung ist Sache des Audiodesigns.
