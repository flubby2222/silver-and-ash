# Axthieb Runde 5 (#1103): Spalter, Feinschliff

Der Mensch hat in Runde 4 den Spalter gewählt. Die Bewegung bleibt: hoch, nach vorn in den Gegner, steckt, zurück. Dauer (33,6 Ticks), Treffer (Tick 8,4) und Ruhehaltung sind unverändert.

- Film: `vergleich.mp4`. Zuerst Runde 5 allein, dann heutiger Schwung | Runde 4 | Runde 5 (Echtzeit, dann 4x langsamer: schnell, aufgeladen und tödlich, im Laufen, Blick nach unten), zuletzt das Aufleuchten ohne und mit Verzögerung.
- „Heutiger Schwung“ zeigt die heutige Bewegung mit neuer Axt und neuer Ruhehaltung, damit nur die Bewegung verglichen wird.
- Bilder: `blatt.jpg`. Haltungswerte: `skripte/haltungen.json`, erzeugt von `skripte/mach.py`.

## Modelle: Runde 4 war halb alt

Runde 4 benutzte schon die Axt „A mit Haken“, aber die Faust aus Runde 13 von #1064 (mit dem beanstandeten dritten Daumenglied). Runde 5 benutzt Axt A (`a885a415`) und die abgenommene Faust aus Runde 14 (`3c0a6b72`), zusammen 1338 Dreiecke. Das Urteil zu Runde 5 gilt also für den Einbau.

## Was neu ist

1. **Arm:** Der Ärmel ist gerade (`skripte/aermel_gerade.py`, gleiches Netz, gleiche Textur). Das Handgelenk war gebrochen, weil der Stiel im Treffer zu flach lag: Stiel und Faust sind starr, also stand die Hand steil zum Arm. Der Stiel liegt jetzt 16 Grad steiler, der Axtkopf trifft nahezu denselben Ort (3 cm weiter vorn). Handgelenk höchstens 44 Grad, der Rest biegt sich am Stulpenende. Der Unterarm endet dort in einer Rundung, sonst stechen beide Rohre ineinander.
2. **Losreißen:** Der Kopf steht 5,8 Ticks fest, während der Stiel federt und dann hebelt. Danach kommt er in 1,7 Ticks frei und fängt sein Gewicht.
3. **Aufleuchten** erst beim Auftreffen, umschaltbar in der Probe.
4. **Ausholen:** Aufgeladen sind 93 % der Modellecken des Axtkopfs im Bild (Runde 4: 27 %), schnell 99 % (80 %).

## Phasen (Ticks, 60 je Sekunde)

| Phase | Ticks | Verlauf | Stiel nach vorn gekippt, schnell (aufgeladen) |
|---|---|---|---|
| Ausholen | 0–4,2 | abgebremst | -9 (-21) Grad |
| Hieb | 4,2–8,4 | beschleunigt, der Arm läuft vor, der Stiel kippt nach | 56 (60) |
| Treffer-Halt | 7 Bilder bei 8,4, macht das Spiel | steht | 56 (60) |
| Biss | bis 9,8 | abgebremst | 67 (71) |
| Federn | bis 10,9 und bis 12,0 | weich, Kopf steht | 62,5 / 66 (+4) |
| Hebeln | bis 15,6 | langsam an, Kopf steht | 78 (82) |
| Ruck | bis 17,3 | sofort schnell, abgebremst | 27 |
| Gewicht fangen | bis 19,6 | weich | 36 |
| Zurück | bis 27, setzt sich bis 33,6 | weich | 9, dann Ruhe |

## Treffer im Bild und Gegner, die sofort sterben

Schaden, Tod und Ton entstehen in `Core` bei Schwungbeginn, 8,4 Ticks bevor die Schneide ankommt. Das bleibt so. Nur das Bild wartet:

- **Gegner lebt:** Er leuchtet und zuckt beim Auftreffen. Das Leuchten verblasst schon während des Halts, das Zucken folgt danach.
- **Gegner stirbt bei Schwungbeginn** (schneller Hieb auf angeschlagene, aufgeladener Hieb auf gesunde Ghule): Für die Regeln ist er sofort tot. Im Bild steht er noch 8,4 Ticks still in seiner letzten Haltung, leuchtet dann auf, wird 7 Bilder gehalten und sinkt zusammen. Ohne Verzögerung sinkt er schon, bevor die Axt ihn berührt.
- **Weiter zu früh:** Lebensbalken und Trefferton. Das ist beim Einbau zu entscheiden; den Ton beurteilt der Mensch.
- Gorm leuchtet verzögert. Krypta-Wächter und Fledermaus habe ich nicht umgestellt.
- Die Probe verzögert jeden Treffer, auch den der Pistole. Beim Einbau darf nur der Nahkampftreffer der Axt warten.

## Geprüft

