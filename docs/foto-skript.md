# Foto-Skript

Das Spiel kann sich selbst fotografieren: Es baut eine festgelegte **Szene** mit festem Seed auf, lässt die Simulation eine festgelegte Zahl von Ticks laufen, speichert zwei PNG-Dateien und beendet sich – ohne Maus, Tastatur oder Zuschauer. Gedacht für Tester (Bildschirmfotos zu jedem sichtbaren PR), Designer (Probestücke „wie im Spiel“) und die Leitung (Stil-Vergleiche). Issue #224.

## Aufruf

```
dotnet run --project src/SilverAndAsh.Game -- --photo ghoul-4m --out tmp\fotos\ghoul-1
```

```
dotnet run --project src/SilverAndAsh.Game -- --photo all --out tmp\fotos\lauf-1
```

```
dotnet run --project src/SilverAndAsh.Game -- --photo list
```

- `--photo <szene>` – eine Szene; `all` – alle nacheinander; `compare` – die Vergleichsszenen in allen Bild-Varianten (siehe unten); `list` – Namen und Beschreibung aller Szenen ausgeben (ohne Fenster).
- `--out <ordner>` – wohin die Bilder kommen. Ohne `--out`: `%LOCALAPPDATA%\SilverAndAsh\photos` (auf C:). **Sitzungen geben immer `--out` an und schreiben in den eigenen Worktree unter `tmp\`** (Issue #1442), sonst bleiben die Bilder auf C: liegen; ein relativer Pfad wie `tmp\fotos\lauf-1` gilt ab dem Ordner, in dem der Befehl läuft. **Nie committen.** Der Ordner von `--out` muss **leer oder neu** sein (Issue #639); liegt schon etwas darin, bricht das Spiel vor dem ersten Bild mit Exit-Code `1` und der Meldung „The folder for the pictures is not empty: …“ ab (ohne den Vorsatz „Could not load the level“ anderer Startfehler, Issue #651) – sonst lägen Bilder eines früheren Laufs neben den neuen und würden versehentlich mit ihnen verglichen. Für jeden Lauf also einen neuen Ordner nehmen (`lauf-2`, `vergleich-2` …). Der Standardordner ohne `--out` wird nicht geprüft; dort überschreibt jede Szene nur ihre eigenen zwei Dateien. Clips (`--clip`) räumen ihre Einzelbilder weiter selbst weg (siehe unten). **Bekommt eine Option eine neue Bedingung** wie diese, gehören alle Beispiele der Option in der Doku in denselben PR (`git grep -n -e "--out" -- docs`); sonst führen alte Beispiele beim zweiten Lauf in den neuen Fehler (Issue #651).
- **Nicht beschreibbarer Ordner** (Issue #231): Ist der Ordner eine Datei, liegt eine Datei auf dem Weg dorthin oder fehlen die Rechte, bricht der Start **vor dem Fenster** mit `Cannot write into the folder '…': <Grund> Choose another folder with '--out'.` und Exit-Code `1` ab. Dazu legt der Start den Ordner an, schreibt eine Probedatei hinein und löscht sie wieder; bei `--clip` auch in den Unterordner jeder Szene. Dasselbe gilt für `--input-script` mit `--hidden`.
- **`--level`, `--seed` und `--give` gelten nur fürs Spielen** (Issue #231): Die Szenen von `--photo`, `--clip` und `--bench` bringen ihre eigenen Welten mit, deshalb lehnt der Start die Kombination mit einer Meldung ab. Ausnahme ist `--room <datei> --photo entrance`: Dort wählt `--seed` die Aufstellung; `--give` wird angenommen, ändert das Bild aber nicht.
- **Log:** Foto-, Clip-, Bench- und Rauchtest-Läufe des Spiels (`--photo`, `--clip`, `--bench`, `--smoke`) schreiben ihr Log nach `%TEMP%\SilverAndAsh-tools\logs` (die zehn neuesten Dateien bleiben, wie sonst auch) und nicht in `%LOCALAPPDATA%\SilverAndAsh\logs`: Dort behält das Spiel nur die zehn neuesten Dateien, und jeder Foto-Lauf würde ein Log einer echten Spielrunde verdrängen (Issue #1295). Wer nach einem Foto-Lauf eine Meldung sucht, schaut dort nach. Die Wahl trifft `LogFolder` in `Core`. Alle anderen Starts (ohne Option, `--room`, `--showroom`, `--course`, `--level`, `--input-script` ohne `--hidden`) loggen weiter in den echten Ordner.
- Pro Szene entstehen zwei Dateien:
  - `<szene>.png` – das 3D-Bild in Spielauflösung (854 × 480), so wie es die Grafikkarte zeichnet, ohne HUD.
  - `<szene>-screen.png` – das ganze Fenster (1280 × 720) mit HUD, Karte, Inventar usw. **Schilder** (Musterraum, Prüfstrecke) und der Name des Levels stehen nur hier: Sie werden über das 3D-Bild gelegt und fehlen in `<szene>.png`.
  - Blickwinkel (70° senkrecht), Höhe des 3D-Bilds (480 Zeilen) und Startfenster (1280 × 720) stehen an einer Stelle, `CameraFrame` in Core (Issue #736); Spiel und Tests der Fotos rechnen damit.
- `--window <breite>x<höhe>` – andere Fenstergröße, z. B. `--window 2240x960` für 21:9. Das 3D-Bild behält 480 Zeilen, seine Breite folgt der Form des Fensters (21:9 → 1120, 16:10 → 768, 4:3 → 640; #350). Das Fenster muss ganz auf den Bildschirm passen, sonst ist das Fensterbild abgeschnitten. **Schärfer wird das 3D-Bild dadurch nicht:** `--window` vergrößert nur das Fensterbild (`-screen.png`); das 3D-Bild bleibt bei 480 Zeilen, nur seine Breite folgt der Form (gemessen: `--window 1600x600` gibt `-screen.png` 1600 × 600 und das 3D-Bild 1280 × 480). Für mehr Bildpunkte im 3D-Bild gibt es keinen Schalter.
- `--speed <faktor>` – nur beim Spielen (nicht für Fotos): lässt das Spiel um diesen Faktor schneller laufen, erlaubt sind 0,5 bis 2 mit Punkt als Dezimalzeichen, z. B. `dotnet run --project src/SilverAndAsh.Game -- --speed 1.25` (Issue #1032, Spieltest-Versuch). Das Fenster rechnet dann je echter Sekunde mehr Ticks (bei 1,25 sind es 75 statt 60); ein Tick bleibt gleich lang, `Core` und `assets/balance.json` bleiben unberührt. Bilder, Effekte und Animationen laufen im selben Faktor mit, der Klang behält seine Tonhöhe. Nur in der Debug-Fassung; ohne den Schalter läuft alles wie bisher.
- Für einen Durchlauf öffnet sich kurz ein Fenster; es schließt sich von selbst. `all` dauert wenige Sekunden. Mit `--hidden` erscheint keines (siehe unten).
- Die FPS-Anzeige und die Debug-Anzeige (Geschwindigkeit, Abklingzeiten) fehlen auf den Fotos – sie würden nur Zufallswerte zeigen.

**Nur in der Debug-Version** (`dotnet run`), wie `--give`. Die Release-Version für Spieler bricht mit einer Meldung ab, wenn jemand `--photo` angibt; sie schreibt keine Dateien.

## Verborgen laufen (`--hidden`)

Für Prüfläufe an einem Rechner, an dem jemand arbeitet (Issue #1434). `--hidden` geht nur zusammen mit `--photo`, `--clip`, `--bench` oder `--input-script` ([versteckt fahren](eingabe-skript.md#versteckt-fahren---hidden)), sonst bricht der Start mit einer Meldung ab. Für Fotos, Clips und Bildzeit:

```
dotnet run --project src/SilverAndAsh.Game -- --photo ghoul-4m --hidden --window 854x480 --out tmp\fotos\verborgen-1
```

```
dotnet run --project src/SilverAndAsh.Game -- --clip blade-quick --hidden --out tmp\clips\verborgen-1
```

```
dotnet run --project src/SilverAndAsh.Game -- --bench ghoul-4m --hidden
```

- **Kein Fenster:** Es wird schon beim Öffnen versteckt und nie gezeigt. **Kein Ton:** Foto-, Clip- und Bench-Läufe öffnen ohnehin kein Audiogerät.
- **Der Datenordner `%LOCALAPPDATA%\SilverAndAsh` bleibt unberührt:** `settings.json`, `runs.log` und Aufnahmen werden dort weder gelesen noch geschrieben (stattdessen gilt `%TEMP%\SilverAndAsh-tools\hidden-data`), das Log geht wie bei jedem Foto-Lauf nach `%TEMP%`. Deshalb verlangen `--photo` und `--clip` mit `--hidden` ein `--out`.
- **Standard-Einstellungen:** Deine `settings.json` zählt nicht. Auf Fotos wirken davon die Einstellungen für Lebensbalken, Schadenszahlen und Minimap: Alle drei sind ab Werk an. Wer eine abgeschaltet hat, bekommt ohne `--hidden` Bilder ohne sie, mit `--hidden` Bilder mit ihr. Die Szenen `ghouls-lifebars-4m` und `ghouls-lifebars-10m` und der Clip `feedback-kills` zeigen die Balken immer. Die Szenen `menu-settings`, `menu-settings-middle`, `menu-settings-audio`, `menu-settings-end` und `menu-settings-gif` zeigen außerdem die eingestellten Werte (nur die Zeile „Display“ richtet sich nach dem Fenster).
- **Bildzeiten** aus verborgenen und sichtbaren Läufen nicht miteinander vergleichen: Ob sie gleich sind, ist nicht gemessen.

## Szenen

`--photo list` zeigt die aktuelle Liste. Die Szene `entrance` steht nicht darin: Sie gehört zu einer einzelnen Raumvorlage und geht nur zusammen mit `--room` (`--room <datei> --photo entrance`, siehe [level-format.md](level-format.md); dafür wird nur diese eine Vorlage geladen, Issue #534). Stand bei Einführung:

| Szene | Zeigt |
|---|---|
| `start-room` | Ebene 0, wie ein Durchlauf beginnt: Startraum, Ebenen-Name, Standardwaffen |
| `room-combat`, `room-corridor`, `room-treasure`, `room-secret` | je einen Raum dieser Art aus seiner entferntesten Ecke, Blick zur Raummitte |
| `room-antechamber` | den Vorraum vom Eingang aus: seitlich die Bosstür, in der fernen Ecke der Boss-Tor-Teleporter (Issue #565) |
| `room-boss` | den Bossraum aus 12 m, Gorm im Blick |
| `height-35`, `height-45`, `height-60`, `height-80`, `height-stairs-80` | eine offene Holztür zwischen zwei Deckenhöhen (vor / hinter der Tür: 3,5/8, 4,5/6, 6/4,5, 8/3,5 m) und die Wendeltreppe in einem Bossraum von 8 m (Issue #1405) |
| `earth-room`, `earth-room-corner`, `earth-room-yoke`, `earth-room-gap`, `earth-room-10m`, `earth-room-back` | den Geheimraum aus Erde mit aufgebrochener Wand, aus den Blicken der angenommenen Probe #1402: aus dem Durchbruch, aus der Ecke daneben, ein Joch von nahem, der Übergang von Stein zu Erde von außen, aus 10 m und zurück zum Durchbruch (Issue #1416) |
| `earth-room-wall` | die rissige Wand von der Erdseite, noch ganz (Issue #1416) |
| `earth-room-breach-a` bis `earth-room-breach-d`, `earth-room-breach-mirrored` | der Durchbruch von außen in jedem der vier Wandmuster und vor einem gespiegelten Raum: Laufen die Steine der Wand ohne Naht in die Bruchkante? (Issue #1416) |
| `earth-room-around`, `earth-room-corner-around` | dieselben zwei Blicke mit der Vergleichsfassung der Erde: einmal rund um den Raum, Kacheln 6,4 m breit; im Spiel gilt die Fassung mit 8 m |
| `ghoul-4m`, `ghoul-10m`, `bat-4m`, `bat-10m` | einen Ghul bzw. eine Fledermaus in einer leeren Halle aus 4 m bzw. 10 m |
| `ghoul-windup` | einen Ghul beim Ausholen (Hälfte der Ausholzeit) |
| `ghoul-marked-4m`, `ghoul-marked-late` | einen markierten Ghul aus 4 m: gleich nach dem Markieren (Ring aus Schrägstreifen und „6.0s“ über dem Kopf) bzw. mit noch 0,4 s Markierung, während er näher kommt (Issue #506) |
| `ghoul-strong-4m`, `ghoul-strong-10m` | den starken Ghul (rechts) neben einem normalen (links) aus 4 m bzw. 10 m; beide kommen aus derselben Halle, die Chance der Variante ist dafür auf 0 m Mindestentfernung gestellt (Issue #851) |
| `ghoul-strong-windup`, `ghoul-strong-strike` | den starken Ghul allein aus 4 m beim Ausholen (Hälfte der Ausholzeit) bzw. im Tick, in dem sein Schlag trifft (Issue #851) |
| `ghoul-burning-4m` | einen Ghul aus 4 m, gleich nachdem eine Cleansing Flame ihn erfasst hat: 16 kleine Messing-Flammen auf Kopf, Schultern, Armen und Händen, der Körper messingbraun getönt, „4.0s“ über den Flammen (Issues #507, #889) |
| `ghoul-burning-8m`, `ghoul-burning-10m`, `ghoul-burn-ended` | derselbe brennende Ghul aus 8 m bzw. 10 m (ab etwa 10 m trägt vor allem die Tönung), und der Ghul aus 10 m in dem Tick, in dem das Feuer abgelaufen ist: keine Flammen, keine Tönung mehr (Issue #889) |
| `ghoul-marked-8m`, `ghoul-mark-ended`, `bat-marked-4m`, `gorm-marked` | einen markierten Ghul aus 8 m, im Tick, in dem die Markierung abgelaufen ist (kein Ring mehr), eine markierte Fledermaus aus 4 m und Gorm aus 8 m: ein Ring aus knochenweißen Schrägstreifen mit dunkler Kontur um die ganze Figur (Issue #890) |
| `ghoul-leech-4m`, `ghoul-leech-8m`, `bat-leech-4m`, `gorm-leech` | Ghul, Fledermaus und Gorm mit einem Leech am Körper (im Spiel sitzt Leech nie auf einem Gegner, das Foto setzt ihn von Hand): violette Tönung, gepunkteter Ring, Streifen am Körper, ein gestrichelter Faden mit Perlen und Tropfen (Issue #890) |
| `ghouls-five-effects-8m`, `ghouls-five-effects-4m` | fünf Ghule nebeneinander (von rechts nach links: gekühlt, betäubt, in Brand, markiert, mit Leech) aus 8 m bzw. 4 m: alle fünf Effekte nebeneinander, keiner rot (Issue #890) |
| `ghoul-chilled-4m` | einen Ghul aus 4 m, gleich nachdem ein Grave Chill ihn erfasst hat: frostblauer Schimmer (Stoff 7) und „4.0s“ über dem Kopf (Issue #508) |
| `ghoul-stunned-4m`, `ghoul-stunned-10m` | einen Ghul aus 4 m bzw. 10 m, gleich nachdem ein Stun ihn erfasst hat: drei Plus-Funken kreisen über dem Kopf, „1.5s“ darüber (Issues #509, #778) |
| `ghouls-chilled-stunned` | zwei Ghule nebeneinander aus 6 m, der eine gerade gekühlt („4.0s“), der andere gerade betäubt („1.5s“) – zum Vergleich, ob sich beide Effekte unterscheiden lassen (Issue #509) |
| `ghouls-chilled-stunned-burning-8m` | drei Ghule nebeneinander aus 8 m: rechts gerade gekühlt, in der Mitte betäubt, links in Brand gesetzt - Frost, Funken und Flammen aus der Entfernung auseinanderhalten (Issue #889) |
| `ghouls-chilled-stunned-4m`, `ghouls-chilled-stunned-10m`, `ghouls-burning-stunned-4m`, `ghouls-marked-stunned-4m` | zwei Ghule nebeneinander, links betäubt, rechts gekühlt, brennend bzw. markiert – unterscheidet man die Funken von den anderen Effekten an der Form? (Issue #778) |
| `ghoul-chilled-and-stunned-4m` | einen Ghul aus 4 m, gekühlt und betäubt zugleich: Frost am Körper, Funken über dem Kopf, beide Restzeiten (Issue #778) |
| `bat-burning-4m`, `bat-burning-8m`, `gorm-burning` | eine brennende Fledermaus aus 4 m bzw. 8 m und ein brennender Gorm aus 8 m in der Halle in Höhe des Bossraums: acht bzw. sechzehn Flammen, Messing-Tönung (Issue #889) |
| `bat-stunned-4m`, `gorm-stunned`, `gorm-stunned-windup` | eine betäubte Fledermaus in der Luft; Gorm betäubt aus 8 m, einmal ruhig, einmal beim Ausholen zum Kettenschwung, das weiterläuft (Issue #778) |
| `bat-screech` | eine Fledermaus beim Kreischen, der Ankündigung des Sturzflugs (Hälfte der Kreischzeit) |
| `bat-dive` | eine Fledermaus im Sturzflug auf den Spieler |
| `pistol-recoil` | die Pistole gleich nach dem Schuss: hochgerissen, Hahn gefallen, Mündungsfeuer |
| `pistol-recoil-consecrated` | die Pistole gleich nach einem geweihten Schuss: das Mündungsfeuer in blassen, kalten Farben (Smoke-Test prüft die Palettenfarben, #853) |
| `blade-charged` | die Silberklinge voll aufgeladen: zurückgezogen und zitternd |
| `blade-swing-half` | ein schneller Klingenstoß zwei Bilder nach dem Beginn: Die Hand holt noch aus, bevor die Klinge nach vorn geht (#265, #1583) |
| `blade-swing-full` | ein schneller Klingenstoß in dem Bild, in dem die Spitze ankommt, der Arm nach vorn gestreckt (#265, #1583) |
| `club-rest` | die Keule als Modell in der Hand, in Ruhe, gehalten wie die Klinge (#403) |
| `club-swing-half` | ein schneller Keulenhieb halb ausgeholt, dieselbe Bewegung wie bei der Klinge (#403) |
| `showroom-club` | die Keule in der Hand vor der liegenden Keule (Common) im Schauraum (#403) |
| `gorm` | Gorm aus 6 m in seinem Bossraum |
| `gorm-swing-windup` | Gorm wirbelt die Kette über dem Kopf: die Ankündigung des Kettenschwungs, die Kette gerade zu seiner Rechten; in einer 6 m hohen Halle wie sein Bossraum (#254) |
| `gorm-swing` | Gorm im Kettenschwung von seiner Linken zu seiner Rechten, ein Drittel des Bogens; in einer 6 m hohen Halle wie sein Bossraum (#254) |
| `gorm-throw-windup` | Gorm vor dem Hakenwurf, der Haken glüht rot: die Ankündigung, zur Hälfte vorbei; in einer 6 m hohen Halle wie sein Bossraum (#254) |
| `gorm-hammer-windup` | Gorm reißt die Keule hoch über den Kopf: die Ankündigung des Hammerschlags, kurz vor dem Höhepunkt; in einer 6 m hohen Halle wie sein Bossraum (#254) |
| `gorm-shockwave` | Gorms Schlagwelle halb ausgelaufen (Radius 6 m) aus 14 m, wie das Ende von `gorm-slam-far` angehalten; mit `--bench` misst man, was das Zeichnen der Welle kostet (#299) |
| `gorm-stones-early`, `gorm-stones-late` | Gorm in Phase 2 nach einem Hammerschlag: die Einschlagzonen der Steine auf dem Boden (Ring und Scheibe), ein Drittel gefüllt bzw. kurz vor dem Einschlag, auf Augenhöhe (#1045) |
| `gorm-phase2` | Gorm in Phase 2 (rote Male) aus 10 m in seinem Bossraum, am Ende seines Brüllens |
| `gorm-roar-deflect` | Gorm brüllt und ist unverwundbar, aus 6 m: Ein Pistolenschuss ist gerade an ihm abgeprallt, mit dem kalten Schimmer auf ihm und den Funken am Einschlag (#1584) |
| `gorm-roar-axe` | dasselbe mit der Jagdaxt aus der Nähe: Ihre Schneide ist gerade angekommen, die Funken kommen mit ihr und nicht mit dem Schwung (#1618) |
| `hud-weapons` | das HUD mit allen Waffenplätzen belegt (Keule, Pistole, Gewehr, Donnerbüchse) |
| `hud-rifle` | wie `hud-weapons`, aber mit dem Gewehr (2) in der Hand |
| `knives-rest-3`, `knives-rest-2`, `knives-rest-1`, `knives-throw`, `knives-flight`, `knives-dummy-3m`, `knives-gorm-3m`, `knives-stone-3m`, `knives-reload-down`, `knives-reload-up`, `hud-knives` | die Wurfmesser: Fächer in der Hand mit drei, zwei und einem Messer, Wurf, Messer im Flug, im Dummy, in Gorm und in der Wand aus 3 m (für dieses Bild ohne Abprallen, Issue #822), Nachladen, HUD-Zeichen (Issue #821) |
| `knives-stone-8m` | drei Wurfmesser in der Wand aus 8 m, ohne Abprallen wie `knives-stone-3m`: Bleiben die größer gezeichneten Messer auf die Entfernung zu sehen? (Issue #831) |
| `loot-shimmer-3m`, `loot-shimmer-8m`, `loot-shimmer-weapons-3m`, `loot-shimmer-knives-2m`, `loot-shimmer-blade-2m`, `loot-shimmer-rifle-2m`, `loot-shimmer-blunderbuss-2m`, `loot-shimmer-long-3m`, `loot-shimmer-all-weapons-3m`, `loot-shimmer-pair-3m`, `loot-shimmer-frost-4m`, `loot-shimmer-step-4m`, `loot-shimmer-30` | der Schimmer der Beute mit Stufe (Issue #825) in einer kahlen Halle, ohne Hände: je ein Gegenstand der vier Stufen mit Gegenstand, die Peitsche (Legendary, Issue #1799) und die Wurfmesser aus 3 m und 8 m, Keule, Gewehr, Jagdaxt und Armbrust als Modell, und die Wurfmesser als drei Messer, die Wurfmesser allein aus 2 m, die Silberklinge als ihr eigenes, gerades Modell aus 2 m (Issue #841), Gewehr und Donnerbüchse je als ihr Modell aus 2 m und beide mit den Wurfmessern aus 3 m (Issue #892), Keule, Jagdaxt und Peitsche als Beute-Modell nebeneinander aus 3 m und 5 m (`loot-shimmer-melee-3m`, `-5m`, Issue #999), Pistole, Donnerbüchse und Pfahl-Armbrust ebenso (`loot-shimmer-pistol-crossbow-3m`, `-5m`, Issue #999), alle neun Waffen in zwei Reihen aus 3 m (`loot-shimmer-all-weapons-3m`, Issue #999), zwei Stücke 0,4 m nebeneinander, ein Stück neben der Reif-Scheibe eines Ghuls, je ein Stück am Pfeiler und vor einer Stufe, und dreißig Stücke in einem Raum (für `--bench loot-shimmer-30`) |
| `weapon-pictures-hud`, `weapon-pictures-hud-melee`, `weapon-pictures-hud-long`, `weapon-pictures-inventory` | die Waffen-Bilder als drehende Modelle (Issue #838), nach 40 Ticks, jedes Feld in seinem eigenen Winkel: das HUD mit Silberklinge, Pistole, Pflockarmbrust und Wurfmessern; das HUD mit Jägeraxt, Pistole, Gewehr und Donnerbüchse als Modell; das HUD mit Silberklinge, Pistole, Gewehr und Donnerbüchse (Issue #892); die Ausrüstungsseite (G) mit allen vier Waffenplätzen belegt (Jagdaxt, Gewehr, Pflockarmbrust, Wurfmesser) |
| `hud-reload` | die Pistole im Startraum leergeschossen: „Reload [R]“ unter dem Fadenkreuz (Issue #259) |
| `hud-texts` | alle Schriftzüge zugleich, jeder in seiner Zeile: „Reload [R]“ und „[F] Take Rifle (Rare)“ unter dem Fadenkreuz, „[X] Choose boon“ und die Weihezeit unten links (Issue #340) |
| `hud-calm-life-235` | wie `hud-calm`, aber mit 235 höchsten HP statt 100: der Lebensbalken ist länger, die Teilstriche stehen weiter bei jeweils 25 HP (Issue #972) |
| `hud-boss-life-235` | das HUD im Bosskampf mit 235 höchsten HP, dem Höchstwert eines Durchlaufs: der längste Lebensbalken neben Gorms Balken (Issue #973) |
| `hud-skillpoints` | das HUD mit dem ersten Skillpunkt: Platzhalter-Text „1 skill point“ rechts neben dem Erfahrungsbalken, alle Boons gewählt (Issue #502) |
| `inventory` | die Menüseite „Equipment“ (G) mit belegten Waffenplätzen, oben die beiden Reiter (Issues #348, #1665) |
| `inventory-card-whip`, `chest-reveal-legendary` | die Stufe Legendary (Issue #1799): die Peitsche auf der Ausrüstungsseite mit ihren Werten bzw. beim letzten Schlag aus einer Truhe |
| `inventory-items`, `inventory-items-many`, `inventory-items-scrolled` | die Ausrüstungsseite mit allen Gegenständen, Eisenflasche dreimal und Egel zweimal (Issues #976, #1632); bei den beiden anderen auf vierzehn Nischen aufgefüllt (es gibt nur acht Arten), oben mit Rollbalken und ans Ende gedreht, der Zeiger auf dem letzten Stück |
| `map` | die Menüseite „Map“ (Tab) früh im Durchlauf: rechts Werte und fünf gewählte Boons, links davon die Karte (Issues #347, #348, #1261) |
| `map-skillpoint` | die Menüseite „Map“ (Tab), während ein Bonus wartet: oben links der gelbe Hinweis „[X] to level up“, die Werte-Tafel rechts deckt ihn nicht (Issues #387, #1261) |
| `map-doors` | die Menüseite „Map“ mit der ganzen Ebene entdeckt: Holztür, Eisentür (Nieten) und verschlossene Eisentür (Schloss) in einem Bild (Issue #1488) |
| `map-travel` | die Menüseite „Map“ mit allen gefundenen Teleportern: Zeichen, Namen und der Knopf „Travel to … [Enter]“ (Issue #980) |
| `map-travel-sealed` | dieselbe Seite in einem versiegelten Kampfraum: Teleporter ausgegraut, darunter die Zeile, warum (Issue #980) |
| `chests-4m` | fünf Kisten nebeneinander aus 4 m, abwechselnd verschlossen und unverschlossen, eine davon offen (Issues #249, #1306) |
| `door-normal`, `door-locked`, `door-iron`, `door-boss` | die Tür dieser Art geschlossen in einer leeren Halle aus 6 m (Issue #245); `door-iron` ist die Eisentür ohne Schloss (Issue #1009) |
| `door-normal-half`, `door-locked-half`, `door-iron-half`, `door-boss-half` | dieselbe Tür halb aufgeschwungen (Fortschritt 0,5, im Bild geglättet) |
| `door-normal-open`, `door-locked-open`, `door-iron-open`, `door-boss-open` | dieselbe Tür ganz offen |
| `door-normal-10m`, `door-locked-10m`, `door-iron-10m`, `door-boss-10m` | dieselbe Tür geschlossen aus 10 m: Ist die Türart noch zu erkennen? |
| `door-iron-behind`, `door-iron-behind-open` | die Eisentür von der Seite des Schatzraums aus 4 m, zu und offen: die gerade Nische, in die ihr Flügel aufgeht (Issue #1574) |
| `door-iron-grate-behind` | die geschlossene Eisentür von derselben Seite mit gesenktem Fallgitter: Steht das Gitter neben dem Blattkopf hervor (Issue #1574)? |
| `door-level-iron`, `door-level-iron-open`, `door-level-iron-treasure`, `door-level-iron-treasure-open` | eine Eisentür, wie der Generator sie gesetzt hat, aus dem Gang und aus dem Schatzraum, zu und offen (Issue #1574) |
| `exhibit-door-merchant-closed`, `-half`, `-open`, ebenso `exhibit-door-loot-…` und `exhibit-door-gate-…` | Händler-, Beuteraum- und Gittertür aus Abschnitt A des Musterraums, aus 4 m: zu, halb und ganz offen (Issue #1574) |
| `exhibit-door-gate-open-closet` | die offene Gittertür aus ihrer Kammer: die gerade Nische ihres Rahmens (Issue #1574) |
| `door-cracked` | die rissige Wand zum Geheimraum, ungebrochen |
| `cracked-wall-2m`, `cracked-wall-4m`, `cracked-wall-10m` | die erste rissige Wand der Ebene 0 (ab Seed 1), wie der Generator sie gesetzt hat, aus 2, 4 und 10 m von außen: sitzt die Platte ohne Naht in der Wand (Issue #246)? |
| `cracked-wall-flat` | dieselbe Art Wand von 1 m vor der Fläche und 6 m daneben, also sehr flach (etwa 9°): flimmert die Platte? |
| `cracked-wall-a-4m`, `cracked-wall-b-4m`, `cracked-wall-c-4m` | je eine rissige Wand, deren Fläche die Wandvariante A, B bzw. C zeigt, aus 4 m |
| `cracked-wall-sideways-4m` | eine rissige Wand in einem Ost-West-Durchgang aus 4 m: die Platten um 90° gedreht |
| `cracked-wall-secret-4m` | eine rissige Wand von innen, aus dem Geheimraum, aus 4 m |
| `cracked-wall-break`, `cracked-wall-break-after` | eine rissige Wand aus 2 m vom Geheimraum aus mit voll aufgeladener Klinge zerschlagen: 8 bzw. 100 Ticks nach dem Schlag (Brocken im Flug bzw. am Boden). Im Geheimraum, weil kein Gegner hineinkommt und das Bild stört |
| `door-sideways-half` | eine Holztür in einem Ost-West-Durchgang, halb offen: das Modell ist um 90° gedreht |
| `door-level-seed1`, `door-level-seed2-boss` | die erste Holztür in Seed 1 bzw. das Bosstor in Seed 2, aus 2–3 Zellen Abstand |
| `door-normal-open-below`, `door-barred-open-below` | der Spitzbogen einer Holztür mit halb geöffneten Flügeln, 1,5 m vor ihrer Ebene stehend und schräg nach oben auf den Bogenansatz (den Kämpfer, 0,9 m neben der Mitte, 2 m hoch) blickend; die Hände der Waffe verdecken ihn nicht. Die zweite Szene ist dieselbe Tür mit hochgezogenem Fallgitter (`HasGrate`): Das Gitter selbst wird nicht gezeichnet, der Führungsring schon, und er schaut am Bogenansatz hervor; die beiden Bilder unterscheiden sich nur dort (Issues #730, #722) |
| `door-level-barred` | eine offene Tür des ersten Kampfraums (wie die, durch die man kam) von innen aus 2–3 Zellen Abstand: Der Raum hat beim Betreten versiegelt, das Bild entsteht, sobald das Fallgitter ganz unten ist. Zeigt das Gitter im Level, ohne Modell den Platzhalter (Issue #558) |
| `door-level-barred-shut` | dasselbe mit einer geschlossenen Tür des Kampfraums: Ist das Gitter vor den Flügeln zu sehen? (Issue #572) |
| `menu-title`, `menu-pause`, `menu-settings` | das Titelbild, das Esc-Menü und die Einstellungen (aus dem Esc-Menü) über dem Startraum, gezeichnet wie im Spiel (Issue #349) |
| `menu-settings-middle`, `menu-settings-audio`, `menu-settings-end` | die Einstellungen mit „Hit-stop“ gewählt, auf der Seite Audio („Effects volume“ gewählt) bzw. auf der letzten Seite Controls („Mouse sensitivity“ gewählt; Issues #1030, #1805) |
| `menu-settings-gif` | die Einstellungen mit der GIF-Meldung (F9) darüber bzw. darunter, an derselben Stelle wie im Spiel (Issue #1436) |
| `menu-sample` | die Musterseite der Menü-Bausteine (Issue #1669, [neue-menues.md](design/neue-menues.md)): Überschrift mit Linie, Liste mit Lanze, um eine Zeile geblätterte Nischen, Schaufenster; kein Fenster des Spiels, nur dieses Foto zeigt sie |
| `menu-end` | der Endbildschirm eines verlorenen Laufs mit allen Statistikzeilen, auch denen zum Kampf gegen Gorm (Issue #1436); mit `--window 800x600` für 4:3 |
| `teleporter-locked-3m`, `teleporter-unlocked-3m`, `teleporter-locked-10m`, `teleporter-unlocked-10m` | ein Teleporter gesperrt bzw. freigeschaltet in einer leeren Halle aus 3 m bzw. 10 m, von der Schauseite, Blick auf die Spiegel (Issues #480, #1575) |
| `teleporter-in-use` | man steht auf dem freigeschalteten Teleporter und schaut in den hohen Spiegel: Flammen hoch, Gang im Glas (Issue #1575) |
| `teleporter-hint` | Ebene 0, alle Teleporter freigeschaltet, man steht auf dem im Startraum: „[T] Travel“ unter dem Fadenkreuz |
| `well-hint` | der Brunnen „Sirius' Relief“ aus 2 m in einer leeren Halle, in Reichweite, mit Silber: „[F] Use Sirius' Relief“ mit Preis unter dem Fadenkreuz (Issues #716, #438) |
| `well-poor` | dasselbe ohne Silber: „Not enough silver“ (Issue #438) |
| `well-gift` | nach einem Treffer, ausgespielt: das Stück liegt am Rand des trockenen Brunnens, mit F zu nehmen (Issue #438) |
| `well-ready`, `well-ready-10m` | der Brunnen bereit aus 4 und 10 m: Wasser in Becken und Schale, Strahlen aus den Speiern (die 2 m zeigt `well-hint`) |
| `well-spent-2m`, `well-spent`, `well-spent-10m` | der Brunnen verbraucht und trocken aus 2, 4 und 10 m (Issue #1423) |
| `menu-levelup` | das Levelaufstieg-Fenster (Issue #1326): drei Karten links, Werte-Tafel rechts, die mittlere Karte gezeigt mit ihrer Änderung (Level 0 → 1) |
| `menu-levelup-late` | dasselbe spät im Lauf: Level 5 → 6 bringt einen Skillpunkt, frühere Boons verändern die Werte |
| `menu-travel` | wie `teleporter-hint`, dazu die offene Zielwahl (T): Karte, gewähltes Ziel und Knopf „Travel“ |
| `menu-travel-sealed` | die Zielwahl mit einem Boss-Tor-Teleporter in einem versiegelten Kampfraum, dessen Gegner leben (wie im Koop, wenn ein anderer Spieler dort kämpft): das Ziel steht als „Room sealed“ da. Seit dem Vorraum (Issue #565) steht dieser Teleporter in echten Ebenen nie in einem Kampfraum; die Szene setzt ihn dafür in den Kampfraum vor dem Vorraum (erster Seed ohne Gang davor) |
| `menu-travel-seed14`, `menu-travel-seed23` | die Zielwahl auf den Ebenen mit Seed 14 und 23: dort lagen Ortsnamen auf der Legende bzw. aufeinander (Issue #1606) |
| `model-probe-4m`, `model-probe-10m` | ein einzelnes Ziel auf leerem Boden aus 4 m / 10 m – für Modelle unter Spielbedingungen |
| `stairs-4m`, `stairs-10m` | die Wendeltreppe im Bossraum der Ebene 0 nach Gorms Tod (Issue #300): Gorm stirbt vor dem ersten Tick, die Treppe steigt wie im Spiel auf; das Bild entsteht, sobald sie steht und ihre Lampe leuchtet, aus 4 m bzw. 10 m vom Fuß, mit Blick auf ihre halbe Höhe |
| `stairs-hole`, `stairs-in-hole` | das Loch im Gewölbe von Gorms Halle von unten (Issue #1813): vor dem Kampf mit Blick in Ring und Schacht, und mit der stehenden Treppe darin |
| `gorm-loot-4m`, `gorm-loot-8m` | Gorms Beute neben seinem Körper (Issue #833): Gorm stirbt vor dem ersten Tick und liegt nach 1,5 s auf dem Rücken; Ausrüstungsstück, Blutfläschchen und Silber liegen in einer Reihe vor seinen Füßen. Blick aus 4 m von vorn rechts bzw. aus 8 m von vorn links, ohne HUD |
| `showroom-stairs` | die Wendeltreppe im Raumteil des Musterraums aus 5 m, mit Blick auf zwei Drittel ihrer Höhe: das Schild „Spiral stairs“ hängt unter der 6-m-Decke (Issue #727); die oberen 2 m der Treppe samt Lampe stecken hier über der geschlossenen Decke, sie gehören in den Schacht von Gorms Halle (Issue #1813) |
| `showroom-boss-door` | die Bosstür im Abschnitt A des Musterraums aus 4,5 m vor ihrer Mitte, mit Blick auf 2,5 m Höhe: das Portal über zwei Zellen mit seinem Schild (Issue #599) |
| `course-boss-stairs` | der Bossraum der Prüfstrecke nach dem Sieg (Issue #727): Gorm stirbt vor dem ersten Tick, die Treppe steigt wie im Spiel auf; das Bild entsteht, sobald sie steht, aus 6 m zwischen Portal und Treppe, mit Blick auf zwei Drittel ihrer Höhe bis unter die Decke; das Bild entsteht erst, wenn der Name des Levels verblasst ist (`CourseScenes.BannerTicks`, 215 Ticks, aus `LevelNameBanner.Seconds` in Core berechnet, Issue #736). Das Schild der Station 6 hängt im Vorraum, hinter der Südwand und weiter als 16 m entfernt, und kann hier nicht im Bild sein (Issue #722) |
| `equipment-rifle` | das Gewehr (Rare) im Musterraum aus 0,8 m: „[F] Take Rifle (Rare)“ in Knochenweiß mit dunklem Schatten (Issues #317, #832) |
| `equipment-axe`, `equipment-blade`, `equipment-crossbow` | je eine Waffe im Musterraum aus 0,8 m: ihre Karte mit dem Kartenbild im Bildfenster (Issue #1345) |
| `equipment-common`, `equipment-rare`, `equipment-epic`, `equipment-legendary`, `equipment-vampiric` | je ein Stück dieser Stufe im Musterraum aus 0,8 m (ein Gegenstand; Legendary: die Peitsche): sein Schein in der Farbe seiner Stufe, „[F] Take …“ in Knochenweiß (Issue #832) |
| `loot-prompt-common`, `loot-prompt-rare`, `loot-prompt-epic`, `loot-prompt-vampiric` | je ein Stück dieser Stufe am Boden einer kahlen Halle aus 1,2 m, angesehen und in Reichweite: „[F] Take …“ in Knochenweiß mit dunklem Schatten über dem Schimmer in der Stufenfarbe – ist er lesbar? Aus 3 m gibt es den Hinweis nicht: Die Reichweite ist 2 m vom Auge (Issue #832) |
| `equipment-taken-epic`, `equipment-taken-vampiric` | Hunter's Eye (Epic) bzw. Leech (Vampiric) im Musterraum mit F genommen: die Karte links, 45 bzw. 15 Ticks danach – beim vampirischen Fund noch mit dem blutroten Schein vom Rand |
| `column-intact-6m`, `column-hit1-6m`, `column-hit2-6m`, `column-broken-6m` (auch `-10m`) | je eine Stufe der zerbrechenden Säule im Musterraum aus 6 m bzw. 10 m: unversehrt (Z0), nach einem Schlag (Z1), vor dem letzten Schlag (Z2), zerbrochen (Z3); die Schlagseite zeigt zur Kamera (Issue #601) |
| `showroom-a-corridor`, `showroom-a-room`, … `showroom-c-room` | je einen Teil des Musterraums (Issue #283, [musterraum.md](musterraum.md)): Wandvariante A, B oder C, der Gangteil (3,5 m) mit den Türen und der rissigen Wand bzw. der Raumteil (6 m) mit den Stücken, vom Westende des südlichen Laufwegs schräg auf die Nordwand, mit Schildern |

## Bild-Varianten vergleichen (`--look`, `--photo compare`)

Für ADR 0010 gab es vier Bild-Varianten zum Vergleich (#234). Der Mensch hat Variante 2 gewählt; sie ist seit #237 der Standard in Debug und Release. Die anderen bleiben als Debug-Werkzeug:

| `--look` | Variante |
|---|---|
| `1` | ohne Körnung: Nebel, volle Farbtiefe, 854 × 480 (bis #237 der Standard) |
| `2` | 15 Bit (5 je Kanal) mit festem 4 × 4-Bayer-Muster, Nebel bleibt (**Standard**, auch ohne `--look`) |
| `3` | wie 2, aber kein Nebel: ab 9 m fallen Pixel nach dem Muster weg (bei 18,2 m alle), die Laterne dunkelt weiter ab |
| `4` | wie 3 in 640 × 360 |

```
dotnet run --project src/SilverAndAsh.Game -- --look 3
```

```
dotnet run --project src/SilverAndAsh.Game -- --photo compare --out tmp\fotos\vergleich-1
```

- `--look <1-4>` gilt fürs Spielen und für einzelne Fotos (`--photo ghoul-4m --look 4`).
- `--photo compare` nimmt Gang, Kampfraum, Ghul aus 4 m und 10 m, Ghul beim Ausholen, Fledermaus aus 10 m und Gorm in allen vier Varianten auf (`<szene>-look<n>.png`, `<szene>-look<n>-screen.png`) und legt je Szene ein beschriftetes 2 × 2-Vergleichsbild `<szene>-compare.png` aus den Fensterbildern an.
- Die Werte stehen in [`LookVariants.cs`](../src/SilverAndAsh.Game/Rendering/LookVariants.cs) neben `LookSettings`, die Formeln getestet in [`Dithering.cs`](../src/SilverAndAsh.Core/Presentation/Dithering.cs); der Shader `assets/shaders/level.fs` rechnet dieselben.

## Wie es funktioniert

- **Die Szenen stehen im Core**, an einer Stelle: [`PhotoScenes.cs`](../src/SilverAndAsh.Core/Photos/PhotoScenes.cs). Jede Szene ist ein Name, eine Zeile Beschreibung und eine Funktion, die mit dem [`PhotoStudio`](../src/SilverAndAsh.Core/Photos/PhotoStudio.cs) eine [`PhotoSetup`](../src/SilverAndAsh.Core/Photos/PhotoSetup.cs) baut: die Welt, die Zahl der Ticks, die Eingaben je Tick, wann früher abgedrückt wird, welches Menü (Titel, Pause, Einstellungen) darüber liegt.
- **Kein Sonderweg in den Spielregeln:** Die Welten sind normale `GameWorld`s (Ebene 0 mit Seed `PhotoStudio.Seed`, oder eine kleine handgebaute Halle). Gewählt wird nur, wo der Spieler steht (`Player.PlaceAt`, `internal` – nur der Core kann es aufrufen) und wohin er schaut (über die normale Blick-Eingabe). Waffen kommen über `Equip`/`Stow`, das Menü öffnet sich über die Eingabe `PressMenu` (`MenuKey.Equipment` wie bei G, `MenuKey.Map` wie bei Tab).
- **Das Spiel zeichnet die Fotos mit demselben Code wie im Spiel** (`DrawWorld`/`DrawScreen` in `Program.cs`): pro Tick werden die Ereignisse gelesen und die Ansichten um 1/60 s weitergestellt, danach wird ein Bild gezeichnet und gespeichert. Was sich mit der Zeit bewegt (etwa das Pulsieren von Vampiric), folgt dieser Uhr der Ansichten, nicht der Zeit seit Fensterstart – sonst wäre z. B. „[F] Take …“ in `equipment-vampiric-screen.png` bei jedem Lauf etwas anders gefärbt (Issue #639). Zwei Läufe derselben Szene geben so bytegleiche Bilder (geprüft mit `cmp` an `equipment-vampiric` und `map`, seit Issue #651 auch an `inventory` und `menu-travel`: Das Inventar nimmt das Pulsieren aus derselben Uhr, die Zielwahl zählt den Doppelklick mit ihrer eigenen Uhr seit dem Öffnen). Im Darstellungs-Code steht kein `Raylib.GetTime()` mehr; neue Bewegungen bekommen die Uhr der Ansichten übergeben. **Jede Szene beginnt diese Uhr bei null** (Issue #231), damit sie einzeln und mitten in `--photo all` dasselbe Bild gibt; welche Dateien überhaupt eine Uhr lesen dürfen, hält der Test `PictureSourceTests` fest.
- Die Raum-Szenen nehmen den ersten Seed ab `PhotoStudio.Seed`, dessen Ebene so einen Raum hat. Ändert sich der Generator, wandern die Bilder mit – sie bleiben aber für denselben Stand gleich (Tests prüfen das).

## Eine Szene ergänzen

Eine Zeile in der passenden Themenliste in [`PhotoScenes.cs`](../src/SilverAndAsh.Core/Photos/PhotoScenes.cs) (etwa `GhoulScenes()`, `HudScenes()`, `MenuScenes()`; `PhotoScenes.All` setzt sich aus diesen Listen zusammen, Issue #589), zum Beispiel ein Ghul aus 6 m:

```csharp
new("ghoul-6m", "A ghoul 6 m away in a bare hall.",
    studio => new PhotoSetup(studio.Arena('G', 6))),
```

Bausteine im `PhotoStudio`:

- `StartRun()` – Ebene 0 wie zu Beginn eines Durchlaufs.
- `InRoom(RoomKind.…)` – Ebene 0, Spieler in einem Raum dieser Art.
- `BeforeGorm(metres)` – Ebene 0, Spieler im Bossraum, so weit von Gorm, Blick auf ihn.
- `Arena(figur, metres)` – leere Halle, eine Figur (`G` Ghul, `B` Fledermaus, `T` Gorm, `D` Puppe) in dieser Entfernung (Vielfaches von 2 m).
- `PhotoStudio.Face(player, punkt)` – Blick auf einen Punkt richten.

Und in der `PhotoSetup`: `Ticks` (wie lange die Welt läuft), `Input` (Eingabe je Tick, z. B. `PressMenu = MenuKey.Equipment` in Tick 0), `StopWhen` (früher abdrücken, z. B. sobald ein Ghul ausholt), `Menu` (Titel, Pause oder Einstellungen darüber), `IsModelProbe`.

Danach: Name in den Test `Every_scene_the_issue_asks_for_is_there` aufnehmen ([`PhotoSceneTests.cs`](../tests/SilverAndAsh.Core.Tests/Photos/PhotoSceneTests.cs)), die Szene einmal laufen lassen und **das Bild ansehen**.

Die Aufnahme [`photo-scenes.txt`](../tests/SilverAndAsh.Core.Tests/Photos/photo-scenes.txt) hält jede Szene in der Reihenfolge von `--photo all` als eine Zeile fest: Name, Ticks, Menü, Schalter, Beschreibung. Eine neue Szene bekommt dort **genau eine neue Zeile** an ihrer Stelle; ist der Test `Every_scene_keeps_its_place_name_description_and_setup_as_recorded` rot, nennt er Zeilennummer, aufgenommene und jetzige Zeile. Ändert sich dabei die Zeile einer **anderen** Szene, ist das ein Warnsignal, kein Grund zum Abnicken. Aufnahme-Tests vergleichen nur, was eine Szene selbst festlegt – nichts, was aus dem Balancing folgt (wie lange sie läuft, wo der Spieler am Ende steht).

## Bewegte Vorschau (`--clip`)

Ein Foto zeigt einen Augenblick. Ob eine Bewegung stimmt – der Klingenschwung, das Hochreißen der Pistole, das Aufschwingen einer Tür –, sieht man erst im Ablauf. `--clip` filmt dafür eine **Bewegungs-Szene**: feste Eingaben je Tick, alle zwei Ticks ein Bild (30 Bilder pro Sekunde Spielzeit). Issue #286.

```
dotnet run --project src/SilverAndAsh.Game -- --clip blade-charge --out tmp\clips\lauf-1
```

```
dotnet run --project src/SilverAndAsh.Game -- --clip all --out tmp\clips\lauf-2
```

```
dotnet run --project src/SilverAndAsh.Game -- --clip list
```

- `--clip <szene>` – eine Bewegungs-Szene; `all` – alle nacheinander; `list` – Namen, Bildrate und Beschreibung ausgeben (ohne Fenster).
- Die Bilder landen in `%LOCALAPPDATA%\SilverAndAsh\clips\<szene>\frame-0000.png`, `frame-0001.png` … (mit `--out <ordner>` in `<ordner>\<szene>\`; Sitzungen nehmen immer `--out tmp\...` im eigenen Worktree). Das erste Bild zeigt den Zustand vor dem ersten Tick. Alte Bilder im Szenen-Ordner werden vorher gelöscht.
- Gezeichnet wird wie beim Foto das ganze Fenster mit HUD (1280 × 720), mit demselben Code wie im Spiel.
- Wie `--photo` nur in der Debug-Version; nicht mit `--photo` oder `--bench` kombinierbar.

### Bildzeiten je Clip (`--clip-times`)

Ein Ruckler beim ersten Auftreten eines Effekts ist im Film nicht zu sehen: Jedes Bild kommt gleich lang. `--clip-times` schreibt deshalb zu jedem Bild die Zeit mit (Issue #1860). Der Schalter geht nur zusammen mit `--clip <szene>` und `--hidden` (ein sichtbares Fenster wartet auf den Bildschirm):

```
dotnet run --project src/SilverAndAsh.Game -- --clip blade-charge --hidden --clip-times --out tmp\clips\zeiten-1
```

- Neben den Bildern liegt `<szene>\frame-times.csv`: oben die Hinweise als `#`-Zeilen, dann `picture,tick,draw_ms,update_ms`. `picture` ist die Nummer in `frame-0000.png`.
- Auf Konsole und Log stehen je Clip die Zahlen wie bei `--bench` (Mittel, Median, 99. Perzentil) über `draw_ms`, das **längste Bild mit Nummer und Tick** und die längste `update_ms`. Ist Bild 0 das längste, steht darunter auch das längste danach: Bild 0 lädt zugleich, was die Szene zum ersten Mal braucht. Ebenso beim ersten `update_ms` (vor `frame-0001`), in dem Code zum ersten Mal läuft.
- **Enthalten** (`draw_ms`): Welt und Bildschirm mit HUD zeichnen, auf die Grafikkarte warten (`glFinish`) und das Bild abschließen. `update_ms`: die Ticks seit dem Bild davor mit ihren Ereignissen und Ansichten.
- **Nicht enthalten:** das Zurücklesen und Speichern des PNG, Ton (kein Audiogerät), die Aufnahme der letzten Sekunden (dafür `--bench`). Zwischen zwei Bildern wird nicht gezeichnet; was nur dort erschiene, misst der Lauf nicht.
- Die Zahlen stammen aus dem Debug-Build mit verborgenem Fenster ohne VSync. Sie taugen zum Vergleich auf demselben Rechner, nicht als Bildzeit des Spiels. Einzelne Ausreißer entstehen auch durch Speicherbereinigung und Last auf dem Rechner: Ein Ruckler zählt erst, wenn er **in einem zweiten Lauf an derselben Nummer** wiederkommt. Bei `--clip all` trifft das erste Laden nur den ersten Clip, der etwas braucht; wer das erste Auftreten messen will, filmt die Szene allein.
- Ohne den Schalter ist die Ausgabe unverändert. Eine `frame-times.csv` eines früheren Laufs wird wie die alten Bilder gelöscht.