- `pruefe.py`, Vierteltick-Schritte, fünf Ladestufen, dazu das Halten: 0 Durchstiche durch Pistole und Pistolenarm, kein offenes Ärmelende, 0 Bildpunkte Blick in die Stulpe, Reichweite höchstens 0,264 m (Grenze 0,30). Die Gegenprobe schlägt erst bei 30 cm Verschiebung an (169 Durchstiche), bis 28 cm bleibt sie leer: Die Axt läuft weit vor der Pistole.
- Im Spiel gedreht und in den Phasen angesehen: Laufen, Sprung, Blick nach oben (55 Grad) und unten (38 Grad), dicht vor der Wand, Waffenwechsel im Schlag, starker Ghul, Gorm, Hieb ins Leere. Nichts sticht durch.
- Waffenwechsel im Schlag: Die Axt verschwindet sofort, die Klinge läuft auf der Schwunguhr weiter. So ist es heute schon.
- Ruhehaltung: `waffenhaltung_pruefen.py` misst mit geradem Ärmel dasselbe wie mit dem alten. Im Ruhebild ändert sich nur die Ecke des Ärmels unten links (PSNR 37 dB).

## Schwächen

- **Ins Leere:** Die Axt steckt und ruckt auch dann, wenn nichts getroffen wurde. Vorschlag: Ohne Treffer von Tick 9,8 direkt zum Punkt „Gewicht fangen“ gehen. Dafür braucht die Haltung die Auskunft „getroffen“, die `HitStop` schon hat. Nicht gebaut.
- **Nah am Gegner im Laufen:** Der Ghul läuft unter der Axt durch, weil er sich bis zum Auftreffen weiterbewegt. Der Hieb trifft im Bild dann über ihm.
- Der Ärmel füllt im Treffer weiter das linke untere Bildviertel, jetzt aber als ein gerader Arm.
- Beim aufgeladenen Ausholen ist der Haken am oberen Rand noch leicht angeschnitten.
- Beim Hebeln sieht man am linken Rand zwei bis drei Bilder lang eine Falte mit Zacken, wo Stulpe und Unterarm sich biegen.

## Einbau

**Modelle**
- `hunters_axe.glb` (Axt A) und die Faust aus #1064 nach `assets/models/`, Erzeuger nach `tools/models/`, dazu `assets/HERKUNFT.md`, Kartenbild und `icon_axe`.
- Der gerade Ärmel als eigene Datei, etwa `axe_sleeve.glb`. `club_hand.glb` bleibt für Keule und Peitsche. Umwandlung: `aermel_gerade.py`.

**Code**
- `WeaponPose.cs`, Eintrag `HuntersAxe`: neue Dateien, `BendsAtGrip` und `SleeveFollowsBend` aus, die `Rest…`-Werte durch die abgenommene Ruhehaltung ersetzen. `SwingShareOfCooldown` 0,7 und `StrikeEnd` 0,25 bleiben.
- Neue Klasse in `Core/Presentation`, etwa `AxeStrike`: Haltungen als Tabelle, dazu Handgelenk (25 Grad frei, 44 Anschlag), Stulpenende (20 frei, 34 Anschlag) und Schulterziel (-0,45 / -0,55 / -0,15). Vorlage ist `AxeStrikeProbe.cs` auf diesem Branch. Das Feld `roll` entfällt, es ist überall 0.
- Verzögerung des Treffers im Bild: Wartezeit aus `HitStop.SecondsToImpact`, nicht als feste Zahl. Stellen: `GhoulViews.cs`, `ModelGormView.cs`, `GormView.cs`, `CryptWardenReactions.cs`, `BatViews.cs`. Am besten eine gemeinsame Klasse in `Core`, die Ereignisse bis zum Auftreffen zurückhält.

**Tests, die folgen müssen**
- Laut Urteil an #1448 schlagen mit dem neuen Modell drei an: `AchsenScriptTests` zweimal, `AxeRestPoseTests` einmal. Mit neuer Ruhehaltung und neuem Hieb sind weitere aus `AxeRestPoseTests` betroffen (Drehung um 55 Grad, Griffneigung, Spitze am oberen Rand, Höhe des Schwungs), außerdem `AxeSleeveFollowsTests` und `MeleeHandleInCuffTests`. Das habe ich gelesen, nicht laufen lassen.
- `FirstPersonReachTests` muss auch mit Sprung, Ausweichen und Mausruck unter 0,30 m bleiben. Mein Wert 0,264 m gilt ohne diese Zuschläge.
- Neu: Kopf steht von Tick 9,8 bis 15,6 still; Anfang und Ende des Hiebs sind genau die Ruhehaltung; kein Sprung zwischen zwei Bildern; ein bei Schwungbeginn getöteter Ghul steht bis zum Auftreffen; ein Pistolentreffer wartet nicht.

**Regeln der Waffenhaltung, an die Abnahme vom 10.12. anzupassen**
- Regel 2 (Oberkante höchstens y = 80): Die Axt liegt bei 115.
- Regel 5 (Achse -15 bis 0 Grad): Die Axt liegt bei +6,4.
- Regeln 1, 3 und 4 sind bestanden (62,9 px, 0 px, 61,5 px).

## Neu drehen

Probe-Stand in Debug bauen, `skripte/foto/AxtSzenen.csproj` bauen (`-p:CoreDll=…`), dann `skripte/drehen.sh <Fassung> <Szene> <Ordner>` und `skripte/film.sh <Ordner> <Ziel>`.