### Zwei Aufnahmen vergleichen (`clip-vergleich.py`)

Vorher/Nachher Bild für Bild, etwa `main` gegen den Branch eines PR: dieselbe Szene je Stand in einen eigenen Ordner filmen, dann

```
python -X utf8 tools/clip-vergleich.py tmp\clips\vorher\blade-quick tmp\clips\nachher\blade-quick
```

- Angegeben werden die **Szenen-Ordner** mit `frame-0000.png` …; verglichen werden Rot, Grün und Blau jedes Pixels.
- Ergebnis: `GLEICH`, `VERSCHOBEN um k Bild(er)` (dieselben Bilder, früher oder später) oder `VERSCHIEDEN`, dazu Zahl der abweichenden Bilder, das erste und das größte. Exit-Code `0` gleich, `1` abweichend oder verschoben, `2` nicht vergleichbar.
- Bei Abweichungen liegen in `<nachher>-vergleich` (oder `--out <ordner>`) `vergleich.csv` (je Bild die Zahl veränderter Pixel und ihr Rahmen) und `blatt.png`: das erste abweichende Bild und die größten Unterschiede, je Zeile vorher | nachher | Unterschied (magenta, gelb gerahmt), darüber Bildnummer und Zahl der Pixel. `--zeilen` und `--breite` stellen das Blatt ein.
- Eine Aufnahme, in der die Bildgröße wechselt, wird benannt.
- Braucht nur Python und ffmpeg. Prüfung des Werkzeugs: `python -X utf8 tools/clip-vergleich.tests.py`.

**Clip zusammensetzen** (braucht [ffmpeg](https://ffmpeg.org/) im PATH, z. B. per `winget install Gyan.FFmpeg`; fehlt es, sagt das Skript das):

```
powershell -ExecutionPolicy Bypass -File tools\clip.ps1 tmp\clips\lauf-1\blade-charge
```

```
powershell -ExecutionPolicy Bypass -File tools\clip.ps1 tmp\clips\lauf-2\blade-quick -Half -Gif
```

- Ergebnis neben dem Ordner: `blade-charge.mp4`, mit `-Half` `…-half.mp4` (halbe Geschwindigkeit, für schnelle Bewegungen), mit `-Gif` ein GIF (640 px breit, öffnet sich überall).
- `-Sheet` macht statt eines Clips ein **Übersichtsbild** `<szene>-sheet.png`: bis zu 16 Bilder gleichmäßig über die Szene verteilt, 4 × 4, von links oben nach rechts unten zu lesen. Gedacht für alle, die Bilder ansehen, aber kein Video abspielen können – etwa eine Claude-Sitzung oder ein PR-Kommentar. Einzelne Bilder (`frame-0050.png`) stehen daneben im Szenen-Ordner.
- `-Fps` ändert die Bildrate; Standard 30 passt zur Schrittweite der Szenen (`--clip list` zeigt sie).
- **Beschrifteter Film** für ein Urteil des Menschen: `python tools/clip_beschriften.py <bilder-ordner> <texte.txt> <film.mp4> --lupe 4` setzt unter das unveränderte Spielbild einen Streifen mit dem Text zum Zeitpunkt (je Zeile `<Tick>;<Text>`) und auf Wunsch einer Lupe auf die Bildmitte (Issue #1017).
- **Bilder und Clips nie ins Repository legen.**

| Bewegungs-Szene | Zeigt |
|---|---|
| `blade-charge` | die Silberklinge gedrückt gehalten, bis sie voll aufgeladen ist, eine Weile zitternd, dann losgelassen: der volle Schwung und zurück in Ruhe |
| `earth-room-enter` | von außen durch die aufgebrochene Wand in den Geheimraum aus Erde gehen und sich umsehen (Issue #1416) |
| `earth-room-break` | die rissige Wand vor dem Geheimraum aus Erde mit einem aufgeladenen Schlag einschlagen, hindurchgehen und sich umsehen (Issue #1416) |
| `blade-quick` | ein schneller Klingenhieb (ein Tick gedrückt), der Schwung und zurück in Ruhe |
| `pistol-shot` | ein Pistolenschuss: Hochreißen, Hahn, Mündungsfeuer, die Pistole kommt zur Ruhe |
| `pistol-reload` | Nachladen (R) mit einem verbrauchten Schuss, von der Taste bis zum vollen Magazin |
| `pistol-shot-consecrated` | ein geweihter Pistolenschuss: das Mündungsfeuer in seinen blassen, kalten Farben |
| `pistol-shot-walk` | ein Pistolenschuss, danach 30 Ticks vorwärts gehen: der Rauch bleibt stehen, wo er entstand |
| `pistol-shot-turn` | ein Pistolenschuss, danach Seitwärtsschritt und Vierteldrehung nach rechts in 30 Ticks: der Rauch bleibt stehen |
| `pistol-shot-wall` | der Spieler dreht sich zur Seitenwand, läuft hinein und schießt mit der Nase an der Wand: der Rauch steht vor der Wand |
| `pistol-shot-in-swing` | ein Pistolenschuss mitten im Klingenhieb: beide Hände gleichzeitig |
| `pistol-reload-in-swing` | Nachladen (R) und mitten darin ein Klingenhieb |
| `pistol-reload-cancelled` | Nachladen, nach der Hälfte die Büchse gewählt (2, das Nachladen bricht ab), dann wieder die Pistole (1) |
| `rifle-reload-to-pistol` | Büchse gewählt (2) und geschossen, Nachladen (R), nach der Hälfte die Pistole (1): sie darf die Nachladehaltung nicht zeigen |
| `rifle-rest-walk` | Gewehr gewählt und in Ruhe gehalten, 60 Ticks vorwärts gehen und dabei eine Vierteldrehung nach rechts: Wippen und Nachziehen der langen Waffe (#859) |
| `blunderbuss-rest-walk` | dasselbe mit der Donnerbüchse (#859) |
| `rest-world`, `rest-blade-pistol`, `rest-club`, `rest-axe`, `rest-whip`, `rest-rifle`, `rest-blunderbuss`, `rest-crossbow`, `rest-knives` | Messbilder für die Waffenhaltung (Issue #1067): dieselbe leere Halle nach 30 Ticks, `rest-world` ohne Hände und Waffen, die übrigen mit je einer Waffe in Ruhe (Nahkampf links, Fernkampf rechts; `rest-blade-pistol` mit den Standardwaffen). `python tools/waffenhaltung_pruefen.py --ordner <Ordner mit den 13 Fotos>` misst daran die Regeln aus der Art-Bible und vergleicht die Lage jedes Ärmels im Bild mit der Armnorm (`docs/design/armnorm.json`, #1661). Gemessen werden nur die Bilder ohne `-screen` (854 × 480, ohne HUD); der Check weist andere Größen mit Exit-Code 2 ab. Die 13 Fotos (neun Messbilder, vier Referenzbilder) liegen flach in einem Ordner (`<szene>.png`), nicht je Szene in einem Unterordner |
| `rest-sleeve-blade`, `rest-sleeve-club`, `rest-sleeve-axe`, `rest-sleeve-whip` | Referenzbilder zu den Messbildern (Issue #1077): dieselbe Halle, Hand und Lage wie `rest-blade-pistol`, `rest-club`, `rest-axe`, `rest-whip`, aber ohne die Nahkampfwaffe (nur Ärmel und Pistole; `PhotoSetup.HidesMeleeWeapon`). Der Check schneidet damit jede Nahkampfwaffe aus dem Bild, ohne das Foto einer anderen Waffe zu brauchen. Gehören mit in den Ordner (zusammen 13 Fotos) |
| `lights-torches`, `lights-candles`, `lights-chests`, `lights-wall-lit`, `lights-wall-dark`, `lights-crowd` | Testräume für feste Lichtquellen (Issue #1409): Fackeln, Kerzenständer und Kistenplatz; dieselbe Fackel neben einer Wand von der hellen und von der dunklen Seite; 60 Lichter in einem Raum (Messszene für `--bench`). Nur das Licht, die Modelle kommen mit #855, #1446 und #1542 |
| `candles-3m`, `candles-1m`, `candles-wall-lit`, `candles-wall-dark`, `candles-wall-empty`, `candles-crowd` | die brennenden Kerzenständer (Issue #1446): im T-Gang aus 3 m und aus 1,2 m, an einer Wand von der Seite des Ständers und von der anderen (mit und ohne Ständer, zum Vergleich der Pixel) und zwölf Ständer in einem Raum |
| `hall-props-corner`, `hall-props-urn`, `hall-props-bucket` | die zerbrechlichen Stücke in Gorms Halle, heil: die zwei Fässer und der Eimer in der Ecke am Tor, die Urne daneben und der Eimer an der Stirnwand (Issue #1855) |
| `hall-props-jug` | der Tonkrug an der Westwand von Gorms Halle, heil (Issue #1867) |
| `rifle-reload` | Gewehr geschossen und nachgeladen (R), vom Schlüssel bis zum vollen Magazin: Mündung senken, Kammer auf, vier Patronen, Kammer zu, spannen (#926) |
| `blunderbuss-reload` | dasselbe mit der Donnerbüchse: Mündung heben, Ladestock mit zwei Stößen, Hahn spannen (#926) |
| `rifle-shot` | ein Schuss mit dem Gewehr: Rückstoß (12 Ticks), Mündungsblitz, Rauch und Licht, dann wieder in Ruhe (#878) |
| `blunderbuss-shot` | ein Schuss mit der Donnerbüchse: Rückstoß (30 Ticks, schwingt kurz über die Ruhelage), Mündungsblitz, Rauch und Licht (#878) |
| `rifle-shot-consecrated` | dasselbe mit geweihter Munition: die Waffe schimmert bleich, der Blitz in den kalten Farben (#878) |
| `blunderbuss-shot-consecrated` | dasselbe mit der Donnerbüchse (#878) |
| `door-normal-opening` | eine hölzerne Doppeltür aus 6 m von vorn, geöffnet (F): der ganze Schwung, bis sie offen steht |
| `door-boss-opening` | dasselbe mit dem Bosstor |
| `stairs-rising` | die Wendeltreppe im Bossraum nach Gorms Tod aus 6 m: der ganze Aufstieg aus dem Boden, bis sie steht und ihre Lampe leuchtet |
| `stairs-climbed` | Gorms Ende und der Weg hinaus (Issue #1813): der letzte Schuss, sein Fall, die Treppe steigt durch das Loch im Gewölbe, der Spieler geht hin, sieht an ihr hinauf und steigt mit F hinauf |
| `gorm-slam` | Gorms Hammerschlag aus der Nähe: der Spieler steht 8 m vor ihm, hinter ihm stehend, Blick auf Gorm; die Welle aus aufbrechendem Stein läuft auf ihn zu und trifft ihn, sobald der rote Riss seine Füße erreicht (#299) |
| `gorm-slam-far` | derselbe Schlag aus 14 m, außerhalb der Reichweite (12 m): die ganze Welle von vorn, bis sie vor dem Spieler ausläuft, Boden Variante A |
| `gorm-slam-far-b`, `gorm-slam-far-c` | dasselbe auf Boden Variante B bzw. C (C, das Kopfsteinpflaster, liegt im Spiel nie im Bossraum) |
| `column-breaking` | die zerbrechende Säule im Musterraum aus 6 m, von der Hallenseite in voller Höhe, ohne Waffen in der Hand, Raumtitel und Schilder (`PhotoSetup.ShowsOnlyTheWorld`), alle drei Ticks ein Bild: der Bruch, der Fall der Stücke (81 Ticks) mit der Staubwolke und der liegende Stumpf (Issue #601) |
| `knives-ricochet` | ein Wurfmesser prallt in einer Ecke der Halle vom Boden und von der Seitenwand ab und bleibt in der Wand 3 m voraus stecken, mit Tempo und Reichweite des Spiels und festen zwei Abprallern, jeden Tick ein Bild; für einen langsamen Film `tools\clip.ps1 … -Fps 20 -Half` (Issue #822) |
| `knives-throw-8m` | ein gerader Wurf auf die Übungspuppe 8 m voraus, mit Tempo und Reichweite des Spiels: das Messer mit seiner hellen Spur, bis es steckt (Issue #831) |
| `knives-ricochet-across` | ein Wurf schräg an die Seitenwand einer breiten Halle, quer durchs Bild: der ganze Weg des Messers mit Spur, der Knick an der Wand und das Stück danach, mit festem einem Abpraller (Issue #831) |
| `knives-throw-2m` | derselbe gerade Wurf auf eine Übungspuppe 2 m voraus, jeden Tick ein Bild: Das Messer kommt aus der Hand und ohne Sprung zur Seite in der Puppe an (Issue #831) |
| `knives-ricochet-near` | ein naher Abpraller: die Seitenwand 1 m links, die Wand voraus 4 m entfernt, das Messer trifft die Seitenwand nach knapp 2 m in der Bildmitte; jeden Tick ein Bild, mit festem einem Abpraller (Issue #831) |
| `knives-throw-running-ghoul` | ein Wurf auf einen Ghul, der auf den Spieler zuläuft, aus 3,5 m, jeden Tick ein Bild: Der Ghul läuft dem Messer entgegen, es trifft früher als bei einem stehenden Ziel und kommt ohne Schwenk zur Seite an. Für einen Film in Echtzeit `tools\clip.ps1 … -Fps 60` (Issue #842) |
| `ghoul-burn-2s`, `gorm-burn-2s` | ein Ghul bzw. Gorm aus 8 m, von Cleansing Flame erfasst: das ganze Feuer (4 s = 240 Ticks) und drei Ticks danach, jeden zweiten Tick ein Bild; die Flammen schlagen in ihren fünf Bildern, die Funken steigen, mit dem letzten Tick sind Flammen und Tönung weg (Issue #889) |
| `ghoul-marked-3s`, `ghoul-leech-1s` | ein Ghul aus 8 m, markiert (hier nur 3 s, kürzer als im Spiel: die ganze Markierung und drei Ticks danach), bzw. aus 4 m mit Leech (1,5 s und drei Ticks danach): die Streifen des Rings wandern, Perlen und Tropfen laufen; mit dem letzten Tick sind Ring und Tönung weg (Issue #890) |
| `bat-spit-5m`, `bat-spit-8m` | eine Fledermaus aus 5 m bzw. 8 m, die an ihrem Platz gehalten wird: die Ankündigung des Speiens mit dem Umhang, das Aufreißen beim Schuss und der Weg zurück in den Flügelschlag, jeden Tick ein Bild (Echtzeit mit `tools\clip.ps1 … -Fps 60`); das Geschoss fliegt auf den Spieler zu (Issue #1482) |
| `ghouls-wait-open`, `ghouls-wait-corner` | fünf Ghule im offenen Feld bzw. vier um einen Spieler in der Ecke, 18 s: Sie schlagen nacheinander zu, und wer wartet, schleicht um den Spieler oder steht, wenn kein Platz ist (Issue #1403) |
| `candles-walk`, `candles-strike`, `candles-crowd-walk` | am Kerzenständer des T-Gangs vorbeigehen und ihn dabei ansehen; zwei Hiebe der Klinge auf ihn (Eisen bricht nicht, er brennt weiter); zwischen zwölf Ständern gehen, ohne dass ein Licht springt (Issue #1446) |
| `hall-props-break` | in Gorms Halle erst den Eimer in der Ecke am Tor mit der Pistole zerschießen, dann die zwei Fässer daneben mit einem Hieb zerschlagen, das Silber liegen sehen und darübergehen; der Seed ist so gewählt, dass in allen dreien Silber liegt, und die Welt kennt keine Räume, damit es wie im Kampf liegen bleibt (Issue #1855) |
| `hall-jug-blow`, `hall-jug-shot` | den Tonkrug an der Westwand von Gorms Halle mit einem Hieb oder einem Pistolenschuss zerschlagen, das Silber liegen sehen und darübergehen; der Seed ist so gewählt, dass Silber darin liegt (Issue #1867) |
| `teleporter-way`, `teleporter-first-find`, `teleporter-travel`, `teleporter-travel-mirrors`, `teleporter-travel-again` | den gefundenen Teleporter betreten, verlassen und noch einmal halb betreten (der Gang kehrt um); den blinden Spiegel zum ersten Mal betreten; im Gehen zur Mittelhalle reisen; stehend zum Boss-Tor reisen und vor dessen offenem Spiegel ankommen; zum Boss-Tor und, während die Scheibe noch läuft, weiter zur Mittelhalle (Issue #1808) |
| `well-miss`, `well-miss-third`, `well-common`, `well-vampiric`, `well-poor-press` | ein Wurf in „Sirius' Relief“ aus Spielersicht: eine Niete; die dritte Niete, nach der die Speier abreißen und das Wasser abläuft; ein Common-Stück und ein Vampiric-Stück, die aus dem Wasser an den Rand steigen; F mit zu wenig Silber (Issue #438) |
| `well-first-find` | ein nie gefundenes Epic-Stück kommt schwarz aus dem Wasser, dann bricht das Schwarz ab (Issues #438, #1312) |
| `crypt-warden-death`, `-side`, `-far`, `-wall`, `-column`, `-blow`, `-ring` | der Tod des Gruftwächters (ein Lebenspunkt, Schuss nach einer halben Sekunde): vorn, von der Seite, aus 8 m, an der Wand, an der Säule, mitten im Ausholen und während der Ansage des Lichtrings; sein Silber wird hier nicht angezogen, damit die Beute liegen bleibt. Blickwinkel wie die Filme der Probe #1264 (Issue #1546) |
| `dungeon-ball-and-chain-past` | Der Spieler läuft durch die Kugel der Kerkerkette, schlägt mit der Klinge an der Hängekette vorbei und läuft auch durch sie hindurch (Issue #1475) |
| `dungeon-ball-through-and-shot` | Der Spieler läuft durch die Kugel der Kerkerkette, dreht sich um und schießt auf sie: Der Schuss endet an der Kugel (Issue #1475) |
| `dungeon-straw-bed-struck` | Drei Hiebe mit der Klinge auf das Strohbett, das ganz bleibt: für seinen Treffer-Klang (Issue #1475) |
| `crypt-warden-summon`, `-stunned`, `-rising`, `-fight` | der Gruftwächter ruft Ghule (Issue #1567), in einem kahlen verriegelten Raum: der ganze Ablauf aus 5 m, derselbe Ruf durch eine Betäubung abgebrochen, derselbe Ruf mit dem Spieler 2,2 m vor ihm (die Ghule steigen um beide herum auf) und der Ruf im Kampf mit der Klinge; die Pause vor dem ersten Ruf ist überall verkürzt, und nur in `-fight` geht und schlägt er |
| `crypt-warden-wound-far`, `-near`, `-call`, `-hits`, `-front`, `-death` | die Wunde am Rücken des Gruftwächters (Issue #1802): von hinten aus 8 m und aus 2,2 m, während er ausholt, schlägt und sich erholt; während er ruft und der Spieler näher kommt; ein Schuss in den Rücken, einer in die Wunde und ein Hieb in die Wunde; drei Schüsse und ein Hieb von vorn, die abprallen; sein Tod durch einen Schuss in die Wunde |
| `loot-shimmer-melee-turn` | Keule, Jagdaxt und Peitsche als Beute aus 3 m über eine volle Drehung, von allen Seiten zu sehen (Issue #999) |
| `loot-shimmer-pistol-crossbow-turn` | Pistole, Donnerbüchse und Pfahl-Armbrust als Beute aus 3 m über eine volle Drehung (Issue #999) |
| `loot-shimmer-all-weapons-turn` | alle neun Waffen als Beute in zwei Reihen über eine volle Drehung, von allen Seiten zu sehen (Issue #999) |
| `loot-shimmer-near`, `loot-shimmer-far` | Beute aller fünf Stufen (je ein Gegenstand, für Legendary die Peitsche) und die Wurfmesser aus 3 m und aus 8 m über eine volle Drehung (5,2 s), alle drei Ticks ein Bild: Schweben, Aufleuchten in Stufen, pulsierender Bodenschein, aufsteigende Funken (Issue #825) |
| `weapon-pictures-hud-turn`, `weapon-pictures-inventory-turn` | die Waffen-Bilder als drehende Modelle über eine volle Drehung (5,2 s), alle zwei Ticks ein Bild: die vier Waffenfelder des HUD (Silberklinge, Pistole, Pflockarmbrust, Wurfmesser) und die Ausrüstungsseite (G) mit ihren vier Waffenplätzen. Mit `--window 854x480` aufnehmen; für einen Film in Echtzeit die Bilder mit 30 Bildern je Sekunde abspielen (Issue #838) |
| `feedback-kills` | Zwei, drei und fünf Ghule mit je einem Hieb, dazwischen eine Vierteldrehung: die Meldung über dem Fadenkreuz, beim letzten Hieb zugleich der Levelaufstieg (Issue #1015). Fenster mit HUD ansehen. |
| `feedback-combo-bright`, `feedback-combo-dark` | Eine ganze Combo beider Hände, 19 s, in einem kleinen Raum (Wände im Laternenlicht) und in einer weiten Halle (Hintergrund schwarz): der Bogen am Fadenkreuz, ein Kill auf jeder Stufe, ein aufgeladener Schlag in eine Gruppe von fünf, zweimal dieselbe Hand, abgelaufene Zeit. Beide Waffen machen gleich viel Schaden, damit die Treffer allein entscheiden, wann ein Ghul fällt (Issue #1017). Fenster mit HUD ansehen. |

**Eine Bewegungs-Szene ergänzen:** ein Eintrag in `MotionScenes.All` ([`MotionScenes.cs`](../src/SilverAndAsh.Core/Photos/MotionScenes.cs)) – dieselben Bausteine wie bei den Fotos, nur mit `Input` je Tick und genug `Ticks` für den ganzen Ablauf, zum Beispiel:

```csharp
new("blade-double", "Two quick blade swings in a row.",
    studio => new PhotoSetup(studio.Arena('D', 10))
    {
        Ticks = 100,
        Input = tick => PlayerInput.None with { Melee = tick is 12 or 50 },
    }),
```

Optional als vierter Wert eine andere Schrittweite (`FrameEvery`, Standard 2 Ticks). Danach den Namen in den Test `Every_clip_the_issue_asks_for_is_there` aufnehmen ([`MotionSceneTests.cs`](../tests/SilverAndAsh.Core.Tests/Photos/MotionSceneTests.cs)), die Szene filmen und **den Clip ansehen**. Die Tests prüfen für jede Szene, dass zweimal Filmen dieselben Ticks, Zustände und Ereignisse liefert. Bildprüfsummen gibt es nicht, weil Zeichnen ein Fenster mit Grafikkarte braucht, das die CI nicht hat.

## Modell-Probe

**Vorher/nachher-Vergleich mit `--photo all`:** Eine neue Szene verschiebt in diesem Lauf den Zeit- und Schimmer-Zustand der Szenen, die nach ihr kommen; einzelne Szenen (Treppen, Schaufenster, Bossraum, Teleporter) sehen dann anders aus, obwohl sich an ihnen nichts geändert hat (beim Issue #851: 19 von 554 Dateien). Zum Belegen „Fotos unverändert“ die abweichenden Szenen einzeln fotografieren (`--photo <szene>`) und die Dateien per Prüfsumme vergleichen; einzeln sind sie Bit für Bit gleich.

**Nur ein Teil des Bildes soll sich ändern:** `python tools/foto_maskenvergleich.py --vorher <a>/rest-axe.png --nachher <b>/rest-axe.png --grund <a>/rest-world.png --maske <a>/rest-sleeve-axe.png --maske <b>/rest-sleeve-axe.png [--bild vergleich.png]` erlaubt Änderungen nur dort, wo ein Maskenbild vom Grundbild abweicht (hier: Ärmel und Pistole ohne Waffe, vorher und nachher), und meldet jedes andere geänderte Pixel (Exit-Code 1; Issue #1097).

`model-probe-4m` und `model-probe-10m` zeigen den Ghul als geladenes Modell (`assets/models/ghoul.glb`, siehe [`modelle.md`](modelle.md)), genau wie im Spiel. Fehlt das Modell, zeigen sie – wie das Spiel – den Platzhalter; die Warnung steht dann im Log.

## Bildzeit messen (`--bench`)

Bei jedem neuen Modell oder jeder neuen Textur stellt sich die Frage, ob die Bildrate einbricht. `--bench <szene>` beantwortet sie:

```
dotnet run --project src/SilverAndAsh.Game -- --bench room-combat
```

- Die Szene wird aufgebaut wie beim Foto. Die Simulation steht danach still.
- Gezeichnet wird ohne VSync und ohne Bildraten-Grenze: zuerst 100 Bilder zum Aufwärmen, dann 1 000 gemessene. Jedes Bild entsteht vollständig wie im Spiel, also Welt und dann Bildschirm mit HUD.
- Am Ende stehen auf der Konsole und im Log die mittlere Bildzeit (mit fps), der Median, das 99. Perzentil und das langsamste Bild in Millisekunden. Jede Szene wird dreimal gemessen: ohne und mit der Aufnahme der letzten 5 Sekunden (Zeile „…, recording“, mit dem Speicher der Bilder und dem Zuwachs des Prozesses; die Aufnahme nimmt ihre Bilder wie bei 60 Bildern je Sekunde, also jedes vierte, Issue #1038) und während diese Aufnahme als GIF geschrieben wird (Zeile „…, writing the GIF“: Dauer der Übergabe auf dem Hauptthread, Schreibdauer, Bildzeiten in dieser Zeit und Pfad; das GIF landet in `%TEMP%\SilverAndAsh-tools\bench-recordings`, nie im Ordner des Spielers, Issue #1039). Danach schließt sich das Fenster, der Exit-Code ist 0.
- Die Auswertung steht in [`FrameTimeStatistics`](../src/SilverAndAsh.Core/Diagnostics/FrameTimeStatistics.cs) im Core. Das 99. Perzentil ermittelt sie nach dem Nearest-Rank-Verfahren und testet es.
- Wie `--photo` geht `--bench` nur in der Debug-Version. Die Zahlen gelten also für den Debug-Build und sind nur untereinander vergleichbar, nicht mit der Release-Version.

**Vorher/Nachher im selben Build:** Für den Vergleich mit dem Stand vor einer neuen Textur oder einem neuen Modell benennst du die Datei im Ausgabeordner (`src/SilverAndAsh.Game/bin/Debug/net10.0/assets/…`) um. Dann greift der Rückfall: Die Fläche wird einfarbig gezeichnet bzw. der Platzhalter erscheint. Miss jede Szene mehrmals, denn einzelne Läufe streuen um etwa ±1 ms. Die Grafikkarte steht im Konsolen-Text von raylib (`Renderer:`).

## Rauchtest (`--smoke`)

Prüft in einem Zug, ob das Spiel jede Foto-Szene zeichnen kann (Issue #329). Die Szenen-Liste ist dieselbe wie bei `--photo all` (`PhotoScenes.All`).

```
dotnet build src/SilverAndAsh.Game
dotnet run --no-build --project src/SilverAndAsh.Game -- --smoke
```

- Das Fenster bleibt **versteckt**. Gespeichert wird nichts. Lokal dauert ein Lauf etwa 17 s.
- Jede Szene wird aufgebaut wie beim Foto und einmal gezeichnet. Eine Szene **scheitert**, wenn sie eine Ausnahme wirft oder wenn das 3D-Bild oder das Fensterbild nur eine einzige Farbe hat. Verglichen werden dabei Rot, Grün und Blau, der Alphawert zählt nicht.
- Ausgabe: je gescheiterter Szene eine Zeile `FAILED <szene>: <grund>`, am Ende `SMOKE <n> scene(s) drawn, <f> failed.`
- Exit-Code `0` heißt: alle Szenen in Ordnung. `1` heißt: mindestens eine Szene gescheitert oder gar keine gezeichnet. `2` heißt: Das versteckte Fenster ließ sich nicht öffnen, etwa weil OpenGL 3.3 fehlt.
- `--smoke` steht **allein**, ohne andere Optionen. Es geht nur in der Debug-Version, wie `--photo`.
- Das Spiel ist eine `WinExe`. Ruft man die exe in PowerShell direkt auf, kehrt der Aufruf sofort zurück, ohne Ausgabe und ohne Exit-Code. Ausgabe und Exit-Code bekommt man nur mit `dotnet run` (wie oben) oder wenn man die Ausgabe in eine Pipe leitet, z. B. `…\SilverAndAsh.Game.exe --smoke | Out-Host`. Das ist auch für einen späteren CI-Schritt wichtig.
- Die Entscheidung „einfarbig“ und die Auswertung (Zeilen und Exit-Code) stehen ohne Raylib in [`SmokeCheck`](../src/SilverAndAsh.Core/Photos/SmokeCheck.cs) im Core und sind dort getestet.
