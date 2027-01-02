# Balancing-Werte ändern

Alle Werte, die das Spiel leichter oder schwerer machen – Leben, Schaden, Abklingzeiten, Geschwindigkeiten, Zeiten, Reichweiten –, stehen in **[`assets/balance.json`](../assets/balance.json)**. Man kann sie ändern, **ohne das Spiel neu zu bauen**. Hintergrund: [ADR 0004](entscheidungen/0004-fortschritt-stufen-beute-skills.md).

## Wo liegt die Datei?

| Wo | Welche Datei |
|---|---|
| Im Repository | `assets/balance.json` – das ist die **Vorlage** mit den Standardwerten |
| Beim Entwickeln (`dotnet run`) | `src/SilverAndAsh.Game/bin/Debug/net10.0/assets/balance.json` – eine Kopie, die beim Bauen neu geschrieben wird |
| Im Release (`.zip`) | `assets/balance.json` neben `SilverAndAsh.Game.exe` |

Zum **Ausprobieren** die Kopie neben dem Spiel ändern. Ein Wert, der **bleiben** soll, gehört in die Vorlage im Repository – per Pull Request (und dann auch in `Balance.cs`, siehe unten).

## Aufbau

```jsonc
{
  "restartDelay": 2,          // Sekunden bis zum Neustart nach dem Tod
  "victoryDelay": 2,          // Sekunden vom Sieg über den Boss bis zum Siegbildschirm
  "player": { "maxHealth": 100, "maxSpeed": 6, ... },
  "blade":  { "damage": 40, "cooldown": 0.4, ... },
  "pistol": { ... },
  "dummy":  { ... },
  "ghoul":  { "speed": 4.5, ... },
  "bat":    { ... },
  "experience": { "ghoul": 30, "bat": 20, "levelCosts": [ { "fromLevel": 0, "cost": 270 }, { "fromLevel": 10, "cost": 540 }, ... ] },
  "boons":  { "offered": 3, "staminaRegen": 0.05, "health": 5, "damage": 0.05, "experience": 0.025 },
  "drops":  { "ghoulChance": 0.3, "batChance": 0.15, "consecratedAmmoShare": 0.3 },   // 0 = nie, 1 = immer
  "silver": { "ghoulChance": 0.5, "batChance": 0.5, "ghoulMin": 1, "ghoulMax": 3, "batMin": 1, "batMax": 3, "flySpeed": 12, "collectDelay": 0.5 },   // Chance und Silber pro Kill; Flug zum Spieler im geräumten Raum (#1041)
  "keys":   { "roomChance": 0.05, "enemyChance": 0, "cryptWardenChance": 0.6, "crossbowSkeletonChance": 0.2, "maxAboveLocks": 1 },   // Schlüssel pro geräumtem Raum / Kill / Gruftwächter / Armbrust-Skelett (Elite-Ghul: variants.ghoul.keyChance); Obergrenze je Ebene: Schlösser + 1 (#1811)
  "chests": { "treasureChestsMin": 1, "treasureChestsMax": 1, "treasure": { ... }, "secret": { ... }, "equipmentChance": { ... } },   // eine Kistenart: Stufe des Inhalts nach Ort und Schloss (#1306); kein Silber, keine Fläschchen (#1304)
  "loot": { "higherTierChance": 0.1, "itemShare": 0.7 },   // Beute-Topf: Chance auf eine Stufe höher, Anteil Gegenstand statt Waffe
  "doors":  { "normalOpenTime": 0.9, "lockedOpenTime": 1.3, "bossOpenTime": 2.2 },  // Sekunden, bis eine Tür ganz aufgeschwungen ist
  "bloodVial": { "heal": 50 },
  "consecratedAmmo": { "fireRateMultiplier": 2, "duration": 10 },
  "bloodBolt": { ... }
}
```

- Zeiten in **Sekunden**, Strecken in **Metern**, Geschwindigkeiten in **m/s**.
- **Kommentare** mit `//` sind erlaubt, ebenso ein Komma nach dem letzten Eintrag.
- Jeder Wert ist in der Datei kurz kommentiert; ausführlich in [`src/SilverAndAsh.Core/Balance.cs`](../src/SilverAndAsh.Core/Balance.cs).
- **Nicht** in der Datei: Körpergrößen (müssen zur Level-Geometrie passen) und die Mausempfindlichkeit (eine Einstellung des Spielers).

## Ändern und ausprobieren

1. Wert in der Datei ändern, speichern.
2. Spiel neu starten – oder in der **Testversion** (`dotnet run`) einfach **F5** drücken: Die Datei wird neu gelesen und das Level startet mit den neuen Werten (auf Ebene 0 mit demselben Seed, also demselben Grundriss, solange sich `layout` nicht ändert). Oben links erscheint kurz „Balancing reloaded“.

## Balance-Report: Erwartungswerte ohne Spielen

Der Report baut viele Ebenen genau wie das Spiel (Standard 500 Seeds) und zeigt, was eine Ebene im Schnitt bringt. Für jeden Wert gibt es Durchschnitt, Minimum und Maximum:
- Räume;
- Gegner und Gegner-HP;
- erreichte Stufe;
- Silber nach Quelle (#1886);
- Schlüssel gegen Schlösser;
- Kisten je Stufe;
- Ausrüstung aus Kisten (erwartet) und von Gorm;
- Heilung;
- eine grobe Zeitschätzung.

Ein Lauf dauert wenige Sekunden. Aufruf aus dem Repository-Ordner:

```bash
dotnet run --project tools/SilverAndAsh.BalanceReport
```

Mehr Ebenen oder eine andere Datei:

```bash
dotnet run --project tools/SilverAndAsh.BalanceReport -- --seeds 1000
```
```bash
dotnet run --project tools/SilverAndAsh.BalanceReport -- meine-werte.json
```

**Vorher/nachher vergleichen:** Datei kopieren, Werte ändern, dann

```bash
dotnet run --project tools/SilverAndAsh.BalanceReport -- --compare meine-werte.json
```

Das zeigt `assets/balance.json` (A) neben der Kopie (B) und den Unterschied B - A.

**So liest man ihn:**
- **Anzahlen** (Räume, Gegner, Kisten, Schlösser, Stücke aus Kisten und von Gorm) sind exakt.
- **Alles mit Zufall** (Silber und Schlüssel von Gegnern, Phiolen) ist ein **Erwartungswert**: Chance × Anzahl.
- **Die Zeit ist eine grobe Schätzung:** jedes Bodenfeld einmal mit voller Geschwindigkeit durchlaufen, jeden Gegner nur mit der Klinge besiegt. Zum Abgleich dient `runs.log`. Der erste Abgleich (15.11.): Schätzung 6,5 min, gespielt 6:11.

Die Berechnung steht in [`BalanceReport.cs`](../src/SilverAndAsh.Core/Balancing/BalanceReport.cs), das Tool in [`tools/SilverAndAsh.BalanceReport`](../tools/SilverAndAsh.BalanceReport/Program.cs). Das Tool gehört nicht zum Release.

Für die Beute über viele Seeds (Waffen, Gegenstände, Silber je Quelle) gibt es [`tools/SilverAndAsh.LootReport`](../tools/SilverAndAsh.LootReport/Program.cs); Aufruf siehe unten unter „Silber und Beute je Quelle“.

### Silber und Beute je Quelle (#1886)

Beide Berichte zeigen, was auf einer Ebene wirklich zu holen ist. Stand 02.01.2027, `assets/balance.json` unverändert.

**Zeilen im Balance-Report** (Gruppe *Silver*): *From enemies*, *In props in rooms*, *In props in Gorm's hall*, *From Gorm* und die Summe *All sources, all taken*. *Total* bleibt wie früher nur das Gegner-Silber, *In breakable props, all broken* die Summe aller Behälter. Gorms zweites Stück (#1042) zählt in *From Gorm* der Gruppe *Equipment* mit; die Regel ist die des Spiels (`LootPlan`). Eine Kiste deckt nur eine Art ab; fehlt eine Art, gibt Gorm sie als sein einziges Stück. Ein zweites Stück gibt er nur, wenn **keine** Kiste außerhalb der Geheimräume Ausrüstung gibt. Mit den Standardwerten kommt das in 1000 Seeds nie vor, weil die Schatzraum-Kisten immer Ausrüstung geben (#1568).

**Beute-Report:** `dotnet run -c Release --project tools/SilverAndAsh.LootReport -- --seeds 1..1000` (Optionen: `[balance.json] [--seeds N | A..B] [--format md|csv] [--out Datei]`). Er spielt je Seed die echte Ebene: alle Gegner, alle Räume mit ihren Kisten, Gorm, dann jeden zerbrechlichen Behälter (Räume, danach Halle) und zuletzt Sirius' Relief, bis er leer ist. Neu sind die Quellen *Props in rooms* und *Props in Gorm's hall*, die Tabelle *Silver per run by source*, *Runs that find a piece* (je Stück: aus Kisten und von Gorm, aus dem Brunnen, aus beidem) und die Brunnen-Zahlen. Rund 1,5 min für 1000 Seeds.

**Bewusst nicht gezählt** (steht auch in der Ausgabe beider Werkzeuge):
- Kisten geben kein Silber (#1304), Armbrust-Skelette auch nicht; die vom Gruftwächter gerufenen Ghule lassen nichts fallen.
- Der Brunnen ist keine Quelle: Preis und Stück stehen getrennt. Der Report wirft erst am Ende, zieht also aus dem, was Kisten und Gorm übrig ließen; wer früher wirft, nimmt ihnen das Stück weg.
- Gorms Extra-Silber bei leerem Topf kennt nur der Beute-Report.
- Nicht gespielt: der Händler (gibt es noch nicht), ausgelassene Kisten oder Behälter, eine andere Reihenfolge.

**Vorher und nachher über 1000 Seeds** (Standardwerte):

| Silber je Ebene (Mittel) | Vorher | Nachher |
|---|---:|---:|
| Gegner | 89,8 | 89,8 |
| Behälter in Räumen | im Beute-Report nicht gezählt | 48,0 |
| Gorm | im Balance-Report nicht gezählt, sonst 125,0 | 125,0 |
| Behälter in Gorms Halle | im Beute-Report nicht gezählt | 3,0 |
| **Alles** (Beute-Report; Min / Median / Max) | 214,8 (166 / 215 / 272) | **265,8 (201 / 266 / 332)** |
| Balance-Report, *All sources* (Erwartungswert) | gab es nicht | 266 |

| Legendary (Peitsche), Anteil der Läufe | |
|---|---:|
| aus Kisten und von Gorm | 14,9 % |
| aus Sirius' Relief | 2,3 % |
| aus beidem | 17,2 % |

Der Brunnen steht in 815 von 1000 Läufen, nimmt im Schnitt 1,75 Würfe und 43,7 Silber (je Lauf, auch ohne Brunnen gerechnet) und gibt in 566 Läufen ein Stück. Gegner und Behälter in Räumen bezahlen in jedem der 1000 Läufe alle Würfe, auch ohne Gorms Silber.

## Spielzeit ablesen (#963)

Die Median-Spielzeit aus [ADR 0013](entscheidungen/0013-steam-fahrplan-demo-und-vollspiel.md) kommt aus der lokalen `%LOCALAPPDATA%\SilverAndAsh\runs.log`. Das Spiel sendet nichts. Ablesen:

```powershell
powershell -ExecutionPolicy Bypass -File tools/spielzeit.ps1
powershell -ExecutionPolicy Bypass -File tools/spielzeit.ps1 -Seit 2026-12-10
```

Die Ausgabe nennt je **gewonnen**, **verloren**, **beendet** (beides zusammen) und **abgebrochen** die Zahl der Läufe, Median, Minimum und Maximum (Minuten:Sekunden), darunter die Räume, in denen verlorene und abgebrochene Läufe endeten. `-Pfad` liest eine andere Datei, etwa eine, die ein Playtester geschickt hat.

- **Gezählt wird Spielzeit,** also ohne Titel, Esc-Menü und Endbildschirm.
- **Gewonnen** heißt: Gorm besiegt und die Treppe hinaufgestiegen; dort endet auch die Demo (Entscheidung in #967).
- **Abgebrochen** heißt: zurück zum Titel, Spiel geschlossen oder mit F5 neu gestartet, bevor der Lauf zu Ende war. Solche Läufe stehen erst seit #963 in der Datei. Stürzt das Spiel ab oder wird der Prozess beendet, entsteht keine Zeile.
- **Alte Läufe mischen alte Stände:** mit `-Seit` auf den Stand einschränken, den man messen will. Auch Läufe der Testversion mit `--give` oder `--level` stehen in der Datei.
- Je Zeile stehen seit #963 am Ende `ticks` (60 je Sekunde) und `room` (Raum-Vorlage, in der der Lauf endete; `-` ohne Räume).

## Balancing-Runden

Vor jedem Release gibt es eine Balancing-Runde (Regel in `CLAUDE.md`):
1. Report laufen lassen, Ausgangswerte festhalten.
2. Neue Werte begründet vorschlagen und mit `--compare` prüfen.
3. Einen ganzen Durchlauf spielen und `runs.log` ansehen.
4. Nachjustieren.

**Kampfräume mit dem Bot vergleichen (#1404):** Ein Befehl kämpft jeden Kampfraum nur mit der Klinge, nur mit der Pistole und mit beiden (Combo) und gibt Überlebensrate, Zeit, Schaden, Combo-Stufen und „angesagt / getroffen“ als Tabelle aus. Schalter und Lesart stehen in [bot-und-gegenprobe.md](bot-und-gegenprobe.md#räume-vergleichen-fight---room).

```
dotnet run --project tools/SilverAndAsh.BotRun -c Release -- fight --room all --seeds 1..20 --reaction 0,0.25 --parallel 2
```

Musterraum, Prüfstrecke und seit #754 auch die Raum-Vorschau (`--room`) schreiben keine Zeile in `runs.log`. Ältere Vorschau-Läufe lassen sich dort nicht sicher erkennen, weil eine Zeile weder Raum noch Startart nennt; einen Hinweis gibt höchstens die Raumzahl (`rooms 0/0`, `0/1` oder `1/1` statt der Kampfräume einer ganzen Ebene 0, wie sie aber auch ein Lauf mit `--level` zeigt).

Ergebnis hier eintragen, neueste Runde oben.

### Zwischenschritt – 01.01.2027 (#1816, Ghule kommen von mehreren Seiten, vorläufig)

**Anlass:** Urteil des Menschen aus dem Spieltest: „merkt man nicht wirklich. i guess ein späterer Flanking versuch wäre sinnvoll (landen maist immernoch in einer reihe.“

| Wert (neu) | Stand | Bedeutung |
|---|---|---|
| `surround.angle` | 90° | so viel Abstand, vom Spieler aus gesehen, wollen zwei Ghule voneinander; 0 schaltet die Regel ab |
| `surround.aside` | 60° | höchstens so weit weicht einer vom geraden Weg ab |
| `surround.straight` | 2 m | die letzten Meter kommen alle geradeaus |
| `surround.patience` | 2 s | so lange darf einer näher als 4 m sein, ohne in Schlagweite zu kommen; dann kommt er geradeaus |
| `surround.within` | 14 m | weiter vom Spieler weg weicht keiner aus |
| `surround.lead` | 0,5 s | so weit zielt ein Ausweichender vor einen laufenden Spieler |
| `attackTurns.waitSlack` | 0,15 m | so weit dürfen die anderen einen wartenden Ghul aus der Schlagweite schieben, ohne dass er neu anläuft (gegen das Zucken am Rand der Gruppe) |

Kein vorhandener Wert ist geändert. „Vorher“ ist `main` cda62a79 oder derselbe Code mit `surround.angle` und `attackTurns.waitSlack` 0; dann ist die Welt Byte für Byte die alte (`WorldTickTraceTests`). Gemessen vor dem Einmischen der Schadens-Combo (#1797).

**Von wie vielen Seiten** (`dotnet run -c Release tools/ghoul-sides.cs -- --seeds 24`, 15 s je Seed). Seiten: Gruppen mit mindestens 45° Abstand, vom Spieler aus gesehen; in Reihe: Anteil der Ghule, die hinter einem anderen stehen.

| Ort | Spieler | Seiten | in Reihe |
|---|---|---|---|
| Halle, 3 Ghule | steht | 2,05 → 2,68 | 13 → 0 % |
| Halle, 4 Ghule | steht | 2,19 → 3,07 | 20 → 0 % |
| Halle, 5 Ghule | steht | 2,86 → 3,56 | 16 → 0 % |
| Halle, 3 / 4 / 5 | weicht zurück, bleibt kurz stehen | 1,27 → 2,11 / 1,37 → 1,78 / 1,24 → 2,28 | 37 → 2 / 38 → 9 / 54 → 6 % |
| Halle, 3 / 4 / 5 | ändert jede halbe Sekunde die Richtung | 1,17 → 1,54 / 1,15 → 1,59 / 1,13 → 1,54 | 42 → 18 / 54 → 26 / 62 → 35 % |
| Halle, 3 / 4 / 5 | läuft im Kreis | 1,00 → 1,37 / 1,00 → 1,53 / 1,00 → 1,02 | 50 → 14 / 59 → 21 / 65 → 31 % |
| vier Kampfräume | steht | 2,49–2,94 → 2,78–3,19 | 9–17 → 3–11 % |
| vier Kampfräume | weicht zurück, bleibt kurz stehen | 1,37–1,84 → 1,73–1,99 | 24–33 → 12–19 % |
| vier Kampfräume | ändert jede halbe Sekunde die Richtung | 1,30–1,42 → 1,46–1,64 | 52–54 → 40–46 % |
| möblierte Halle, 5 Ghule | läuft seitwärts hin und her | 1,16 → 1,31 | 57 → 52 % |
| möblierte Halle, 5 Ghule | weicht zurück, bleibt kurz stehen | 1,18 → 1,31 | 40 → 30 % |
| möblierte Halle, 5 Ghule | ändert jede halbe Sekunde die Richtung | 1,21 → 1,45 | 57 → 45 % |

In offener Fläche ist der Unterschied groß, in den Kampfräumen mit laufendem Spieler kleiner: Ein Spieler läuft 6 m/s, ein Ghul 5 m/s, und hinter einer Ecke gibt es nur einen Weg.

**Zittern:** Wo neben dem geraden Weg kein Platz ist, geht ein Ghul seinen gewöhnlichen Weg und weicht erst nach einer Sekunde ununterbrochenem Platz wieder aus (`Surrounding.StraightTime`, fest im Code). Gezählt ist, wie oft ein allein stehender Ghul binnen einer Sekunde dreimal oder öfter um mehr als 120° dreht, in vier Kampfräumen und der möblierten Halle mit drei bewegten Spielern, 600 Seeds: ohne die Regel 4, mit ihr 4. Die erste Fassung ohne diese Sekunde kam in 200 Seeds auf 26 statt 0, jetzt ist es dort 1. Die Spalte `trembles` in `tools/ghoul-sides.cs` zählt dasselbe.

**Versetzte Angriffe** (`tools/attack-spacing.cs`, 5 Seeds): In reinen Ghul-Gruppen bleibt der kleinste Abstand zwischen zwei Treffern 0,45 s, keiner liegt darunter. Treffer je Sekunde bei GG 1,8 → 1,6, GGG 1,9 → 1,8, GGGGG 2,2 → 2,2. Nur mit Fledermäusen sinkt der kleinste Abstand in GGBB von 0,42 auf 0,33 s (Anteil unter 0,45 s: 2 → 3 %) und in GGGBBW von 0,42 auf 0,40 s. Beim gehenden Spieler (`--walk --seeds 10`) bleibt es ebenfalls bei 0,45 s; derselbe Ghul wartet dort zu zweit und zu dritt höchstens 5,5 statt 2,3 und 2,1 s auf seinen nächsten Angriff. Der Sprung des starken Ghuls (`tools/leap-announcements.cs`) bleibt gleich bis auf die Räume: Dort wird er öfter zu Ende geführt (72 → 74 % und 74 → 76 % der Ansagen).

**Schwierigkeit** (`fight --room all --depth 1`, vier Kampfräume, je drei Waffenwege, 40 Seeds, Mittel über alle): mit 0,25 s Reaktion Schaden 18,1 → 17,3 und Tode 1 → 0 von 480, mit 0,4 s Reaktion Schaden 37,0 → 38,2 und Tode 8 → 17 von 480 (davon 7 in `combat/t-crossing` mit beiden Waffen). Wer schnell ausweicht, merkt davon kaum etwas; wer langsam reagiert, stirbt öfter. Ein Spieler, der gar nichts tut, verliert in der Film-Szene (fünf Ghule strikt hintereinander) in 8 s rund doppelt so viel Leben, weil vorher nur die vorderen an ihn herankamen.

### Zwischenschritt – 01.01.2027 (#1867, der Tonkrug in Gorms Halle zerbricht)

Neue Werte: `props.silverChances.jug` 0,25 und `props.hitsToBreak.jug` 1, wie bei den anderen Behältern. Sechs statt fünf Behälter in der Halle: im Mittel 6 × 0,25 × 2 = **3,0 Silber je Ebene** aus der Halle statt 2,5 (min 0, max 18). Der Krug ist die letzte Zeile der Ausstattung: Bei gleichem Seed ändert sich sonst nichts. Gemessen über 1000 Seeds (`tools/SilverAndAsh.BalanceReport`): Silber in Props je Ebene 50,7 statt 50,2 (min bis max 41 bis 62).

### Zwischenschritt – 01.01.2027 (#1855, die Behälter in Gorms Halle zerbrechen)

Kein Wert geändert. Die zwei Fässer, zwei Eimer und die Urne in Gorms Halle zerbrechen jetzt und geben Silber nach `props.silverChances` ihrer Art: fünf Behälter je Ebene, im Mittel 5 × 0,25 × 2 = **2,5 Silber je Ebene** zusätzlich (min 0, max 15). Die Züge der Halle kommen hinter allen anderen: Bei gleichem Seed ändert sich anderswo nichts. Gemessen über 1000 Seeds (`tools/SilverAndAsh.BalanceReport`): Silber in Props je Ebene 50,2 statt 47,7 (min bis max 41 bis 61).

### Zwischenschritt – 01.01.2027 (#1028, zwei Radien je Geschoss, vorläufig)

**Anlass:** Issue #1028: Schüsse eines Spielers sollen gegen Gegner großzügig sein, aber nicht an Ecken hängen bleiben. Jedes Geschoss hat jetzt zwei Radien, einen gegen Gegner und einen gegen die Umgebung (Regel: [Waffen](wiki/waffen.md), „Zwei Radien“).

| Wert (m) | vorher | neu | Bedeutung |
|---|---|---|---|
| `shotWidths.pistol.enemies`, `.rifle.enemies` | 0, fest im Code | 0,02 | so knapp darf die Linie an einem Gegner vorbeigehen |
| `shotWidths.stakeCrossbow.enemies`, `.throwingKnives.enemies` | 0, fest im Code | 0,05 | Pflock und Messer sind dicker als eine Kugel |
| `shotWidths.blunderbuss.enemies` | 0, fest im Code | 0 | ihr Kegel ist schon großzügig, mehr wäre mehr Schaden |
| `shotWidths.*.world` | 0, fest im Code | 0 | endet erst, wenn die Mitte den Stein trifft |
| `bloodBolt.worldRadius`, `crossbowSkeleton.boltWorldRadius` | 0, fest im Code | 0 | wie bisher, jetzt einstellbar; gegen Spieler bleiben 0,15 und 0,1 |

**Was sich nicht ändert:** Was eine genaue Linie trifft, trifft sie weiter in derselben Zone, und ein Streifschuss zählt nie als Kopf oder Wunde. Die Zahl der Kopftreffer und der Treffer in die Wunde des Gruftwächters bleibt also gleich. Hinter Wand, Säule und Gittertür ist weiter niemand zu treffen. `enemies` darf höchstens 0,25 sein, `world` nie größer als `enemies`.

**Trefferquote** (`dotnet run tools/shot-width.cs`, 400 Schüsse je Zeile, Zielfehler 1,5° Standardabweichung, stehende Gegner, Seed 1; Mittel aus Ghul und Armbrust-Skelett auf 6 und 12 m, „vorher“ mit allen Radien 0):

| Waffe | Ziel | Treffer vorher | nachher | Kopftreffer | Schaden je Schuss |
|---|---|---|---|---|---|
| Pistole | Rumpf | 79,7 % | 82,4 % | 2,3 %, gleich | 28,3 → 29,2 |
| Pistole | Kopf | 48,6 % | 54,4 % | 24,1 %, gleich | 21,3 → 23,4 |
| Gewehr | Rumpf | 79,7 % | 82,4 % | 2,3 %, gleich | 64,7 → 66,8 |
| Gewehr | Kopf | 48,6 % | 54,4 % | 24,1 %, gleich | 48,5 → 53,1 |
| Donnerbüchse | Rumpf | 64,0 % | 64,0 % | 10,7 %, gleich | 15,8, gleich |
| Donnerbüchse | Kopf | 63,5 % | 63,5 % | 8,5 %, gleich | 13,8, gleich |
| Armbrust | Rumpf | 79,7 % | 85,2 % | 2,3 %, gleich | 145,5 → 155,4 |
| Armbrust | Kopf | 48,6 % | 62,3 % | 24,1 %, gleich | 109,1 → 133,8 |
| Wurfmesser | Rumpf | 81,7 % | 87,0 % | 2,3 %, gleich | 74,5 → 79,4 |
| Wurfmesser | Kopf | 55,4 % | 67,7 % | 24,4 %, gleich | 60,8 → 71,9 |

Am stärksten wirkt es, wo jemand auf den kleinen Kopf zielt und knapp danebenliegt: Aus einem Fehlschuss wird ein Körpertreffer.

**Grenze für größere Werte:** Die Tests zu #433 verlangen, dass ein Pistolenschuss 3 cm neben Kopf oder Schulter des Ghuls vorbeigeht. Mehr als 0,02 für die Pistole braucht also eine bewusste neue Regel.

**Report und Bot-Läufe:** Der Balance-Report (500 Ebenen, `--compare` gegen `main`) ist vorher und nachher gleich; Trefferquoten rechnet er nicht ein. Der Kampf-Bot (`fight`, Seeds 1–6, Pistole, Gewehr und Armbrust, gegen `main`) gewinnt vorher und nachher 18 von 18 Läufen. 15 Läufe sind Zeile für Zeile gleich, darunter alle mit der Pistole; drei laufen nach einem Streifschuss anders weiter (Gewehr Seed 2 und 6, Armbrust Seed 6). Mittlere Laufzeit: Pistole 6:27, gleich; Gewehr 6:19 → 6:18; Armbrust 6:25 → 6:29. Der Bot zielt genau und verfehlt kaum, deshalb zeigt er die Trefferquote nicht. Messer und Donnerbüchse kennt er nicht.

### Zwischenschritt – 31.12.2026 (#1814, Silber aus allen Behältern, vorläufig)

**Anlass:** Issue #1814 aus dem Spieltest: Alle Behälter sollen eine Chance auf Silber haben.

| Wert | vorher | neu | Bedeutung |
|---|---|---|---|
| `props.silverChances.barrel`, `.pumpkin`, `.largeCrate`, `.mediumCrate`, `.smallCrate`, `.bucket`, `.urn` | `props.silverChance` 0,1 (ein Wert für alle) | 0,25 | Behälter: Anteil mit Silber darin, je Art |
| `props.silverChances.table`, `.chair` | 0,1 | 0,1 | Möbel: wie bisher |
| `props.silverMin`, `.silverMax` | 1, 3 | 1, 3 | unverändert |

Jeder Prop verbraucht weiter dieselben zwei Zufallszüge: Bei gleichem Seed hat alles, was vorher Silber enthielt, auch jetzt dieselbe Menge; neue Funde kommen nur dazu. Eine eigene Balancing-Datei mit dem alten Schlüssel `props.silverChance` meldet „Unknown name“ und nimmt die Standardwerte.

**Gemessen** über 1000 Seeds (`tools/SilverAndAsh.BalanceReport`, `tools/prop-count.cs`), Silber je Ebene:

| Je Ebene | vorher | nachher |
|---|---|---|
| Silber in Props, alle zerschlagen (min bis max) | 20,7 (17 bis 25) | 47,7 (38 bis 59) |
| Silber von Gegnern (erwartet, unverändert) | 89,9 | 89,9 |
| Zusammen, alles zerschlagen und eingesammelt | 110,6 | 137,6 (+24 %) |
| Brunnen: erwartete Ausgabe / höchstens | 42,2 / 75 | 42,2 / 75 |
| Übrig nach drei Würfen (75) | 35,6 | 62,6 |

Nach Art (nachher, je Ebene): 28 Fässer geben 14,0, je 14 Kisten der drei Größen 21,2, 17 Urnen 8,7, 2 Eimer 1,0, 0,3 Kürbisse 0,1, je 7 Tische und Stühle 2,7.

**Im Verhältnis zu den Preisen:** Ausgeben kann man Silber bisher nur am Brunnen (25 je Wurf, höchstens drei Würfe, höchstens ein Brunnen je Ebene); einen Händler gibt es nicht. Schon die Gegner allein geben im Mittel mehr als drei Würfe (89,9 gegen 75), mit den Behältern bleiben nach drei Würfen im Mittel rund 63 Silber übrig, das sind zweieinhalb weitere Würfe. Gorms Silber (im Mittel 125, `tools/SilverAndAsh.LootReport`) kommt erst am Ende der Ebene dazu. Silber ist damit nicht knapp; **vor einem Händler oder weiteren Ausgaben** sind Preise und Silberquellen zusammen neu zu rechnen.

### Zwischenschritt – 31.12.2026 (#438, Silber in den Brunnen, vom Menschen entschieden)

**Anlass:** Die Regel des Brunnens ist entschieden. Bis dahin kostete ein Wurf nichts und gab nichts.

| Wert | vorher | neu | Bedeutung |
|---|---|---|---|
| `well.price` | – | 25 | Silber je Wurf, vom Spieler, der wirft |
| `well.hitChance` | `well.luckChance` 0,5 (nur Klang) | 0,35 | Chance je Wurf auf ein Stück, auch beim dritten; keine Garantie |
| `well.maxThrows` | 1 | 3 | Würfe je Brunnen; nach einem Treffer ist er trocken |
| `well.shares` | – | 14 / 12 / 6 / 2 / 1 | Anteile Common / Rare / Epic / Legendary / Vampiric eines Treffers (in 35 Punkten je Wurf) |

**Balance-Report** über 1000 Seeds, Werte je Ebene. Er rechnet mit einem Spieler, der das Silber hat und wirft, bis der Brunnen trocken ist.

| Je Ebene | vorher | nachher |
|---|---|---|
| Brunnen (Anteil der Ebenen) | 0,82 | 0,82 |
| Würfe (erwartet; an einem Brunnen 2,07) | – | 1,69 |
| Silber am Brunnen (an einem Brunnen 51,8, höchstens 75) | 0 | 42,2 |
| Stücke aus dem Brunnen (an einem Brunnen 0,73) | 0 | 0,59 |
| Stücke zusammen (Truhen 3, Gorm 1, Brunnen) | 4,0 | 4,59 |
| Silber von Gegnern (erwartet) | 89,9 | 89,9 |
| Silber in Props, alle zerschlagen (neue Zeile) | (20,7) | 20,7 |

**Beim Lesen:** „Total“ unter Silber zählt weiter nur die Gegner; das Silber der Props steht seit diesem Schritt in einer eigenen Zeile. Ein Spieler hat je Ebene also rund 90 bis 111 Silber, je nachdem, was er zerschlägt: genug für drei Würfe (75), solange sonst nichts Silber kostet. Die Chance, dass drei Würfe nichts geben, ist 0,65³ = 27 %.

### Zwischenschritt – 30.12.2026 (#1803, Gorm: dreifaches Leben, vorläufig)

**Anlass:** Issue #1803 aus dem Spieltest: Gorm soll dreimal so viel Leben haben.

| Wert | vorher | neu | Bedeutung |
|---|---|---|---|
| `gorm.maxHealth` | 3600 | 10800 | Gorms Leben. Phase 2 beginnt weiter beim Anteil `music.tensionHealth` (0,67), der Balken zeigt weiter nur den Anteil |

**Balance-Report:** Er rechnet Gorms Leben in „Enemy health (with Gorm)“ und in die Kampfzeit ein, also +7200 Gegner-Leben und bei der Klinge (100 Schaden/s) +72 s je Lauf.

**Gemessen** mit dem Kampf-Bot in der Halle (`fight --room boss/great-hall --seeds 1..20 --reaction 0,0.25`, je Waffenpaar ein Lauf, `--repo` mit alten bzw. neuen Werten). Alle Zellen 20/20 gewonnen. Die Keule kann der Bot nicht führen.

| Waffe | Reaktion | Kampf in s | Phase 2 ab s | Säulen zerstört (Mittel von 6) | alle 6 zerstört | Abschnitte Phase 1 | Durchläufe Phase 2 | Wechsel neben der Taktgrenze |
|---|---|---|---|---|---|---|---|---|
| Klinge | 0,00 | 45,9 → 128,5 | 33,8 → 58,7 | 3,0/6 → 3,2/6 | 0/20 → 0/20 | 1,0 → 3,0 | 0,0 → 4,0 | 0/100 |
| Klinge | 0,25 | 37,9 → 100,5 | 30,9 → 49,8 | 3,0/6 → 3,5/6 | 0/20 → 0/20 | 1,0 → 2,0 | 0,0 → 3,0 | 0/80 |
| Pistole | 0,00 | 68,9 → 198,3 | 38,3 → 83,2 | 4,6/6 → 4,0/6 | 0/20 → 0/20 | 2,0 → 5,0 | 1,0 → 7,0 | 0/140 |
| Pistole | 0,25 | 68,6 → 200,1 | 38,1 → 83,0 | 4,5/6 → 4,6/6 | 0/20 → 0/20 | 2,0 → 5,0 | 1,0 → 7,0 | 0/140 |
| Klinge + Pistole | 0,00 | 35,7 → 92,1 | 30,7 → 49,8 | 3,6/6 → 3,9/6 | 0/20 → 0/20 | 1,0 → 2,0 | 0,0 → 2,0 | 0/80 |
| Klinge + Pistole | 0,25 | 32,4 → 85,0 | 27,8 → 44,9 | 3,0/6 → 4,6/6 | 0/20 → 0/20 | 1,0 → 2,0 | 0,0 → 2,0 | 0/80 |
| Axt | 0,00 | 43,3 → 116,3 | 32,9 → 56,7 | 3,0/6 → 3,0/6 | 0/20 → 0/20 | 1,0 → 3,0 | 0,0 → 3,0 | 0/100 |
| Axt | 0,25 | 38,4 → 96,3 | 29,8 → 49,8 | 3,0/6 → 3,5/6 | 0/20 → 0/20 | 1,0 → 2,0 | 0,0 → 2,2 | 0/80 |
| Armbrust | 0,00 | 61,8 → 204,6 | 33,9 → 85,9 | 4,6/6 → 4,5/6 | 0/20 → 0/20 | 1,5 → 5,0 | 1,0 → 6,8 | 0/140 |
| Armbrust | 0,25 | 57,1 → 183,3 | 34,1 → 67,9 | 5,0/6 → 4,6/6 | 0/20 → 0/20 | 1,0 → 4,0 | 1,0 → 7,0 | 0/120 |
| Axt + Armbrust | 0,00 | 25,2 → 77,8 | - → 42,7 | 3,0/6 → 3,0/6 | 0/20 → 0/20 | 1,0 → 2,0 | 0,0 → 2,0 | 0/80 |
| Axt + Armbrust | 0,25 | 21,4 → 64,4 | - → 38,7 | 2,5/6 → 5,0/6 | 0/20 → 0/20 | 1,0 → 2,0 | 0,0 → 1,0 | 0/80 |
| Peitsche | 0,00 | 64,2 → 178,3 | 38,7 → 77,6 | 4,5/6 → 5,0/6 | 0/20 → 0/20 | 2,0 → 4,0 | 1,0 → 6,0 | 0/120 |
| Peitsche | 0,25 | 61,3 → 168,3 | 37,8 → 73,8 | 4,0/6 → 3,5/6 | 0/20 → 0/20 | 2,0 → 4,0 | 1,0 → 5,4 | 0/120 |
| Flinte | 0,00 | 68,9 → 190,7 | 36,5 → 84,5 | 5,0/6 → 5,0/6 | 0/20 → 0/20 | 1,6 → 5,0 | 1,5 → 6,2 | 0/140 |
| Flinte | 0,25 | 59,4 → 180,3 | 36,3 → 76,8 | 4,5/6 → 5,5/6 | 0/20 → 9/20 bei 94,3 s, danach noch 95,6 s (50%) | 1,6 → 4,0 | 1,0 → 5,9 | 0/120 |
| Peitsche + Flinte | 0,00 | 38,6 → 103,1 | 30,7 → 50,9 | 3,6/6 → 4,5/6 | 0/20 → 0/20 | 1,0 → 2,0 | 0,0 → 2,8 | 0/80 |
| Peitsche + Flinte | 0,25 | 38,8 → 99,5 | 29,8 → 49,8 | 3,0/6 → 5,0/6 | 0/20 → 0/20 | 1,0 → 2,0 | 0,0 → 2,9 | 0/80 |

**Beim Lesen:** Der Bot weicht fast allem aus (Schaden an ihm 0 bis auf einzelne Zellen), hat in der Raum-Vorschau keine Gaben und keine Beute und nutzt die Säulen nicht als Deckung. Die Zeiten sind Vergleichswerte, keine Spieldauer; die Säulen brechen nur durch Gorms Angriffe. Abschnitte Phase 1 zählt begonnene Abschnitte der Bossmusik (Anfang, Schlagzeug, Schleife), Durchläufe Phase 2 die 16-s-Schleife. Bei „alle 6 zerstört“ brachen vor der Änderung in keiner Zelle alle Säulen.

**Ganze Läufe** (`fight --seeds 1..3 --reaction 0.25`, fünf Waffen, ohne Befunde), Kampf gegen Gorm in s: Klinge 38,4 → 96,9, Pistole 69,8 → 200,4, Axt 38,7 → 96,1, Peitsche 57,5 → 158,4, Armbrust 52,6 → 175,3 (Mittel der Läufe, die Gorm erreichten). Phase 2 ab 30–40 s → 50–84 s. Alle 6 Säulen brachen vorher nie, jetzt in 1 von 3 Läufen mit der Pistole (bei 98,0 s, danach 101,1 s, 51 %) und 1 von 3 mit der Armbrust (bei 81,1 s, danach 93,5 s, 54 %). Kein Abschnittswechsel neben der Taktgrenze.

### Zwischenschritt – 27.12.2026 (#1044, Peitsche nach Abstand, vorläufig)

Die Aussagen zur Peitsche in Runde 7 darunter beschreiben den Stand **vor** diesem Schritt.

**Anlass:** Spieltest zu 0.14.0: „Peitsche sollte im fernkampf mehr schaden als im nahkampf verursachen“, zur Trefferzahl „ein paar mehr wären nicht schlecht“; am 27.12. beides vorläufig angenommen.

| Wert | vorher | nachher |
|---|---|---|
| `whip.angle` | 26 | 30 |
| `whip.nearDamage` (neu) | – (1) | 0,7 |
| `whip.farDamage` (neu) | – (1) | 1,25 |

`nearDamage` und `farDamage` stehen in jedem Nahkampf-Block, bei Klinge, Keule und Axt auf 1. **Gemessen wird wie die Reichweite:** von den Augen des Spielers, der schlägt, zum nächsten Punkt der Körpermitte-Linie, weniger Körperradius (auch nach oben und unten). Anteil = dieser Abstand durch `range`, begrenzt auf 0 bis 1; Faktor = `nearDamage` + (`farDamage` − `nearDamage`) × Anteil. Aufladung und Boons rechnen darauf, gerundet wird einmal. Props zählen weiter in Hieben. Karte und Menüs zeigen weiter den Grundwert 45.

**Was der Zug bedeutet:** Nach dem ersten Hieb steht der Gegner 1,5 m vor dem Spieler, das sind beim Ghul 1,22 m bis zur Oberfläche: 37 statt 45 Schaden. Der Ghul (100) braucht weiter 3 Hiebe, der Starke Ghul (250) 7 statt 6 (erster Hieb bei 1,2 bis 6 m). Steht er beim ersten Hieb direkt am Körper (33 je Hieb), sind es 8.

**Gruppen** (5 Ghule im 90°-Sektor vor dem Spieler, Regel wie in `tools/gruppen-treffer.py`, mit Abstandsfaktor):

| Waffe | bis 6 m: Treffer je Schlag / Schaden/s | bis 3 m: Treffer je Schlag / Schaden/s |
|---|---|---|
| Peitsche vorher (26°) | 1,92 / 124 | 2,01 / 129 |
| Peitsche nachher (30°) | 2,36 / 155 | 2,73 / 150 |
| Klinge | 0,83 / 83 | 3,31 / 331 |
| Keule | 0,75 / 68 | 3,00 / 273 |
| Axt | 1,12 / 112 | 4,47 / 447 |

Gegen eine verteilte Gruppe liegt die Peitsche damit wieder deutlich vorn (155 gegen 112 der Axt, im 60°-Sektor 233 gegen 112), unter dem Stand mit 50° (191). Die Rechnung steht still, hängt an der angenommenen Verteilung und kennt den Zug nicht: Herangezogene Gegner bekommen nur noch 37 je Hieb, nahe Gruppen räumen die anderen Waffen weiter viel schneller.

**Gemessen im echten Ablauf** (Ticks, Zug, Abklingzeit, kurze Schläge, 8 s, 400 Aufstellungen; Ghule ohne Schaden und mit unbegrenztem Leben; der Spieler steht und blickt geradeaus). Schaden je Sekunde, Stand `main` 80ab43e0 (mit den versetzten Angriffen, #1403), am 27.12. nachgemessen. **Aufstellung:** Der Spieler steht vorn in der Mitte einer Halle und blickt geradeaus; außer den gezählten Ghulen ist keiner im Raum. Ein Ghul steht gerade vor ihm, fünf sind zufällig in einem 90°-Sektor davor verteilt; „stürmt an“: Start 6 bis 9 m entfernt, „steht“: 1 bis 6 m.

| Waffe | 1 Ghul, stürmt an | 5 Ghule, stürmen an (90°) | 1 Ghul, steht | 5 Ghule, stehen bis 6 m verteilt |
|---|---|---|---|---|
| Peitsche vorher (26°) | 63 | 78 | 63 | 92 |
| Peitsche nachher (30°) | 53 | 84 | 52 | 104 |
| Peitsche 28° (nicht gewählt) | 53 | 75 | 52 | 90 |
| Axt | 89 | 319 | 23 | 102 |
| Keule | 43 | 253 | 1 | 4 |
| Klinge | 83 | 177 | 22 | 74 |

„Steht“ heißt: Die Ghule laufen nicht (die Peitsche zieht sie trotzdem); kurze Waffen erreichen ferne Ghule dort nicht. Gegen **einen** anstürmenden Ghul ist die neue Peitsche etwas schwächer als vorher (63 → 53) und liegt vor der Keule (43), hinter Klinge (83) und Axt (89). Gegen **fünf** ist sie etwas stärker als vorher (78 → 84) und liegt klar hinter Klinge (177), Keule (253) und Axt (319). **Die Werte „steht“ für Axt, Keule und Klinge sind nicht belastbar:** Sie hängen an der angenommenen Verteilung (Axt gegen fünf je nach Aufstellung 46, 102 oder 161, Tester); ein Vergleich mit der Peitsche (98 bis 104) folgt daraus nicht. Die 155 Schaden/s der Rechnung oben (ohne Zug) kommen im Spielablauf nicht vor.

**Kampf-Bot, vorher → nachher**, gemessen vor #1403 (ganzer Weg bis Gorm, `fight --weapon whip`): Seeds 1..20 gewonnen 20/20 → 19/20 (ein Tod an Ghulen, Seed 11), Ghul-Treffer auf den Bot 1 → 7, Fledermaus-Spucke 4 → 5. Auf Seeds 1..60 (Tester) 60 → 59 Siege, Ghul-Treffer 4 → 7, Spucke 16 → 14: Die Verschlechterung in 1..20 war Zufall. In der T-Kreuzung (`--room combat/t-crossing --depth 1 --seeds 1..100`, Peitsche allein) überlebt: ohne Reaktionszeit 95 → 94, mit 0,25 s 84 → 90 von 100, also besser. Der Balance-Report (Level-Erzeugung) ist unverändert.

### Runde 7 – 26. und 27.12.2026 (vor dem Release nach 0.14.0, Issue #1713, kein Wert geändert)

**Anlass:** Balancing-Runde vor dem nächsten Release, verglichen mit dem Tag `v0.14.0`. Alle Zahlen sind am 27.12. auf `main` ed864c9c neu gemessen; darin sind Props (#1707), Konter (#1705), Fledermaus am Teleporter (#1706) und die Gruftwächter (#1518, PR 1720). Was danach bis 0282be6a dazukam (#1730, #661, #1686, #1703, #1717, #1550, #1535), ändert keinen Balancing-Wert. **In dieser Runde ist kein Wert geändert;** die Vorschläge unten entscheiden Leitung und Mensch.

#### Werte seit 0.14.0 (`assets/balance.json`)

| Wert | 0.14.0 → heute | Issue | Warum |
|---|---|---|---|
| `headshotMultiplier` (Pistole, Gewehr ×3; Armbrust, Messer ×2; Donnerbüchse ×1), `gorm.headMultiplier` 1,5 | entfallen; neu `player.critDamage` 1,5 | #1551 | Krit-Schaden statt Kopf-Faktor je Waffe |
| `items.huntersEyeHeadshot` 0,5 → `items.huntersEyeCritDamage` 0,5, neu `boons.critDamage` | +50 % mal Kopf-Faktor → +50 Punkte Krit; Boon +25 Punkte | #1551 | wie oben |
| `combo.window`, `.damageMultiplier` → `combo.extraTime`, Stufen ab 5 / 10 / 15 Treffern | 1,5 s und ×1,5 Schaden → +25 / 50 / 75 % Erfahrung, kein Schaden | #1593 | Combo belohnt, macht nicht stärker |
| `experience.doubleKillBonus`, `.tripleKillBonus`, `.multiKillBonus` | neu 0,25 / 0,5 / 0,75 | #1015 | Mehrfach-Kill |
| `ghoul` / `cryptWarden` / `bat.sightRange` | 12 / 14 / 15 → 19 m | #1573 | wer sichtbar ist, greift an |
| `statusEffects.stun` | 0,5 s → 1,5 s, Gorm nur 20 % langsamer | #1594 | Effekte waren nicht zu merken |
| `statusEffects.cleansingFlame` | 2 s × 5 → 4 s × 10 Schaden | #1594 | wie oben |
| `statusEffects.graveChill` | 20 % / 2 s → 40 % / 4 s (Gorm 20 %) | #1594 | wie oben |
| `statusEffects.marked` | +12,5 % / 3 s → +25 % / 6 s | #1594 | wie oben |
| `statusEffects.leech.share` | 2,5 → 5 % | #1594 | wie oben |
| `stagger.*` | neu: 0,3 s (Gorm 0,2 s), Schonzeit 1,5 s (Gorm 5 s) | #1086 | aufgeladene Schläge lohnen |
| `chests.combatRoomChance`, `chests.combat` | 0,15 → entfallen | #1568 | Kisten nur in Schatz- und Geheimräumen |
| `chests.equipmentChance.common` | 0,3 → 1 | #1568 | keine leere Kiste |
| `difficulty.cryptWardenRoomsBeforeBoss`, neu `.cryptWardensPerLevelMax` | 2 → 3, höchstens 2 | #1518 | jede Ebene hat ein oder zwei Gruftwächter |
| `drops.cryptWardenVialsMax` | 3 → 1 | #1518 | ein Wächter gibt genau ein Fläschchen |
| `counter.*`, `weight.heavyKnockbackMax`, `cryptWarden.knockbackFactor` | neu: Fenster 0,3 s ab halber Ladung, Rückstoß 3 m; schwere Gegner höchstens ein Viertel | #1087 | [Konter](#zwischenschritt--26122026-1087-konter-vorläufig) |
| `props.*` | neu: Tisch 3 Treffer, alles andere 1; in 10 % der Fälle 1 bis 3 Silber | #1443 | zerbrechliche Gegenstände |

Ohne Wirkung auf Kampf und Beute: `tremble.*` (#1529), `well.waterVolume` 1 → 0,631 (#1582). Waffenschaden, Leben, Schaden der Gegner und Budgets sind **unverändert, die Peitsche auch**.

#### Balance-Report (vergleichbar)

1000 Ebenen, je Stand mit seinen Vorlagen und Werten. In beiden Spalten rechnet der Report-Code von heute (er zählt die Gruftwächter mit). Räume und Fläche sind gleich.

| Kennzahl je Ebene | 0.14.0 | heute |
|---|---|---|
| Gegner (Ghule / davon Varianten / Fledermäuse / Wächter) | 96,2 (72,6 / 8,9 / 23,4 / 0,22) | 93,3 (69,2 / 8,1 / 22,8 / 1,35) |
| Gegner-Leben mit Gorm | 13 196 | 13 046 (−1 %) |
| Erfahrung / erreichte Stufe | 2659 / 9,27 | 2612 / 9,14 (−2 %) |
| Silber von Gegnern | 97 | 100 |
| Silber aus Props (nicht im Report) | 0 | etwa 21 |
| Kisten (min bis max) | 4,95 (3 bis 9) | 3,0 (immer 3) |
| davon verschlossen | 1,84 | 1,50 |
| Schlüssel / Schlösser / Schlüssel je Schloss | 2,61 / 2,81 / 1,09 | 3,13 / 2,48 / 1,43 |
| Kisten mit Common-Inhalt | 2,3 | 0,56 |
| Kisten mit Rare / Epic / Vampiric-Inhalt | 1,17 / 1,19 / 0,29 | 1,01 / 1,13 / 0,31 |
| Ausrüstung aus Kisten / gesamt mit Gorm | 3,34 / 4,34 (2,6 bis 5,8) | 3,0 / 4,0 (immer 4) |
| Fläschchen von Gegnern / geheilte Leben | 7,84 / 235 | 8,43 / 253 (+8 %) |
| Zeit (Schätzung) | 11,0 min | 11,0 min |

Der Report rechnet ohne sichere Schlüssel, Combo, Mehrfach-Kill, Kopftreffer, Statuseffekte und Props.

**Props** (`dotnet run tools/prop-count.cs -- --seeds 1000`): je Ebene 119 Props (100 bis 141), davon 105 zerbrechlich (86 bis 126); zu erwarten sind 20,9 Silber (17 bis 25). Zusammen mit den Gegnern also rund 121 Silber statt 97 (+24 %). Silber kann man noch nicht ausgeben, deshalb wirkt das auf keinen Kampf; **vor dem Händler** sind `props.silverChance` und die Gegner-Beute zusammen neu zu rechnen.

#### Was die Zahlen des Reports nicht zeigen: Kopftreffer (#1551)

Das merkt man im Spieltest am ehesten. Ghul mit der Pistole: **2 statt 1** Kopftreffer; Starker Ghul: **5 statt 3** (Gewehr 3 statt 2). Pistole mit Hunter's Eye 158 → 70 je Kopftreffer. Donnerbüchse am Kopf 12 → 18 je Kugel. Ganze Tabelle unter [Krit-Schaden statt Kopf-Faktoren](#krit-schaden-statt-kopf-faktoren-1551-vorläufig).

#### Kampf-Bot: was vergleichbar ist und was nicht

- **Nicht vergleichbar mit 0.14.0 und Runde 6:** Seit #1514 ist es ein anderer Bot (er umkreist und weicht aus; damals 0 Siege von 200). Jeder Unterschied wäre der Bot, nicht das Spiel.
- **Vergleichbar** ab jetzt mit dieser Runde. Gegenüber der ersten Messung der Runde (9e016dc6, vor Props, Konter und Wächtern) sind die ganzen Läufe ohne Verzögerung 10 bis 27 s länger; das passt zu den zusätzlichen Gruftwächtern (ein Wächter-Raum dauert rund 20 s länger). Die Räume-Vergleiche (ohne Wächter) sind fast gleich geblieben, eine Ausnahme steht unter der Tabelle.
- **Grenzen:** Er zielt auf die Körpermitte (Krit-Schaden sieht er kaum), lädt nicht gezielt auf (kein Taumeln, kein Konter), kennt Keule, Donnerbüchse und Wurfmesser nicht. Ohne Verzögerung ist er keine untere Schranke für einen Menschen.

**Ganzer Lauf bis Gorm** (`fight --seeds 1..6`, je Waffe 6 Läufe, 0 Befunde). Zeit und Schaden sind Mittel aller Läufe, auch der verlorenen.

| Waffe | Siege 0 s | Zeit | erlittener Schaden | Siege 0,25 s | Zeit | erlittener Schaden |
|---|---|---|---|---|---|---|
| Klinge | 6/6 | 168 s | 20 | 5/6 | 134 s | 76 |
| Jagdaxt | 6/6 | 155 s | 18 | 5/6 | 135 s | 69 |
| Peitsche | 6/6 | 204 s | 3 | 6/6 | 199 s | 51 |
| Pistole | 6/6 | 232 s | 17 | 5/6 | 198 s | 56 |
| Gewehr | 6/6 | 220 s | 8 | **4/6** | 168 s | 68 |
| Armbrust | 6/6 | 227 s | 17 | 6/6 | 229 s | 53 |

Sechs Läufe streuen stark. Die fünf verlorenen endeten alle früh in einem Kampfraum, auf Erfahrungsstufe 1 oder 2 nach 2 oder 3 geräumten Kampfräumen (von 12 bis 14), drei durch einen Ghul, zwei durch ein Geschoss.

**Einzelne Räume** (`fight --room all --depth 1 --seeds 1..20`, 0 Befunde). Kampfräume: vier Vorlagen, 80 Kämpfe je Zelle; Gorm: 20 Kämpfe. Zeit nur gewonnener Kämpfe, je Zelle Reaktion 0 s / 0,25 s.

| Waffe | Räume: Zeit | Räume: Schaden | Räume: Tode | Gorm: Zeit |
|---|---|---|---|---|
| Klinge | 15,9 / 14,7 s | 3 / 21 | 1 / 0 | 46 / 39 s |
| Jagdaxt | 16,9 / 15,4 s | 2 / 20 | 0 / 1 | 43 / 39 s |
| Peitsche | 17,0 / 16,7 s | 4 / **14** | 0 / **5** | **73 / 68 s** |
| Pistole | 23,4 / 23,7 s | 9 / 14 | 1 / 2 | 71 / 71 s |
| Armbrust | 27,3 / 27,8 s | 8 / 14 | 1 / 1 | 64 / 61 s |
| Gewehr | 23,8 / 24,2 s | 6 / 13 | 0 / 1 | 69 / 64 s |
| beide Hände: Klinge + Pistole | 13,8 / 13,2 s | 1 / 20 | 0 / 0 | 36 / 32 s |
| beide Hände: Axt + Armbrust | 12,9 / 13,2 s | 3 / 18 | 0 / 0 | 25 / 21 s |
| beide Hände: Peitsche + Gewehr | 14,2 / 13,7 s | 0 / **3** | 0 / 0 | 39 / 39 s |

**Auffällig:** Alle fünf Tode mit der Peitsche (0,25 s) liegen in der T-Kreuzung (15 von 20 geräumt, sonst 20 von 20); in der ersten Messung war es ein Tod über alle Räume. **Nachgemessen** (nur dieser Raum, 0,25 s, Seeds 1..100): Peitsche allein 84 von 100 geräumt (0 s: 94), Klinge 100, Axt 98, Peitsche mit Gewehr 100. Vor den Props (#1443), vor und nach dem Konter (#1087) und auf dem Stand der ersten Messung schafft die Peitsche allein je 81 von 100: **Props und Konter sind nicht die Ursache.** Auf diesen Ständen gehen die Seeds 1..20 alle gut; die Props verschieben nur, welche Seeds verlieren. Der Bot hängt nie: Er läuft nach vorn, weicht zur Eingangstür zurück und schlägt dort im Pulk weiter; alle 16 Tode liegen in oder direkt vor dieser Tür in den ersten 9 s. Er spielt hier also schlecht. Vermutlich macht das Heranziehen der Peitsche den Unterschied zu Klinge und Axt (nicht geprüft). Ob der Raum mit der Peitsche für einen Menschen zu schwer ist, zeigt der Bot nicht: im Spieltest darauf achten.

**Weitere Bot-Läufe:** `furnished --seeds 1..3000`: 2 Befunde, Seeds 1706 und 1963 (Gorm bleibt an einem Prop stehen, bekannt als #1510), 1 Seed ohne Weg für Gorm übersprungen (2024). `hunt --seeds 1..200`: **0 Befunde**; die Fledermaus-Befunde der ersten Messung sind mit #1706 weg.

#### Peitsche (#1044)

| Waffe | Schaden je s (Körper) | am Kopf | Reichweite | 5 Ghule bis 6 m | 5 Ghule bis 3 m |
|---|---|---|---|---|---|
| Klinge | 100 | – | 2,5 m | 83 | 331 |
| Jagdaxt | 100 | – | 2,5 m | 112 | 447 |
| Keule | 91 | – | 2,0 m | 69 | 272 |
| **Peitsche** | **64** | – | **6 m** | **124** | **129** |
| Wurfmesser | 68 | 101 | 40 m | | |
| Armbrust | 60 | 90 | 60 m | | |
| Donnerbüchse (alle Kugeln) | 60 | 90 | 12 m | | |
| Gewehr | 48 | 72 | 80 m | | |
| Pistole | 43 | 65 | 50 m | | |

Schaden je Sekunde samt Nachladen, ohne Aufladen. Gruppen: `python tools/gruppen-treffer.py --reichweite 6` bzw. `3` (Ghule zufällig im 90°-Sektor, ohne Wände und ohne Heranziehen).

**Befund:** Die Peitsche ist im Bot **nicht zu stark**: in Kampfräumen etwa so schnell wie Klinge und Axt bei rund zwei Dritteln ihres Schadens (0,25 s: 14 gegen 21 und 20, im ganzen Lauf 51 gegen 76 und 69), gegen Gorm die langsamste Nahkampfwaffe. Dagegen steht: In den Kampfräumen starb der Bot mit ihr 5-mal, immer in der T-Kreuzung (Klinge 0, Axt 1). Ihre Stärke ist der Abstand. **Die beiden Urteile aus dem Spieltest zu 0.14.0** („im fernkampf mehr schaden als im nahkampf“, „ein paar mehr wären nicht schlecht“) **sind noch nicht umgesetzt.**

**Empfehlung (Vorschlag, nicht geändert):**
1. **Nur `balance.json`: `whip.angle` 26 → 30.** Treffer je Schlag bei 5 Ghulen bis 6 m 1,92 → 2,37 (Schaden je s 124 → 152), bis 3 m 2,01 → 2,74 (129 → 176). Das bleibt in beiden Abständen unter dem alten Kegel von 50° (2,97 und 2,81), den der Mensch „sehr stark“ fand. 32° wäre die nächste Stufe (2,58 und 3,10, nah schon über dem alten). Noch nicht gegen die Tests geprüft.
2. **Eigener Schritt mit Code (Risikoklasse mittel): Schaden nach Entfernung.** Etwa ×0,7 bis 2,5 m (32 Schaden, 45 je s), linear bis ×1,25 ab 5 m (56, 80 je s). Ein Ghul braucht nah 4, an der Spitze 2 Treffer; mit Heranziehen (ein ferner, dann nahe Treffer) bleibt es bei 3 wie heute, der Starke Ghul bräuchte 8 statt 6. **Frage an den Menschen dazu:** Weil die Peitsche heranzieht, trifft gegen Ghule fast nur der erste Schlag aus der Ferne. Soll das Heranziehen bleiben?

#### Gruftwächter (#1518)

**Entscheidungen des Menschen (26.12.2026):** mindestens einer je Ebene, „nicht mehr als 2“, dazu „Immer genau eins“ Fläschchen. Umgesetzt und auf `main`. Vorher hatten nur 169 von 1000 Ebenen einen Wächter.

`dotnet run tools/warden-count.cs -- --seeds 1000`, Seeds 1..1000, mit der Obergrenze 2:

| `cryptWardenRoomsBeforeBoss` | Ebenen mit Wächter | Wächter im Mittel | Ebenen mit 0 / 1 / 2 | nächster, Räume ab Start |
|---|---|---|---|---|
| 2 (Wert von 0.14.0) | 169 (16,9 %) | 0,21 | 831 / 128 / 41 | 6 |
| **3 (heute)** | **1000 (100 %)** | **1,35** | **0 / 655 / 345** | 5 |
| 4 | 1000 (100 %) | 1,78 | 0 / 216 / 784 | 4 |
| 5 | 1000 (100 %) | 2,0 | 0 / 0 / 1000 | 3 |

Auch über 10 000 Seeds hat keine Ebene null Wächter (6362 mit einem, 3638 mit zwei), keiner steht näher als 4 Räume am Start.

**Räume mit Wächter** (`dotnet run -c Release --project tools/SilverAndAsh.WardenFight`, 0,25 s Reaktion, Seeds 1..12, 17 Räume je Waffe, Eintritt durch die Tür mit vollem Leben, Stufe 0), dieselben Räume ohne Wächter daneben:

| Waffe | mit Wächter geräumt | ohne | Schaden mit / ohne | Sekunden mit / ohne |
|---|---|---|---|---|
| Klinge | 17/17 | 16/17 | 19 / 26 | 35 / 14 |
| Pistole | **14/17** | 16/17 | 27 / 29 | 50 / 28 |
| Axt | 17/17 | 16/17 | 18 / 30 | 31 / 15 |
| Peitsche | 17/17 | 17/17 | 11 / 9 | 42 / 16 |
| Armbrust | 16/17 | 16/17 | 18 / 22 | 47 / 28 |
| Gewehr | 16/17 | 16/17 | 14 / 24 | 47 / 26 |

Kein Tod in diesen Räumen kam zuletzt vom Wächter. Die Räume sind zu schaffen, dauern aber rund doppelt so lang.

#### `runs.log`

Keine Zahlen: Der Bot schreibt keine Zeile, eigene Spielläufe mit Fenster gab es nicht, die Datei des Menschen ist weder gelesen noch verändert.

#### Wiederholen, wenn offene PRs gemergt sind

| PR | ändert | wiederholen |
|---|---|---|
| #1693 Armbrust-Skelett | neuer Gegner, Budget, Beute, Erfahrung | alles |
| #1727 versetzte Angriffe | wann mehrere Gegner treffen | ganzer Lauf, Räume-Vergleich |
| #1719 Gorms Halle | feste Ausstattung der Boss-Halle | Gorm-Zeilen, `furnished` |

```
dotnet run --project tools/SilverAndAsh.BalanceReport -c Release -- --seeds 1000
dotnet run tools/warden-count.cs -- --seeds 1000
dotnet run tools/prop-count.cs -- --seeds 1000
dotnet run --project tools/SilverAndAsh.BotRun -c Release -- fight --seeds 1..6 --weapon blade,pistol,axe,whip,crossbow,rifle --reaction 0 > full-0.txt
dotnet run --project tools/SilverAndAsh.BotRun -c Release -- fight --seeds 1..6 --weapon blade,pistol,axe,whip,crossbow,rifle --reaction 0.25 > full-025.txt
dotnet run --project tools/SilverAndAsh.BotRun -c Release -- fight --room all --depth 1 --seeds 1..20 --reaction 0,0.25 --melee blade --ranged pistol --parallel 2 > rooms-blade.txt
dotnet run --project tools/SilverAndAsh.BotRun -c Release -- fight --room all --depth 1 --seeds 1..20 --reaction 0,0.25 --melee axe --ranged crossbow --parallel 2 > rooms-axe.txt
dotnet run --project tools/SilverAndAsh.BotRun -c Release -- fight --room all --depth 1 --seeds 1..20 --reaction 0,0.25 --melee whip --ranged rifle --parallel 2 > rooms-whip.txt
dotnet run --project tools/SilverAndAsh.BotRun -c Release -- fight --room combat/t-crossing --depth 1 --seeds 1..100 --reaction 0,0.25 --melee whip --ranged rifle --parallel 2
python tools/fight-table.py full-0.txt full-025.txt rooms-blade.txt rooms-axe.txt rooms-whip.txt
dotnet run -c Release --project tools/SilverAndAsh.WardenFight -- 12 0.25 all
dotnet run -c Release --project tools/SilverAndAsh.WardenFight -- 12 0.25 rifle
```

`--parallel` gibt es nur mit `--room`; der ganze Lauf läuft einzeln (rund 20 s je Lauf auf ausgelastetem Rechner, ein Räume-Vergleich rund 2 min). „all“ sind bei den Bot-Waffen alle außer dem Gewehr. `dotnet run tools/seed-survey.cs -- --seed 625` zeigt, was ein Seed für den Spieltest früh bietet.

### Hinweis – 24.12.2026 (#1514): Reihen des Kampf-Bots sind ab hier nicht mehr vergleichbar

Seit #1514 umkreist der Bot `fight` sein Ziel, weicht angesagten Angriffen und Geschossen aus und kämpft auch gegen den Gruftwächter. Alle Reihen davor (auch Runde 6) stammen vom alten Bot; Vergleiche über diese Grenze sagen nichts über das Spiel. Mit denselben Seeds 1..40: Siege 0 → 198 von 200, Gorm erreicht 5 → 198, Schaden je geräumtem Raum 43,1 → 2,3, in 117 der 198 Siege ohne jeden Schaden (nachher neu gemessen am 25.12.2026; die Vorher-Werte stammen von bd02ddf0, das Spiel hat sich dazwischen geändert) (Tabelle in [bot-und-gegenprobe.md](bot-und-gegenprobe.md#kampf-bot-fight)).

**Beim Deuten:** Der Bot reagiert ohne Verzögerung und kennt Reichweiten und Zeiten genau. Seine Siegquote ist damit keine untere Schranke mehr für das, was ein Mensch schafft; sie zeigt, was mit sauberem Ausweichen möglich ist. Er hält Ghule auch dadurch auf Abstand, dass er schneller ist als sie (6 gegen 5 m/s).

### Zwischenschritt – 28.12.2026 (#1595, Boon „Impact“, vorläufig)

**Anlass:** Ein Boon erhöht die Chance, dass ein Nahkampftreffer taumeln lässt. Ohne Boon ist die Chance der Ladestand des Schlags (#1086); jede Wahl legt einen festen Anteil darauf, höchstens 100 %. Konter, Schonzeiten und Schusswaffen bleiben, wie sie sind. Urteil des Menschen zur ersten Fassung mit 10 Punkten je Wahl: „Stagger als boon ist cool, aber 10 % ist viel zu viel. - 10 Pickups und man staggert alles.“

| Wert (neu) | Stand | Bedeutung |
|---|---|---|
| `boons.stagger` | 0,03 | je Wahl 3 Punkte mehr Taumel-Chance, nach zehn Wahlen **30 %** |

**Messung** (`dotnet run tools/stagger-uptime.cs -- --boons 0,1,3,5,10 --charges 0,1 --minutes 30`): pausenlose Schläge gegen einen stehenden, unsterblichen Gegner ohne Rückstoß, 30 Minuten je Zelle. Je Zelle **Anteil der Treffer, die taumeln lassen / Anteil der Zeit im Taumeln**, als Spanne über Silberklinge, Keule, Jagdaxt und Peitsche. Spalten: Wahlen (Aufschlag auf die Chance).

| Gegner, Schlag | 0 (+0 %) | 1 (+3 %) | 3 (+9 %) | 5 (+15 %) | 10 (+30 %) |
|---|---|---|---|---|---|
| Ghul, leicht | 0 % / 0 % | 2,4–2,7 % / 0,9–2,1 % | 6,7–7,5 % / 2,6–5,8 % | 9,3–12 % / 3,9–9 % | 14–19 % / 6,4–15 % |
| Ghul, voll | 49–100 % / 9–27 % | 50–100 % / 9–27 % | 50–100 % / 9–27 % | 50–100 % / 9–27 % | 50–100 % / 9–27 % |
| Schwerer Gegner (dicker Ghul), leicht | 0 % / 0 % | 2,4–2,7 % / 0,9–2,1 % | 6,7–7,5 % / 2,6–5,8 % | 9,3–12 % / 3,9–9 % | 14–19 % / 6,4–15 % |
| Schwerer Gegner (dicker Ghul), voll | 50–100 % / 10–27 % | 50–100 % / 10–27 % | 50–100 % / 10–27 % | 50–100 % / 10–27 % | 50–100 % / 10–27 % |
| Gorm, leicht | 0 % / 0 % | 2,1–2,2 % / 0,5–0,9 % | 4,6–5,6 % / 1,2–1,9 % | 5,7–7,6 % / 1,7–2,4 % | 7,1–11 % / 2,4–3 % |
| Gorm, voll | 25–33 % / 2,9–3,5 % | 25–33 % / 2,9–3,5 % | 25–33 % / 2,9–3,5 % | 25–33 % / 2,9–3,5 % | 25–33 % / 2,9–3,5 % |

- **Eine Wahl ist kaum zu merken:** Von 100 leichten Treffern lassen 2–3 taumeln.
- **Zehn Wahlen:** 30 % Chance, gemessen aber nur 14–19 % der leichten Treffer beim Ghul und 7–11 % bei Gorm, weil Treffer in der Schonzeit nicht würfeln können.
- **Volle Schläge** ändern sich nicht: Sie lassen schon ohne Boon sicher taumeln, sobald die Schonzeit vorbei ist.
- **Schwerer Gegner:** Der dicke Ghul (`heavy`, wie der Gruftwächter 0,3 s Taumeln und 1,5 s Schonzeit) hat bei leichten Schlägen dieselben Zahlen wie der Ghul.
- **Niemand wird festgehalten:** Bei leichten Schlägen liegen zwischen zwei Taumlern beim Ghul mindestens 97 Ticks (Schonzeit 90), bei Gorm mindestens 301 (Schonzeit 300). Kürzer wird es nur beim vollen Schlag durch den Konter, mit und ohne Boon.

**Zum Vergleich, nur gemessen und nicht eingebaut:** erste Wahl stärker, jede weitere schwächer, nie mehr als 20 Punkte – Aufschlag `20 × (1 − 0,7^Wahlen)`, also 6 / 10,2 / 13,1 / 15,2 / 16,6 … und nach zehn Wahlen **19,4 %** (`--curve 0.06,0.2`).

| Gegner, Schlag | 0 (+0 %) | 1 (+6 %) | 3 (+13,1 %) | 5 (+16,6 %) | 10 (+19,4 %) |
|---|---|---|---|---|---|
| Ghul, leicht | 0 % / 0 % | 4,6–5,5 % / 1,9–4,2 % | 8,6–11 % / 3,6–8,3 % | 10–12 % / 4,2–9,8 % | 11–14 % / 4,7–11 % |
| Ghul, voll | 49–100 % / 9–27 % | 50–100 % / 9–27 % | 50–100 % / 9–27 % | 50–100 % / 9–27 % | 50–100 % / 9–27 % |
| Schwerer Gegner (dicker Ghul), leicht | 0 % / 0 % | 4,6–5,5 % / 1,9–4,2 % | 8,6–11 % / 3,6–8,3 % | 10–12 % / 4,2–9,8 % | 11–14 % / 4,7–11 % |
| Schwerer Gegner (dicker Ghul), voll | 50–100 % / 10–27 % | 50–100 % / 10–27 % | 50–100 % / 10–27 % | 50–100 % / 10–27 % | 50–100 % / 10–27 % |
| Gorm, leicht | 0 % / 0 % | 3,7–4,1 % / 0,9–1,6 % | 5,4–7,2 % / 1,6–2,3 % | 5,9–8,1 % / 1,8–2,5 % | 6,3–9 % / 2–2,7 % |
| Gorm, voll | 25–33 % / 2,9–3,5 % | 25–33 % / 2,9–3,5 % | 25–33 % / 2,9–3,5 % | 25–33 % / 2,9–3,5 % | 25–33 % / 2,9–3,5 % |

### Zwischenschritt – 27.12.2026 (#1403, Angriffe versetzt, vorläufig)

**Anlass:** Urteil des Menschen: „Goule sollten nicht gleichzeitig zuschlagen, Fledermäuse nicht gleichzeitig spukken können. Es sollte grade so genug zeit zum ausweichen zwischen angriffen geben (gemessen an durchschnittlicher reaktionszeit und input lag)“. Gemessen wird deshalb zwischen den *Treffern* beim Spieler, nicht zwischen den Ansagen: Die Ansagen sind verschieden lang, und die Spucke fliegt.

| Wert (neu) | Stand | Begründung |
|---|---|---|
| `attackTurns.gap` | 0,45 s | mindestens so viel Zeit zwischen zwei Treffern: 0,25 s Reaktion, etwa 0,1 s Bildschirm und Maus, der Rest für den Schritt zur Seite |
| `attackTurns.viewHalfAngle` | 60° | gilt als gesehen; das Breitbild zeigt 51° zu jeder Seite, ein naher Ghul ragt von 60° noch hinein |
| `attackTurns.behindDelay` | 0,6 s | so viel länger wartet ein Gegner außerhalb der Sicht vor jedem Angriff: Ein Ghul schlägt dann alle 1,7 s statt alle 1,1 s |
| `attackTurns.waitPace` | 0,3 | Anteil seiner Geschwindigkeit, mit dem ein wartender Gegner am Boden um den Spieler schleicht, damit er nicht erstarrt wirkt |
| `attackTurns.waitSideTime` | 2 s | so lange bleibt er dabei mindestens auf seiner Seite, bevor er umkehrt; mit 1,5 s lagen fünf Ghule im offenen Feld und vier an der Wand noch knapp an der Grenze (0,48 Wechsel je s) |
| `attackTurns.keepPlaceTime` | 1 s | so lange behält ein wartender Gegner Vorrang und Wartezeit, nachdem er die Reichweite verloren hat; mit 0,5 s wartete in der Gruppe BBBWGG einer am Boden noch bis 14,6 s, mit 1 s bis 9,9 s (gehender Spieler, siehe unten) |

Kein vorhandener Wert ist geändert. Gorm nimmt nicht teil; er kämpft allein. „Aus“ ist unten derselbe Code mit `gap` und `behindDelay` 0.

**Stehender Spieler** (`dotnet run tools/attack-spacing.cs`, 5 Seeds zu 60 s, der Spieler weicht nicht aus und stirbt nicht; G Ghul, B Fledermaus, W Gruftwächter). Abstand zwischen zwei Treffern: kleinster / mittlerer / Anteil unter 0,45 s. Übrige Spalten: mittlerer / längster Wert.

| Gegner | Abstand aus | Abstand an | Treffer je s, aus → an | s zwischen zwei Angriffen desselben Gegners, an | Wartezeit Ghul, an | Wartezeit Fledermaus, an |
|---|---|---|---|---|---|---|
| GG | 0,33 / 0,55 / 50 % | 0,45 / 0,55 / 0 % | 1,8 → 1,8 | 1,10 / 1,10 | 0,00 / 0,13 s | – |
| GGG | 0,00 / 0,36 / 67 % | 0,45 / 0,52 / 0 % | 2,7 → 1,9 | 1,57 / 2,12 | 0,46 / 1,02 s | – |
| GGGGG | 0,00 / 0,22 / 80 % | 0,45 / 0,45 / 0 % | 4,5 → 2,2 | 2,25 / 2,25 | 1,13 / 1,48 s | – |
| GGGGGGGG | 0,00 / 0,14 / 88 % | 0,45 / 0,45 / 0 % | 7,2 → 2,2 | 3,60 / 3,60 | 2,40 / 2,83 s | – |
| BB | 0,00 / 0,78 / 51 % | 0,38 / 0,92 / 2 % | 1,2 → 1,1 | 1,85 / 3,45 | – | 0,37 / 2,08 s |
| BBBB | 0,00 / 0,39 / 74 % | 0,40 / 0,52 / 8 % | 2,5 → 1,9 | 2,07 / 3,70 | – | 0,68 / 2,68 s |
| GGBB | 0,00 / 0,32 / 74 % | 0,42 / 0,51 / 2 % | 3,0 → 1,9 | 2,03 / 2,98 | 0,90 / 1,63 s | 0,62 / 1,58 s |
| GGGBBW | 0,00 / 0,23 / 84 % | 0,42 / 0,49 / 2 % | 4,3 → 2,0 | 2,92 / 4,85 | 1,68 / 2,02 s | 1,79 / 3,17 s |

**Gehender Spieler** (`dotnet run tools/attack-spacing.cs -- --walk --seeds 10`: Er geht ein Quadrat, eine halbe Sekunde je Seite). Zeit zwischen zwei Angriffen desselben Gegners am Boden, mittlere / längste in s:

| Gegner | aus | an, Regel wie auf `03acd9f6` | an, jetzt |
|---|---|---|---|
| GGG | 1,51 / 2,08 | 1,79 / 2,10 | 1,79 / 2,10 |
| GGGGG | 1,66 / 4,48 | 3,05 / 6,48 | 3,06 / 6,87 |
| GGGBBW | 1,78 / 5,13 | 4,06 / 19,72 | 3,64 / 11,28 |
| BBBGGG | 1,50 / 3,35 | 4,50 / 24,65 | 3,75 / 8,60 |
| BBBWGG | 1,75 / 4,47 | 4,69 / 27,68 | 3,51 / 9,93 |

Auf `03acd9f6` verfiel der Vorrang nach einem Tick und die Wartezeit nach 0,25 s; jetzt bleibt beides 1 s erhalten.

Ghule und Gruftwächter erreichen einen gehenden Spieler jedes Mal nur für etwa 0,6 s. Verfiel ihr Vorrang, sobald sie die Reichweite verloren, belegten die Fledermäuse, die ihn von überall treffen, jeden freien Platz. Deshalb behält ein wartender Gegner Vorrang und Wartezeit noch 1 s (`attackTurns.keepPlaceTime`). Dafür warten die Fledermäuse länger: bei BBBGGG im Mittel 2,24 s statt 0,86 s. Die Zahlen gelten nur für eine halbe Sekunde je Seite. Bei einer Sekunde je Seite sind die längsten Pausen 24,8 s (BBBGGG) und 45,2 s (acht Ghule; Messung der Review, 5 Seeds).

**Reine Ghul-Gruppen:** Bei einer Sekunde je Seite (Messung des Testers, 5 Seeds, `03acd9f6` → jetzt) greifen acht Ghule 0,82 → 0,63-mal je Sekunde an, die längste Pause steigt von 36,0 auf 45,2 s. Fünf Ghule greifen 0,55 → 0,87-mal je Sekunde an, die längste Pause sinkt von 52,9 auf 19,9 s. Acht verlieren also Druck, fünf gewinnen. Die Review hat zusätzlich eine gedachte Variante gemessen, die es im PR nie gab: Der Vorrang verfällt sofort, die Wartezeit bleibt 1 s erhalten (5 Seeds, eine Sekunde je Seite). Gegen sie wären es bei acht Ghulen 1,37 → 0,63 Angriffe je Sekunde und 37,0 → 45,2 s längste Pause, bei BBBGGG 48,0 → 24,8 s längste Pause.

**Kampf-Bot auf `6e8b8339`** (Messung des Testers, `fight --depth 1`, 20 Seeds): 600 von 600 Kämpfen gewonnen, auf `main` 596 von 600. Die Tabellen des Kampf-Bots weiter unten stammen von vor dem behaltenen Vorrang.

**Mit Armbrust-Skeletten** (#334; S steht 8 m entfernt, dieselbe Messung mit 5 Seeds, mit behaltenem Vorrang). Es wartet, bevor es spannt, nicht danach; gerechnet wird bis zum Einschlag des Bolzens.

| Gegner | Abstand aus | Abstand an | Treffer je s, aus → an | s zwischen zwei Angriffen desselben Gegners, an | Wartezeit Ghul, an | Wartezeit Fledermaus, an | Wartezeit Skelett, an |
|---|---|---|---|---|---|---|---|
| S | 2,98 / 2,98 / 0 % | 2,98 / 2,98 / 0 % | 0,3 → 0,3 | 2,98 / 2,98 | – | – | 0,00 / 0,00 s |
| SS | 0,00 / 1,45 / 51 % | 0,45 / 1,46 / 0 % | 0,7 → 0,7 | 2,98 / 2,98 | – | – | 0,00 / 0,00 s |
| SSS | 0,00 / 0,96 / 68 % | 0,45 / 0,98 / 0 % | 1,0 → 1,0 | 2,98 / 2,98 | – | – | 0,00 / 0,00 s |
| GS | 0,03 / 0,80 / 23 % | 0,45 / 1,03 / 0 % | 1,2 → 1,0 | 2,08 / 2,98 | 0,48 / 1,47 s | – | 0,00 / 0,00 s |
| GGGS | 0,00 / 0,32 / 72 % | 0,45 / 0,53 / 0 % | 3,0 → 1,9 | 2,12 / 2,98 | 0,82 / 1,43 s | – | 0,00 / 0,00 s |
| GGBBS | 0,00 / 0,29 / 79 % | 0,43 / 0,51 / 3 % | 3,4 → 1,9 | 2,54 / 4,18 | 1,33 / 1,98 s | 1,17 / 2,85 s | 0,00 / 0,00 s |
| GWS | 0,00 / 0,61 / 39 % | 0,45 / 0,86 / 0 % | 1,6 → 1,2 | 2,57 / 4,68 | 0,85 / 2,12 s | – | 0,00 / 0,02 s |
| GGGBBWS | 0,00 / 0,21 / 87 % | 0,43 / 0,51 / 2 % | 4,6 → 2,0 | 3,54 / 4,68 | 2,31 / 3,23 s | 2,85 / 4,90 s | 0,50 / 0,92 s |

Das Skelett selbst wartet kaum: Bis zu seinem Einschlag vergehen mindestens 1,6 s, und so weit voraus ist fast immer Platz. Dafür warten Ghule und Fledermäuse in seiner Nähe länger. Mehrere Skelette versetzen sich beim ersten Schuss und bleiben danach versetzt.

**Wie viele zugleich ausholen:** Die Regel begrenzt den Abstand der Treffer, nicht die Zahl der Ansagen. Ghule allein (Ansage 0,5 s) holen höchstens zu zweit aus, mit Gruftwächtern (Schlag 1 s, Lichtring 1,8 s) bis zu vier zugleich. Schläge und Lichtringe landen auch dann mindestens 0,45 s auseinander (15 Gruppen, je 10 Seeds zu 60 s, Spieler stehend und in Bewegung). Enger kommen nur Paare mit Spucke oder Biss einer Fledermaus, weil sich deren Flugzeit nach dem Ausholen noch ändert: beim stehenden Spieler meist wenige Hundertstel (kleinster Abstand 0,30 s), läuft er ihnen entgegen oder davon, vereinzelt bis fast gleichzeitig (0,03 s).

**Wie die Ghule warten** (dieselbe Messung, zweite Tabelle; „vorher“ ist der erste Stand der Regel, bei dem ein Ghul umkehrte, sobald ihm etwas im Weg stand). Gezählt wird jeder Wechsel der Seite, auf der ein Ghul um den Spieler geht; vorher mit Seeds 1..10, nachher mit denselben.

| Szene | Wechsel je s und Ghul, vorher → nachher | davon binnen 1 s nach dem letzten | steht, nachher |
|---|---|---|---|
| offenes Feld, 3 Ghule | 0,31 → 0,28 | 4 → 0 | 6 % |
| offenes Feld, 5 Ghule | 0,76 → 0,40 | 282 → 0 | 39 % |
| offenes Feld, 8 Ghule | 1,73 → 0,21 | 4186 → 0 | 81 % |
| an der Wand, 4 Ghule | 1,25 → 0,31 | 248 → 0 | 53 % |
| in der Ecke, 4 Ghule | 2,73 → 0,03 | 1371 → 0 | 97 % |

Ein wartender Gegner geht nur los, wenn Platz für mehr als einen kleinen Schritt (0,6 m) ist. Ist auf keiner Seite Platz, steht er und schaut den Spieler an.

**Kampf-Bot, alle Räume zusammen** (`BotRun fight --room all --reaction 0,0.25 --parallel 2`), je Zelle aus → an. Der Schaden ist der Mittelwert je Kampf, der Abstand wie oben kleinster / mittlerer / Anteil unter 0,45 s.

*Ebene 0, Seeds 1..5 (25 Kämpfe je Zeile):* Siege überall 25 von 25, vorher wie nachher.

| Waffe, Reaktion | Zeit in s | Schaden | Abstand aus | Abstand an | Wartezeit Ghul (mittel / längste, an) | Wartezeit Fledermaus (an) |
|---|---|---|---|---|---|---|
| Nahkampf, 0 s | 16,7 → 16,3 | 0 → 0 | 0,07 / 1,16 / 21 % | 0,45 / 1,26 / 0 % | 0,11 / 0,88 s | 0,10 / 0,62 s |
| Nahkampf, 0,25 s | 14,3 → 14,2 | 4,0 → 4,8 | 0,02 / 1,19 / 23 % | 0,42 / 1,42 / 2 % | 0,10 / 1,08 s | 0,07 / 0,63 s |
| Fernkampf, 0 s | 24,1 → 24,0 | 0 → 0 | 0,02 / 1,50 / 31 % | 0,45 / 2,01 / 0 % | 0,11 / 0,63 s | 0,14 / 0,88 s |
| Fernkampf, 0,25 s | 24,1 → 24,1 | 0 → 0 | 0,02 / 1,40 / 35 % | 0,45 / 1,70 / 0 % | 0,11 / 0,72 s | 0,14 / 0,88 s |
| beide, 0 s | 12,9 → 12,9 | 0 → 0 | 0,00 / 1,06 / 20 % | 0,45 / 1,15 / 0 % | 0,07 / 0,40 s | 0,08 / 0,68 s |
| beide, 0,25 s | 12,2 → 12,4 | 10,4 → 10,4 | 0,00 / 1,00 / 30 % | 0,45 / 1,30 / 0 % | 0,07 / 0,50 s | 0,05 / 0,63 s |

*Ebene 1 mit größeren Gruppen, Seeds 1..20 (`--depth 1`, 100 Kämpfe je Zeile):*

| Waffe, Reaktion | Siege | Zeit in s | Schaden | Abstand aus | Abstand an | Wartezeit Ghul (an) | Wartezeit Fledermaus (an) |
|---|---|---|---|---|---|---|---|
| Nahkampf, 0 s | 100 → 100 | 22,2 → 21,3 | 2,4 → 2,6 | 0,00 / 0,76 / 49 % | 0,30 / 1,07 / 10 % | 0,21 / 1,47 s | 0,18 / 1,80 s |
| Nahkampf, 0,25 s | 100 → 100 | 19,0 → 19,1 | 18,9 → 20,0 | 0,00 / 0,81 / 47 % | 0,23 / 1,09 / 10 % | 0,26 / 1,77 s | 0,17 / 1,62 s |
| Fernkampf, 0 s | 99 → 100 | 33,1 → 32,5 | 6,5 → 6,7 | 0,00 / 0,64 / 56 % | 0,20 / 0,85 / 10 % | 0,41 / 2,40 s | 0,28 / 2,97 s |
| Fernkampf, 0,25 s | 98 → 99 | 33,5 → 32,6 | 10,8 → 9,4 | 0,00 / 0,63 / 56 % | 0,20 / 0,83 / 11 % | 0,41 / 2,35 s | 0,28 / 3,60 s |
| beide, 0 s | 100 → 100 | 18,3 → 17,8 | 1,2 → 0,8 | 0,00 / 0,62 / 54 % | 0,28 / 0,86 / 10 % | 0,27 / 2,05 s | 0,19 / 1,33 s |
| beide, 0,25 s | 100 → 100 | 16,9 → 16,8 | 23,1 → 21,4 | 0,00 / 0,67 / 57 % | 0,23 / 1,07 / 10 % | 0,28 / 2,00 s | 0,21 / 1,52 s |

**Kampf-Bot mit Armbrust-Skeletten** (`BotRun fight --room all --depth 1 --seeds 1..20 --reaction 0,0.25 --parallel 2`, 100 Kämpfe je Zeile). „Aus“ heißt hier: Ghul, Fledermaus und Gruftwächter halten sich an die Regel, das Skelett noch nicht. Die Tabelle stammt wie die beiden davor von vor dem behaltenen Vorrang (`0cc9dc04`).

| Waffe, Reaktion | Siege | Zeit in s | Schaden | Abstand an | Wartezeit Ghul (an) | Wartezeit Fledermaus (an) | Skelett nach der Pause bis zum Spannen (an) | Bolzen angesagt/getroffen |
|---|---|---|---|---|---|---|---|---|
| Nahkampf, 0 s | 100 → 100 | 21,9 → 21,8 | 1,8 → 1,6 | 0,28 / 1,14 / 9 % | 0,24 / 1,90 s | 0,22 / 1,50 s | 0,79 / 3,42 s | 118/1 → 114/0 |
| Nahkampf, 0,25 s | 100 → 100 | 19,3 → 19,5 | 20,3 → 19,9 | 0,27 / 1,19 / 9 % | 0,27 / 2,35 s | 0,23 / 1,62 s | 0,98 / 3,08 s | 109/2 → 101/4 |
| Fernkampf, 0 s | 100 → 100 | 33,1 → 33,3 | 5,3 → 4,1 | 0,15 / 1,06 / 9 % | 0,35 / 2,18 s | 0,28 / 2,62 s | 0,67 / 6,08 s | 214/8 → 181/3 |
| Fernkampf, 0,25 s | 100 → 100 | 33,3 → 33,2 | 9,7 → 9,1 | 0,25 / 1,03 / 9 % | 0,35 / 2,08 s | 0,31 / 2,48 s | 0,79 / 5,27 s | 240/4 → 198/9 |
| beide, 0 s | 100 → 100 | 18,7 → 18,4 | 1,0 → 0,6 | 0,20 / 0,97 / 12 % | 0,25 / 1,53 s | 0,25 / 2,37 s | 0,97 / 2,95 s | 115/1 → 103/1 |
| beide, 0,25 s | 100 → 100 | 17,5 → 17,6 | 23,8 → 22,2 | 0,27 / 1,10 / 11 % | 0,26 / 1,63 s | 0,24 / 2,07 s | 0,97 / 3,78 s | 116/2 → 106/2 |

Den Abstand „aus“ nennt die Tabelle nicht: Die Messung zählte die Bolzen dort noch nicht mit. In der Spalte des Skeletts steckt auch, was es ohne Sicht oder auf dem Weg zu einem freien Platz verbringt; das eigentliche Warten steht in der Tabelle davor.

**Mit Skelett, der Spieler geht umher** (`tools/attack-spacing.cs -- --walk --seeds 10`, eine halbe Sekunde je Seite, mit behaltenem Vorrang; Mittel / Höchstwert in s, Regel an). Die zweite und dritte Spalte zählen die Gegner am Boden ohne Fledermäuse.

| Gegner | zwischen zwei Angriffen desselben Gegners | dieselbe Gruppe ohne Skelett | Wartezeit Skelett |
|---|---|---|---|
| GGGS | 2,32 / 5,38 | 1,79 / 2,10 | 0,01 / 0,18 |
| GGBBS | 2,75 / 5,52 | 2,22 / 4,70 | 0,02 / 0,53 |
| GGGBBWS | 4,23 / 12,12 | 3,64 / 11,28 | 0,86 / 2,60 |

Ein Skelett verlängert die Pausen der anderen also etwas, wartet selbst aber höchstens 2,6 s. Sein Bolzen kommt bei einem gehenden Spieler nicht immer zur berechneten Zeit an: Bei GGBBS liegen 16 % der Einschläge enger als 0,45 s (ohne Skelett 9 %), bei GGGBBWS 11 % (ohne 13 %).

**Vorrang zwischen Skelett und Gruftwächter:** Beide fragen dieselbe Regel. Wer länger nicht angegriffen hat, geht vor; bei Gleichstand der Gruftwächter. Beim Verteilen der Plätze im Raum kommt er immer zuerst.

**Bots mit Skeletten und behaltenem Vorrang:** `fight --seeds 1..3` gewinnt 15 von 15 Läufen, `hunt --seeds 1..60` hat 0 Befunde.

- **Warum bleiben einzelne Abstände unter 0,45 s?** Ein begonnener Angriff wird nicht verlängert oder angehalten. Läuft der Spieler, während eine Fledermaus zum Speien leuchtet, kommt die Spucke früher oder später an als beim Beginn berechnet (gemessen in Ebene 1: meist bis 0,1 s, höchstens 0,25 s). Beim stehenden Spieler sind es höchstens 0,07 s.
- **Schwere Kämpfe:** Auf einen Spieler kommen jetzt höchstens etwa 2,2 Treffer je Sekunde, egal wie viele Gegner da sind. Große Gruppen machen damit weniger Druck als bisher; für den Bot, der fast allem ausweicht, ändert sich kaum etwas.
- **Folge für den Konter:** Der Abstand (0,45 s) ist länger als das Konterfenster (0,4 s seit #1798, vorher 0,3 s). Ghule unter sich stehen damit nie zugleich im Fenster. Mit Fledermäusen gilt das nicht, weil der Abstand den Einschlag misst, ihr Fenster aber schon beim Speien endet: Bei 2 Ghulen und 2 Fledermäusen steht in 45 bis 60 % der Fenster ein zweites offen (mit 0,3 s waren es 40 bis 49 %). Ein Peitschenschlag erreicht dabei selten beide (gemessen von der Review zu PR 1850).
- **Fledermaus an den Spiegeln eines Teleporters (#1694):** Dort ist der Weg zum Spieler oft nur einen Augenblick frei. Die 0,6 s im Rücken zählen deshalb schon, sobald der Sturzflug fällig ist. Gemessen an acht Stellen mit je 20 Seeds zu 60 s: Eine einzelne Fledermaus beißt 5,1- bis 6,9-mal je Minute statt 6,0- bis 7,2-mal; die längste Pause an diesen acht Stellen war 24 s. In engen Spiegel-Nischen pausiert sie aber auch allein bis zu 60 s, mit und ohne die Regel: In zwei Nischen aus `BatMirrorsTests` (je 100 Seeds zu 60 s, gemessen von der Review) biss sie 5,61- → 4,85-mal und 4,05- → 3,43-mal je Minute, also rund 15 % seltener, und Pausen über 30 s gab es in 5 → 7 und 36 → 39 von 100 Läufen. Bei dreien in einer engen Nische sind es bis zu 42 s (ohne die Regel bis zu 40 s).
- **Nicht gemessen:** Der Gruftwächter kommt in den Kampfräumen des Bots nicht vor, nur in der Messung mit stehendem Spieler.
- **Offen für den Spieltest:** ob 0,45 s sich fair anfühlen und ob die wartenden Gegner lebendig wirken.

### Zwischenschritt – 26.12.2026 (#1087, Konter, vorläufig)

**Anlass:** Ein aufgeladener Nahkampfschlag im letzten Augenblick vor einem angekündigten Angriff bricht ihn ab und schleudert den Gegner zurück. Nach dem Urteil des Menschen vom selben Tag ist der Zeitraum eng, dafür gibt es keinen Zufall und keine Wartezeit; ein Stern in den Augen zeigt ihn an.

| Wert (neu) | Stand | Bedeutung |
|---|---|---|
| `counter.window` | 0,3 s | so lang vor dem Angriff gelingt der Konter; der Stern blitzt auf, wenn es beginnt |
| `counter.minCharge` | 0,5 | ab dieser Aufladung gelingt er im Fenster immer, darunter nie |
| `counter.knockback` | 3 m | Flug des Ghuls beim Konter, mit jeder Nahkampfwaffe; andere Gegner mal ihrem Faktor (Fledermaus 4,5 m) |
| `counter.knockbackTime` | 0,25 s | Dauer des Flugs, wie bei der Keule |
| `weight.heavyKnockbackMax` | 0,25 | schwere Gegner nehmen von jedem Schub höchstens ein Viertel (0,75 m beim Konter) |
| `cryptWarden.knockbackFactor` | 1 | der Gruftwächter bekommt erstmals einen Rückstoß, aber nur beim Konter; der Höchstwert für schwere Gegner macht daraus ein Viertel |

Alle Werte sind **vorläufig**, kein vorhandener Wert ist geändert. Bei der voll aufgeladenen Keule bleibt ihr eigener Schub (6 m), weil er der größere ist.

**Messung im Zweikampf** (`dotnet run tools/counter-duel.cs`): Ein stehender Spieler ohne Ausweichen kämpft gegen einen Gegner.

*Wie oft gelingt der Konter?* Anteil Konter je Treffer, 10 Kämpfe zu 60 s je Zelle gegen unsterbliche Gegner, jeder Schlag um 0,04 s gestreut. „Blind“ lädt immer nur halb und schlägt sofort, ohne auf den Stern zu achten, einmal in gleichmäßigem, einmal in ungleichmäßigem Takt (Pausen bis 0,5 s). „Stern +0,20“ hält den Schlag geladen und lässt 0,20 s nach dem Stern los. Die drei rechten Spalten rechnen 0,05 s für Bildschirm und Maus dazu (`--lag 0.05`).

| Gegner, Waffe | blind, gleichmäßig | blind, ungleichmäßig | Stern +0,20 | +0,25 | +0,30 | +0,20 mit Aufschlag | +0,25 mit Aufschlag | +0,30 mit Aufschlag |
|---|---|---|---|---|---|---|---|---|
| Ghul, Silberklinge | 25 % | 10 % | 99 % | 89 % | 55 % | 89 % | 55 % | 14 % |
| Ghul, Keule | 0 % | 1 % | 99 % | 88 % | 55 % | 88 % | 55 % | 13 % |
| Ghul, Jagdaxt | 19 % | 42 % | 100 % | 89 % | 55 % | 89 % | 55 % | 13 % |
| Ghul, Peitsche | 24 % | 32 % | 100 % | 90 % | 55 % | 90 % | 55 % | 13 % |
| Ghul-Variante, Silberklinge | 17 % | 27 % | 99 % | 89 % | 55 % | 89 % | 55 % | 13 % |
| Ghul-Variante, Keule | 93 % | 46 % | 99 % | 89 % | 54 % | 89 % | 54 % | 12 % |
| Ghul-Variante, Jagdaxt | 25 % | 28 % | 99 % | 89 % | 55 % | 89 % | 55 % | 14 % |
| Ghul-Variante, Peitsche | 35 % | 30 % | 100 % | 90 % | 55 % | 90 % | 55 % | 13 % |
| Gruftwächter, Silberklinge | 14 % | 8 % | 99 % | 90 % | 56 % | 90 % | 56 % | 14 % |
| Gruftwächter, Keule | 12 % | 16 % | 100 % | 91 % | 58 % | 91 % | 58 % | 14 % |
| Gruftwächter, Jagdaxt | 11 % | 13 % | 100 % | 91 % | 56 % | 91 % | 56 % | 14 % |
| Gruftwächter, Peitsche | 20 % | 13 % | 100 % | 90 % | 56 % | 90 % | 56 % | 14 % |

- **Warum 0,3 s:** Wer 0,25 s nach dem Stern loslässt, trifft mit Bildschirm und Maus in gut der Hälfte der Fälle, mit 0,20 s in neun von zehn. Mit einem Fenster von 0,25 s waren es ohne den Aufschlag schon nur 54 bis 58 %, mit ihm wären es 12 bis 14 %.
- **Ungeladenes Schnellschlagen kontert nie.** Blind mit halber Aufladung gelingt in ungleichmäßigem Takt zwischen 1 und 46 % der Schläge, gegen den Gruftwächter 8 bis 16 %.
- **Für die Balancing-Runde (#1088):** Ein völlig gleichmäßiger Takt fällt in einzelnen Paarungen mit dem des Gegners zusammen und kontert dann bis zu 93 % der Schläge (Ghul-Variante mit Keule). Welche Paarung das trifft, hängt an wenigen Ticks: Seit der Gegner erst beim Ankommen der Waffe losfliegt, sind es andere als vorher. Das gilt für lange Kämpfe; ein echter Ghul stirbt nach ein bis zwei Treffern.

*Was bringt er im Kampf?* Sekunden bis zum Tod / erlittene Treffer / Konter je Kampf, 10 Zweikämpfe je Zelle. „Schnell“ schlägt ohne Aufladung, „halb“ mit halber, „voll“ mit voller Aufladung, sobald der Gegner in Reichweite ist; „Stern“ hält den Schlag und lässt 0,20 s nach dem Stern los. Auch ein Konter, der tötet, zählt mit.

| Gegner, Waffe | schnell | halb | voll | Stern |
|---|---|---|---|---|
| Ghul, Silberklinge | 1,9 s / 1 / 0 | 2,0 s / 0 / 1 | 2,5 s / 1 / 0 | 3,4 s / 0 / 2 |
| Ghul, Keule | 1,8 s / 0 / 0 | 1,2 s / 0 / 0 | 1,2 s / 0 / 0 | 1,7 s / 0 / 1 |
| Ghul, Jagdaxt | 1,9 s / 1 / 0 | 1,1 s / 0 / 0 | 1,2 s / 0 / 0 | 1,7 s / 0 / 1 |
| Ghul, Peitsche | 1,8 s / 1 / 0 | 1,8 s / 1 / 0 | 2,8 s / 1 / 0 | 4,3 s / 1 / 2 |
| Ghul-Variante, Silberklinge | 3,6 s / 2 / 0 | 3,8 s / 1 / 1 | 5,3 s / 4 / 0 | 8,7 s / 3 / 4 |
| Ghul-Variante, Keule | 3,8 s / 1 / 0 | 3,5 s / 1 / 0 | 4,3 s / 2 / 0 | 6,5 s / 2 / 3 |
| Ghul-Variante, Jagdaxt | 3,5 s / 2 / 0 | 2,5 s / 1 / 0 | 3,3 s / 2 / 0 | 4,0 s / 1 / 2 |
| Ghul-Variante, Peitsche | 4,0 s / 3 / 0 | 4,2 s / 3 / 0 | 4,5 s / 2 / 1 | 6,8 s / 2 / 3 |
| Gruftwächter, Silberklinge | 35,2 s / 12 / 0 | 48,9 s / 14,9 / 3,1 | 57,6 s / 21 / 0 | 109,3 s / 7 / 38 |
| Gruftwächter, Keule | 37,9 s / 13 / 0 | 48,6 s / 10 / 8 | 64,1 s / 17 / 6 | 106,3 s / 9 / 30 |
| Gruftwächter, Jagdaxt | 34,0 s / 12 / 0 | 37,6 s / 13 / 0 | 39,8 s / 10 / 5 | 53,9 s / 3 / 19 |
| Gruftwächter, Peitsche | 44,3 s / 16 / 0 | 52,8 s / 11 / 6,5 | 58,2 s / 15 / 7 | 99,2 s / 0 / 34 |

- **Der Konter spart Treffer, nicht Zeit.** Wer beim Gruftwächter nur auf den Stern schlägt, braucht rund anderthalb- bis dreimal so lang wie mit schnellen Schlägen; er nimmt dafür mit Klinge und Keule 5 und 4 Treffer weniger, mit der Jagdaxt 3 statt 12 und mit der Peitsche keinen.
- **Beim Ghul lohnt er sich nur mit der Klinge** (kein Treffer statt einem); mit Keule und Jagdaxt tötet ihn schon der erste volle Schlag, auch außerhalb des Fensters.
- **Ohne Konter bleibt beim Gruftwächter alles wie vorher** (Entscheidung der Leitung vom 26.12.2026, vorläufig): Kein Schlag schiebt ihn, auch nicht die voll aufgeladene Keule.

**Taumelzeit** (`tools/stagger-uptime.cs`), gegenüber der Messung zu #1086: Beim Ghul ändert sich nur die Peitsche, bei halber Aufladung 16 % → 67,1 %, bei drei Vierteln 16,7 % → 17,3 %, bei voller 16,8 % → 27,2 %. Halb aufgeladen fällt der völlig gleichmäßige Takt dieser Messung fast immer ins Fenster (48,4 Taumeln auf 48,7 Schläge je Minute), und ein Konter hält sich nicht an die Schonzeit. Bevor der Gegner erst beim Ankommen der Waffe losflog, waren es bei halber Aufladung 23,5 %. Mit 0,04 s Streuung kontert dieselbe Paarung im Zweikampf nur 24 % der Schläge; für #1088 bleibt das zu prüfen. Gorm und die anderen Waffen: gleiche Zahlen.

**Report und Bot-Läufe** (Stand der ersten Fassung, nicht wiederholt): Der Balance-Report war vorher und nachher gleich (200 Seeds); er rechnet keine Trefferzustände ein. Der Bot lädt nicht gezielt auf, seine Läufe sagen also nichts über den Konter; dafür ist der Zweikampf da.

### Zwischenschritt – 26.12.2026 (#1086, Taumeln durch aufgeladene Schläge, vorläufig)

**Anlass:** Aufladen soll sich lohnen. Ein aufgeladener Nahkampfschlag bringt den Getroffenen kurz ins Taumeln, mit der Aufladung als Chance (Mensch: „Die chance auf Taumeln steigt linear mit aufladen des schlags“). Eine Schonzeit danach verhindert, dass ein Gegner dauerhaft festgehalten wird.

| Wert (neu) | leicht (Ghul, Fledermaus) | schwer (Ghul-Variante, Gruftwächter) | Boss (Gorm) |
|---|---|---|---|
| `stagger.<light, heavy, boss>.seconds` | 0,3 s | 0,3 s | 0,2 s |
| `stagger.<light, heavy, boss>.graceSeconds` | 1,5 s | 1,5 s | 5 s |

Alle Werte sind **vorläufig**. Kein vorhandener Wert ist geändert.

**Messung der Taumelzeit** (`dotnet run tools/stagger-uptime.cs`, 10 min Dauerangriff je Zelle auf einen stehenden, unsterblichen Gegner, den die Keule nicht schiebt (Rückstoß-Faktor 0), Seed 1; Anteil der Zeit im Taumeln, in Klammern Taumeln je Minute):

| Angriff auf den Ghul | ohne Aufladung | 25 % | 50 % | 75 % | voll |
|---|---|---|---|---|---|
| Silberklinge | 0 % | 6,8 % (14,5) | 10,4 % (22) | 10,3 % (21,8) | 9,7 % (20,5) |
| Keule | 0 % | 5,6 % (11,9) | 8,8 % (18,7) | 9,1 % (19,3) | 9 % (19) |
| Jagdaxt | 0 % | 5 % (10,5) | 6,6 % (14) | 7 % (14,8) | 13,9 % (29,5) |
| Peitsche | 0 % | 10,1 % (10,4) | 16 % (16,5) | 16,7 % (17,2) | 16,8 % (17,3) |

Gorm taumelt je nach Waffe und Aufladung 2,1 bis 3,5 % der Zeit (7 bis 12 Mal je Minute). Zum Vergleich: Der Stun hält den Ghul mit Keule, Jagdaxt und Peitsche 24,5 bis 37,2 % der Zeit (#1594).

**Höchstwerte mit echtem Tempo, Schub und Zug** (Messung des Testers zu PR #1685, 10 min je Zelle, Seed 1, alle vier Waffen und vier Wechsel-Paare). Während die Keule schiebt oder die Peitsche zieht, zählt das Gleiten schon als Taumeln; „abgepasst“ heißt, der Schlag kommt erst nach Ablauf der Schonzeit:

| Gegner | nur Stehen | mit Gleiten, Dauerangriff | mit Gleiten, abgepasst |
|---|---|---|---|
| Ghul | 15,7 % | 20,0 % | 26,9 % |
| Ghul-Variante | 15,7 % | 20,0 % | 27,8 % |
| Gruftwächter | 15,7 % | 13,9 % | 15,7 % |
| Fledermaus | 14,5 % | 14,3 % | 26,2 % |
| Gorm | 3,5 % | 3,5 % | 3,5 % |

Ein Ghul steht also höchstens 15,7 % der Zeit, mit Gleiten ist er bis zu 27,8 % beschäftigt (Peitsche gegen die Ghul-Variante). Gorm bleibt bei höchstens 3,5 %, auch im Waffenwechsel.

- **Die Schonzeit begrenzt, nicht die Chance:** Ab halber Aufladung bringt weiteres Aufladen bei Klinge, Keule und Peitsche im Dauerangriff kaum mehr Taumeln je Minute; dafür ist der einzelne Schlag verlässlicher.
- **Die Peitsche hält am längsten,** weil der Gegner nach ihrem Zug (0,3 s) noch die volle Dauer steht; der Zug zählt in der Messung mit.
- **Die Jagdaxt springt bei voller Aufladung:** Ihr Schlagabstand (rund 2 s) liegt dann knapp über Taumeln und Schonzeit zusammen, also taumelt der Ghul bei jedem Schlag.

**Report und Bot-Läufe:** Der Balance-Report ist vorher und nachher gleich (200 Seeds); er rechnet keine Trefferzustände ein. Die Läufe des Kampf-Bots ändern sich leicht: Er tippt nur, aber ein Tipp lädt schon einen Tick lang auf und taumelt damit in 1,7 % der Treffer (Jagdaxt 1,4 %). `fight` mit den Seeds 1–6 und allen fünf Waffen gewinnt vorher und nachher 30 von 30 Läufen (Messung des Testers), die mittlere Kampfdauer je Waffe ändert sich um höchstens 1 s, der mittlere erlittene Schaden nur bei der Klinge (13,0 → 16,3) und der Jagdaxt (13,3 → 10,0), also um einzelne Treffer. Über aufgeladene Schläge im ganzen Lauf sagt das nichts, denn der Bot lädt nicht gezielt auf. Die Betäubungszeit (`tools/stun-uptime.cs`) kommt nach der Änderung auf dieselben Zahlen wie in der Runde zu #1594.

**Offen:** Ein Lauf im Spiel steht aus. Bild (#1089) und Ton fehlen noch, zu sehen ist nur das Stehenbleiben.

### Zwischenschritt – 25.12.2026 (#1573, ruhende Gegner und Umsetzen, vorläufig)

**Anlass:** Spieltest, „Gegner sind in der ferne ohne aggro immernoch sichtbar. Das macht sie zu leichten zielen - beheben“ und „man sieht sie manchmal despawnen“. **Vorläufig bis zum Spieltest.**

| Wert | vorher | nachher | warum |
|---|---|---|---|
| `ghoul.sightRange` | 12 m | 19 m | Der Nebel endet bei 18,2 m (`CameraFrame.FogEnd`). Wer einen Gegner sehen kann, den sieht jetzt auch der Gegner |
| `cryptWarden.sightRange` | 14 m | 19 m | wie oben |
| `bat.sightRange` | 15 m | 19 m | wie oben |
| Abstand beim Verriegeln (`difficulty.playerDistance` bleibt 3 m) | 3 m | 3 m + 12,1 m Laufweg (mit Hunter's Boots 12,5 m) | Der Platz wird einmal gewählt, solange der Gegner verborgen ist. Der Laufweg ist gerechnet (`GameWorld.ReachWhileEmerging`: zwei Dashes, Rest im Sprung mit Höchsttempo während `emergeTime`), kein eigener Wert |

**Gemessen** (Seeds 0–19, 146 Kampfräume, 1073 Gegner; echter Ablauf, Spieler geht durch die Tür hinein; „sichtbar“ = bis 18,2 m und freie Sichtlinie):

| | vorher | nachher |
|---|---|---|
| Gegner, die beim Auftauchen den Platz wechseln, je nach Bewegungsart | 48 bis 257 | 0 (gleiche drei) |
| Sichtbare Gegner, die 55 Ticks nach dem Verriegeln untätig stehen | 185 bis 253 | 0 bis 6 (drei Bewegungsarten gemessen: stehen, gehen, jagen mit Sprung und Dash); bei drei angesehenen Fällen verdeckte eine Säule die Augen, nur der Körperrand war zu sehen |
| Beim Verriegeln verborgen umgesetzt | 15 | 569 |
| Mittlerer Abstand zum Spieler beim Verriegeln | 14,7 m | 18,5 m (kleinster 14,9 m) |

Über 100 Seeds (724 Räume, 5396 Gegner, neun Bewegungsarten; `EnemyMinimumDistanceTests`): kein Platzwechsel, 0 bis 2 sichtbare Gegner untätig. Näher als 3 m kommt nur in Räumen ohne eine Zelle in rund 15 m Abstand einer heraus, und nur beim schnellsten Weg (Sprung, Dash, Landung, Sprung, Dash): 4 Gegner, mit Hunter's Boots im Sprung durch die Tür 7, kleinster Abstand 2,49 m. Der Laufweg ist eine obere Schranke: Der weiteste gemessene Weg in 0,8 s ist 11,9 m, mit Stiefeln 12,3 m (je 3000 zufällige Eingabefolgen). Für einen dritten Dash oder ein Ausweichen dazu reicht die Ausdauer nicht; Boons ändern daran nichts. Das gilt, solange die Böden der Räume eben sind: Wer von einer Kante läuft, ist ohne bezahlten Sprung in der Luft.

**Kampf-Bot** (`fight`, Seeds 1–12, alle fünf Waffen, je 60 Läufe): geräumte Kampfräume je Lauf 2,62 → 2,23, Überlebenszeit 55 → 49 s, ausgeteilter Schaden 2297 → 2026, Gorm erreicht 4 → 2 Läufe, Siege 0 → 0. **Das Spiel wird für den Bot also etwas schwerer** (rund ein Siebtel weniger Räume), weil ferne Gegner sofort mitkämpfen. Wertung offen bis zum Spieltest; einen Ausgleich (Budget, Schaden) gibt es hier bewusst nicht. `stuck` (Seeds 1–5): 0 Befunde.

### Zwischenschritt – 24.12.2026 (#1594, Waffeneffekte deutlich stärker, vorläufig)

**Anlass:** Spieltest: Die Effekte sind zu kurz und zu schwach, um sie zu merken („Stun sollte signifikant stärker sein. – Gilt für alle elementareffekte“). Betäubung hält Gorm nicht mehr an, sondern macht ihn langsamer.

| Wert | vorher | nachher |
|---|---|---|
| `statusEffects.stun.seconds` | 0,5 s | **1,5 s** |
| `statusEffects.stun.gormSlow` | – (Taumeln 0,2 s, danach 5 s immun) | **20 %** langsameres Gehen |
| `statusEffects.cleansingFlame.seconds` / `.damagePerSecond` | 2 s / 5 (10 Schaden) | **4 s / 10** (40 Schaden) |
| `statusEffects.graveChill.slow` / `.seconds` | 20 % / 2 s | **40 % / 4 s** |
| `statusEffects.graveChill.gormSlow` | – (wie alle: 20 %) | **20 %** (eigener Wert) |
| `statusEffects.marked.bonus` / `.seconds` | 12,5 % / 3 s | **25 % / 6 s** |
| `statusEffects.leech.share` (Waffeneffekt; der Gegenstand `items.leech` bleibt) | 2,5 % | **5 %** |
| `statusEffects.stun.gormStaggerSeconds`, `.gormImmuneSeconds` | 0,2 s / 5 s | entfallen; #1086 legt eigene Werte für Gorms Taumeln an |

Alle Werte sind **vorläufig**. Die Chance je Treffer (10 bis 25 %) bleibt.

**Folge für die Fledermaus:** Die Reinigende Flamme macht jetzt 40 Schaden, eine Fledermaus hat 40 Leben. Eine einzige Auslösung tötet sie also immer, wenn die Flamme zu Ende brennt.

**Messung der Betäubungszeit** (`dotnet run tools/stun-uptime.cs`, 10 min Dauerangriff je Zeile auf einen stehenden, unsterblichen Gegner, Seed 1; Zahlen: Anteil der Zeit betäubt):

| Angriff auf den Ghul | Common 10 % | Rare 15 % | Epic 20 % | Legendary 22,5 % | Vampiric 25 % | längste am Stück | mit 1,5 s Schonzeit |
|---|---|---|---|---|---|---|---|
| Keule, 2 m | **24,5 %** | 35,3 % | 44 % | 46,7 % | 49,8 % | 3,8 s | 17,6 % |
| Jagdbeil, 2 m | 16,7 % | 25,5 % | **33,1 %** | 35,3 % | 38,2 % | 3,2 s | 22,5 % |
| Peitsche, 2 m | 18,6 % | 28,2 % | **37,2 %** | 39,8 % | 43 % | 6,6 s | 20,8 % |
| Gewehr, 8 m | 9,3 % | **13,7 %** | 19,9 % | 21,1 % | 23 % | 2,9 s | 11,6 % |
| Donnerbüchse, 2 m | 50,2 % | **63 %** | 69,2 % | 71,4 % | 73,4 % | 1,5 s | 35,6 % |
| Donnerbüchse, 4 m | 31,2 % | **43,3 %** | 48,8 % | 52,2 % | 55,2 % | 1,5 s | 26,7 % |
| Donnerbüchse, 8 m | 8,4 % | **11,9 %** | 16,8 % | 17,6 % | 19 % | 1,5 s | 9,9 % |
| Armbrust, 8 m | 4,9 % | 7,7 % | 10,1 % | 10,9 % | **12,4 %** | 1,5 s | 12,4 % |
| Wurfmesser, 8 m | 11,5 % | 17,2 % | 23,7 % | 25,8 % | **27,9 %** | 3,5 s | 21,5 % |
| Peitsche und Donnerbüchse, 2 m | 59,6 % | 73,1 % | 80,8 % | 83,3 % | 85,6 % | 10,7 s | 37,1 % |
| Keule und Wurfmesser, 2 m | 33,6 % | 46,8 % | 55,7 % | 59,2 % | 63 % | 5,5 s | 26 % |

Fett ist die eigene Stufe der Waffe. Die Stufenspalten geben jeder Waffe die Chance dieser Stufe. Längste Betäubung und Schonzeit rechnen mit den eigenen Chancen der Waffen; bei zwei Waffen gilt dann: Peitsche und Donnerbüchse **75,6 %**, Keule und Wurfmesser **42,9 %** der Zeit betäubt.

Der Gruftwächter kommt auf dieselben Werte, außer bei der Donnerbüchse, die ihn mit mehr Kugeln trifft:

| Angriff auf den Gruftwächter | Common 10 % | Rare 15 % | Epic 20 % | Legendary 22,5 % | Vampiric 25 % | längste am Stück | mit 1,5 s Schonzeit |
|---|---|---|---|---|---|---|---|
| Donnerbüchse, 2 m | 53,7 % | **64,6 %** | 71,3 % | 73 % | 74,5 % | 1,5 s | 36,3 % |
| Donnerbüchse, 4 m | 48,8 % | **59,9 %** | 66,6 % | 68,8 % | 71,3 % | 1,5 s | 34,4 % |
| Donnerbüchse, 8 m | 23,7 % | **33,6 %** | 41 % | 43,3 % | 45,5 % | 1,5 s | 23,2 % |

Die Donnerbüchse würfelt je Kugel: Ihre Betäubung reißt zwar nach 1,5 s ab, kommt aber fast mit jedem Schuss wieder. Zwei Waffen zusammen halten einen Gegner drei Viertel der Zeit fest.

**Schonzeit (für #1088, hier nicht gebaut):** Eine Sperre von 0,5 bis 2 s nach dem Ende einer Betäubung hält jede einzelne Waffe bei höchstens 36 % (Donnerbüchse: jeder zweite Schuss betäubt nicht), zwei Waffen zusammen bei 36 bis 44 %; bei 1,5 s bleibt jede gemessene Zeile bei höchstens 37 %. 3 s drücken die höchsten Werte auf etwa 25 %. Vorschlag: 1,5 s wie die geplante Schonzeit des Taumelns.

**Report und Bot-Läufe:** Der Balance-Report rechnet keine Statuseffekte ein, und kein Bot-Modus zählt sie; neu gemessen ist nur die Betäubungszeit.

**Offen:** Ein Lauf im Spiel steht aus.

### Runde 6 – 24.12.2026 (vor Release 0.14.0, Issue #1515, kein Wert geändert)

**Anlass:** Balancing-Runde vor dem Release, Stand `main` 4b7e3f92, verglichen mit dem Tag `v0.13.0`. Neu seit 0.13.0, soweit es die Zahlen berührt: Gruftwächter, Gorms Sturmangriff, Combo beider Hände, neue Beute-Regeln (Kisten, Schlüssel, Silber, Fläschchen), Wucht je Gegner und Lauftempo ×1,5 in leeren Ebenen. **In dieser Runde ist kein Wert geändert.** Nach der Runde, am selben Tag, hat der Mensch den Combo-Faktor von 2 auf 1,5 gesetzt; die Messungen gelten weiter, weil keine die Combo erfasst.

#### Werte seit 0.13.0 (`assets/balance.json`)

| Wert | 0.13.0 → 0.14.0 | Issue | Warum |
|---|---|---|---|
| `blade.angle` | 90 → 60 | #977 | Stich statt Schwung |
| `club.knockback` | 3 → 1,5 | #1023 | Wucht je Gegner |
| `ghoul` / `bat` / `variants.ghoul.knockbackFactor` | neu 1 / 1,5 / 0,25 | #1023 | kleine fliegen weit, große kaum |
| `whip.angle`, `.coneStartBehind` | 50 → 26, 0,6 → 2 | #1044 | Mensch: „sehr stark“ |
| `stakeCrossbow.damage` | 100 → 180 | #1046 | Mensch: „viel zu schwach“ |
| `variants.ghoul.healthFactor` | 2 → 2,5 | #1043 | Mensch: starker Ghul zu schwach |
| `combo.window`, `.damageMultiplier` | neu 1,5 s, ×1,5 (bis 24.12.2026 ×2) | #1016 | zweiter Treffer der anderen Hand ist kritisch (nach 0.14.0 ersetzt, #1593) |
| `player.attackBufferWindow` / `rangedPutAwayBuffer` / `reloadDashBuffer` | neu 0,2 s / 0,2 (Anteil der Wartezeit) / 0,75 s | #1024, #1146, #1281 | Eingabe vormerken; Wartezeit nur in der Hand; fast fertiges Nachladen bleibt |
| `player.emptyLevelSpeedFactor` | neu 1,5 | #978 | Rückwege ohne Gegner |
| `cryptWarden.*`, `experience.cryptWarden`, `difficulty.cryptWardenCost` / `…RoomsBeforeBoss` | neu (300 Leben, 40 Schaden, Lichtring; 60 EP; 8 / 2) | #940, #1331, #1332 | neuer Gegner |
| `gorm.charge*` | neu (30 Schaden, ab 12 m, Pause 5 s) | #1231, #1239, #1250, #1253 | Antwort auf Abstandhalten |
| `gorm.phase2Health` → `music.tensionHealth` | 0,5 → 0,67 | #1226, #1251 | Phase 2 kommt mit dem Drop; 75 % war dem Menschen „zu früh“ |
| `gorm.roarTime`, `.stoneWarning` | 1,5 → 2,0 s, 1 → 1,5 s | #1241, #1045 | Animation; Einschlag besser lesbar |
| `gorm.swingLow`, `.swingHigh` | 1,1 → 1,05, 1,6 → 1,2 m | #1252 | Kettenschwung überspringbar |
| `columns.bossRoomRows`, `.bossRoomRowSpacing` | neu 3, 8 m | #1285 | sechs Säulen statt vier |
| `keys.roomChance`, `.enemyChance`, `.cryptWardenChance` | 0,1 → 0,05, 0,01 → 0, neu 0,6 | #1304 | Entscheidung des Menschen: Beute von Gegnern |
| `variants.ghoul.keyChance` | 0,25 → 0,2 | #1304 | wie oben |
| `silver.cryptWarden*`, `drops.cryptWardenVials*`, `silver.flySpeed` / `collectDelay` | neu 3–9, 1–3, 12 / 0,5 | #1304, #1041 | Beute des Wächters; Silber fliegt zum Spieler |
| `chests.*` | vier Arten mit Silber und Fläschchen → eine Art, Inhalt nach Ort und Schloss; `combatRoomChance` 0,25 → 0,15, `treasureChestsMax` 2 → 1, `goodChestsMax` neu 3 | #975, #1306, #1304 | Mensch: weniger Kisten; alle Kisten gleich |
| `loot.piecesPerLevelMin/Max`, `guaranteedWeapons/Items` | neu 2/4, 1/1 | #974, #1042 | Mensch: „Lootdrops sind zu random“ |
| `layout.treasureRooms` | 1 + 1 verschlossener → 2, je 50 % verschlossen | #1009 | Item-Räume |
| `statusEffects.weaponHitChance` | Stufennamen neu, `legendary` neu 0,225 | #1305 | fünf Stufen |

Dazu ohne Wirkung auf die Zahlen unten: `music.*` (#1229, #1251, #1269), `hitShake` (#1021), `tremble` (#1529), `coat` (#1135).

#### Messungen

**Balance-Report (500 Ebenen, Erwartungswerte, kein gespielter Lauf):**

| Kennzahl | 0.13.0 | 0.14.0 |
|---|---|---|
| Kampfräume / Gegner | 13,0 / 96,78 | 13,0 / 96,0 |
| davon starke Ghule | 9,01 | 8,87 |
| Gegner-Leben mit Gorm | 12 768 | 13 125 |
| Erfahrung / Stufe | 2668 / 9,33 | 2646 / 9,25 |
| Silber | 323 | 96 |
| Schlüssel / Schlösser | 4,53 / 3,62 | 2,47 / 2,82 |
| Schlüssel je Schloss | 1,47 | 1,01 (0 bis 4,01) |
| Kisten / Ausrüstung | 7,18 / 4,76 | 4,99 / 4,37 |
| Heilung (mal Maximum) | 285 (2,85) | 222 (2,22) |
| Zeit Gehen / Kämpfen / gesamt | 8,8 / 2,13 / 10,93 min | 8,8 / 2,19 / 10,99 min |

**Der Report ist für 0.14.0 unvollständig:** Er rechnet ohne Gruftwächter, ohne die sicheren Schlüssel (#1490) und ohne Tempo ×1,5 (#978); Silber von Gorm fehlt in beiden Ständen. Die Zeilen *Schlüssel* und *Silber* sind deshalb zu niedrig.

**Beute-Bericht (`SilverAndAsh.LootReport`, Seeds 1..1000, alles eingesammelt; gibt es erst seit 0.13.0, also ohne Vorher):** Schlüssel im Mittel 4,46 (0 bis 12; 1,89 von Gegnern, 2,57 aus geräumten Räumen), verschlossene Kisten 1,83, kein Lauf mit weniger Schlüsseln als Schlössern in den Schatzräumen. Silber 222 (97 Gegner, 125 Gorm). Blutfläschchen 8,87. Ausrüstung: 3 Stücke in 156, 4 Stücke in 844 Läufen.

**Bot `fight`, Seeds 1..40, beide Stände mit demselben Seed-Satz** (Kampfverhalten des Bots seit 0.13.0 gleich; er zieht nicht, wählt keine Waffe, kennt Keule, Gewehr, Donnerbüchse und Messer nicht und **greift den Gruftwächter nicht an**). 0 Befunde, kein Sieg, Gorm erreicht: je 5 von 200 Läufen vorher und nachher.

| Waffe | Median / Mittel Kampfräume 0.13.0 | 0.14.0 | Differenz je Seed (± Standardfehler) | Median Dauer |
|---|---|---|---|---|
| Silberklinge | 3,0 / 2,70 | 3,0 / 3,12 | +0,42 ± 0,29 | 59,6 → 58,8 s |
| Pistole | 3,0 / 2,42 | 3,0 / 2,70 | +0,28 ± 0,25 | 55,2 → 58,6 s |
| Jägeraxt | 3,0 / 3,27 | 3,0 / 2,88 | −0,40 ± 0,21 | 65,0 → 50,3 s |
| Peitsche | 3,0 / 3,12 | 3,0 / 2,62 | −0,50 ± 0,26 | 64,8 → 51,4 s |
| Pflockarmbrust | 2,0 / 2,30 | 2,0 / 2,25 | −0,05 ± 0,27 | 63,4 → 61,5 s |

Keine Differenz liegt über zwei Standardfehlern. Die Zahlen aus Runde 5 (Seeds 1..20, Stand 01.12., teils nicht ausgewertet) sind nur grob vergleichbar; der Vergleich oben ersetzt sie.

**Bot `all`, Seeds 1..6:** 0 Befunde, Exit 0.

**`runs.log`** (nur gelesen, 100 Zeilen, letzter Eintrag 11.12. 21:08): seit 0.13.0 24 Läufe, 11 gewonnen (Median 11:44, 6:09 bis 13:45), 12 verloren (Median 2:43), 1 abgebrochen. **Alle stammen von Ständen vor #1304, #1043, #1046, #1016 und #978** und sagen über 0.14.0 nichts.

#### Auffälligkeiten

**Gemessen (Zählung über erzeugte Ebenen oder Bot):**
1. **Der Gruftwächter kommt selten vor:** 169 von 1000 Ebenen haben einen (zusammen 217), 831 keinen. Er braucht einen Kampfraum höchstens zwei Schritte vor dem Bossraum, dort liegen meist Gang, Schatz- oder Geheimraum. Schon bei PR #942 vom Tester für „die nächste Balancing-Runde“ vermerkt. Seeds mit Wächter: 1 (zwei), 18, 37, 38, 42, 44, 63, 64. Steht als #1518.
2. **Pflockarmbrust:** ausgeteilter Schaden des Bots +61 % (1606 → 2583), geräumte Räume unverändert.
3. Axt und Peitsche enden beim Bot früher (etwa 14 s); Ursache nicht untersucht.

**Gerechnet (Report, Beute-Bericht):**
- **Weniger Heilung:** 285 → 222 (−22 %), weil Kisten keine Fläschchen mehr geben. Der Gruftwächter gleicht das nur in 17 % der Ebenen etwas aus.
- **Weniger Silber:** ohne Gorm etwa −70 % (323 → 96), mit Gorm grob −50 %.
- **Weniger Schlüssel, weniger Kisten:** Schlösser bleiben im Mittel gedeckt (4,46 gegen 2,81), einzelne Ebenen nicht.
- **Zeit:** Der Report sieht keine Änderung; er kann Tempo ×1,5 nicht sehen.

**Vermutet (nicht gemessen):** Ein echter Lauf ist durch #978 kürzer als die 11 min des Reports. Der Bosskampf ist durch den Sturmangriff schwerer, durch Combo und überspringbaren Kettenschwung leichter; welches überwiegt, zeigt kein Bot, weil keiner Gorm besiegt.

#### Offen und vorläufig
- **Alle geänderten Werte sind vorläufig**, soweit der Spieltest sie nicht bestätigt.
- **Häufigkeit des Gruftwächters** (`difficulty.cryptWardenRoomsBeforeBoss`): steht als #1518. Vor dem Release 0.14.0 ändert die Leitung nichts (vorläufig); danach entscheidet das Urteil des Menschen, wie oft er kommen soll.
- **Werkzeug-Lücken:** Report ohne Gruftwächter, sichere Schlüssel und Tempo; `fight` greift den Wächter nicht an und führt fünf Waffen nicht.
- **Gorm, Items, Combo, Statuseffekte:** weder per Bot noch per Report gemessen.

### Zwischenschritt – 27.12.2026 (#1737, Dash trifft Props, vorläufig)

**Anlass:** Issue #1737 und der Auftrag des Menschen vom 27.12.2026: „alle Props, die zerstörbar sind, sollten durch Dashen 1 schaden bekommen.“

| Wert | neu | Bedeutung |
|---|---|---|
| `props.dashDamage` | 1 | als so viele Treffer zählt ein Dash in ein zerstörbares Prop, je Prop höchstens einmal je Dash; 0 schaltet es ab |

**Vorläufig festgelegt:** Zerbricht das Prop, läuft der Dash ungebremst weiter und trifft auch das nächste; hält es (der Tisch bei den ersten zwei Dashes), endet er daran wie bisher. Ein Prop, das nur gestreift wird, zählt nicht. Silber, Bruch und fallende Kisten wie bei einem Hieb. Das Ausweichen am Boden und Gegner treffen nichts.

### Zwischenschritt – 24.12.2026 (#1443, Props zerbrechen, vorläufig)

**Anlass:** Issue #1443. Holz, Ton und Kürbis zerbrechen unter den Waffen der Spieler, Stein und Eisen nie, Gegner zerstören nichts. Neuer Block `props`.

| Wert | neu | Bedeutung |
|---|---|---|
| `props.hitsToBreak.*` | 1, Tisch 3 | Treffer bis zum Bruch je Art (ein Hieb, Schuss oder Messer ist ein Treffer) |
| `props.silverChance` | 0,1 | Anteil der zerbrochenen Props mit Silber darin (selten); seit #1814 je Art unter `props.silverChances`, siehe oben |
| `props.silverMin`, `.silverMax` | 1, 3 | so viel Silber liegt dann darin (wie ein Ghul) |
| `props.fallDelay`, `.fallTime` | 0,07 s, 0,52 s | wann die obere Kiste fällt und wie lange sie in der Luft ist (die abgenommene Bewegung) |
| `props.fallDistance` | 0,8 m | so weit fliegt sie zur Seite des Hiebs, wenn dort Platz ist |
| `props.smallChance` | 0,6 | so oft ist ein Platz für ein kleines Prop (Eimer, Urne, Kürbis) besetzt; die großen stehen in jedem Lauf |

**Vorläufig festgelegt:** Silberfund (Anteil und Menge) und Flugweite. Die fallende Kiste macht keinen Schaden und ist erst nach der Landung wieder zu treffen. Ein Hieb trifft jedes Prop in seinem Kegel, von aufeinander stehenden aber nur das angezielte.

### Zwischenschritt – 23.12.2026 (#1269, Musik hinter dem Levelaufstieg-Fenster, vorläufig)

**Anlass:** Issue #1269 und das Urteil des Menschen vom 20.12.2026: „Ja, sie soll auch etwas dumpfer werden.“ Nur Ton, keine Kampfwerte. **Vorläufig, Urteil des Menschen offen.**

| Wert | vorher | nachher | warum |
|---|---|---|---|
| `music.boonWindowVolume` | – | 0,5 | „Etwa halbe Lautstärke“. Faktor auf die Musik, höchstens 1; die Einstellung des Spielers kommt dazu |
| `music.boonWindowCutoffHz` | – | 500 Hz | Tiefpass (12 dB je Oktave). Die Stücke sind dunkel: bei 1200 Hz änderte sich an der Katakomben-Musik fast nichts. Erlaubt 100 bis 20000 |
| `music.boonWindowFadeSeconds` | – | 0,4 s | Weicher Übergang in beide Richtungen. Erlaubt 0,05 bis 5 |

**Gemessen am erzeugten Signal** (offline, nichts abgespielt; Mitschnitt aus #1254 mit dem Fenster an mehreren Stellen: `dotnet run -c Release --project tools/SilverAndAsh.MusicRender -- --out x.wav --marks x.txt --catacombs-s 14 --boon 4-11,48-56,62-62.2,62.4-62.6,96-104`; mit `--boon-volume` und `--boon-cutoff` lassen sich andere Werte probieren). Höhen = Anteil über 1 kHz; jeweils gegen dieselbe Stelle ohne Fenster:

| Stelle | Pegel davor / während / danach | Höhen davor / während / danach |
|---|---|---|
| Katakomben (4–11 s) | 0 / −6,6 / 0 dB | 0 / −7,9 / 0 dB |
| Boss, Percussion (48–56 s) | 0 / −6,6 / 0 dB | 0 / −15,9 / 0 dB |
| Boss, Drop (96–104 s) | 0 / −6,6 / 0 dB | 0 / −16,1 / 0 dB |

Der größte Schritt von Sample zu Sample ist in keinem Übergang größer als ohne Fenster (auch bei Öffnen und Schließen im Abstand von 0,2 s). Die Katakomben-Musik hat schon von sich aus wenig Höhen; dort fällt das Dumpfe deshalb schwächer aus als im Bosskampf.

### Zwischenschritt – 22.12.2026 (#1135, Mantel des Jägers, nur Darstellung)

Neuer Abschnitt `coat` in `balance.json`: die Werte des schwingenden Mantels, übernommen aus der angenommenen Probe (#1074, `tools/models/mantel_lib.py`). Keine Spielregel hängt daran; nichts im Balance-Report ändert sich.

| Wert | Bedeutung | Wert |
|---|---|---|
| `upper`, `thigh`, `knee`, `hem` | Federfrequenz (rad/s) und Kegel (Grad) je Glied von oben nach unten | 9/55, 7,5/65, 6/75, 5/85 |
| `damping`, `airDrag` | Dämpfung und Luftwiderstand | 0,45, 2,4 |
| `crossStretch`, `crossSquash`, `crossStiffness` | wie weit Nachbarbahnen auseinander und zusammen dürfen, wie fest sie ziehen | 1,35, 0,6, 0,1 |
| `pointMargin`, `cornerMargin` | Abstand der Glieder und der Ecken zu Beinen und Körper (m) | 0,03, 0,04 |
| `sheathBlend`, `handBlend`, `beltBlend` | wie weit Scheide, Hand und Gürtel den Mantel halten | 0,05, 0,14, 0,12 |
| `passes`, `cornerPasses` | Durchgänge je Tick für Glieder und Ecken | 8, 12 |
| `settle` | Anteil des Wegs zur Ruhelage, den ein Glied je Tick gleitet, sobald der Mantel im Stand nicht mehr schwingt | 0,1 |

Abweichung von der Probe: Steht der Jäger still und bewegt sich kein Glied mehr als 1/6000 m je Tick, gleiten die Glieder um `settle` je Tick zurück in ihre Ruhelage und bleiben dort, bis er wieder geht. Ohne das blieb ein Glied nach dem Gehen bis 4,8 cm zwischen Oberschenkel und Arm hängen, weil seine Ruhelage enger liegt als seine Abstände. Die frühere Lösung (im Stand prüfen die Glieder Beine und Körper nicht) ließ den Mantel im Stand den rechten Stiefel schneiden (Review zu #1374).

### Zwischenschritt – 21.12.2026 (#1046 Armbrust, #1043 Starker Ghul, #1044 Peitsche; vorläufig bis zum Spieltest)

**Anlass:** Drei Beobachtungen des Menschen vom 08.12. („Armbrust ist viel zu schwach“, „Großer Ghoule zu schwach (2 headshots)“, „Peitsche ist gegenwärtig sehr stark“). Seither kamen fünf Stufenfarben, Beute von Gegnern und die Wartezeit nur in der Hand (#1146); die Messung rechnet mit dem heutigen Stand von `main`. Pistole, Klinge und Gruftwächter bleiben (Urteile des Menschen).

**Werte (Vorher → Nachher, `assets/balance.json` und `Balance.Default` gleich):**

| Wert | Vorher | Nachher | Issue |
|---|---|---|---|
| `stakeCrossbow.damage` | 100 | 180 | #1046 |
| `stakeCrossbow.reloadTime` | 3 s | 3 s (bleibt, siehe unten) | #1046 |
| `variants.ghoul.healthFactor` (Starker Ghul, Leben) | 2 (200) | 2,5 (250) | #1043 |
| Peitsche (`whip`): Kegelwinkel | 50° | 26° | #1044 |
| Peitsche (`whip`): `coneStartBehind` (Kegelspitze hinter den Augen) | 0,6 m | 2,0 m | #1044 |

**Messung 1 – Schaden je Sekunde samt Nachladen** (Zyklus = (Magazin − 1) · Abklingzeit + max(Abklingzeit, Nachladen)):

| Waffe | Schaden je Sekunde |
|---|---|
| Klinge / Axt / Keule | 100 / 100 / 91 |
| Peitsche | 64 |
| Wurfmesser | 68 |
| Donnerbüchse (nur nah) | 60 |
| Gewehr | 48 |
| Pistole | 43 |
| Armbrust vorher | **33** (die schwächste Waffe) |
| Armbrust nachher (180 Schaden, Nachladen 3 s) | **60** |

**Messung 2 – Treffer bis zum Tod (Körper / Kopf, Fernwaffen haben den Kopfbonus: Pistole ×3, Gewehr ×3, Armbrust ×2, Messer ×2):**

| Gegner | Klinge | Keule | Axt | Peitsche | Pistole | Gewehr | Armbrust | Messer |
|---|---|---|---|---|---|---|---|---|
| Ghul (100) | 3 | 2 | 2 | 3 | 3 / 1 | 2 / 1 | 1 / 1 | 2 / 1 |
| Starker Ghul vorher (200) | 5 | 4 | 3 | 5 | 6 / **2** | 3 / 1 | 2 / 1 | 3 / 2 |
| Starker Ghul nachher (250) | 7 | 5 | 4 | 6 | 8 / **3** | 4 / 2 | 2 / 1 | 3 / 2 |

Die Armbrust zeigt die Spalte mit 180 Schaden (Kopf 360); mit den alten 100 hätte sie den Starken Ghul (250) erst mit 3 Körpertreffern oder 2 Kopftreffern gefällt.

**Messung 3 – Zeit bis zum ersten Schlag des Ghuls** (Tempo 5 m/s, Ausholen 0,5 s, Reichweite 1,6 m, Starker Ghul 2,08 m; ebene Räume, nachgerechnet): Aus der Reichweite der Waffe hat man vor dem ersten Schlag rund 0,6 s (Klinge: Treffer bei 0 und 0,4 s = 2 Treffer, 80 Schaden), (Axt: nur 1 Treffer, 80 Schaden, der zweite käme bei 0,8 s), 0,5 s (Keule: 1 Treffer, 50 Schaden; beim normalen Ghul 0,68 s und 2 Treffer). Die Peitsche zieht den Ghul beim ersten Treffer auf 1,5 m heran; er steht rund 0,3 s still (`knockbackTime`) und holt dann 0,5 s aus: der erste Schlag kommt etwa 0,8 s nach dem ersten Peitschentreffer, dazwischen liegen zwei Treffer (Zeit 0 und 0,7 s), also 90 Schaden. Fernwaffen sehen den Ghul ab 12 m: Fenster (12 − 2,08) / 5 + 0,5 ≈ 2,5 s. Ein Starker Ghul mit 250 Leben fällt darin mit sauberen Kopftreffern weiter vor dem ersten Schlag: Pistole (105 je Kopftreffer) trifft bei 0, 0,7 und 1,4 s, der dritte Treffer (315) tötet nach 1,4 s; Wurfmesser (180 je Kopftreffer): 2 Treffer, tot nach 1,0 s; Gewehr: 2 Kopftreffer (480), tot nach 1,4 s; Armbrust: 1 Kopftreffer (360), sofort. Mit 200 Leben waren es bei der Pistole 2 Treffer (0,7 s). Die 250 Leben verlangen also nur einen Treffer mehr; wer nur den Körper trifft, braucht mit der Pistole 8 Treffer.

**Messung 4 – Gruppen (Peitsche, #1044):** Die Beobachtung des Menschen vom 21.12. („die Peitsche trifft viele Gegner auf einmal“) misst man nicht mit einem Gegner. `tools/gruppen-treffer.py` setzt 5 Ghule zufällig (gleichmäßig nach Fläche) in einen 90°-Sektor vor dem Spieler und wendet die Trefferregel von `MeleeStrike.Hits` an (Körpermitte im Kegel, Kegelspitze 0,6 m hinter den Augen, Reichweite bis zum Körperrand, Ghul Radius 0,4 m und Höhe 1 m, Augen 1,6 m; ohne Wände und ohne Heranziehen, das die Peitsche eher noch stärker macht):

| Schaden je Sekunde bei 5 Ghulen | bis 6 m | bis 3 m |
|---|---|---|
| Klinge | 83 | 331 |
| Keule | 69 | 272 |
| Axt | 112 | 447 |
| Peitsche (Winkel 50, Spitze 0,6, vorher) | **191** | 181 |
| Peitsche (Winkel 30, Spitze 0,6; bricht den Fuß-Test) | 95 | 57 |
| Peitsche (26° / Spitze 2,0, nachher) | **124** | 129 |

Die Peitsche ist also in größerem Raum (Gegner bis 6 m verteilt) die Gruppenwaffe, mit fast dem Doppelten der Axt, nahe am Körper dagegen schwächer als Axt und Klinge. Das stützt die Beobachtung. Ein Winkel von 30 allein (Spitze 0,6) holte sie zwar in die Nähe der Axt zurück (95 gegen 112), bricht aber den Fuß-Test; gewählt wurde 26° mit Spitze 2,0 (124 gegen 112, Entscheidung 3).


**Pfadsuche (#535):** noch **offen**. Ein Fundbericht dort zeigt, dass Ghule an Stufen ab 0,5 m stehen bleiben. „Erst Pathing lösen“ ist also nicht erfüllt. Die Messungen oben hängen nicht an der Wegsuche (Treffer bis zum Tod, freie Zeit auf ebenem Boden), sagen aber nichts über Stufen, Podeste und Gruben. Beim Spieltest darauf achten, ob der Starke Ghul zäher oder nur festgesteckt wirkt.

**Bot-Durchläufe** (`BotRun fight --seeds 1..6 --weapon all`, 0 Funde vorher und nachher; der Bot gewinnt mit keiner Waffe und ist eine untere Schranke; er zieht nicht mit der Peitsche und führt kein Gewehr, keine Donnerbüchse, keine Keule, keine Messer). Besiegte Kampfräume je Seed 1–6:

| Waffe | Vorher | Nachher |
|---|---|---|
| Klinge | 5, 5, 1, 2, 5, 2 (20) | 5, 3, 1, 2, 3, 2 (16) |
| Axt | 4, 5, 4, 3, 4, 2 (22) | 4, 5, 4, 3, 4, 2 (22) |
| Peitsche | 4, 2, 3, 4, 3, 2 (18) | 4, 2, 3, 4, 3, 2 (18) |
| Armbrust | 2, 0, 2, 2, 1, 2 (9) | 2, 0, 2, 2, 1, 2 (9) |
| Pistole | 0, 2, 2, 2, 1, 2 (9) | 0, 2, 2, 2, 1, 2 (9) |

Die Armbrust räumt im Bot gleich viele Räume (der Bot schießt nur einmal je Nachladen und stirbt an den ersten Gruppen), richtet aber mit 180 Schaden deutlich mehr an: Schaden an Gegnern in Seed 1–6 zusammen 9520 statt 5520 (+72 %). Die Klinge verliert je zwei Räume in Seed 2 und 5, zusammen vier (20 auf 16), an zähe Starke Ghule; das ist die gewollte Folge von 250 Leben. Der Bericht (`BalanceReport --compare`, 500 Seeds): Gegnerleben (mit Gorm) 12681 → 13125 (+443), Zeit mit der Klinge 2,11 → 2,19 min, Gesamtzeit 10,92 → 10,99 min; Erfahrung, Stufe, Schlüssel und Heilung unverändert.

**Entscheidungen:**

1. **Armbrust (#1046):** Schaden 100 → 180; das Nachladen bleibt bei 3 s, weil Klang, Haltung und Foto-Szenen an dieser Zeit hängen (drei Tests und `photo-scenes.txt` wurden rot, als ich 2,5 s probierte, und ein Test verlangt, dass sie langsamer lädt als alle anderen Fernwaffen; das hätte Code verlangt, also nicht angefasst). Ein Treffer tötet einen Ghul weiter, ein Kopftreffer (360) einen Starken Ghul bis 360 Leben; der Bolzen durchschlägt weiter vier Gegner (`pierce` 4). Mit 60 statt 33 Schaden je Sekunde ist sie keine Notlösung mehr, bleibt aber unter Klinge und Axt (100) und lädt am langsamsten aller Fernwaffen. Nicht angefasst: Durchschlag, Kopfbonus ×2, Magazin 1.
2. **Starker Ghul (#1043):** `healthFactor` 2 → 2,5. Mit 200 Leben fiel er mit zwei Pistolen-Kopftreffern; jetzt sind es drei. Ehrlich: Mit sauberen Kopftreffern fällt er weiter vor dem ersten Schlag (Messung 3); die 250 verlangen nur einen Treffer mehr. Der Wert bleibt, er ist Sache des Spieltests. Schaden (×1,25), Größe und Reichweite bleiben.
3. **Peitsche (#1044): Kegel enger, Spitze weiter hinten, und nichts mehr hinter dem Spieler.** Die Messung mit Gruppen (Messung 4) zeigt sie auf Entfernung als Gruppenwaffe; Winkel 30 allein bricht den Fuß-Test (kleinster Winkel mit der alten Spitze: 48). Raster `tools/peitschen-raster.py` (Winkel 26–50 × Spitze 0,6–2,0): Ein enger Kegel mit weit nach hinten verlegter Spitze bleibt dicht am Körper breit (der Ghul am Fuß wird getroffen) und weit vorn schmal. Gewählt: **Winkel 26, `coneStartBehind` 2,0** (Schaden 45, Abklingzeit 0,7, Reichweite 6 und Heranziehen bleiben). Mit der Spitze 1,8 (Winkel 26: 116 / 113) ging der Fuß-Test noch rot (Spielerradius 0,35 m); ab 2,0 besteht er. Die Reichweite zählt weiter von den Augen, nicht von der Spitze.

   **Korrektur nach dem Review: Die weite Spitze traf hinter den Spieler.** Meine frühere Aussage „nichts hinter dem Spieler wird neu getroffen“ war falsch: Das Raster prüfte nur einen Ghul (Achse bis 1 m hoch) und zählte Punkte gegen die alte Peitsche. Reviewer und Tester fanden: Fledermaus 1 m hinter dem Spieler 40 → 0 Leben, Gruftwächter 1,2 m dahinter 300 → 295 (Raster 0,05 m, Körpermitte mehr als 0,3 m hinter den Augen: Fledermaus, Gorm und Gruftwächter 262 Treffer statt 14). Die 14 Treffer der alten Werte (50° / 0,6) liegen alle dort, wo sich Körper und Spieler überschneiden würden (Abstand unter Spielerradius plus Körperradius: nicht erreichbar); mit 26° / 2,0 sind es erreichbare Lagen. **Das ist jetzt im Code behoben, nicht im Wert:** `MeleeStrike.Hits` trifft keinen Körper, der GANZ hinter der Ebene durch die Augen quer zur Blickrichtung liegt (`Vector3.Dot(zumKörper, Blickrichtung) < -Körperradius`), gleich welche Kegelspitze; wie die Reichweitenprüfung zählt sie den Radius mit, eine Waffen-Ausnahme gibt es nicht. Das gilt für alle Nahkampfwaffen und für die Blutbolzen, die das Parierschild zerschlägt (derselbe Aufruf). Tests: `MeleeBehindTests` (Klinge und Peitsche mit den Werten aus `Balance.Default`, alle Körperformen, auch die Fledermaus über Augenhöhe, Neigungen 0 bis ±70°; dazu ein echter Peitschenschwung gegen Fledermaus und Gruftwächter dahinter und ein Blutbolzen dahinter; ohne die neue Zeile werden 8 dieser Tests rot). „Hinten“ ist im Test unabhängig von der Formel gerechnet: Lage auf dem Boden, von der waagerechten Blickrichtung aus.

   **Was die Regel an anderen Waffen ändert** (`python tools/peitschen-raster.py --pruefen --alt --raster 0.1`: Abtastung ±8 m, fünf Körperformen, Neigungen 0 / ±20 / ±45 / ±70°, ohne gegen mit Regel; „erreichbar“ = Körper überschneidet den Spieler nicht): Klinge 13 von 14055 Treffern verloren, **0 erreichbare**; Keule 27 von 22829, **0 erreichbare**; die alte Peitsche (50° / 0,6) 9 von 35869, 0 erreichbare. **Die Jägeraxt verliert 507 von 72757 Treffern (0,7 %), davon 144 erreichbare:** Körper, deren Mitte mehr als ihr Radius hinter der Augenebene liegt; ihr Schwung (150°) hat sie bisher getroffen. Die bestehende Axt-Prüfung (`HuntersAxeTests.One_swing_of_the_axe_hits_every_ghoul_in_its_wide_cone_but_not_the_one_beside_it`: Ghule 72° von der Spitze entfernt, rund 0,11 m hinter der Augenebene) bleibt unverändert und grün, weil der Radius des Ghuls (0,4 m) mehr als diese 0,11 m beträgt. Die Regel nimmt nur Treffer weg, neue kommen für keine Waffe hinzu. Die Peitsche 26° / 2,0 verliert 176 erreichbare Treffer (von 19735 ohne Regel), und genau das sind die Treffer hinter dem Spieler.

   **Grenze der Regel, offen genannt:** Wer die Ebene nur teilweise verlässt, wird noch getroffen: Keule und Axt treffen weiter Körper dicht neben und knapp hinter der Ebene, wie bisher (Axt: bis etwa den Radius des Körpers hinter der Ebene), und bei geneigtem Blick, wenn die Ebene schräg liegt, auch Körper, die auf dem Boden hinter dem Spieler stehen (der Ghul unten, auf den man hinabblickt, oder die Fledermaus oben; Keule ab etwa 45°, Axt ab etwa 0–10° Neigung). Das ist keine Verschlechterung, aber auch nicht behoben. **Klinge und Peitsche: bei keiner der geprüften Lagen (alle Körperformen und -höhen, Neigung bis ±70°) ein erreichbarer Treffer, dessen Körpermitte waagerecht hinter dem Spieler liegt** (Messung: 0).

   **Neu getroffen gegenüber der alten Peitsche, nach der Regel** (alle Körperformen, Blick waagerecht, Raster 0,05 m): erreichbar sind nur 38 Punkte (Gruftwächter 14, Fledermaus in Augenhöhe 10, Ghul 2, Fledermaus tief und hoch je 6), alle 0,4–0,75 m vor der Augenebene und höchstens 0,6 m daneben, also vor dem Spieler; keiner hinten (z < 0). **Seitliche Toleranz, offen:** Gegen einen Ghul bei 3 m trifft die Peitsche nur noch bis 18° neben der Blickrichtung (vorher 27°; bei 1,5 m 20° statt 27°, bei 6 m 16° statt 20°). Ob man einzelne Gegner noch verzeihend genug trifft, wenn man etwas daneben zielt, entscheidet der Spieltest.

| 5 Ghule, Schaden/s | Vorher (50° / 0,6) | Nachher (26° / 2,0) | Axt |
|---|---|---|---|
| bis 6 m | 191 | **124** | 112 |
| bis 3 m | 181 | **129** | 447 |
| Ghul am Fuß (Test) | trifft | trifft | |
| Einzelziel geradeaus 1,5–6 m | trifft | trifft | |

Peitschenwerte und die Regel „kein Körper ganz hinter der Blickebene“ geändert; alle bestehenden Tests unverändert, volle Core-Suite grün (8297 Tests, Release). Bot-Lauf `fight --weapon whip`, Seeds 1–6: 17 statt 18 Räume (5, 2, 3, 2, 3, 2), 0 Funde; mit der Klinge 16 Räume (5, 3, 1, 2, 3, 2), 0 Funde. Offen im Spieltest: trifft sie noch zu viele auf einmal, trifft sie einzelne Gegner noch zuverlässig, auch seitlich?

**Gegenprobe:** Beim Probelauf mit Nachladen 2,5 s wurden vier Tests rot (Haltung der Armbrust, „langsamer als jede andere Fernwaffe“, Länge der Nachlade-Datei, `photo-scenes.txt`); deshalb bleibt die Zeit bei 3 s. `balance.json` und `Balance.Default` wurden gemeinsam geändert (Test `The_shipped_file_holds_exactly_the_standard_values` grün); die Tests rechnen mit `Balance.Default`.

**Vorläufig bis zum Spieltest.** Offen sind die Urteile zu Armbrust, Starkem Ghul und Peitsche (Zeilen 48–50 in `docs/spieltest-liste.md`).

### Zwischenschritt – 20.12.2026 (#1306, eine Kistenart: Inhalt nach Ort und Schloss, vorläufig)

**Anlass:** Entscheidung des Menschen in der Fragerunde #1268: Jede Kiste sieht gleich aus, egal was drin ist; die vier Arten (Beggar, Guard, King, Vampire, `ChestTier`) entfallen. Der Ort bestimmt die Chancen auf die Stufe des Inhalts (Kampfraum schwach, Schatzraum besser, Geheimraum am besten), eine verschlossene Kiste hat deutlich bessere Chancen, und Vampiric gibt es nur aus verschlossenen Kisten. Der Korridor `loot.piecesPerLevel` (2 bis 4) bleibt.

**Wie gebaut:** Beim Platzieren würfelt eine Kiste zuerst ihr Schloss (`chests.<ort>.lockedChance`), dann die Stufe ihres Inhalts aus den Anteilen ihres Orts und Schlosses (`chests.<ort>.open` oder `.locked`, je Stufe `common` bis `vampiric`; [ChestPlacement.cs](../src/SilverAndAsh.Core/World/ChestPlacement.cs)). Die höchste Stufe einer unverschlossenen Kiste ist Legendary (`ChestPlan.HighestTier`): Beim Platzieren zählt ihr Vampiric-Anteil nicht, und beim Öffnen steigt die Ziehung nie über diese Grenze (`LootPool.Draw(..., highestTier:)`); ist im Topf nur noch Vampiric, bleibt eine unverschlossene Kiste leer. `balance.json` lässt für `chests.*.open.vampiric` nur 0 zu. Die Chance auf ein Ausrüstungsstück hängt weiter an der Stufe des Inhalts (`chests.equipmentChance`, nur für Common wirksam, siehe #975). `goodChestsMax` wandelt überzählige Kisten weiter zu Common um und behält ihr Schloss.

| Wert | vorher | nachher | warum |
|---|---|---|---|
| `chests.beggar`, `.guard`, `.king`, `.vampire` (Anteile je Raumart, `lockedChance`, `equipmentChance`) | je Art | entfallen | eine Kistenart; eine Datei mit den alten Abschnitten meldet „Unknown name“ |
| `chests.combat` | – | Schloss 0,18; offen 0,8 / 0,18 / 0,02 (Common / Rare / Epic); verschlossen 0,39 / 0,44 / 0,17 | schwächste Chancen |
| `chests.treasure` | – | Schloss 0,44; offen 0,45 / 0,38 / 0,17; verschlossen 0,06 / 0,26 / 0,51 / Vampiric 0,17 | besser |
| `chests.secret` | – | Schloss 0,62; offen Rare 0,6 / Epic 0,4; verschlossen 0,2 / 0,56 / Vampiric 0,24 | am besten, nie Common |
| `chests.equipmentChance` | je Art 0,3 / 0,5 / 0,8 / 1 | je Stufe 0,3 / 0,5 / 0,8 / 1 / 1 | gleiche Werte, jetzt nach Stufe des Inhalts |

Die Anteile sind so gewählt, dass die Mischung je Ort etwa der alten aus den vier Arten entspricht (Kisten je Stufe je Lauf vorher → nachher: Common 2,26 → 2,30, Rare 1,15 → 1,16, Epic 1,22 → 1,19, Vampiric 0,32 → 0,29). Legendary hat Anteil 0, weil die Stufe damals leer war (seit #1799 liegt dort die Peitsche; der Anteil ist weiter 0).

**Loot-Report, Seeds 1..1000** (`dotnet run -c Release --project tools/SilverAndAsh.LootReport -- --seeds 1..1000`):

| Kennzahl | vorher | nachher |
|---|---|---|
| Stücke je Lauf | 3 × 132, 4 × 868 | 3 × 156, 4 × 844 |
| Waffen / Gegenstände je Lauf (Mittel) | 1,39 / 2,48 | 1,40 / 2,45 |
| Kisten je Lauf | 3 / 5 / 9 (Min / Median / Max) | gleich |
| verschlossene Kisten je Lauf | – | 0 bis 5, Mittel 1,83 |
| Vampiric aus unverschlossenen Kisten | – | 0 |
| Vampiric aus verschlossenen Kisten (Kampf / Schatz / Geheim) | – | 6 / 182 / 183 |
| Läufe mit weniger Schlüsseln als Schlössern im Schatzraum | 0 | 0 |

Stufen der gefundenen Stücke, verschlossen gegen unverschlossen: Kampfraum offen 91 / 192 / 49 / 0 (Common / Rare / Epic / Vampiric), verschlossen 6 / 112 / 57 / 6; Schatzraum offen 74 / 296 / 213 / 0, verschlossen 7 / 147 / 401 / 182; Geheimraum offen 0 / 215 / 173 / 0, verschlossen 0 / 99 / 330 / 183; Gorm 0 / 0 / 801 / 210.

**Was wegfällt:** Die Abstufung im Kampfraum nach Nähe zum Bossraum (`combatShareNear`/`combatShareFar` der Arten) und der Unterschied zwischen Schatzräumen hinter verschlossener und offener Tür (`treasureShare`/`lockedTreasureShare`). Beides entscheidet jetzt das Schloss der Kiste selbst. Eine unverschlossene Kiste mit Epic-Inhalt kann nicht mehr eine Stufe höher steigen (Stand damals: Legendary leer, Vampiric ihr verwehrt; seit #1799 steigt sie zur Peitsche).

### Zwischenschritt – 20.12.2026 (#1304, Beute von Gegnern statt aus Kisten, vorläufig)

**Anlass:** Entscheidung des Menschen: Kisten geben nur noch Waffen und Gegenstände; Silber, Blutfläschchen und Schlüssel kommen von Gegnern. Normale Gegner lassen keinen Schlüssel fallen, ein geräumter Kampfraum mit 5 %, ein Elite-Ghul mit 15 bis 20 % (aus dem Balancing ermitteln), der Gruftwächter (Elite+) mit 50 bis 70 %, dazu immer Silber und mehrere Fläschchen. Alle Zahlen sind Startwerte (`provisional`).

| Wert | vorher | nachher | warum |
|---|---|---|---|
| `chests.*.silverMin`, `.silverMax`, `.bloodVialChance` | Silber je Güte 10 bis 20 (Beggar), 20 bis 35 (Guard), 40 bis 60 (King), 80 bis 120 (Vampire); Fläschchenchance 0,1 / 0,25 / 0,5 / 1 | entfallen | Kisten geben kein Silber und keine Fläschchen mehr; auch das Ersatz-Silber bei leerem Vorrat entfällt |
| `keys.roomChance` | 0,1 | 0,05 | Vorgabe |
| `keys.enemyChance` | 0,01 | 0 | normale Gegner lassen keinen Schlüssel fallen (der Schlüssel bleibt als Wert, weil der Ghul ohne Variante darauf zurückfällt) |
| `variants.ghoul.keyChance` | 0,25 | 0,2 | Elite-Ghul: **sinkt von 25 auf 20 %**, oberes Ende der Vorgabe 15 bis 20 % |
| `keys.cryptWardenChance` | – (der Gruftwächter ließ nie einen Schlüssel fallen) | 0,6 | Gruftwächter, Mitte von 50 bis 70 % |
| `silver.cryptWardenMin`, `.cryptWardenMax` | – (der Gruftwächter ließ nie Silber fallen) | 3, 9 | immer; etwa das Dreifache eines Ghuls (1 bis 3), viel Geld |
| `drops.cryptWardenVialsMin`, `.cryptWardenVialsMax` | – | 1, 3 | immer 1 bis 3 Fläschchen |
| `drops.cryptWardenChance` | 0,5 (ein Verbrauchsstück: Fläschchen oder geweihte Munition, nie Silber oder Schlüssel) | entfällt | der Gruftwächter lässt **keine geweihte Munition mehr** fallen, sondern sicher Fläschchen; die Munition kommt weiter von Ghulen und Fledermäusen |

**Gemessen** (`tools/SilverAndAsh.LootReport`, Seeds 1 bis 200, Mittel je Lauf; vorher auf dem Stand von `main` vor dem PR):

| Quelle | Silber vorher | Silber nachher | Schlüssel vorher | Schlüssel nachher | Fläschchen vorher | Fläschchen nachher |
|---|---|---|---|---|---|---|
| Gegner | 95,39 | 96,69 | 2,92 | 1,87 | 7,18 | 7,63 |
| geräumte Räume | – | – | 2,96 | 2,42 | – | – |
| Kampfraum-Kisten | 36,02 | 0 | – | – | 0,29 | 0 |
| Schatzraum-Kisten | 70,07 | 0 | – | – | 0,77 | 0 |
| Geheimraum-Kisten | 48,21 | 0 | – | – | 0,50 | 0 |
| Gorm | 124,14 | 124,87 | – | – | 1,0 | 1,0 |
| **Gesamt je Lauf** | **373,82** | **221,56** | **5,88** | **4,28** | **9,74** | **8,63** |

**Lesart:** Das Silber je Lauf sinkt um etwa 40 % (die Kisten gaben 154 von 374), die Schlüssel um etwa 27 %, die Fläschchen um 11 %. Die Zahl der Ausrüstungsstücke bleibt (Waffen 1,36 / 1,34, Gegenstände 2,51 / 2,52). Die Zufallsströme der Ebene verschieben sich (die Kisten würfeln kein Silber und keinen Fläschchen-Wurf mehr), deshalb sind „vorher“ und „nachher“ andere Ebenen; die Werte vergleichen Mittel, keine Seeds.

**Beobachtungspunkt Schlüssel (Tester, Seeds 1 bis 200):** Läufe mit weniger Schlüsseln als Schlössern (Türen plus Kistenschlösser) steigen von 9 auf 17 von 200; fehlende Schlüssel insgesamt von 10 auf 21. Mittel je Lauf 1,00 Türen und 1,78 Kistenschlösser. Kein Lauf ohne Schlüssel mit einer verschlossenen Kiste, kein Lauf mit weniger Schlüsseln als Türen; der Satz „weniger Schlüssel als Schatzraum-Schlösser“ im LootReport zeigt in beiden Ständen 0 von 200. Das Spiel bleibt also durchspielbar, aber es wird knapper; Spieltest-Zeile 37 fragt danach.

**Noch offen:** Silber kauft im Spiel noch nichts, die geringere Menge spürt also niemand, bis der Händler kommt. Ob die Schlüssel für alle Schlösser reichen, hängt davon ab, dass die gesicherten Schlüssel (siehe Runde zu #1042) weiter fallen; sie sind unverändert. Die Elite-Chancen sind Schätzwerte; die Messung im Spiel (Spieltest-Zeile 37) entscheidet.

### Zwischenschritt – 20.12.2026 (#1281, Dash und Ausweichen brechen ein fast fertiges Nachladen nicht ab, vorläufig)

**Anlass:** Urteil des Menschen: „Toleranz heißt, dass das nachladen nur zu 50% abgeschlossen sein muss, um den reload nicht nochmal machen zu müssen, wenn man dasht. ist im moment sehr frustrierend. Jetzt, wo ich drüber nachdenke, wär eine feste zeit wahrscheinlich besser. Nimm dazu 50% der nachladezeit der Pistole. Die dient als puffer für alle waffen.“

| Wert | vorher | nachher | warum |
|---|---|---|---|
| `player.reloadDashBuffer` | – (jeder Dash und jedes Ausweichen bricht das Nachladen ab) | 0,75 s (45 Ticks, vorläufig) | Hälfte der Pistolen-Nachladezeit (1,5 s), fester Wert für alle Fernwaffen. Fehlen beim Start eines Dashs oder Ausweichens höchstens so viele Ticks, läuft das Nachladen zu Ende; sonst bricht es ab. Waffenwechsel bricht immer ab. 0 schaltet den Puffer ab; negative Werte warnen. Das Ausweichen am Boden folgt vorläufig derselben Regel (Lesart der Leitung, der Mensch sprach vom Dash) |

Ob der feste Wert für Gewehr, Donnerbüchse und Armbrust (2 bis 3 s Nachladezeit) zu knapp ausfällt und ob das Ausweichen mitzählt, entscheidet der Spieltest.

### Zwischenschritt – 17.12.2026 (#1239, spätere Anstürme ohne Ankündigung, vorläufig)

**Anlass:** Urteil des Menschen zu #1231: Nach dem Phasenwechsel soll der Ansturm direkt nach dem Brüllen kommen; „die Sprintangriffe, die danach getriggert werden, sollen schneller triggern. Dazu soll keine Ankündigung kommen, da der Angriff nur kommt, wenn der Spieler kitet“, und „der Spieler ist weit von Gorm entfernt“. Der erste Ansturm bleibt wie er war (Brüllen 1,5 s, Laden 0,8 s). **Alle Werte vorläufig, gewählt von der Leitung bzw. Code-Sitzung.**

| Wert | vorher | nachher | warum |
|---|---|---|---|
| `gorm.chargeRepeatWindUp` | – (alle Anstürme 0,8 s) | 0 s | Warnzeit jedes späteren Ansturms: 0 = er rennt in dem Tick los, in dem Abstand, Sicht und Wartezeit stimmen; ohne Warn-Ereignis. Der Wert bleibt einstellbar |
| `gorm.chargeCooldown` | 10 s | 5 s | „schneller triggern“: Der Mensch nannte keine Zahl; der Auslöser bleibt der große Abstand (über 12 m, bis 20 m) |

Null ist bei `chargeRepeatWindUp` erlaubt. Ausweichen bleibt möglich (Tests mit `Balance.Default`, Tick für Tick, aus knapp über 12 m Abstand): Ein Dash zur Seite wird verfehlt, wer geradeaus zurückläuft, wird getroffen. Ob 5 s zu oft oder die fehlende Warnung zu hart ist, entscheidet der Spieltest.

### Zwischenschritt – 17.12.2026 (#1231, Gorms Sturmangriff in Phase 2, vorläufig)

**Anlass:** Issue #1231. Wer in Phase 2 Abstand hält, soll nicht mehr sicher sein: Gorm stürmt auf ihn los. Der erste Ansturm folgt direkt auf das Brüllen zum Phasenwechsel (auch aus der Nähe), danach wählt er ihn vor jedem anderen Angriff, sobald ein Spieler weiter als `chargeMinDistance` und höchstens `chargeRange` entfernt in Sicht steht und die Wartezeit um ist. **Alle Werte vorläufig, gewählt von der Code-Sitzung**; der Spieltest entscheidet.

| Wert | vorher | nachher | warum |
|---|---|---|---|
| `gorm.chargeWindUp` | – | 0,8 s | Warnung (Brüllen mit erhobenen Armen); in Phase 2 nicht verkürzt, damit man sie lesen kann |
| `gorm.chargeSpeed` | – | 16 m/s | knapp dreimal so schnell wie ein Spieler (6 m/s): Zurückweichen hilft nicht. Lader: höchstens 30 (ein halber Meter je Tick) |
| `gorm.chargeTurnRate` | – | 30 °/s | begrenzte Lenkung: Wer beim Losrennen quer läuft oder kurz vor dem Aufprall (etwa 4 m) zur Seite ausweicht, wird verfehlt; wer früh ausweicht und dann stehen bleibt, wird getroffen. Mit 50 °/s holte er einen quer laufenden Spieler noch ein (Test). Lader: 0 bis 360 |
| `gorm.chargeRunLength` | – | 40 m | längster Lauf. Reicht, um einen Spieler einzuholen, der aus 20 m Abstand während der Warnung und des Laufs geradeaus zurückweicht (dafür braucht er rund 38 m); mit 30 m endete der Lauf vor ihm (Test) |
| `gorm.chargeRange` | – | 20 m | er stürmt nur auf einen Spieler in dieser Entfernung |
| `gorm.chargeMinDistance` | – | 12 m | ... und nur, wenn der weiter weg steht: Aus der Nähe bleibt es bei Hammer und Schwung; zwischen 8 und 12 m und während der Wartezeit wirft er wie bisher |
| `gorm.chargeDamage` | – | 30 | weniger als sein Hammer (40), so viel wie sein Schwung (30) |
| `gorm.chargeClubReach` | – | 1,6 m | auch wer so weit seitlich seiner Bahn auf der Keulenseite (seiner Linken) steht, wird von Arm und Keule getroffen (#1250). Gemessen an den Haltungen des ersten Sturmangriffs: Unterarm bis 1,95 m, Keule bis 2,48 m von der Mitte (`breite_max` aus Probestück #982 ist schon der Abstand von der Mitte und gilt für die ganze Folge samt Warnung, nicht halbieren). **Bewusst kürzer als die Keule:** Die bestehenden Tests zu Quer-Laufen und Ausweichen zur Keulenseite lassen den Spieler dort rund 2 m neben der Bahn vorbei. Gemessen an `Balance.Default`: bei 1,7 m wird nur `GormChargeMotionTests.A_hit_and_a_crash_end_in_different_poses_and_both_end_in_his_rest_over_the_recover_time` rot, bei 1,8 m acht Tests, ab 1,9 m neun (ebenso bei 2,0, 2,2 und 2,48 m). Soll die Keule bis zur Spitze treffen, muss der Mensch über diese Tests entscheiden. Der Kettenarm reicht nur 0,77 m hinaus, nicht über den Rumpf, und hat keinen Streifen. Der Streifen ist nur so tief wie ein Spieler breit (`ArmDepth` 0,45 m vor den Schultern); das hängt an `gorm.chargeSpeed`: Ab etwa 0,45 m je Tick (27 m/s) könnte ein Spieler ihn überspringen. Vorläufig. 0: nur der Rumpf trifft |
| `gorm.chargeCrashRadius` | 2,5 m (Wunsch 2–3 m) | 5 m | Ein Ansturm, der an einer Wand endet, löst eine kleine Schockwelle aus Gorms Füßen aus (#1253): Geschwindigkeit, Schaden (`hammerDamage`) und Höhe wie beim Hammer (`shockwaveSpeed`, `shockwaveHeight`), aber nur so weit. Wortlaut des Menschen zuerst: „mit kleinerem radius (2-3m)“; nach den Fotos am 2026-12-20: „mach 5m draus“ (vorher 2,5 m, jetzt 5 m; Hammerwelle: 12 m). Die Welle braucht bei 8 m/s gut 0,6 s bis zum Rand. Gemessen von Gorms Mitte: Sein Körper hat 0,9 m Radius (`BodySizes.Gorm.Radius`); die 1,35 m sind der Trefferabstand des Ansturms (0,9 + Spielerradius 0,35 + `ChargeContactMargin` 0,1). Ein Spieler, der ihn berührt, steht 1,25 m von der Mitte, die Welle reicht bei 5 m also etwa 3,75 m über die Berührung hinaus (bei den alten 2,5 m waren es 1,25 m). Vorläufig |
| `gorm.chargeKnockback` / `chargeKnockbackTime` | – | 4 m in 0,3 s | der Spieler fliegt weg und landet außerhalb der Hammer-Reichweite |
| `gorm.chargeRecoverTime` | – | 2 s | er steht außer Atem: Zeit zum Zurückschlagen. In Phase 2 nicht verkürzt |
| `gorm.chargeCooldown` | – | 10 s (ab #1239: 5 s) | frühestens so lange nach dem Ende des letzten Laufs der nächste |

Null verbietet der Lader bei Warnung, Tempo, Reichweite, Lauflänge, Stoßzeit und Erholung; erlaubt ist sie bei Lenkung (geradeaus), Mindestabstand, Schaden, Stoß und Wartezeit.

**Bot-Vergleich** gegen `main` (e98cdc44), Seeds 1..6, Modi `boss` und `all`: Ausgaben byteweise gleich, 0 Befunde; der Boss-Bot gewinnt in allen 6 Seeds. Die Bots melden nur Zählungen (Boss erreicht, gewonnen), nicht, wie oft Gorm stürmt oder trifft. Ob der Ansturm lesbar und ausweichbar ist, zeigen die Tests in `GormChargeTests`; ob er sich gut anfühlt, entscheidet der Spieltest.

### Zwischenschritt – 19.12.2026 (#1251, Phase 2 später, Bossmusik noch lauter, vorläufig)

**Anlass:** Issue #1251, Urteil des Menschen nach dem Spieltest des Bosskampfs: „Gorms 2te phase kommt zu früh“, „Boss musik Lauter“. Rückfrage der Leitung: Beginn in der Mitte (65–70 %), Lautstärke „noch lauter“. **Vorläufig, Urteil des Menschen offen** (beide Zahlen hat die Leitung gewählt; Klang beurteilt der Mensch im nächsten Spieltest).

| Wert | vorher | nachher | warum |
|---|---|---|---|
| `music.tensionHealth` | 0,75 | 0,67 (**vorläufig**) | Der Riser beginnt bei 67 % von Gorms Gesundheit (Mitte von 65–70 %); der Riser setzt an der nächsten Taktgrenze ein, Phase 2 beginnt weiter auf dem Drop (laut Test rund 17–18 s nach der Schwelle) |
| `music.bossVolume` | 1,41 | 1,99 (**vorläufig**) | Noch etwa +3 dB (1,41 × 1,41), insgesamt etwa +6 dB gegenüber der Datei. Das ist der größte Wert unter der Obergrenze 2,0 des Laders; bei gleichzeitigem Einsatz im Raster bleiben alle gemessenen Fälle unter 0 dBFS, versetzte und sample-genaue Einsätze gehen darüber (siehe Messung); der Mensch hat das am 2026-12-19 angenommen („Lassen“) |

**Pegelmessung** (`python tools/audio/boss_pegel.py assets/audio`, Raster 0,01 s = 6800 Einsatzstellen der 68-s-Musikdatei, Master 0,7). Rechnung je Kanal wie im Spiel: Musik × Faktor × Pan-Gewinn, plus Geräusche im vollen Pegel × Pan-Gewinn, an jedem Sample; Spitze nach dem Master, schlimmste Stelle.

**Pan-Gesetz (belegt):** raylib mischt jede Stimme in `MixAudioFrames` (`src/raudio.c`, Tag 6.0; Tag 5.5 hat dieselbe Formel mit Pan 0..1) so: `right = (pan + 1)/2`, `left = 1 - right`, Gewinn je Kanal `0,5·x·(3 − x²)`. Mitte (Pan 0) gibt 0,6875 je Kanal, Pan ±1 gibt 1 auf der einen und 0 auf der anderen Seite. Dahinter gibt es weder Clamp noch Limiter. Musikströme und Geräusche laufen beide durch diese Funktion; der Standard-Pan ist 0. Die Version der mitgelieferten nativen DLL ist nur mittelbar belegt: Die Raylib-cs-8.1.0-Doku nennt „-1.0 left, 0.0 center, 1.0 right“, passend zum Kommentar in `SoundPlayer.cs`, und das ist der Pan-Bereich seit raylib 6.0.

**Pans der Stimmen im Bosskampf** (aus dem Code): Musik Pan 0 (der Strom setzt keinen Pan). Der Schuss ist ein Geräusch des Spielers (`ShotFired : IPlayerSound`) und liegt in der Mitte (Pan 0). Gorms Geräusche (Aufschlag, Treffer-Laut, Schwung-Ansage, Brüllen) kommen aus der Lage im Raum; ihr Pan ist auf `hearing.maxPan` = 0,8 begrenzt (`Hearing.Pan`), gerechnet wird die schlechtere der beiden Seiten (+0,8 und −0,8).

| Fall (Musik plus …) | Faktor 1,41 (vorher) | Faktor 1,99 (nachher) | größter Faktor unter 0 dBFS |
|---|---|---|---|
| Schuss | −5,0 dBFS | −4,1 dBFS | 4,16 |
| Gorms Treffer-Laut (`treffer-2`) | −3,8 dBFS | −2,6 dBFS | 3,52 |
| Gorms Kopftreffer | −4,7 dBFS | −3,4 dBFS | 3,93 |
| Gorms Schwung-Ansage | −1,7 dBFS | −0,6 dBFS | 2,40 |
| Gorms Aufschlag | −2,6 dBFS | −1,5 dBFS | 2,95 |
| Gorms Brüllen | −5,5 dBFS | −3,8 dBFS | 3,70 |
| Schuss + Treffer-Laut | −2,6 dBFS | −1,6 dBFS | 2,98 |
| Schuss + Kopftreffer | −3,4 dBFS | −2,5 dBFS | 3,86 |
| Schuss + Schwung-Ansage | −1,6 dBFS | −0,6 dBFS | 2,38 |
| Schuss + Aufschlag | −0,9 dBFS | etwa −0,1 dBFS | 2,02 (nur auf dem Raster) |
| Schuss + Brüllen | −4,3 dBFS | −3,4 dBFS | 3,68 |
| Schuss + Treffer-Laut + Aufschlag | −0,9 dBFS | −0,1 dBFS | 2,08 |

**Ergebnis, nur für das, was gerechnet ist:** Bei gleichzeitigem Einsatz der Geräusche und Musik im Raster 0,01 s liegt die Spitze bei 1,99 in allen zwölf Fällen unter 0 dBFS; Schuss + Aufschlag liegt mit etwa −0,1 dBFS am dichtesten (alte Musikdatei; mit der neuen liegt Schuss + Treffer-Laut + Aufschlag mit −0,2 dBFS am dichtesten). Der „größte Faktor“ in der Tabelle (2,02 für Schuss + Aufschlag) gilt nur auf diesem Raster.

**Was darüber liegt** (Review und Test zu PR #1287, bei 1,99, Master 0,7; mit `--versatz` nachgerechnet, wo es das Skript kann):

| Fall | Spitze | Anmerkung |
|---|---|---|
| Schuss + Aufschlag, Einsatz auf ein beliebiges Sample | bis etwa **+0,5 dBFS** | 223 von 2 998 800 Einsatzstellen (0,007 %); größter sauberer Faktor sample-genau etwa 1,67 |
| Schuss 2 Ticks nach dem Aufschlag | +0,2 dBFS | Faktor 1,87 (nachgerechnet mit `--versatz 2`) |
| Schuss + Aufschlag + Schmerz des Spielers (Pan 0) | +0,1 dBFS | |
| geweihter Schuss + Aufschlag | bis **+1,1 dBFS** | nur in den 10 s Weihe, die beim Betreten noch laufen |
| Schuss + Haken-Treffer | −1,0 dBFS | `HookHit` hat keinen Ort, liegt in der Mitte (Pan 0); Haken-Treffer mit Seiten-Pan wäre lauter, kommt im Code aber nicht vor |
| Schuss + Wurf-Ansage | −0,4 dBFS | Faktor 2,23 |

Es gibt keinen Limiter; das Gerät schneidet bei ±1 hart ab. Die Umrechnung auf 48 kHz ist nicht gerechnet; Spitzen zwischen den Samples können sich um Zehntel dB verschieben. Nicht gerechnet sind außerdem der übrige Raumklang und zwei gleichzeitige Aufschläge. **Stand der Musikdatei:** Alle Zahlen dieses Abschnitts sind mit `musik-boss-r43.ogg` vor #1255 (Hi-Hat 9 dB leiser) gerechnet. Mit der neuen Datei ergibt die Nachmessung auf dem Raster bei 1,99: Schuss + Aufschlag −0,4 dBFS (größter Faktor 2,28), Schuss + Treffer-Laut + Aufschlag −0,2 (2,14), Aufschlag −2,0, Schwung-Ansage −0,7; die versetzten und sample-genauen Fälle sind damit nicht neu gerechnet. **Entscheidung:** Der Mensch hat die Abweichung am 2026-12-19 angenommen („Lassen“; Alternative war 1,6); der Wert 1,99 bleibt, geprüft wird im Spieltest nach Gehör.

Bots: Die Werte ändern nur den Zeitpunkt des Risers und einen Lautstärke-Faktor der Darstellung, keine Kampfwerte.

### Zwischenschritt – 19.12.2026 (#1252, Gorms Kettenschwung überspringbar, vorläufig)

**Anlass:** Der Mensch nach dem Spieltest des Bosskampfs: „kann man über gorms kettenschwung springen? - Sollte man.“ **Vorab-Prüfung (Test `GormSwingJumpTests`, Tick für Tick, auf dem unveränderten `main`):** Nein. Die Kette traf von 1,1 bis 1,6 m über Gorms Füßen; ein Sprung hebt die Füße höchstens auf 1,3 m (`jumpHeight`), der Körper blieb also immer in der Kette.

| Wert | vorher | nachher | warum |
|---|---|---|---|
| `gorm.swingLow` | 1,1 m | 1,05 m (**vorläufig**) | Der Ausweich-Körper ist 1 m hoch; der Kopf bleibt knapp unter der Kette, Ducken geht weiter darunter durch. |
| `gorm.swingHigh` | 1,6 m | 1,2 m (**vorläufig**) | Wer mit den Füßen über 1,2 m ist, wenn die Kette vorbeikommt, springt darüber. Ein Sprung (0,8 s, Scheitel 1,3 m) ist 13 Ticks (etwa 0,22 s) rund um den Scheitel über dieser Höhe; zu früh oder zu spät gesprungen wird man getroffen. |

Die Darstellung liest beide Werte aus `Gorm.SwingArea`; die Kette liegt jetzt auf 1,05 bis 1,2 m. Die Haltung „Schwung“ (`GormPose.Swing`) hält die Faust darauf: Der Kettenarm hängt etwas tiefer (Spreizung 49 statt 52 Grad, Hub 0 statt 15 Grad). Das Fenster ist eng gewählt (Scheitel); wird es im Spieltest zu hart, lassen sich beide Werte senken; unter 1,0 m (Höhe des Ausweich-Körpers) geht das Ducken nicht mehr darunter durch.

### Zwischenschritt – 17.12.2026 (#1229, Riser früher, Bossmusik lauter, vorläufig)

**Anlass:** Issue #1229, Urteil des Menschen nach dem Boss-Test vom 17.12.2026: Während Gorm wartet, richtet man viel Schaden an; Phase 2 darf früher kommen, und die Bossmusik darf lauter sein. **Vorläufig, Urteil des Menschen offen** (beide Zahlen hat die Leitung gewählt; Klang und Lautstärke beurteilt der Mensch im nächsten Spieltest).

| Wert | vorher | nachher | warum |
|---|---|---|---|
| `music.tensionHealth` | 0,6 | 0,75 (**vorläufig**) | Der Riser beginnt bei 75 % von Gorms Gesundheit; er läuft weiter 16 s einmal, Gorms Phase 2 beginnt weiter auf dem Drop. Die Wartezeit fällt damit früher im Kampf, nicht kürzer |
| `music.bossVolume` | 1,0 (fest im Code, `BossFightMusicVolume`) | 1,41 (**vorläufig**) | Faktor auf die Bossmusik im Mischer, etwa +3 dB. Die Datei `musik-boss-r43.ogg` bleibt unverändert (Spitze −7,4 dBFS, Mittel −24,1 dB); der Strom trägt 32-Bit-Gleitkomma, ein Faktor über 1 übersteuert erst am Gerät, und dort lässt der Faktor 1,41 eine Spitze von −4,4 dBFS vor dem Master (0,7). Der Lader lässt höchstens 2 zu (+6 dB, Spitze −1,4 dBFS). Die anderen Stücke bleiben unverändert |

Bots: Die Werte ändern nur den Zeitpunkt des Risers und einen Lautstärke-Faktor der Darstellung, keine Kampfwerte.

### Zwischenschritt – 17.12.2026 (#1226, Phasenwechsel auf dem Drop, vorläufig)

**Anlass:** Issue #1226. Die Bossmusik ist jetzt boss-r43 in Abschnitten. Fällt Gorms Gesundheit auf `music.tensionHealth` (unverändert 0,6), legt Core den Riser auf die erste Taktgrenze ab T + V; Gorms Phase 2 beginnt im Tick, in dem der Drop einsetzt (16 s später), unabhängig von seiner Gesundheit. Fällt Gorm vorher, kommt keine Phase 2, sondern der Ausklang.

| Wert | vorher | nachher | warum |
|---|---|---|---|
| `gorm.phase2Health` | 0,5 | – (gestrichen) | Der Phasenwechsel hängt jetzt am Drop, nicht mehr an der Gesundheit. Steht der Name noch in einer eigenen `balance.json`, warnt der Lader (unbekannter Name) |

Bot-Vergleich gegen `main` (9abc2934), Seeds 1..6, Modi `boss`, `death`, `stuck` und `fight --weapon all`: Ausgaben byteweise gleich, 0 Befunde. Die Bots melden nur Zählungen (Boss erreicht, gewonnen), keine Zeitpunkte; dass Phase 2 jetzt später kommt, zeigen die Tests in `BossMusicTests`, nicht die Bot-Ausgabe.

### Zwischenschritt – 16.12.2026 (#1207, Spannungs-Schwelle und Phasenwechsel auf dem Schlag, vorläufig)

**Anlass:** Issue #1207. Fällt Gorms Gesundheit auf die Spannungs-Schwelle, plant Core die Spannungs-Schleife der Bossmusik auf den ersten Takt ab T + V; bei halber Gesundheit (`gorm.phase2Health`, unverändert 0,5) wartet sein Phasenwechsel auf den ersten Schlag ab T + V (bei 120 BPM 14 bis 43 Ticks, 0,23 bis 0,72 s). Bis dahin bleibt er in Phase 1, greift an und nimmt Schaden.

| Wert | vorher | nachher | warum |
|---|---|---|---|
| `music.tensionHealth` | – | 0,6 (**vorläufig**) | Anteil von Gorms Gesundheit, ab dem die Bossmusik in die Spannung geht (Vorschlag aus der Musik-Architektur). Erlaubt 0 bis 1 |

Die Bots spielen den Bosskampf mit der Wartezeit: Gorms Phase 2 beginnt bis zu 0,72 s später als vorher. Andere Läufe ändern sich nicht.

### Zwischenschritt – 16.12.2026 (#1204, Musik-Uhr, vorläufig)

**Anlass:** Issue #1204. Core plant die Wechsel der Musik selbst auf dem Raster der Stücke (`docs/design/musik-architektur.md`). Noch spielt Game nichts davon ab (eigener Mischer: #1205); hörbar ändert sich nichts.

| Wert | vorher | nachher | warum |
|---|---|---|---|
| `music.leadTicks` | – | 14 Ticks (0,23 s) | Vorlauf V aus der Musik-Architektur: Ein Wechsel, ausgelöst im Tick T, beginnt an der ersten Taktgrenze ab T + V; ein geplanter Wechsel darf nur gestrichen werden, solange er mindestens V Ticks entfernt ist. 14 deckt den Puffer des Mischers (rund 186 ms) |
| `music.combatAfterTicks` | – | 360 Ticks (6 s, **vorläufig**) | Nachlaufzeit des Kampfes: so lange ohne Anzeichen eines Kampfes (ein Gegner bemerkt, holt aus oder trifft, ein Spieler wird getroffen, ein Raum schließt sich), dann ist der Kampf vorbei und die Kampf-Schicht blendet aus. Ob „bemerkt“ der richtige Auslöser ist, ist offen (Musik-Architektur, Entscheidung 1) |

Beide müssen größer als 0 sein; sonst warnt der Lader und nimmt den Standardwert. Die Bots hören keine Musik, ihre Läufe hängen von den Werten nicht ab.

### Zwischenschritt – 13.12.2026 (#1146, Wartezeit der Fernkampfwaffe nur in der Hand, vorläufig)

**Anlass:** Issue #1146. Bisher lief die Wartezeit jeder getragenen Fernkampfwaffe weiter, auch in der Tasche: Schießen, wechseln, zurückwechseln gab sofort wieder einen Schuss. Jetzt läuft sie nur in der Hand. Wegstecken vor dem Puffer: nach dem Ziehen läuft die volle Wartezeit neu. Wegstecken im Puffer: nach dem Ziehen ist die Waffe schussbereit. Gilt für Zahlentaste, Mausrad, Tausch aus dem Beutel und Fallenlassen der Waffe in der Hand; mit nur einer Waffe ändert sich nichts. Die Animation je Waffe folgt in eigenen Schritten.

| Wert | vorher | nachher | warum |
|---|---|---|---|
| `player.rangedPutAwayBuffer` | – (jede Waffe wartet auch in der Tasche ab) | 0,2 (die letzten 20 % der Wartezeit, vorläufig) | Vorschlag der Leitung, vom Menschen als Richtung bestätigt (Issue #1146: „Ein Puffer zum ende der Animation hin ist glaub ich sinnoll um frustration vorzubeugen.“); die Größe prüft der Spieltest. Bei der Pistole (0,7 s = 42 Ticks) sind das die letzten 8 Ticks, beim Gewehr (1,4 s = 84 Ticks) die letzten 16. 0 schaltet den Puffer ab (jedes Wegstecken in der Wartezeit startet sie neu); negative Werte warnen. |

**Bot:** `all --seeds 1..6`: 0 Befunde. Die Bots wechseln die Fernwaffe nicht (kein `SelectSlot`/`CycleSlot` unter `tools/SilverAndAsh.BotRun`), ihre Läufe hängen von der neuen Regel nicht ab; der Kampf-Bot spielt mit der Pistole oder Armbrust allein, also dem unveränderten Fall mit einer Waffe. Einen Speicherstand gibt es noch nicht, die Wartezeit wird nirgends abgelegt.

### Zwischenschritt – 11.12.2026 (#1023, Wucht je Gegner, vorläufig)

Formel: **Weite = Rückstoß des Angriffs × Faktor des Gegners.** Der Rückstoß des Angriffs ist wie bisher `knockback` (einfacher Schlag) bis `chargedKnockback` (voll aufgeladen), linear dazwischen (`MeleeBalance.KnockbackAt`). Ein Faktor statt einer abgezogenen Masse, weil er für jede Waffe gleich wirkt, 1 genau das alte Verhalten ist und 0 „steht fest“ heißt, ohne dass eine Weite negativ werden kann. Die Dauer des Stoßes (`knockbackTime`) bleibt; ein leichter Gegner fliegt also schneller. Ein Zug der Peitsche (`pullTo`) geht weiter an dieselbe Stelle und kennt den Faktor nicht.

| Wert | vorher | jetzt | Begründung |
|---|---|---|---|
| `ghoul.knockbackFactor` | – (1) | 1 | Der Ghul ist das Maß; für ihn bleibt die Formel wie bisher. |
| `bat.knockbackFactor` | – (1) | 1,5 | Klein und leicht: fliegt vom selben Schlag anderthalbmal so weit (2,25 m / 9 m). Sie fliegt bewusst über die Reichweite des nächsten Schlags hinaus; das Kriterium „in Reichweite des zweiten Schlags“ gilt für sie nicht (ein Test hält das fest). |
| `variants.ghoul.knockbackFactor` | – (1); im ersten Stand dieses PR 0,5 | 0,25 | Mal dem Faktor des Ghuls; die größere Variante kommt nur aus dem Tritt (0,375 m / 1,5 m). Mit 0,5 stand sie nach dem einfachen Keulenschlag 2,75 m entfernt (Mitte zu Mitte, Körperradius 0,52 m, Keule 2 m ab Oberfläche): außer Reichweite. Sie rückt nicht nach, weil sie in ihrer um 1,3 verlängerten Angriffsreichweite bereits steht und dort ausholt. Mit 0,25 ist es 2,375 m, der zweite Schlag trifft. |
| `club.knockback` | 3 | 1,5 | Abnahmekriterium „nach dem ersten Schlag steht der Gegner in Reichweite des zweiten“: Mit 3 m stand der Ghul beim nächsten bereiten Tick 3,33 m entfernt (Mitte zu Mitte), außerhalb der 2 m der Keule. Mit 1,5 m trifft der zweite Schlag. |
| `club.chargedKnockback` | 6 | 6 | Der aufgeladene Schlag ist der Schluss einer Folge und darf weit werfen. |

Gorm und der Gruftwächter haben keinen Rückstoß (wie bisher); einen Faktor für sie gibt es erst, wenn sie sich schieben lassen sollen. Der Kampf-Bot (`fight`) kennt die Keule nicht, seine Läufe ändern sich nicht. **Regel (vorläufig, Leitung):** Schwere Gegner (Faktor unter 1: Ghul-Variante) bringt ein einfacher Schlag nur aus dem Tritt: Nach dem einfachen Schlag steht ein *anlaufender* Ghul oder eine anlaufende Ghul-Variante beim nächsten möglichen Schlag (erster bereiter Tick, Taste einen Tick gehalten) jeder Nahkampfwaffe in Reichweite (Test `After_a_plain_swing_an_approaching_heavy_enemy_stands_in_reach_of_the_next_one`, tickweise mit `Balance.Default`). **Grenze (Entscheidung des Menschen, 2026-12-13: „so lassen, im Spieltest prüfen“):** Die Regel gilt nur für anlaufende Gegner. Ein Ghul, der schon ausholt (`WindingUp`), bleibt nach dem Stoß dort stehen und steht beim Folgeschlag der Keule außerhalb der Reichweite (2,4 bis 3,0 m); ebenso, wenn die Taste so lange gehalten wird (Ghul ab 6 Ticks, Variante ab 8 Ticks), dass der Gegner inzwischen ausholt. Die Keule bleibt dabei, wie sie ist; sie kommt auf die Liste für den Spieltest. Leichte Gegner (Fledermaus, Faktor über 1) fliegen bewusst weit und stehen dann außerhalb der Reichweite (Test `A_light_enemy_flies_far_on_purpose_…`). Der Bot-Modus `bat` und der Test `BossPortalStoneTests` stoßen mit `Knockback.Blow`, also mit demselben Faktor wie das Spiel. Der Modus `slam` teilt den Stoß durch den Faktor des Gegners (`DoorSlam.KnockIn`): Er prüft, was die Tür mit einem Körper im Durchgang tut, nicht wie weit die Keule wirft; die Ghul-Variante kommt mit 1,5 m Stoß nicht mehr vom Anlauf in den Durchgang und würde sonst nicht mehr mit Schwung geprüft (gemessen 114 Läufe mit Schwung und 72 übersprungene, Plätze wie vor dem PR, `NotCarried` bleibt 6). Alle Zahlen vorläufig bis zum Spieltest.

### Zwischenschritt – 10.12.2026 (#1024, Angriff vormerken, vorläufig)

**Anlass:** Issue #1024. Ein Nahkampf-Druck während der Abklingzeit ging bisher verloren; jetzt merkt sich der Spieler ihn für ein Fenster und beginnt das Laden im ersten bereiten Tick. Bestehende Werte sind unverändert.

| Wert | vorher | nachher | warum |
|---|---|---|---|
| `player.attackBufferWindow` | – (kein Puffer) | 0,2 s (12 Ticks, vorläufig) | Übliche Größe für Eingabe-Puffer; kürzer als jede Nahkampf-Abklingzeit, damit Hämmern nichts bringt (Kampf-Pfeiler 4). 0 schaltet den Puffer ab; negative Werte warnen. |

**Bot-Vergleich** (Seeds 1..6, `dotnet run -c Release --project tools/SilverAndAsh.BotRun -- all --seeds 1..6` und `-- fight --seeds 1..6 --weapon all`, vorher gegen `main` 4e10a2ad):
- `all`: Ausgabe Byte für Byte gleich.
- `fight`, Fernwaffen (Pistole, Pflockarmbrust): gleich – der Puffer gilt nur für den Nahkampf.
- `fight`, Nahkampf: Der Kampf-Bot drückt jeden zweiten Tick neu. Vorher fiel sein Druck oft in die Abklingzeit, und der Schlag kam bis zu einen Tick zu spät; jetzt kommt er im ersten bereiten Tick. Die Abweichung ist erwartet; durch die verschobenen Treffer laufen die Kämpfe danach anders.

| Waffe (Summe 6 Seeds) | Ticks überlebt vorher → nachher | Kampfräume vorher → nachher | Schaden vorher → nachher |
|---|---|---|---|
| Silberklinge | 18778 → 19548 | 13 → 15 | 10872 → 12481 |
| Jägeraxt | 22614 → 21063 | 18 → 16 | 17968 → 18173 |
| Peitsche | 15361 → 17942 | 12 → 15 | 9605 → 11163 |

Die Einzelläufe streuen stark in beide Richtungen (Axt Seed 3: 2265 → 1610 Ticks, Peitsche Seed 2: 407 → 2542); sechs Seeds reichen für kein Urteil über die Stärke, nur für die Aussage, dass nichts bricht.

### Beute-Regeln – 09.12.2026 (Issue #974, vom Menschen bestätigt; Einzelheiten vorläufig)

**Anlass:** Der Mensch hat am 09.12.2026 die Vorschläge aus der Beute-Messung darunter beurteilt (Stand siehe dort). Umgesetzt sind die Regeln 1, 2 (geändert), 3 und 5 (eingeschränkt); Regel 4 (Munition) nicht.

**Wie gebaut:** Beim Bau der Welt plant [`LootPlan`](../src/SilverAndAsh.Core/Gameplay/LootPlan.cs) einmal je Ebene, mit eigenen Zufallsgeneratoren aus dem Seed (kein anderer Zufallsstrom verschiebt sich; Silber und Schlüsselwürfe sind gleich geblieben):
- **Regel 2, Korridor:** Jede Kiste würfelt die Ausrüstungschance ihrer Stufe wie bisher, aber schon beim Bau. Liegt die Zahl außerhalb von `loot.piecesPerLevelMin` .. `loot.piecesPerLevelMax` (2 bis 4, neu in `balance.json`), wird sie hineingeschoben. Innerhalb des Korridors bleibt jede Kiste, wie sie gewürfelt hat.
- **Regel 1 über Regel 3:** Gorm gibt eine Waffe, wenn bis zu ihm keine gefallen ist, sonst einen Gegenstand (`LootPool.Draw(..., item: ...)`, die Würfe bleiben gleich viele). Seine Stufe würfelt er wie bisher. Damit hat jede Ebene mit Gorm mindestens eine Waffe.
- **Regel 5:** Je Schloss in einem Schatzraum (verschlossene Tür in den Raum und verschlossene Kisten darin) lässt ein zufällig gewählter Kampfraum beim Räumen sicher einen Schlüssel fallen, zusätzlich zum gewürfelten Raumschlüssel, wenn der schon fällt, aber nur bis zur gesicherten Zahl. Geheimraum und Gegner-Drops bleiben Zufall (Wortlaut des Menschen: „ja, für die in den Chest räumen ja, nicht für die im secret Raum und gedropte. Der händler kommt ja noch...“).

**Vorläufig, Vorschlag der Code-Sitzung** (wo die Regeln sich treffen oder offen sind):
- **Gorms Stück zählt im Korridor mit.** Die Kisten tragen deshalb höchstens 3 und mindestens 1 Stück, wenn Gorm in der Ebene ist.
- **Zu viele Stücke:** Ausgelassen werden zuerst die Kisten der niedrigsten Stufe, innerhalb einer Stufe in zufälliger Reihenfolge. Sie geben dann nur Silber.
- **Zu wenige Stücke:** Aufgefüllt werden zuerst Kisten außerhalb von Geheimräumen, dort die höchste Stufe zuerst.
- **„Chest-Räume“ heißt Schatzräume** (`RoomKind.Treasure`). Ihre verschlossene Tür zählt als Schloss, weil man ohne sie nicht an die Kisten kommt.
- **Gesicherte Schlüssel:** einer je Kampfraum in zufälliger Reihenfolge; mehrere in einem Raum nur, wenn es weniger Kampfräume als Schlösser gibt.
- **Regel 3 und die Vorräte:** Ist die gewollte Art in Gorms Stufe aufgebraucht, nimmt er die andere Art derselben Stufe (Regel des `LootPool`, unverändert). Royal hat nur zwei Gegenstände. In 19 der 128 Läufe, die vor Gorm schon eine Waffe hatten, gibt er deshalb trotzdem eine Waffe. Die Stufe bleibt, wie der Mensch es wollte.

**Vorher/Nachher** (Seeds 1..200, `dotnet run -c Release --project tools/SilverAndAsh.LootReport -- --seeds 1..200`, alle 1420 Kisten geöffnet):

| Maß | Vorher | Nachher |
|---|---|---|
| Läufe ohne Waffe | 38 von 200 (19 %) | 0 |
| Waffen je Lauf (Min–Max, Mittel) | 0–4, 1,49 | 1–3, 1,27 |
| Gegenstände je Lauf | 0–7, 3,2 | 1–3, 2,52 |
| Ausrüstung je Lauf (Min–Max, Mittel) | 1–9, 4,68 | 2–4, 3,79 |
| Läufe außerhalb von 2 bis 4 Stücken | 109 von 200 | 0 |
| Schlüssel je Lauf (Min–Max, Mittel, Läufe mit 0) | 0–11, 4,38, 4 % | 1–13, 6,52, 0 % |
| Läufe mit weniger Schlüsseln als Schlössern in Schatzräumen | 34 von 200 | 0 |
| Gorms Stufe (Royal / Vampiric) | 152 / 48 | 157 / 43 |

| Stücke je Lauf | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Vorher | 2 | 13 | 28 | 50 | 46 | 42 | 12 | 5 | 2 |
| Nachher | 0 | 6 | 31 | 163 | 0 | 0 | 0 | 0 | 0 |

Schlösser in Schatzräumen je Lauf: Min 1, Median 2, Max 5. Der Wert „vorher“ für die Schlüssel kommt aus einem Lauf mit abgeschalteter Sicherung; seine Schlüsseltabelle gleicht der alten Messung Zahl für Zahl. Silber, Blutfläschchen und Munition sind unverändert. Gorms Stufe hat sich verschoben, weil die Kisten nicht mehr beim Öffnen aus dem Strom des `LootPool` würfeln; die Verteilung (Vampiric-Chance) ist dieselbe.

**Grenzen der Messung:**
- Gemessen wird wie vorher: Jede Kiste wird geöffnet, und das Werkzeug gibt jeder verschlossenen Kiste einen Schlüssel. Dass die Schlüssel *reichen*, zeigt deshalb nur die Zählung „weniger Schlüssel als Schlösser“, nicht ein echtes Aufschließen.
- Die Sicherung zählt Schlüssel insgesamt. Ein Spieler, der Schlüssel zuerst für Kisten in Kampfräumen ausgibt, kann im Schatzraum trotzdem zu wenige haben. Ein Schlüssel passt in jedes Schloss.
- Gesicherte Schlüssel fallen nur, wenn die Kampfräume geräumt werden.
- Ist der `LootPool` leer, gibt eine Kiste Silber statt Ausrüstung. Das zählt nicht als Stück. Die Messung weist es nicht eigens aus; der Korridor hielt in allen 200 Läufen.
- Eine Ebene mit weniger Kisten als dem Mindestwert kann ihn nicht erreichen. Eine Ebene ohne Gorm hat keine Waffen-Garantie. Beides kommt in Ebene 0 nicht vor.
- Der Händler fehlt noch. Mit ihm muss der Korridor neu gemessen werden.

### Mindest-Beute je Ebene – 10.12.2026 (Issue #1042, vorläufig)

**Anlass:** Wunsch des Menschen: „Brauchen Mindest drop raten pro floor (mind. 1 Waffe und 1. Item)“.

**Wie gebaut:** Beim Bau der Welt legt [`LootPlan.Guarantee`](../src/SilverAndAsh.Core/Gameplay/LootPlan.cs) mit einem eigenen Zufallsstrom (`SeedStream.ChestKinds`) fest, welche Kisten außerhalb von Geheimräumen, die ohnehin Ausrüstung geben, eine Waffe (`loot.guaranteedWeapons`, 1) und welche einen Gegenstand (`loot.guaranteedItems`, 1) geben müssen. Die Kiste zieht dann mit `LootPool.Draw(..., item: Art, exact: true)`: Die Art wird durch alle Stufen ab der Kistenstufe gesucht, bevor die andere Art genommen wird. Es kommt kein Stück dazu; der Korridor 2 bis 4 und das Silber bleiben. Gibt es weniger solche Kisten als Arten, zieht Gorm die fehlende Art (statt „Waffe, wenn noch keine gefallen ist“). Fehlen beide Arten (keine Kiste außerhalb der Geheimräume gibt Ausrüstung), gibt Gorm beide: ein zweites Stück, das neben dem ersten liegt (`LootGuarantee.GormSecondItem`). Der Fall kam in den Seeds 1..3000 in 23 Ebenen vor (0,77 %, etwa Seeds 209, 528, 529, 648); vorher fehlte dort eine Art, jetzt keine (Stücke je Lauf in 1..3000: vorher 2 bis 4, 2×23 / 3×385 / 4×2592, nachher 3 bis 4, 3×408 / 4×2592). Ohne Gorm kann die Garantie weiter nicht gehalten werden. Ist der Topf für die Art leer, gilt die Garantie für diese Art nicht (die Kiste gibt die andere Art oder Silber).

**Vorher/Nachher** (Seeds 1..200, Beute-Bericht, alle Kisten geöffnet, Gorm besiegt; „erreichbar“ = Kisten außerhalb von Geheimräumen und Gorm):

| Maß | Vorher | Nachher |
|---|---|---|
| Ebenen ohne erreichbare Waffe | 23 von 200 | 0 |
| Ebenen ohne erreichbaren Gegenstand | 0 von 200 | 0 |
| Ebenen ohne Waffe, nur Kisten (ohne Gorm) | 102 | 18 |
| Ebenen ohne Gegenstand, nur Kisten (ohne Gorm) | 23 | 10 |
| Stücke je Lauf | 3 (28×), 4 (172×) | 3 (28×), 4 (172×) |
| Waffen je Lauf (Min–Max, Mittel) | 1–3, 1,25 | 1–2, 1,36 |
| Gegenstände je Lauf (Min–Max, Mittel) | 1–3, 2,61 | 1–3, 2,51 |
| Silber je Lauf (Mittel) | 373,8 | 373,8 |
| Blutfläschchen je Lauf (Mittel) | 9,74 | 9,74 |

**Vorläufig, Vorschlag der Code-Sitzung:**
- Gorm zählt als erreichbar, die Garantie hängt also nicht allein an den Kisten: In den 18 beziehungsweise 10 Ebenen, in denen weniger als zwei Kisten außerhalb der Geheimräume Ausrüstung geben, trägt Gorm die fehlende Art. Wer Gorm nicht besiegt, hat dort die Garantie nicht.
- Das Silber ist nicht angeglichen; das entscheidet die Balancing-Runde.
- Eine Ebene ohne Kiste außerhalb der Geheimräume und ohne Gorm kann die Garantie nicht halten; das kommt in Ebene 0 nicht vor.

### Sicherer Schlüssel für versprochene Beute – 24.12.2026 (Issue #1490, vorläufig)

**Anlass:** Die Mindest-Beute (#1042) konnte in einer verschlossenen Kiste außerhalb der Schatzräume liegen, ohne sicheren Schlüssel dafür (Seeds 356 und 664).

**Wie gebaut:** `LootPlan.GuaranteedKeys` zählt neben den Schlössern der Schatzräume jede verschlossene Kiste außerhalb davon, die versprochene Beute hält (`LootPlan.GuaranteedLootLocks`). Kein Balancing-Wert geändert, kein Zufallsstrom verschoben: Die Kampfräume für die ersten Schlüssel bleiben dieselben, die zusätzlichen kommen in die nächsten der gemischten Reihenfolge.

**Gewählt statt „unverschlossene Kisten bevorzugen“:** Das Bevorzugen hätte über die Seeds 1..1000 an keiner Ebene etwas geändert. Außerhalb der Geheimräume geben nie mehr als zwei Kisten Ausrüstung (11 Ebenen keine, 145 eine, 844 zwei), beide werden für die zwei versprochenen Stücke gebraucht.

**Vorher/Nachher** (Seeds 1..1000, Beute-Bericht):

| Maß | Vorher | Nachher |
|---|---|---|
| Sichere Schlüssel je Lauf (Mittel) | 1,85 | 2,03 |
| Schlüssel je Lauf (Min–Max, Mittel) | 0–12, 4,29 | 0–12, 4,46 |
| Schlüssel je Schloss (Mittel Schlüssel / Mittel Schlösser, 2,81 je Lauf) | 1,53 | 1,59 |
| Ebenen mit zusätzlichem sicherem Schlüssel | – | 171 (10 davon mit zwei); in 161 steigt die Schlüsselzahl, sonst lag dort schon ein gewürfelter |
| Stücke Ausrüstung, Silber, Stufen | | unverändert |

Der Balance-Report (1000 Ebenen) ist gleich: Er rechnet nur die Schlüssel aus Zufall.

### Weniger und seltenere gute Kisten – 10.12.2026 (Issue #975, vorläufig)

**Anlass:** Zwei Urteile des Menschen. Erstens: „Alle Kisten sollten (solange pool vorhanden) items/Waffen dropen, bis auf die Beggars Chest“. Zweitens, nachdem die erste Fassung die Beute je Lauf auf Ø 5,8 Stücke gehoben hatte: „Weniger Kisten spawns und Gute kisten spawnen seltener“, „so angepasst, dass das target erreicht wird“. Das Ziel ist der Korridor aus #974: 2 bis 4 Stücke je Ebene, Kisten und Gorm zusammen. **Alle neuen Werte sind vorläufig** (bis zur Balancing-Runde vor dem Release).

**Bestand vorher (wo Zahl und Stufe der Kisten festgelegt werden):** [`ChestPlacement.Place`](../src/SilverAndAsh.Core/World/ChestPlacement.cs) beim Bau der Ebene. Kampfräume bekommen eine Kiste mit Chance `chests.combatRoomChance` (0,25), Schatzräume `treasureChestsMin..Max` (1 bis 2), jeder Geheimraum eine. Die Stufe würfelt `PickTier` aus den Anteilen je Stufe (`combatShareNear/Far`, `treasureShare`, `lockedTreasureShare`, `secretShare`). Schloss, Silber und Fläschchen würfelt `Roll`. Die Ausrüstung entscheidet erst beim Weltbau `LootPlan` (Korridor 2 bis 4). Gemessen über Seeds 1..200: **Kisten je Lauf Min 4, Median 7, Max 11 (Ø 7,1)**, davon gute Kisten (Guard, King, Vampire) Ø 4,53.

**Die Regel bleibt, der Weg ist ein anderer:** Jede Kiste außer der Beggar's Chest gibt ein Stück, solange der Topf reicht ([`LootPlan.ChestsGivingEquipment`](../src/SilverAndAsh.Core/Gameplay/LootPlan.cs)). Damit der Korridor trotzdem hält, gibt es weniger Kisten und weniger gute:
- `combatRoomChance` 0,25 → **0,15**; `treasureChestsMax` 2 → **1** (ein Schatzraum hat eine Kiste).
- Anteile verschoben: Beggar's Chest häufiger (Kampfraum 0,70/0,55 → **0,80/0,65**; Schatzraum 0,20 → **0,40**), Guard's seltener (0,27/0,37 → **0,18/0,28**; Schatzraum 0,45 → **0,35**), King's seltener (0,03/0,08 → **0,02/0,07**; Schatzraum 0,30 → **0,20**). Vampire's und Geheimraum-Anteile unverändert.
- Neuer Wert **`goodChestsMax` = 3**: höchstens so viele Kisten über der Beggar's Chest je Ebene. Was darüber läge, wird beim Platzieren zur Beggar's Chest an derselben Stelle (niedrigste Stufe zuerst, innerhalb der Stufe die zuletzt platzierte); die Kiste eines Geheimraums wird nie umgewandelt. Der Raum bleibt ein Kistenraum, keine Kiste ist leer, und der Korridor hält: 3 gute Kisten + Gorm = 4 Stücke höchstens, mit Beggar's Chests aus dem Plan nie mehr als der Höchstwert (`ChestsGivingEquipment` begrenzt sie).
- `equipmentChance` je Stufe (0,3 / 0,5 / 0,8 / 1): Für Guard, King und Vampire **wirkungslos** (die Stufen geben immer, nur der leere Topf macht eine Kiste leer); sie bleiben in `balance.json` stehen, damit die Datei zur Beggar's Chest passt (dort gilt 0,3 weiter) und kein Format bricht. Entfernen wäre eine eigene Aufräum-Änderung.

**Vorher/Nachher** (Seeds 1..200, `dotnet run -c Release --project tools/SilverAndAsh.LootReport -- --seeds 1..200`, main gegen diesen Zweig):

| Maß (je Lauf) | Vorher (main) | Nachher | Änderung |
|---|---|---|---|
| Kisten (Min / Median / Max, Mittel) | 4 / 7 / 11, 7,1 | 3 / 5 / 8, 4,9 | −30 % |
| Gute Kisten (Mittel) | 4,53 | 2,68 | −41 % |
| – Guard / King / Vampire | 2,45 / 1,77 / 0,31 | 1,12 / 1,33 / 0,23 | |
| Beggar's Chests | 2,58 | 2,26 | |
| Ausrüstung (Stücke) | 2–4, 3,79 | 3–4, 3,86 | Korridor 2–4 hält in 200 von 200 Läufen |
| Läufe mit 4 Stücken | 163 | 172 | |
| Waffen / Gegenstände (Mittel) | 1,27 / 2,52 | 1,25 / 2,61 | |
| **Silber** (Mittel, Min–Max) | 443,6 (312–717) | **373,8 (285–512)** | **−16 %** |
| **Blutfläschchen** (Mittel) | 10,30 | **9,74** | **−5 %** |
| Schlüssel (Mittel) | 6,34 | 5,88 | −7 % |
| Munition | 3,28 | 3,28 | gleich |
| Schlösser in Schatzräumen (Median, Max) | 2, 5 | 2, 3 | |

**Was weniger Kisten für Silber und Fläschchen heißt:** Das Silber sinkt um rund 70 je Lauf (−16 %); der Gegner-Anteil (Ø 95) und Gorms (Ø 124) bleiben, ausgefallen ist Kisten-Silber, vor allem aus Kampf- und Schatzräumen (Kampfraum Ø 66 → 36, Schatzraum Ø 109 → 70). Die Fläschchen sinken kaum (−5 %), weil der größere Teil von den Gegnern kommt (Ø 7,2 von 10,3); die gute Kiste mit der höchsten Fläschchen-Chance (Vampire 1,0, King 0,5) wird seltener, die Beggar's Chest (0,1) häufiger. Wer die Silber-Wirtschaft halten will, muss `silverMin/Max` der Kisten oder die Gegner-Drops anheben; das ist eine Entscheidung für die Balancing-Runde, hier nicht angefasst.

**Grenzen (ehrlich):** Gemessen wird die feste Reihenfolge des Werkzeugs, jede Kiste wird geöffnet. Ein Spieler, der Kampfraum-Kisten nicht aufdeckt, findet weniger. Nur Ebene 0 existiert; mit weiteren Ebenen und dem Händler muss der Korridor neu gemessen werden. Ist der Topf leer, gibt die Kiste Silber ein zweites Mal (unverändert).

### Beute-Messung über 200 Seeds – 09.12.2026 (Issue #974, nur Messung, nichts geändert)

**Anlass:** Der Mensch sagt: „Lootdrops sind zu Random“. Dieser Abschnitt misst, was über viele Seeds wirklich fällt. Es ändert sich weder Spielverhalten noch `assets/balance.json`.

**Aufruf:** `dotnet run -c Release --project tools/SilverAndAsh.LootReport -- --seeds 1..200` (Optionen: `[balance.json] [--seeds N | A..B] [--format md|csv] [--out Datei]`; CSV hat eine Zeile je Seed und Quelle). Der Lauf dauert etwa 5 s. Die Rechnung steht in [`LootReport.cs`](../src/SilverAndAsh.Core/Balancing/LootReport.cs), das Tool in [`tools/SilverAndAsh.LootReport`](../tools/SilverAndAsh.LootReport/Program.cs); getestet in `LootReportTests`. Das Tool gehört nicht zum Release.

**Methode:** Es baut je Seed die echte Ebene 0 (`LevelZero.NewRun`, `Balance.Default`) und spielt den echten Ablauf der Welt: Gegner sterben über `TakeDamage` (die Drops würfelt `GameWorld.DropFromTheDead`), das Betreten der Räume räumt Arenen, lässt Raumschlüssel fallen und hebt Kisten, geöffnet werden die Kisten mit einem echten `Interact`-Tick, Gorm fällt zuletzt. Keine nachgebaute Formel; der Zufall kommt allein aus dem Seed im Spielzustand.

**Was die Messung nicht abdeckt (ehrlich):**
- **Die Beute hängt davon ab, wie gespielt wird.** Gemessen wird *eine feste Reihenfolge*: erst alle Gegner, dann die Räume nach Nummer mit ihren Kisten, Gorm zuletzt, und **jede Kiste wird geöffnet** (jede hat einen Schlüssel). Silber der Gegner und die Ausrüstung aus dem `LootPool` (jedes Stück nur einmal) kommen aus gemeinsamen Zufallsströmen; andere Reihenfolge oder ausgelassene Kisten verschieben, *was* fällt, nicht die Größenordnung. Der Spieler lässt in der Wirklichkeit Kisten aus, also liegt die echte Beute eher darunter.
- Kein Spielgeschick, kein Schaden, kein Tod; Ghul-Varianten und Schlüsselwürfe sind dabei.
- Der Zugang zum Geheimraum (bröckelnde Wand, #985) wird nicht abgelaufen; der Spieler steht direkt im Raum.
- Der Händler ist nicht abgebildet. Nur Ebene 0 existiert; „je Ebene“ heißt hier „je Seed“.
- Kisteninhalt (Stufe, Schloss, Silber, Trank) steht schon beim Bau der Ebene fest; nur die Ausrüstung wird beim Öffnen gezogen.

#### Ergebnis (Seeds 1..200, alle 1420 Kisten geöffnet; Kisten je Lauf Min 4, Median 7, Max 11)

Summe je Lauf (alle Quellen zusammen; Standardabweichung und Variationskoeffizient gibt das Werkzeug selbst aus):

| Wert (Summe je Lauf) | Min | Median | Max | Mittel | Standardabw. | Variationskoeffizient | Läufe mit 0 |
|---|---:|---:|---:|---:|---:|---:|---:|
| Waffen | 0 | 1 | 4 | 1,49 | 1,02 | 0,69 | 19 % |
| Gegenstände | 0 | 3 | 7 | 3,2 | 1,23 | 0,38 | 1 % |
| Silber | 309 | 443,5 | 673 | 444,71 | 63,08 | 0,14 | 0 % |
| Blutfläschchen | 4 | 11 | 20 | 10,73 | 2,95 | 0,27 | 0 % |
| Munition | 0 | 3 | 8 | 3,2 | 1,74 | 0,54 | 4 % |
| Schlüssel | 0 | 4 | 11 | 4,38 | 2,30 | 0,53 | 4 % |

Ausrüstung je Lauf (Waffen plus Gegenstände): Mittel 4,68, Standardabweichung 1,51.

| Stücke | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Läufe | 2 | 13 | 28 | 50 | 46 | 42 | 12 | 5 | 2 |

Nach Quelle (jeweils **Summe je Lauf und Quelle**, nicht je Kiste: Min / Median / Max; Waffen im Mittel und Anteil Läufe ohne). Eine 0 heißt, dass der Lauf aus dieser Quelle nichts hatte, etwa keine Kampfraum-Kiste (Seed 64); einzelne Kisten sind nie leer, ihr Silber liegt je Stufe zwischen `silverMin` und `silverMax` (10 bis 120):

| Quelle | Silber | Waffen (Mittel, Läufe ohne) | Gegenstände (Mittel) |
|---|---|---|---|
| Gegner | 52 / 95 / 139 | 0 | 0 |
| Kampfraum-Kisten | 0 / 59 / 194 | 0,36 (67 %) | 0,87 |
| Schatzraum-Kisten | 27 / 106 / 234 | 0,55 (54 %) | 1,19 |
| Geheimraum-Kisten | 20 / 44,5 / 120 | 0,22 (79 %) | 0,50 |
| Gorm | 100 / 126 / 150 | 0,36 (64 %) | 0,64 |

Gegner geben außerdem Blutfläschchen (Median 7), Munition (3) und Schlüssel (3); geräumte Räume geben Schlüssel (Median 1, 23 % der Läufe keinen). Ohne Waffe aus Kisten (Gorm nicht gezählt) bleiben 58 von 200 Läufen.

Stufe der gefundenen Stücke nach Herkunft (alle Läufe zusammen):

| Herkunft | Worn | Forged | Royal | Vampiric |
|---|---:|---:|---:|---:|
| Beggar's Chest | 142 | 14 | 0 | 0 |
| Guard's Chest | 0 | 212 | 31 | 0 |
| King's Chest | 0 | 0 | 249 | 27 |
| Vampire's Chest | 0 | 0 | 0 | 61 |
| Gorm | 0 | 0 | 152 | 48 |

Kistenstufen je Lauf laut Balance-Report: Beggar 2,6 (0–7), Guard 2,44 (0–6), King 1,77 (0–4), Vampire 0,31 (0–2); verschlossene Kisten im Mittel 2,62 (0–6), erwartete Schlüssel 4,46, Schlüssel je Schloss 0,44–5,42.

**Ausreißer (Seed, Wert):**

| Maß | Wenigste | Meiste |
|---|---|---|
| Stücke Ausrüstung | 55 (1), 105 (1), 2 (2) | 4 (9), 68 (9), 5 (8) |
| Silber | 151 (309), 15 (311), 110 (311) | 4 (673), 78 (601), 191 (599) |
| Waffen | 1 (0), 2 (0), 12 (0) | 4 (4), 68 (4), 78 (4) |

Die vollständigen Tabellen je Quelle liefert das Tool (`--format md`), die Rohdaten je Seed `--format csv`.

#### Vorschlag der Leitung – Stand 09.12.2026

Jede Regel nennt den Messwert, auf dem sie ruht. Am 09.12.2026 hat der Mensch geurteilt; umgesetzt im Abschnitt *Beute-Regeln* darüber:
- Regel 1: **bestätigt**.
- Regel 2: **geändert**, Korridor 2 bis 4 statt 3 bis 6.
- Regel 3: **bestätigt**.
- Regel 4: **nicht gebaut**.
- Regel 5: **eingeschränkt** auf die Schatzräume; nicht für den Geheimraum und nicht für Gegner-Drops.

1. **Mindestens eine Waffe je Ebene.** 19 % der Läufe (38 von 200) finden gar keine Waffe, die Seeds 1, 2 und 12 gleich zu Beginn; Waffen schwanken am stärksten (Variationskoeffizient 0,69, Spanne 0–4).
2. **Ein Korridor für Ausrüstung je Ebene** (etwa 3 bis 6 Stücke, durch ein Mindest-/Höchstmaß im `LootPool`). Heute reicht es von 1 (Seeds 55, 105) bis 9 (Seeds 4, 68); 34 von 200 Läufen liegen außerhalb von 3 bis 6.
3. **Gorms Stück als festes Muster statt Münzwurf.** Seine Beute ist zu 64 % ein Gegenstand und nur zu 36 % eine Waffe; die Stufe ist schon fest (Royal 152, Vampiric 48). Vorschlag: Gorm gibt eine Waffe, wenn der Lauf bis dahin keine fand, sonst einen Gegenstand.
4. **Munition je Lauf sichern.** Munition fällt nur aus Gegnern (Mittel 3,2, Spanne 0–8); 4 % der Läufe (8 von 200) bekommen keine, und die Streuung ist mit 0,54 die zweithöchste nach den Waffen (0,69). Vorschlag: ein Zähler über die besiegten Gegner, der nach einer festen Zahl ohne Treffer eine Munition garantiert, statt jede einzeln zu würfeln.
5. **Schlüssel für verschlossene Kisten sichern.** 4 % der Läufe haben 0 Schlüssel, die Schlüssel je Schloss reichen von 0,44 bis 5,42, und die Summe streut mit 0,53 fast so stark wie die Munition. Vorschlag: mindestens so viele Schlüssel erreichbar, wie es Schlösser gibt.

Gestrichen gegenüber der ersten Fassung: ein Silber-Boden je Kiste. Das Silber einer Kiste ist nie leer (mindestens `silverMin` 10), und das Silber je Lauf streut mit 0,14 am wenigsten; die Messung stützt dort keine Regel.

Nicht vorgeschlagen, aber gemessen: Beggar-Kisten heben ihre Stufe in 14 von 156 Fällen (9 %) um eine Stufe an.

### Runde 5 – 01.12.2026 (vor dem Release, Issue #205, eine Wertänderung, vorläufig)

**Anlass:** Balancing-Runde vor dem Release, Stand `main` 3dc0b270. Neu seit Runde 4: Keule, Jägeraxt, Peitsche, Gewehr, Donnerbüchse, Pflockarmbrust, Wurfmesser, acht Items, starke Ghule und die Statuseffekte.

**Werte:** Genau **ein Wert geändert**: `keys.enemyChance` 0,025 → 0,01 (in `assets/balance.json` und als Standard in `Balance.cs`), **vorläufig (Entscheidung der Leitung, Spieltest steht aus)**. Spieldauer laut Report **vorher und nachher 10,93 min** (Länge bleibt, wie vorgegeben).

#### Designziele (Konzept 2)

Jedes Ziel sagt, wofür es da ist und woran man es misst. **„vorläufig“** = Vorschlag der Code-Sitzung, noch kein Urteil des Menschen. Das Wort „Beleg“ nennt, was den Wert heute zeigt; **Berechnung** heißt: von Hand aus `balance.json` gerechnet, nicht gemessen.

| Ding | Ziel | Beleg heute | Stand |
|---|---|---|---|
| Silberklinge | Startwaffe im Nahkampf: verlässlich, mittlere Reichweite, nie die beste Wahl, nie nutzlos. Beleg: `fight`-Bot räumt im Median 3 Kampfräume. | Bot 3,0 (Mittel 2,90, Streuung 1,29); Berechnung etwa 100 Schaden/s, 3 Treffer je Ghul | vorläufig |
| Keule | Langsamer, schwerer Schlag mit Rückstoß: hält Gegner auf Abstand. Beleg: 2 Treffer je Ghul. | Berechnung 91 Schaden/s; kein Bot-Modus | vorläufig |
| Jägeraxt | Breiter Bogen (150°) gegen Gruppen, dafür langsam. Beleg: Bot räumt so viel wie die Klinge. | Bot 3,0 (Mittel 3,11, Streuung 0,88); Berechnung 100 Schaden/s | vorläufig |
| Peitsche | Reichweite (6) und Heranziehen statt Wucht. Beleg: Bot knapp unter der Klinge (er zieht nicht), Effekt etwa alle 3,5 s. | Bot 2,5 (Mittel 2,56); Berechnung 64 Schaden/s, 0,29 Effekte/s | vorläufig |
| Pistole | Startwaffe auf Distanz: Kopfschuss lohnt (seit #1551: Krit-Schaden 150 %, vorher x3), Nachladen kostet. Beleg: Bot räumt weniger als die Nahkämpfer. | Bot 2,0 (Mittel 2,30, Streuung 1,13); Berechnung 50 Schaden/s | vorläufig |
| Gewehr | Genauer, langsamer Schuss mit Durchschlag; Kopfschuss tötet einen Ghul. Betäubung löst aus und ist erkennbar. | Berechnung 57 Schaden/s, 0,11 Effekte/s; Tester: 16 m unverändert 0,161 | Stun erkennbar: Urteil des Menschen zum Bild (#884, 2026-11-30), kein Urteil über Stärke oder Häufigkeit; Stärke vorläufig |
| Donnerbüchse | Starke Waffe auf kurze Distanz; **der Effekt gilt je Kugel**, das ist gewollt („ein Bonus für eine Donnerbüchse mit Effekt“, Mensch, 2026-11-30). Beleg: Tester-Zahlen unten. | Effekt je Schuss 0,43 bei 4 m, 0,30 bei 6 m, im Nahbereich bis 0,77 (neun Kugeln, 1−0,85⁹); Berechnung etwa 0,24 Effekte/s bei 4 m | Kugelregel: Urteil des Menschen; Stärke vorläufig |
| Pflockarmbrust | Seltene Waffe: ein Schuss, hoher Schaden, Durchschlag durch eine Reihe. Beleg: tötet einen Ghul mit einem Treffer. | Bot 2,0 (Mittel 2,10, Streuung 1,21), der Bot reiht keine Gegner auf; Berechnung 33 Schaden/s mal Reihe | vorläufig |
| Wurfmesser | Drei Messer, die abprallen und stecken bleiben: Streuschaden aus der Ferne. Beleg: `knives`-Modus ohne Befund. | 6 Läufe: 6336 geworfen, 11 964 Abpraller, 1936 Nachladungen; Berechnung etwa 68 Schaden/s | vorläufig |
| Ghul | Der Normalgegner: stirbt in 2 bis 3 Treffern der Nahwaffen, bedroht aber im Rudel. Beleg: Report „Ghule“ und „Gegner-Leben“. | 73,3 je Ebene, 100 Leben | vorläufig |
| Starker Ghul | Seltener, zäher Gegner (doppeltes Leben, 1,25-facher Schaden) für Abwechslung, **nur weit vom Start**; trägt öfter einen Schlüssel (25 %). Beleg: Report „Ghoul variants“. | 9,0 je Ebene; Schlüsselzahl siehe Wette 1 (Gegner-Schlüsselchance jetzt 1 %) | Ort: Urteil des Menschen („Weit vom Start“); Rest vorläufig |
| Fledermaus | Schnell und schwach (40 Leben): zwingt zum Zielen, kein Dauerbrenner. Beleg: Report „Bats“. | 23,5 je Ebene | vorläufig |
| Gorm | Ziel des Laufs: Kopf als Schwachstelle (x1,5), langer Kampf (3600 Leben). Beleg: kein Bot spielt ihn aus. | **nicht gemessen** (offen) | vorläufig |
| Wanderstiefel | Kleine Dauerhilfe: 10 % schneller. Beleg: Report „Zeit: Gehen“ (liest Items nicht). | **nicht gemessen** | vorläufig |
| Eisenflasche | Blutfläschchen heilen 50 % mehr: lohnt, wenn man Fläschchen findet. Beleg: Report „Health healed“ mal 1,5 (Berechnung). | Berechnung etwa +142 Heilung (285 × 0,5), also rund 427 statt 285 | vorläufig |
| Silberrosenkranz | Jede Tötung heilt 3: belohnt Rudelkämpfe. Beleg: Berechnung etwa 290 Heilung je Ebene bei 97 Gegnern. | Wert aus ADR 0005 (Wert des Menschen) | Wert: Entscheidung des Menschen; Ziel vorläufig |
| Schnellzieh-Holster | Fernwaffen laden 30 % schneller: Waffenwahl für Schützen. Beleg: Nachladezeit mal 0,7 (Berechnung). | **nicht gemessen** | vorläufig |
| Klingenparade | Nahkampf zerschlägt Blutbolzen: ein Gegenmittel gegen Fernangriffe. Beleg: Test, kein Report. | **nicht gemessen** | vorläufig |
| Jägerauge | +50 Prozentpunkte Krit-Schaden bei Kopftreffern (#1551): belohnt Zielen. Beleg: Berechnung (150 % wird 200 %). | **nicht gemessen** | vorläufig |
| Blutegel (Item) | Heilt 5 % des ausgeteilten Schadens: soll Heilung bringen, ohne die Fläschchen zu ersetzen. Beleg: Berechnung 5 % von etwa 12 768 = etwa 640 Leben je Ebene, wenn von Anfang an getragen. | **Offen:** das ist mehr als doppelt so viel wie die Fläschchen (285) | vorläufig |
| Aschenherz | Einmal Tod abwenden (30 Leben): ein Sicherheitsnetz. Beleg: Test, kein Report. | **nicht gemessen** | vorläufig |
| Blutfläschchen | Hauptquelle der Heilung: 30 Leben, im Schnitt etwa das Dreifache des Maximums je Ebene. Beleg: Report „Healed / max health“. | 2,85 | vorläufig |
| Geweihte Munition | Seltene Hilfe für die Fernwaffen. Beleg: Test, kein Report. | **nicht gemessen** | vorläufig |

23 Designziele; **Urteile des Menschen** liegen nur zu diesen Dingen vor: Kugelregel der Donnerbüchse (nur die Regel, nicht ihre Stärke), Stun am Gewehr erkennbar (Bild-Urteil, #884), Ort des starken Ghuls, Wert des Rosenkranzes (ADR 0005); **alle übrigen Ziele und alle Zahlenwerte sind vorläufig.** Zu den Zahlen selbst hat der Mensch bisher kein Urteil gegeben.

#### Messungen

**Gemessen und gerechnet:** Der Balance-Report ist ein Erwartungswert-Modell über erzeugte Ebenen, kein gespielter Lauf (die Zeit schätzt er etwa mit dem Schaden der Klinge je Sekunde). Bot-Läufe und `runs.log` sind gespielt; „Berechnung“ in den Tabellen ist von Hand aus `balance.json` gerechnet.

**Report vorher (500 Ebenen, `main`):** 13,0 Kampfräume, 96,78 Gegner (davon 9,01 starke Ghule), Gegner-Leben mit Gorm 12 768, Erfahrung 2668, Stufe 9,33, Silber 323, Schlüssel 5,85, Schlösser 3,62, **Schlüssel je Schloss 1,90 (0,66 bis 8,03)**, Kisten 7,18, Ausrüstung 4,76, Heilung 285 (2,85-mal Maximum), Zeit Gehen 8,8 min, Kämpfen 2,13 min, **gesamt 10,93 min**.

**Bot `fight`, Seeds 1 bis 20, ein Schlag mit dem Bot (Untergrenze, der Bot wählt keine Waffe, zieht mit der Peitsche nicht, reiht keine Gegner auf):** kein Lauf gewonnen, 0 Befunde, Exit 0. Mehrere Zeilen je Waffe ließen sich nicht auswerten; die Zahlen unten sind aus den ausgewerteten.

| Waffe | Median geräumte Kampfräume | Mittel | Streuung | Median Dauer |
|---|---|---|---|---|
| Silberklinge | 3,0 | 2,90 | 1,29 | 59,9 s |
| Pistole | 2,0 | 2,30 | 1,13 | 50,2 s |
| Jägeraxt | 3,0 | 3,11 | 0,88 | 59,6 s |
| Peitsche | 2,5 | 2,56 | 1,04 | 55,0 s |
| Pflockarmbrust | 2,0 | 2,10 | 1,21 | 60,5 s |

Läufe je Waffe: Klinge 20, Pistole 20, Armbrust 20, Axt 19, Peitsche 18 (je Waffe wurden einzelne Zeilen nicht ausgewertet). Standardfehler des Mittels: Klinge 0,29, Pistole 0,25, Axt 0,20, Peitsche 0,25, Armbrust 0,27. **Klinge, Axt und Peitsche liegen innerhalb des Rauschens beieinander** (Klinge gegen Axt etwa 0,6 Standardfehler der Differenz). **Pistole und Armbrust räumen weniger** als Axt und Klinge: Axt gegen Pistole etwa 2,5 Standardfehler der Differenz, Klinge gegen Pistole 1,6, Klinge gegen Armbrust 2,0. Das stützt das Ziel „Pistole räumt weniger als die Nahkämpfer“, ist aber bei 18 bis 20 Läufen und einem Bot, der nur Untergrenzen liefert, kein Beleg für eine Wertänderung; eine Änderung nach diesen Zahlen wäre nicht begründet. Keule, Gewehr, Donnerbüchse und Wurfmesser spielt `fight` nicht.

**Bot `knives`, Seeds 1 bis 6:** 0 Befunde; 6336 geworfen, 11 964 Abpraller, 370 im Ziel steckend, 5673 im Stein, 1936 Nachladungen.

**Donnerbüchse gegen Peitsche und Axt (Effekt je Sekunde, Berechnung; Tester-Messung aus #205):** Donnerbüchse 4 m 189/1187 = 0,159 vor und 510/1187 = 0,430 nach #887 (Schüsse mit Effekt), 6 m 171/1077 = 0,159 vor und 320/1077 = 0,297 nach; Gewehr 16 m unverändert 0,161. Je Sekunde ergibt das für die Donnerbüchse etwa 0,24 (4 m) und 0,17 (6 m), für die Peitsche 0,29 und die Axt 0,25. **Die Donnerbüchse ist damit kein Ausreißer nach oben**; die Trefferchance bleibt, wie sie ist (Vorgabe der Leitung für diese Runde, vorläufig; sie ist ein Wert je Stufe, `weaponHitChance.forged`, keine Eigenschaft der Donnerbüchse). Sie fällt nur in der Nähe auf (bis 0,77 je Schuss).

**`runs.log`** (`%LOCALAPPDATA%\SilverAndAsh\runs.log`, 76 Zeilen, letzter Eintrag 30.11. 20:44), neu ausgezählt: **26 Siege und 50 Niederlagen insgesamt, davon 2 Siege seit Runde 4** (26.11. und 30.11.). Dauer der 8 Siege seit dem 19.11. (Minuten:Sekunden Spielzeit, keine Uhrzeiten): 7:39, 8:40, 9:47, 10:39, 10:52, 10:58, 11:08 und 13:18, **Median 10:45** und damit nahe an der Schätzung von 10,93 min. Der Sieg vom 30.11. dauerte 13:18 (81 Ghule, 21 Fledermäuse, Schaden genommen 243, Silber 564), der vom 26.11. 10:39 (Schaden genommen 205). Die fünf Niederlagen vom 30.11. dauerten 3:03 bis 7:38. Achtung: Die Läufe vor Runde 4 stammen aus älteren Ständen des Spiels. Ob sich ein Durchlauf richtig anfühlt, sagt `runs.log` nicht; das urteilt der Mensch im Spieltest.

#### Wetten (Konzept 3)

| Nr. | Wert | Vorher → nachher | Erwartung | Ergebnis (Report) | Gegenprobe |
|---|---|---|---|---|---|
| 1 | `keys.enemyChance` | 0,025 → 0,01 | „Schlüssel je Schloss“ geht von 1,90 auf etwa 1,5, „Schlüssel (erwartet)“ von 5,85 auf etwa 4,5; alle anderen Zeilen und die Zeit bleiben | **Eingebaut, vorläufig (Entscheidung der Leitung, Spieltest steht aus).** Report im Repository, 500 Ebenen: Schlüssel 5,85 → **4,53** (min 2,59, max 7,74), Schlüssel je Schloss 1,90 → **1,47** (0,44 bis 6,66). Schlösser 3,62, Kampfräume, Gegner (96,78), Silber (323), Ausrüstung (4,76), Heilung (285) und Zeit (**10,93 min**, Gehen 8,8, Kämpfen 2,13) unverändert. Zum Vergleich mit Kopie der Datei: 0,015 gibt 4,97 und 1,61; 0,005 gibt 4,09 und 1,33. | Nur die Datei auf 0,01 geändert: `The_shipped_file_holds_exactly_the_standard_values` wird rot (Erwartet `EnemyChance = 0,025`, tatsächlich 0,01). Mit `Balance.cs` zusammen grün. Mit 0,025 liefert der Report wieder 5,85 und 1,90. |

**Warum die Wette Nr. 1:** ADR 0005 sagt „im Schnitt etwa so viele Schlüssel wie Schlösser“; die Runden 1 bis 3 nahmen 1,14 bis 1,32 hin. Seit den starken Ghulen (#336, 25 % Schlüsselchance) lag der Wert bei 1,90, fast doppelt so viele Schlüssel wie Schlösser. Der Wert steht an zwei Stellen (Datei und Standardwert in `Balance.cs`); die Leitung hat dafür genau diese eine Zeile in `src/` freigegeben. Mit 1,47 liegt das Verhältnis der Mittelwerte (4,53 zu 3,62) bei etwa 1,25. Der starke Ghul behält seine 25 % (Issue #336), `roomChance` bleibt 0,1.

Weitere Änderungen unterbleiben, weil Messung und Ziel nicht auseinanderlaufen oder nichts belegt ist: Waffen (Bot-Unterschiede sind Rauschen), Donnerbüchse (Absicht, kein Ausreißer), Rosenkranz (Wert des Menschen, ADR 0005).

**Offen und vorläufig:**
- **„Ein Durchlauf fühlt sich richtig an“** (Abnahmekriterium von #205) bleibt offen: Es braucht den Spieltest des Menschen.
- **Blutegel (Item):** Rechnerisch etwa 640 Leben je Ebene gegen 285 aus Fläschchen. Der Report liest Items nicht; ob das im Spiel zu stark wirkt, entscheidet der Spieltest.
- **Pflockarmbrust:** Der Bot reiht keine Gegner auf, ihre Stärke ist per Bot nicht messbar.
- **Peitsche:** Der Bot zieht nicht, der Wert ist eine Untergrenze.
- **Gorm, Items (außer Rechnung), geweihte Munition:** nicht per Bot oder Report messbar; kein Bot-Modus kämpft einen ganzen Lauf bis zum Sieg (0 Siege in 20 Seeds je Waffe).
- **Keule, Gewehr, Donnerbüchse:** `fight` kennt sie nicht; nur Berechnung und Tester-Zahlen.
- **Wette 1** ist vorläufig; ob 1,47 Schlüssel je Schloss sich im Spiel richtig anfühlt, urteilt der Mensch im Spieltest.

### Zwischenschritt – 28.11.2026 (#822, Wurfmesser prallen ab, vorläufig)

**Anlass:** Issue #822. Ein Wurfmesser prallt von Stein ab, solange es keinen Gegner getroffen hat.

| Wert | vorher | nachher | warum |
|---|---|---|---|
| `knifeFlight.ricochets` | – (das Messer blieb im ersten Stein stecken) | 2 (**vorläufig**) | Wert aus dem Issue: zweimal abprallen, der dritte Stein hält das Messer. Bei 30 m/s und 40 m Reichweite reicht das in den Räumen des Spiels (Kanten bis etwa 20 m) für einen Wurf über die Bande und zurück. `0` schaltet das Abprallen ab |

`ricochets` darf 0 sein, aber nicht negativ. Sonst warnt der Lader und nimmt den Standardwert.

**Vorläufig festgelegt (von der Leitung):** voller Schaden nach dem Abprallen, kein Tempoverlust (deshalb gibt es dafür keinen Wert in der Datei), der Werfer wird nicht getroffen (Spieler sind für Messer keine Ziele; das Messer fliegt durch ihn hindurch). **Vorläufig von der Code-Sitzung:** Die Reichweite zählt über den ganzen Weg, ein Abpraller schenkt keine neue. Nach dem Abprallen fliegt das Messer im selben Tick den Rest seiner Strecke. Ein Messer, das schon im Stein startet (Werfer steht an der Wand), bleibt dort stecken, ohne abzuprallen. Der Abpraller klingt wie das Messer in Stein (#820), ohne Spur an der Wand.

**Report:** `BalanceReport --compare` mit der Datei von `main` (`cc0e5d91`) gegen diesen Schritt, 500 Ebenen: jede Zeile gleich, Unterschied überall 0,0. Der Report rechnet keine Würfe.

**Bot-Lauf:** `BotRun knives --seeds 1..6` mit den neuen Prüfungen (kein Messer prallt öfter ab, als die Datei erlaubt; die Abpraller sind von 1 an gezählt; die Richtung hat Länge 1; kein Messer im Stein): 0 Befunde bei 6336 Würfen, 11962 Abprallern, 5674 Messern im Stein und 370 im Ziel.

**Offen:** Ob zwei Abpraller mit vollem Schaden zu stark sind (ein Messer hat 90 Schaden und in einem engen Gang drei Wege zum Gegner), zeigt der Spieltest.

### Zwischenschritt – 28.11.2026 (#815, Klang des Brunnens, vorläufig)

**Anlass:** Issue #815. Der Brunnen bekommt seine drei abgenommenen Klänge; dafür braucht der Spielkern einen Glückswurf und das Wasser eine Reichweite.

| Wert | vorher | nachher | warum |
|---|---|---|---|
| `well.luckChance` | – | 0,5 (**vorläufig**) | Die Regeln des Brunnens (#438) sind offen. Bis dahin hat jeder zweite Wurf Glück, damit im Spieltest beide Fälle zu hören sind. Ausgeteilt wird nichts |
| `well.waterRange` | – | 8 m (**vorläufig**) | „nur im Nahbereich“: Die allgemeine Hörweite ist 30 m (`hearing.range`). Das Gurgeln liegt im Mittenband, das das Ambiente freihält (Audio Bible, Regel 6), und soll deshalb nicht den ganzen Raum füllen. Voll bis 2 m (`hearing.nearDistance`), dann mit derselben Biegung wie jeder Klang: 4 m etwa 0,54, 5 m etwa 0,35, 6 m etwa 0,19 |
| `well.waterVolume` | – | 1 (**vorläufig**) | Die Datei ist selbst leise (Spitze −18,0 dBFS, Mittel −36,2 dBFS, rund 12 dB unter dem Wurf); lauter als die abgenommene Probe wird sie nicht (Höchstwert 1) |

`luckChance` und `waterVolume` dürfen 0 sein und höchstens 1; `waterRange` muss größer als 0 sein. Sonst warnt der Lader und nimmt den Standardwert.

**Report und Bot-Läufe:** vom Tester gelaufen (Bericht am PR #817): `BotRun all --seeds 1..6`, `fight --seeds 1..6`, `seeds --seeds 1..1000` und `BalanceReport` geben auf `main` (`ab3658b7`) und mit diesem Schritt Zeile für Zeile dieselbe Ausgabe, 0 Befunde. Die Bots benutzen den Brunnen nicht.

**Der Wurf ändert keinen Kampf:** Das Glück hat einen eigenen, aus dem Seed der Welt abgeleiteten Zufallsstrom (`_wellRandom` in `GameWorld`, wie Beute und Streuung). In der ersten Fassung zog der Wurf aus dem Strom der Kämpfe; danach flogen die Fledermäuse bei 23 von 60 Seeds anders als ohne Wurf (Befund des Testers). Jetzt vergleicht ein Test dieselbe Welt mit und ohne Wurf Tick für Tick.

**Offen:** Ob das Gurgeln zu laut oder zu leise ist und ob 8 m passen, urteilt der Mensch im Spieltest (Prüfstrecke, Station 5).

### Zwischenschritt – 28.11.2026 (#204, Wurfmesser, vorläufig)

**Anlass:** Issue #204, Teil 1 (Regeln). Neue Fernwaffe der Stufe Vampiric: hoher Schaden, niedrige Feuerrate, und als einzige Fernwaffe echte Geschosse statt Sofort-Treffer. Neuer Block `throwingKnives` (gleiche Werte wie jede Fernwaffe) und neuer Block `knifeFlight` für den Flug.

| Wert | vorher | nachher | warum |
|---|---|---|---|
| `knifeFlight.speed` | – | 30 m/s (**vorläufig**) | Wert aus dem Issue („etwa 30 m/s“), das 2,5-Fache des Blutbolzens (12 m/s). Ein Messer fliegt je Tick 0,5 m; auf 6 m zu einer kreisenden Fledermaus (3 m/s) braucht es 12 Ticks, in denen sie 0,6 m weiter ist – mehr als ihr Radius (0,35 m), also muss man vorhalten |
| `throwingKnives.damage` | – | 90 (**vorläufig**) | „hoher Schaden“: mehr als das Gewehr (80), weniger als die Armbrust (100). Eine Fledermaus (40 Leben) fällt mit einem Messer, ein Ghul (100 Leben) mit einem Kopftreffer oder zwei Messern |
| `throwingKnives.cooldown` | – | 1 s (**vorläufig**) | „niedrige Feuerrate“: langsamer als Pistole und Armbrust (0,5 bis 0,7 s), schneller als das Gewehr (1,4 s), das sofort trifft |
| `throwingKnives.magazineSize` | – | 3 (**vorläufig**) | eine Hand voll Messer; wer nicht vorhält, hat zwei weitere Würfe, bevor nachgeladen wird |
| `throwingKnives.reloadTime` | – | 2 s (**vorläufig**) | zwischen Donnerbüchse (1,8 s) und Gewehr (2,5 s); deutlich unter der Armbrust (3 s), weil drei Würfe mit Flugzeit schon langsam sind |
| `throwingKnives.range` | – | 40 m (**vorläufig**) | so weit fliegt ein Messer, dann ist es weg (1,3 s Flug). Unter Armbrust (60 m) und Gewehr (80 m): auf diese Entfernung trifft man ein bewegtes Ziel ohnehin kaum |
| `throwingKnives.headshotMultiplier` | – | 2 (**vorläufig**; mit #1551 entfallen) | wie die Armbrust; Gorms Kopf zählt wie bei jeder Fernwaffe |
| `throwingKnives.pierce` | – | 0, fest | ein Messer bleibt im ersten Treffer stecken. Ein Wert über 0 wird abgelehnt |
| `throwingKnives.pellets` / `spread` | – | 1 / 0 | ein Messer je Wurf, gerade aus |
| `knifeFlight.stuckMax` | – | 24 (**vorläufig**) | so viele Messer bleiben in Wänden und Körpern stecken; beim nächsten verschwindet das älteste. Wirkt erst mit der Darstellung (Teil 2) |

`damage` und `spread` dürfen 0 sein, `spread` höchstens 90, `pierce` muss 0 sein. Alle anderen Werte, auch `speed` und `stuckMax`, müssen größer als 0 sein. Sonst warnt der Lader und nimmt den Standardwert.

**Vorläufig festgelegt:** Das Messer fliegt aus den Augen entlang der Blickrichtung, gerade, ohne Schwerkraft, und hat keine Breite (es trifft, was seine Linie kreuzt). Die erste Strecke fliegt es schon im Tick des Wurfs. Am Ende der Reichweite verschwindet es ohne Spur. Ein Messer in einem Gegner wandert mit ihm und verschwindet, sobald er nicht mehr getroffen werden kann (tot oder am Boden).

**Report und Bot-Läufe:** für diesen Schritt nicht gelaufen. Die Messer kommen wie die Armbrust in den Beutevorrat (Kisten und Gorm). Der Kampf-Bot kennt sie noch nicht (er hält nicht vor). Ob 90 Schaden bei einem Wurf je Sekunde passen, zeigt erst ein Spieltest mit Modell und Klang (eigenes Issue).

### Zwischenschritt – 26.11.2026 (#203, Pflockarmbrust, vorläufig)

**Anlass:** Issue #203, Regeln. Neue Fernwaffe der Stufe Vampiric: ein schwerer Pflock je Ladung, der durch jeden Gegner in einer Reihe geht, bis eine Wand oder Säule ihn aufhält; langsames Nachladen. Neuer Block `stakeCrossbow`, gleiche Werte wie jede Fernwaffe.

| Wert | vorher | nachher | warum |
|---|---|---|---|
| `stakeCrossbow.damage` | – | 100 (**vorläufig**) | mehr als das Gewehr (80): ein Pflock tötet einen Ghul (100 Leben) mit einem Körpertreffer. Das gleicht aus, dass nach jedem Schuss nachgeladen werden muss |
| `stakeCrossbow.pierce` | – | 4 = bis zu 5 Gegner (**vorläufig**) | „mehrere Gegner in einer Reihe“; das Gewehr geht durch einen. Jeder Gegner nimmt den vollen Schaden (wie beim Gewehr), jeder höchstens einmal je Pflock |
| `stakeCrossbow.magazineSize` | – | 1 (**vorläufig**) | eine Armbrust hält einen Pflock; jeder Schuss braucht ein Nachladen |
| `stakeCrossbow.reloadTime` | – | 3 s (**vorläufig**) | „langsam“ aus dem Issue: langsamer als jede andere Fernwaffe (Gewehr 2,5 s, Donnerbüchse 1,8 s) |
| `stakeCrossbow.cooldown` | – | 0,5 s (**vorläufig**) | wirkt kaum, weil nach jedem Schuss nachgeladen wird; wie die Donnerbüchse, die auch nur einen Schuss hält |
| `stakeCrossbow.range` | – | 60 m (**vorläufig**) | weit wie für lange Gänge, aber unter dem Gewehr (80 m), das die Waffe für gezielte Fernschüsse bleibt |
| `stakeCrossbow.headshotMultiplier` | – | 2 (**vorläufig**; mit #1551 entfallen) | weniger als das Gewehr (3), weil der Pflock schon den Körper durchschlägt; Gorms Kopf zählt wie bei jeder Fernwaffe |
| `stakeCrossbow.pellets` / `spread` | – | 1 / 0 | ein Pflock, gerade aus |

`damage`, `pierce` und `spread` dürfen 0 sein, aber nicht negativ; `spread` höchstens 90. Alle anderen Werte müssen größer als 0 sein. Sonst warnt der Lader und nimmt den Standardwert.

**Vorläufig festgelegt:** Der Pflock fliegt wie Pistole und Gewehr sofort (kein sichtbares Geschoss wie die Wurfmesser). Er macht in jedem Gegner gleich viel Schaden, nimmt nicht ab. Hält ihn der fünfte Gegner auf, trifft er keine Wand mehr (wie beim Gewehr: nur ein Pflock, der weniger Gegner trifft als er kann, endet in Wand oder Säule).

**Report und Bot-Läufe:** für diesen Schritt nicht gelaufen. Die Armbrust kommt wie Jagdaxt und Peitsche in den Beutevorrat (Kisten und Gorm); ob 100 Schaden je Pflock bei 3 s Nachladen zu stark oder zu schwach sind, zeigt erst ein Spieltest (Modell und Klang folgen im eigenen Issue).

### Zwischenschritt – 26.11.2026 (#196, Items Teil 2, vorläufig)

**Anlass:** Issue #196. Die zweiten vier Items wirken jetzt. Die Werte stehen im Abschnitt `items`.

| Wert | vorher | nachher | warum |
|---|---|---|---|
| `items.huntersEyeCritDamage` (bis #1551 `huntersEyeHeadshot`) | – | 0,5 = +50 Prozentpunkte | Wert aus dem Issue. Er wird seit #1551 zum Krit-Schaden addiert (vorher mit dem Kopfbonus malgenommen) und gilt auch an Gorms Kopf (**vorläufig**). |
| `items.leech.share` | – | 0,05 = 5 % des Schadens heilen | Wert aus dem Issue. Gleicher Weg wie der Waffeneffekt Leech (2,5 %); Bruchteile sammeln sich gemeinsam. Jeder gezählte Treffer heilt, auch Brennpulse und jede Kugel der Donnerbüchse (**vorläufig**). |
| `items.ashenHeartHealth` | – | 30 Leben nach der Rettung | Wert aus dem Issue, höchstens das Höchstleben |
| Parry Shield | – | kein Wert | Der Hieb zerschlägt jeden Blutbolzen im Kegel der Waffe (Reichweite und Winkel der Waffe). |

`huntersEyeCritDamage` und `leech.share` dürfen 0 sein, aber nicht negativ; `leech.share` höchstens 1. `ashenHeartHealth` muss mindestens 1 sein. Sonst warnt der Lader und nimmt den Standardwert.

**Report und Bot-Läufe:** für diesen Schritt nicht gelaufen. Kein Bot-Modus nimmt Items.

**Offen:** Ob 30 Leben nach der Rettung zu viel sind (es kann mehr sein, als der Spieler vor dem Treffer hatte), urteilt der Mensch im Spieltest.

### Zwischenschritt – 25.11.2026 (#202, Peitsche, vorläufig)

**Anlass:** Issue #202, Teil 1 (Regeln). Neue Nahkampfwaffe der Stufe Royal: weit, mittlerer Schaden, zieht Ghule und Fledermäuse heran (Gorm nicht), aufladbar; voll aufgeladen bricht sie rissige Wände. Neuer Block `whip`, neuer Wert `pullTo` in allen Nahkampf-Blöcken.

| Wert | vorher | nachher | warum |
|---|---|---|---|
| `whip.cooldown` | – | 0,7 s (**vorläufig**) | langsamer als die Klinge (0,4), etwas schneller als die Axt (0,8) |
| `whip.damage` | – | 45 (**vorläufig**) | „mittel“ aus dem Issue: zwischen Klinge (40) und Keule (50) |
| `whip.chargeTime` / `chargeMaxMultiplier` / `chargeStaminaSegments` | – | 1 s / 2 / 1 (**vorläufig**) | wie die Keule; voll aufgeladen bricht sie rissige Wände |
| `whip.range` | – | 6 m (**vorläufig**) | „etwa 6 m“ aus dem Issue, mehr als doppelt so weit wie die Klinge (2,5) |
| `whip.angle` | – | 50° (**vorläufig**) | ein schmaler Hieb. 30° verfehlte einen Ghul direkt vor den Füßen (der Kegel misst von 0,6 m hinter den Augen), 50° trifft ihn |
| `whip.knockbackTime` | – | 0,3 s (**vorläufig**) | so lange dauert das Heranziehen |
| `whip.pullTo` | – | 1,5 m (**vorläufig**) | der Gegner landet knapp außerhalb der Klinge vor dem Spieler; wer schon näher steht, bleibt stehen |
| `blade.pullTo`, `club.pullTo`, `huntersAxe.pullTo` | – | 0 | 0 = zieht nicht |

`pullTo` darf 0 sein, aber nicht negativ; `whip.angle` höchstens 180. Außerhalb warnt der Lader und nimmt den Standardwert.

**Vorläufig festgelegt:** Aufgeladen zieht die Peitsche gleich weit wie unaufgeladen. Betäubte und herabstoßende Gegner werden mitgezogen. Fledermäuse werden waagrecht gezogen und behalten ihre Höhe. Ein Ghul bleibt an einer Grubenkante und vor einer Stufe über 0,4 m stehen; eine Wand dazwischen schirmt ihn ab.

**Report und Bot-Läufe:** für diesen Schritt nicht gelaufen. Die Peitsche kommt wie die Jagdaxt in den Beutevorrat (Kisten und Gorm); ob sich das Heranziehen im Lauf bewährt, zeigt erst ein Spieltest (Modell, Klang und HUD folgen in Teil 2).

### Zwischenschritt – 25.11.2026 (#195, Items Teil 1, vorläufig)

**Anlass:** Issue #195. Die ersten vier Items wirken jetzt. Bisher ließen sie sich finden, taten aber nichts. Die Werte stehen im neuen Abschnitt `items`.

| Wert | vorher | nachher | warum |
|---|---|---|---|
| `items.huntersBootsSpeed` | – | 0,1 = +10 % Höchstgeschwindigkeit beim Gehen | Wert aus dem Issue. Die Stiefel gelten am Boden und in der Luft, aber nicht für Dash und Ausweichen (**vorläufig**). |
| `items.ironFlaskHeal` | – | 0,5 = Blutfläschchen heilen 50 % mehr (30 → 45; halbe Punkte werden aufgerundet) | Wert aus dem Issue |
| `items.silverRosaryHeal` | – | 3 Leben je Kill | Wert aus dem Issue. Er zählt jeden Gegner, auch Gorm und Kills durch Schaden über Zeit, aber keine Übungspuppe (**vorläufig**). |
| `items.quickdrawHolsterReload` | – | 0,3 = 30 % weniger Nachladezeit (Pistole 90 → 63 Ticks, Gewehr 150 → 105, Donnerbüchse 108 → 76), höchstens unter 1 | Wert aus dem Issue. „30 % schneller“ heißt hier ×0,7, nicht ÷1,3 (**vorläufig**). |

Jeder Wert darf 0 sein (das Item tut dann nichts), aber nicht negativ. `quickdrawHolsterReload` muss unter 1 bleiben. Sonst warnt der Lader und nimmt den Standardwert. Die Texte der Items im Spiel nennen die Standardwerte fest; ein Test meldet, wenn sie nicht mehr passen.

**Report und Bot-Läufe:** für diesen Schritt nicht gelaufen. Der Balance-Report rechnet die Heilung durch Blutfläschchen ohne die Flasche, und kein Bot-Modus nimmt Items.

**Offen:** Ob die Unterschiede im Spiel spürbar sind, urteilt der Mensch im Spieltest.

### Zwischenschritt – 25.11.2026 (#510, Leech, vorläufig)

**Anlass:** Issue #510. Fünfter Statuseffekt: Löst ein Treffer *Leech* aus, heilt der Spieler, der getroffen hat, sofort um einen Anteil des Schadens. Keine Dauer, kein Timer, nie über das Höchstleben; Bruchteile sammelt jeder Spieler für sich. Gefundene Waffen würfeln seither gleich wahrscheinlich zwischen den fünf Effekten.

| Wert | vorher | nachher | warum |
|---|---|---|---|
| `statusEffects.leech.share` | – | 0,025 = 2,5 % des Schadens (höchstens 1, **vorläufig**) | Wert aus dem Issue. Ein Gewehrtreffer (80) gibt 2 Leben, eine Keule (50) 1,25, ein Donnerbüchsen-Schuss je nach Kugeln zusammen. |

Der Wert muss größer als 0 sein; liegt er außerhalb, warnt der Lader und nimmt den Standardwert.

**Welcher Schaden zählt (vorläufig):** der, den das Treffer-Ereignis des Gegners meldet. Gegen Gorm mit festsitzender Keule ist das der verdoppelte Schaden. Beim tödlichen Treffer meldet der Ghul heute den ganzen Schaden, Fledermaus und Gorm nur das restliche Leben – Leech zählt jeweils das. Die Meldungen anzugleichen ist eine eigene Aufgabe.

**Report und Bot-Läufe:** für diesen Schritt nicht gelaufen. Wie bei #507 bis #509 rechnet der Report keine Statuseffekte ein, und kein Bot-Modus zählt sie.

**Offen:** Ein Lauf im Spiel steht aus. Leech greift nur, wenn der Treffer den Effekt auslöst (Chance der Seltenheit, 10 bis 25 %); ob das zusammen mit 2,5 % spürbar ist, urteilt der Mensch im Spieltest.

### Zwischenschritt – 25.11.2026 (#509, Stun, vorläufig)

**Anlass:** Issue #509. Vierter Statuseffekt nach *Marked*, *Cleansing Flame* und *Grave Chill*: Ein betäubter Ghul oder eine betäubte Fledermaus steht still und greift nicht an, ein laufendes Ausholen bricht ab. Gorm taumelt nur kurz (bleibt stehen, Ankündigungen laufen weiter) und ist danach eine Weile immun. Gefundene Waffen würfeln seither gleich wahrscheinlich zwischen den vier Effekten.

| Wert | vorher | nachher | warum |
|---|---|---|---|
| `statusEffects.stun.seconds` | – | 0,5 s (höchstens 5, **vorläufig**) | Wert aus dem Issue: lang genug, um einen Ghul aus dem Ausholen zu reißen, zu kurz, um einen Gegner wehrlos zu halten. |
| `statusEffects.stun.gormStaggerSeconds` | – | 0,2 s (nie länger als `seconds`, **vorläufig**) | Wert aus dem Issue: Der Boss soll nur kurz stocken. Ist er länger als `seconds`, nimmt der Lader für beide die Standardwerte. |
| `statusEffects.stun.gormImmuneSeconds` | – | 5 s (höchstens 60, **vorläufig**) | Wert aus dem Issue: Gorm lässt sich nicht im Dauertakt festhalten. Die Immunität beginnt schon mit dem Taumeln. |

> Seit #1594 (24.12.2026) gibt es `gormStaggerSeconds` und `gormImmuneSeconds` nicht mehr, und Gorm taumelt nicht.

Alle drei Werte müssen größer als 0 sein; liegt einer außerhalb, warnt der Lader und nimmt den Standardwert.

**Report und Bot-Läufe:** für diesen Schritt nicht gelaufen. Wie bei #507 und #508 rechnet der Report keine Statuseffekte ein, und kein Bot-Modus zählt sie.

**Offen:** Ein Lauf im Spiel steht aus. Ob 0,5 s spürbar sind und ob Gorm mit 0,2 s zu wenig reagiert, urteilt der Mensch im Spieltest.

### Zwischenschritt – 25.11.2026 (#508, Grave Chill, vorläufig)

**Anlass:** Issue #508. Dritter Statuseffekt nach *Marked* und *Cleansing Flame*: Grave Chill verlangsamt Laufen und Fliegen eines Gegners (Ghul kriechen, Fledermaus kreisen und steigen, Gorm gehen, auch in Phase 2). Ankündigungen, Angriffe und der Sturzflug der Fledermaus behalten ihre Länge. Gefundene Waffen würfeln seither gleich wahrscheinlich zwischen den drei Effekten.

| Wert | vorher | nachher | warum |
|---|---|---|---|
| `statusEffects.graveChill.slow` | – | 0,2 (unter 1, **vorläufig**) | Wert aus dem Issue: Der Gegner bewegt sich mit 80 % seiner Geschwindigkeit. Unter 1, damit er nie stillsteht. |
| `statusEffects.graveChill.seconds` | – | 2 s (höchstens 30) | Wert aus dem Issue, gleich lang wie die Cleansing Flame. Erneutes Auslösen verlängert auf die volle Dauer, stapelt nicht. |

Liegt ein Wert außerhalb, warnt der Lader und nimmt den Standardwert.

**Report und Bot-Läufe:** für diesen Schritt nicht gelaufen. Wie bei #507 rechnet der Report keine Statuseffekte ein, und kein Bot-Modus zählt sie; ein Vergleich würde nur zeigen, dass Türen, Wege und Stillstand gleich bleiben.

**Offen:** Ein Lauf im Spiel steht aus. Ob 20 % Verlangsamung spürbar sind, urteilt der Mensch im Spieltest.

### Zwischenschritt – 25.11.2026 (#507, Cleansing Flame, vorläufig)

**Anlass:** Issue #507. Zweiter Statuseffekt nach *Marked*: Die Cleansing Flame brennt einen Gegner in Pulsen. Gefundene Waffen würfeln seither zwischen *Marked* und *Cleansing Flame*.

| Wert | vorher | nachher | warum |
|---|---|---|---|
| `statusEffects.cleansingFlame.seconds` | – | 2 s (höchstens 30) | Wert aus dem Issue. Erneutes Auslösen verlängert auf die volle Dauer, stapelt nicht. |
| `statusEffects.cleansingFlame.damagePerSecond` | – | 5 (höchstens 100, **vorläufig**) | Wert aus dem Issue: 10 Schaden über die ganze Dauer, ein Viertel eines Klingenschlags. |
| `statusEffects.cleansingFlame.tickSeconds` | – | 0,5 s (höchstens 5, nie länger als `seconds`, **vorläufig**) | Wert aus dem Issue: 4 Pulse mit 2, 3, 2 und 3 Schaden. Die Pulse runden ganzzahlig; die Summe ist genau `damagePerSecond × seconds`, weil die Flamme auf einem Puls enden muss (Regel darunter). |

**Regel:** Die Dauer muss ein ganzes Vielfaches des Pulses sein, gerechnet in Ticks, wie das Spiel sie erzeugt (Sekunden × 60, gerundet; ein Puls kürzer als ein Tick zählt als ein Tick). Sonst brennten die Ticks nach dem letzten Puls umsonst: 2 s mit Puls 0,75 s gäben 7 statt 10 Schaden. Der Lader warnt dann und nimmt für `seconds` und `tickSeconds` die Standardwerte, ebenso, wenn `tickSeconds` länger als `seconds` ist. Beispiele, die gelten: 2 s mit 0,5 s, 0,25 s oder 0,3333 s (20 Ticks); 1 s mit 0,001 s (jeder Tick ein Puls). Die Summe ist dann genau `damagePerSecond × seconds` (ist das keine ganze Zahl, abgerundet). Die Höchstwerte 100 und 5 sind geschätzt, nicht gemessen.

**Report (500 Ebenen), `main` gegen diesen Stand:** zeilengleich bis auf die Laufzeit des Reports. Der Report rechnet Statuseffekte nicht ein; die Cleansing Flame ändert dort nichts.

**Bot-Läufe (`all`, Seeds 1 bis 6), `main` gegen diesen Stand:** Ausgabe zeilengleich (alle Zähler gleich), auf beiden Seiten 0 Befunde, Exit-Code 0. Kein Bot-Modus zählt Statuseffekte; dass die Flamme in seinen Läufen gar nicht vorkommt, ist damit nicht belegt, nur dass sie nichts an Türen, Wegen und Stillstand ändert.

**Offen:** Ein Lauf im Spiel steht aus. Ob 10 Schaden je Flamme spürbar sind, urteilt der Mensch im Spieltest.

### Zwischenschritt – 25.11.2026 (#503, Erfahrungskurve B)

**Anlass:** Issue #503. Der Mensch hat am 20.11.2026 Variante B der Erfahrungskurve gewählt (Skills-Entwurf, Abschnitt 7, #104 Runde 5): Jede Stufe kostet gleich viel, ab Schwellen mehr. Bisher stieg jede Stufe um den Faktor 1,25.

| Wert | vorher | nachher | warum |
|---|---|---|---|
| `experience.firstLevel` / `experience.growth` | 100 / 1,25 (100, 125, 156, 195 …) | entfällt | ersetzt durch die Tabelle darunter |
| `experience.levelCosts` | – | ab Stufe 0: 270, ab 10: 540, ab 20: 1080 | Entscheidung des Menschen (Variante B). Eine Zeile gilt ab ihrer Stufe bis zur nächsten Zeile. |

Spiel (`Player.ExperienceToNextLevel`) und Report (`BalanceReport.LevelReached`) rechnen mit derselben Methode `ExperienceBalance.CostFrom`.

**Report (500 Ebenen), `main` gegen diesen Stand:** Nur eine Zeile ändert sich.

| Kennzahl | vorher | nachher |
|---|---|---|
| Player level reached | 8,65 (8 bis 9) | 9,33 (7 bis 10) |

**Begründung:** Das liegt bei der Erwartung des Entwurfs (im Schnitt etwa Stufe 9, 7 bis 10). Bei einem Skillpunkt je drei Stufen bleiben es am Ende der Katakomben 2 oder 3 Punkte. Die Streuung ist größer als vorher, weil jede Stufe bis 10 gleich viel kostet: Mehr Erfahrung in einer Ebene bremst nicht mehr durch steigende Kosten. Der erste Aufstieg kommt nach 270 statt 100 Erfahrung (etwa 10 statt 4 Kills), der erste Skillpunkt nach 810 statt 381 (etwa 29 statt 14 Kills). Die Schwellen bei 10 und 20 erreicht in den Katakomben kaum jemand; für spätere Ebenen sind sie neu abzugleichen (Entwurf: sonst 8 Punkte nach Ebene 3).

**Offen:** Ein Lauf im Spiel steht aus; `runs.log` enthält nur Läufe mit der alten Kurve.

### Runde 4 – 24.11.2026 (QC-Runde vor dem Spieltest zu 0.12.0, ohne Wertänderung)

**Anlass:** QC-Runde (#690) vor dem Spieltest zu 0.12.0, Stand `main` 47862b7.

**Werte:** In dieser Runde **nichts geändert**, `assets/balance.json` bleibt, wie es ist. Die Bot-Läufe geben keinen Anlass dazu.

**Bot-Läufe (Tester):** Alle sieben BotRun-Modi mit den Seeds 1 bis 6 ohne Befund; `stuck` zusätzlich mit den Seeds 7 bis 40 ohne Befund (2632 Ghule beobachtet, 375 Mal „pressed against another enemy“, 0 Befunde). Keine Abbrüche, Ausnahmen oder Exit-Codes ungleich 0.

**Report (500 Ebenen), Tag `v0.11.1` gegen `main`:** Der Vergleich nur mit getauschter `balance.json` ist zeilengleich zu `main` und belegt nichts: Der Report liest einen Teil der geänderten Werte nicht, und neue Schlüssel fehlen in der alten Datei und fallen auf `Balance.Default` zurück. Der echte Vergleich ist daher Code und Datei von `v0.11.1` gegen `main`:

| Kennzahl | v0.11.1 | main | Veränderung |
|---|---|---|---|
| Kampfräume | 13,01 | 13,0 | gleich |
| Gänge | 9,89 | 10,24 | +0,35 |
| Abstand zum Boss (Räume) | 11,5 (7..21) | 12,67 (8..22) | +1,2 |
| Bodenzellen | 1548 | 1585 | +37 |
| Gegner | 96,86 | 96,78 | gleich |
| Ghule / Fledermäuse | 73,33 / 23,53 | 73,27 / 23,51 | gleich |
| Gegner-Leben (mit Gorm) | 11 875 | 11 867 | gleich |
| Erfahrung / Stufe | 2671 / 8,65 | 2668 / 8,65 | gleich |
| Silber gesamt | 324 | 323 | gleich |
| Kisten | 7,18 | 7,18 | gleich |
| Ausrüstung gesamt | 4,76 | 4,76 | gleich |
| Heilung (erwartet) | 286 (2,86-mal Maximum) | 285 (2,85-mal) | gleich |
| Zeit grob: Gehen | 8,6 min | 8,8 min | +0,2 |
| Zeit grob: gesamt | 10,58 min | 10,78 min | +0,2 |

Beute, Gegnerzahl und Leben sind unverändert; die Ebenen sind etwas größer (längerer Weg zum Boss, grob +0,2 min). Als Ursache **vermutet** der Tester Säulen im Bossraum, die Bosstür über zwei Zellen und das Platzieren; der Report erklärt es nicht, belegt ist es nicht.

**Offen und vorläufig:**
- **Ghul-Schwelle in `stuck` ist knapp:** Längster Stillstand eines jagenden Ghuls ohne Angriff, Schwelle 192 Ticks: Seed 11 mit 188, Seed 27 mit 186, Seed 34 mit 184, Seed 40 mit 175, Seed 20 mit 144, alle anderen unter 61. Ein Hinweis, kein Fehler. Wer `WindUpTime`, `RecoverTime` oder `RepathTime` der Ghule ändert, lässt `stuck` mit den Seeds 1 bis 40 neu laufen und nimmt Seed 11, 27 und 34 zuerst.
- **Kein Bot-Modus kämpft einen ganzen Lauf:** `boss` trägt den Spieler zu Gorm und setzt ihn mit einem Schadenstreffer um; das ist ein Pfad-Test. Aussagen zu Gorms Kampf, zum Tod oder zur Heilung sind per Bot nicht möglich. Gorm im `slam` wird nur stehend geprüft (432 Plätze übersprungen).
- **`runs.log`** enthält nur Läufe bis 20.11. (55 Einträge, 24 gewonnen, 31 verloren), also vor Raumkegel, Säulen, Bosstür und Fallgittern; sie beschreiben nicht den Stand von `main`. Die gewonnenen Läufe (etwa 8:40 bis 11:08) passen zur Schätzung von 10,8 min.
- **Urteil des Menschen** aus dem Spieltest zu 0.12.0 (#691) steht aus, auch ob der längere Weg zum Boss gewollt ist.

### Zwischenschritt – 24.11.2026 (#635, ohne Wertänderung)

**Anlass:** Issue #635: Der Abstand, in dem Gorms Blutfläschchen vor ihm fällt, stand fest im Code und steht jetzt in `balance.json`. Der Wert bleibt gleich; nachgetragen mit #642.

| Wert | vorher | nachher | warum |
|---|---|---|---|
| `gorm.vialDistance` | 1,2 m (im Code) | 1,2 m | So weit vor ihm fällt das Fläschchen bei seinem Tod. Steht dort Stein, eine Säule, eine Wand oder die Treppe im Weg, wird der Platz um ihn herum gedreht, bis er frei ist. |

### Zwischenschritt – 20.11.2026 (#490, vorläufig)

**Anlass:** Issue #490: Gegner standen seitlich neben der Tür und waren beim Eintreten nicht zu sehen. Urteil des Menschen: Nach vorne reicht der bisherige Türabstand, zu den Seiten nicht.

| Wert | vorher | nachher | warum |
|---|---|---|---|
| `difficulty.doorConeAngle` | – (Kreis um die Tür) | 30° (**vorläufig**) | Halber Winkel des Kegels geradeaus in den Raum. Darin sieht man einen Gegner beim Eintreten sofort; dort reicht `doorDistance` (4 m). 45° ließe die Zelle zwei Reihen hinein und zwei zur Seite (5,7 m) zu. |
| `difficulty.sideDoorDistance` | – | 10 m (**vorläufig**) | Abstand außerhalb des Kegels. Der Richtwert 8 m ließ die Zelle zwei Reihen hinein und vier zur Seite zu (8,9 m, 63°); sie liegt außerhalb des Sichtfelds (gut 51° halbe Breite). 10 m schließt sie aus, das Budget wird weiter voll ausgegeben. |

**Messung (250 Seeds, 3254 Kampfräume, 24278 Gegner, Ghule und Fledermäuse; Abstand und Winkel zur nächsten Tür des eigenen Raums):**

Vorher (Kreis von 4 m um jede Tür):

| Abstand \ Winkel | 0–30° | 30–45° | 45–60° | 60–90° | > 90° |
|---|---|---|---|---|---|
| 4–6 m | 2029 | 0 | 697 | 938 | 0 |
| 6–8 m | 1789 | 463 | 748 | 780 | 0 |
| 8–10 m | 2244 | 0 | 365 | 899 | 0 |
| 10–12 m | 2245 | 730 | 493 | 466 | 0 |
| ≥ 12 m | 5778 | 1302 | 1198 | 1114 | 0 |

Seitlich (> 30°) und näher als 8 m: 3626 Gegner = 14,9 %.

Nachher (30°, 10 m):

| Abstand \ Winkel | 0–30° | 30–45° | 45–60° | 60–90° | > 90° |
|---|---|---|---|---|---|
| 4–6 m | 2687 | 0 | 0 | 0 | 0 |
| 6–8 m | 2384 | 0 | 0 | 0 | 0 |
| 8–10 m | 3033 | 0 | 0 | 0 | 0 |
| 10–12 m | 2822 | 963 | 683 | 782 | 0 |
| ≥ 12 m | 6721 | 1486 | 1387 | 1330 | 0 |

Seitlich und näher als 10 m: 0 %. Kein Kampfraum braucht die Notlösung (Gegner auf der am wenigsten schlechten Zelle), das Budget wird in allen Räumen voll ausgegeben, die Zahl der Gegner bleibt gleich.

**Bot-Durchläufe des Testers (nachgetragen mit #499):** Test zu PR #493 am Kopf `fd1c50f` (gemergt als `33ca555e`, 20.11.2026), `Balance.Default`, 30°/4 m/10 m, eigene unabhängige Regelrechnung:

| Messung | main | PR #493 |
|---|---|---|
| 100 Seeds, 9823 Gegner in Kampf- und Bossräumen: Verstöße gegen den Türabstand | 2068 | **0** |
| Räume ohne gültige Zelle (Notlösung `LeastBad`) | – | keiner betroffen |
| Gegnerzahl je Raum (1405 Raumzeilen) | – | Ausgabe gleich wie main |
| Determinismus (je Seed zweimal erzeugt) | – | 0 Abweichungen in 100 Seeds |
| Bot-Lauf, 40 Seeds × 12000 Ticks mit Zufallseingaben | – | kein Absturz |

**Offen:** Spieltest.

### Zwischenschritt – 20.11.2026 (#437, vorläufig)

**Anlass:** Issue #437: Wer lange vor Gorm wegläuft, soll nicht für immer sicher sein. Urteil des Menschen: Vorhalt mit Einrasten (Variante B) und Wurf nach langer Verfolgung mit Warnung (Variante B).

| Wert | vorher | nachher | warum |
|---|---|---|---|
| `gorm.hookLead` | – (zielt auf die Füße) | 1 (**vorläufig**) | Er zielt dorthin, wo das Ziel bei gleichem Tempo ankommt, wenn der Haken es erreicht. |
| `gorm.hookLeadMax` | – | 6 m (**vorläufig**) | Weiter voraus zielt er nie; bei 25 m Abstand läuft ein Spieler sonst über 9 m weit. |
| `gorm.hookLockTime` | – | 0,2 s (**vorläufig**) | 12 Ticks vor dem Wurf rastet das Ziel ein, Gorm erstarrt. Wer dann stehen bleibt oder ausweicht, entkommt. |
| `gorm.chaseThrowTime` | – | 8 s (**vorläufig**) | So lange darf man ihm ohne Angriff davonlaufen, dann wirft er doch – auch direkt nach einem Wurf. |
| `gorm.chaseWarnTime` | – | 2 s (**vorläufig**) | Die letzten 2 s davon schwingt der Haken sichtbar. |

**Bot-Kampf (Zufalls-Bot aus `PlayerTickTraceTests`, 60 Seeds × 4000 Ticks):** Hakentreffer 56 → 65, Seeds mit mindestens einem Treffer 39 → 45. Der Zufalls-Bot wechselt oft das Tempo und entkommt dem Vorhalt manchmal, wird aber im Mittel öfter getroffen.

### Zwischenschritt – 19.11.2026 (#430, vorläufig)

**Anlass:** Issue #430: Gorms Kettenschwung soll weiter reichen, damit ein einzelner Schritt zurück nicht reicht.

| Wert | vorher | nachher | warum |
|---|---|---|---|
| `gorm.swingReach` | 8 m | 12 m (**vorläufig** bis zum nächsten Spieltest) | Gorm holt bei 8 m Abstand (`nearRange`) aus. Ein Schritt zurück (6 m/s, 3 m je Schritt) plus Auslaufen bringt den Spieler auf 11,3 m; 12 m trifft ihn dort noch. Wer während der ganzen 0,9 s bis zum Durchzug weiterläuft, kommt auf gut 13 m und entkommt. 12 m ist auch der Radius der Hammer-Druckwelle; die Halle misst 28 × 28 m. |

Die Darstellung liest die Reichweite aus `Gorm.SwingArea`; Kette und Wirbel werden ohne Codeänderung länger.

**Bot-Kampf (50 Seeds × 60 s gegen Gorm, Treffer je Schwung, 8 m → 12 m):** Stehenbleiben 100 % → 100 %; ein Schritt zurück 62,5 % → 100 % (erster Schwung 0/50 → 50/50); Weglaufen 89,5 % → 89,5 % (erster Schwung 0/50 → 0/50, spätere Treffer kommen nach Hakenzügen aus der Nähe); Ausweichen beim Durchzug 0 % → 0 %.

**Report (500 Ebenen):** zeilengleich mit vorher. Der Report rechnet die Kampfzeit aus Schaden und Abklingzeit, nicht aus der Reichweite.

### Zwischenschritt – 19.11.2026 (#425, vorläufig)

**Anlass:** Spieltest des Menschen zu 0.11.0 (19.11.): „Die Silberklinge trifft zu kurz.“

| Wert | vorher | nachher | warum |
|---|---|---|---|
| `blade.range` | 2 m | 2,5 m (**vorläufig**, Wert der Leitung) | ein Viertel mehr Reichweite; die Keule bleibt bei 2 m |
| `blade.angle` | 90° | 60° (**vorläufig**, #977) | Der Klingenstoß ist schmal und lang; der Kegel gilt nur für die Klinge (Stoß und aufgeladener Stoß), Keule, Axt und Peitsche behalten ihren eigenen Wert. `range`, `coneStartBehind` und Schaden bleiben |

Dieselbe Reichweite gilt für jeden Hieb, für den aufgeladenen Schlag und für das Aufbrechen rissiger Wände. Der Schwung in der Ich-Sicht hängt nicht von der Reichweite ab (er bleibt innerhalb von 30 cm vor den Augen, damit er nicht in Wände ragt).

**Report (500 Ebenen):** zeilengleich mit vorher. Der Report rechnet die Kampfzeit aus Schaden und Abklingzeit, nicht aus der Reichweite.

### Runde 3 – 19.11.2026 (vor 0.11.0, Kurzrunde)

**Anlass:** Release 0.11.0. Seit Runde 2 kamen neue Waffen (Keule, Gewehr, Donnerbüchse), das Nachladen der Pistole und die Grenze für Fledermäuse dazu (siehe Zwischenschritt unten).

**Werte:** In dieser Runde **nichts geändert**. Die Werte der neuen Waffen sind die aus ihren Pull Requests und noch nicht am Spiel geprüft – sie gelten als **vorläufig**.

**Report (500 Ebenen, Durchschnitt):** Silber 324 (97 von Gegnern, 227 aus Kisten), Schlüssel je Schloss 1,24, Kisten 7,2, Ausrüstung 4,8 Stück je Lauf (3,8 aus Kisten, 1 von Gorm), Heilung 286 Leben (2,86-mal das volle Leben), Zeit 10,6 min (8,6 Laufen, 2,0 Kämpfen).

**Durchlauf:** Der Spieltest des Menschen zu 0.11.0 steht noch aus; sein Urteil und die `runs.log` gehen in die nächste Runde ein. Bekannt und offen: Die Ausdauer füllt sich nicht, solange ein Nahkampfschlag aufgeladen wird (#413).

### Zwischenschritt – 19.11.2026 (#391, vorläufig)

**Anlass:** Spieltest vom 18.11.: In einem Raum waren 5 oder 6 Fledermäuse – „ohne genug Schaden für One-Shots nicht machbar“.

| Wert | vorher | nachher | warum |
|---|---|---|---|
| `difficulty.maxBatsPerRoom` | – (keine Grenze) | 3 (**vorläufig**, Wert der Leitung) | nie mehr als drei Fledermäuse in einem Raum; das übrige Budget kauft Ghule |

Die Grenze wirkt in der Raumerzeugung: Hat ein Raum so viele Fledermäuse wie erlaubt, kauft sein Budget nur noch Ghule. Der Zufall bleibt beim Seed der Ebene.

**Report (500 Ebenen, Durchschnitt, mit Grenze gegen ohne):** Fledermäuse 23,5 statt 26,5, Ghule 73,3 statt 69,2, Gegner 96,9 statt 95,7, Erfahrung 2671 statt 2606, Kampfzeit 1,98 statt 1,93 min.

**Zählung der Stufe:** Seit #391 beginnt ein Lauf auf Stufe 0 statt 1. Die Erfahrung je Stufe bleibt gleich (`experience.firstLevel` ist jetzt der Weg von Stufe 0 auf 1). Die Zeile „Player level reached“ im Report liegt deshalb um genau 1 tiefer als in den Runden unten.

### Runde 2 – 16.11.2026 (vor 0.10.0)

**Anlass:** Mit Gorm (v0.10) zwei Siege, Gorm nach 44 und 47 s besiegt. Eindruck: Gorm „viel zu leicht“, Phase 2 „zu harmlos“, der Weg „zu leicht, Länge passt“, Heilung „ab und zu knapp“, also richtig.

| Wert | vorher | nachher | warum |
|---|---|---|---|
| `gorm.maxHealth` | 1600 | 3600 | Kampf von 45 s Richtung 1,5–2 min |
| `gorm.pauseTime` | 1,5 s | 1,2 s | weniger freie Zeit zum Zuschlagen |
| `gorm.hammerDamage` / `swingDamage` / `throwDamage` | 35 / 25 / 15 | 40 / 30 / 20 | Fehler kosten mehr |
| `gorm.phase2SpeedUp` | 1,3 | 1,4 | Phase 2 spürbar schneller |
| `gorm.stoneCount` / `stoneSpread` / `stoneDamage` | 4 / 5 m / 20 | 6 / 4 m / 25 | Steine dichter und gefährlicher |
| `ghoul.speed` / `attackDamage` / `recoverTime` | 4,5 / 25 / 0,8 s | 5 / 30 / 0,6 s | gefährlicher, nicht zahlreicher |
| `bat.biteDamage` / `spitInterval`, `bloodBolt.damage` | 15 / 2 s, 15 | 20 / 1,6 s, 20 | dito |
| `difficulty.budgetFar` | 20 | 24 | hinten etwas mehr Gegner |

**Report (500 Ebenen, Durchschnitt):**

| Kennzahl | vorher | nachher |
|---|---|---|
| Gegner | 84 | 96 |
| Gegner-HP (mit Gorm) | 8661 | 11580 |
| erreichte Stufe | 9,0 | 9,5 |
| Silber | 311 | 323 |
| Schlüssel pro Schloss | 1,14 | 1,23 |
| Heilung (× maximales Leben) | 2,6 | 2,8 |
| Zeit (grobe Schätzung) | 10,0 min | 10,5 min |

**Unterwegs geändert, weil das Anspielen es zeigte** (eigene PRs):
- Die Kette zeigt ihre echte Reichweite (#177).
- Der Kettenschwung streicht jetzt als sichtbarer Bogen von links nach rechts statt überall gleichzeitig zu treffen (#181/#182).
- Die Karte hat eigene Symbole und bleibt beim Laufen offen (#178/#179/#180).

**Gespielt (16.11., drei Durchläufe mit allem zusammen):**
- 5:56 verloren (11/15 Räume);
- 3:47 verloren (6/15 Räume);
- 11:55 gewonnen (15/15 Räume, Stufe 10, 290 Schaden genommen, **Gorm in 1:22**).

Eindruck: Weg „hart, aber fair“, Gorm „passt“. Die Werte bleiben so.

**Offene Fragen aus v0.9 und #165 geklärt:**
- **Kisten sollen blockieren:** ja → eigenes Issue.
- **Wandbruch mit Effekt (Staub, Brocken):** ja → eigenes Issue.
- **Fern-Anteile der Kampfraum-Kisten (55/37/8/0):** passen.
- **Schutzräume:** nicht zu sicher.
- **Risse am Geheimraum:** dezent genug.
- **Abstand nach dem Kettenzug (3 m):** bleibt.

**Noch offen:** Ein gewonnener Durchlauf mit allen Räumen dauert jetzt 12 Minuten, die 20 Minuten aus ADR 0005 sind noch nicht erreicht. Weitere Ebenen kommen mit späteren Versionen.

### Runde 1 – 15.11.2026 (vor 0.9.0)

**Anlass:** Durchlauf in 6:11, nur 115 Schaden genommen, „zu leicht und zu kurz“. Ghul-Köpfe zu leicht zu treffen; Blutphiolen zu häufig und zu stark.

| Wert | vorher | nachher | warum |
|---|---|---|---|
| `layout.combatRoomsMin`/`Max` | 7 / 9 | 12 / 14 | länger: Schritt Richtung 20 Minuten |
| `difficulty.ghoulShareNear` | 0,5 | 0,7 | schon am Anfang mehr Gegner |
| `difficulty.batShareNear` | 0 | 0,25 | Fledermäuse schon früh |
| `ghoul.maxHealth` | 80 | 100 | drei statt zwei Klingenhiebe |
| `ghoul.attackDamage` | 20 | 25 | Fehler kosten mehr |
| `bat.maxHealth` | 30 | 40 | zwei statt ein Pistolenschuss |
| `drops.ghoulChance` / `batChance` | 0,3 / 0,15 | 0,12 / 0,08 | weniger Phiolen |
| `bloodVial.heal` | 50 | 30 | eine Phiole heilt weniger |
| `chests.*.bloodVialChance` | 0,2 / 0,35 / 0,6 / 1 | 0,1 / 0,25 / 0,5 / 1 | weniger Phiolen aus Kisten |
| `keys.roomChance` / `enemyChance` | 0,15 / 0,05 | 0,1 / 0,025 | mehr Räume und Gegner würden sonst 2 Schlüssel pro Schloss bringen |
| Ghul-Kopf (Code, `BodySizes.Ghoul`) | ganze vordere Körperhälfte (80 cm breit) | nur der gezeichnete Kopf (30 cm) | Kopftreffer nur noch auf den Kopf |

**Report (500 Ebenen, Durchschnitt):**

| Kennzahl | vorher | nachher |
|---|---|---|
| Kampfräume | 8,0 | 13,0 |
| Gegner | 50 | 88 |
| Gegner-HP | 3271 | 7223 |
| erreichte Stufe | 7,1 | 9,1 |
| Silber | 254 | 313 |
| Schlüssel pro Schloss | 1,32 | 1,17 |
| Heilung (× maximales Leben) | 5,7 | 2,6 |
| Zeit (grobe Schätzung) | 6,5 min | 9,8 min |

**Gespielt (15.11., drei Durchläufe):**
- 4:38 verloren (6/15 Räume);
- 5:21 verloren (8/14 Räume);
- 4:26 gewonnen (9/14 Räume, Stufe 8, 90 Schaden genommen).

Eindruck: „passt“. Man kann Räume überspringen; der Sieg kam schon nach 9 von 14 Räumen, deshalb liegt die gespielte Zeit unter der Schätzung des Reports, die von *allen* Räumen ausgeht.

**Noch offen:** Die 20 Minuten aus ADR 0005 sind bewusst noch nicht erreicht. Erst spielen, dann in der nächsten Runde weiter (mehr Räume, Boss in v0.10).

## Wenn etwas nicht stimmt

Das Spiel startet **immer**. Was nicht passt, landet als Warnung im Log (`%LOCALAPPDATA%\SilverAndAsh\logs\`):

| Fall | Was passiert |
|---|---|
| Datei fehlt oder ist kaputt (z. B. Klammer vergessen) | alle Standardwerte |
| Ein Wert fehlt | Standardwert für diesen Wert (keine Warnung) |
| Unbekannter Name (Tippfehler, z. B. `"sped"`) | wird ignoriert |
| Falscher Typ (`"maxHealth": "viel"` oder `12.5` bei ganzen Zahlen) | alle Standardwerte (die Datei ist dann „kaputt“) |
| Negativ, oder 0, wo 0 das Spiel kaputt machen würde (z. B. Abklingzeit 0) | Standardwert für diesen Wert |
| Über einer Grenze (Sprung höher als der Raum, Winkel über 180° …) | Standardwert für diesen Wert |
| Minimum größer als Maximum (z. B. `circleRadiusMin` > `circleRadiusMax`) | Standardwerte für beide |
| Tabelle `experience.levelCosts` leer, beginnt nicht bei Stufe 0, steigt nicht von Zeile zu Zeile oder hat eine Zeile mit Kosten 0 oder weniger | die ganze Standardtabelle |

## Standardwerte dauerhaft ändern

Die Standardwerte stehen an **zwei** Stellen: in `Balance.cs` (gilt, wenn ein Wert in der Datei fehlt, und für die Tests) und in `assets/balance.json`. Ein Test prüft, dass beide gleich sind – ändert man nur eine, wird er rot. Also immer beide zusammen ändern.

**`boons.health` und der Lebensbalken:** Kein HUD-Bild muss dafür neu erzeugt werden. Ein Strich steht für 25 Leben (`LifeBar.HealthPerTick`, keine Balancing-Zahl), die Nieten setzt das Spiel selbst unter die Striche; ein anderer Schritt ändert nur, wie weit der Balken je Segen wächst (#489).

## Gruftwächter: Lichtring (#1332, vorläufig)

Zweiter Angriff des Gruftwächters: Er stößt den Stab auf den Boden und lässt einen Ring ausgehen, der Spielern schadet und andere Gegner heilt. Alle Werte stehen unter `cryptWarden` und sind Startwerte bis zum Spieltest.

| Wert | Standard | Bedeutung |
|---|---|---|
| `ringRadius` | 4 | Umkreis in Metern (flach gemessen) |
| `ringTriggerRange` | 5 | der verfolgte Spieler muss näher sein, damit der Ring beginnt |
| `ringWindUpTime` | 1,8 | Ankündigung in Sekunden, immer gleich lang (Schlag: 1) |
| `ringDamage` | 25 | Schaden je Spieler im Umkreis, der in Sicht und nicht in der Luft ist |
| `ringHeal` | 60 | Heilung je anderem lebenden Gegner im Umkreis, nie über sein Maximum |
| `ringHeight` | 0,6 | wer höher gesprungen ist, wird nicht getroffen; gemessen ab der Fläche, auf der er zuletzt stand (`raisedStand.reach`, #1780) |
| `ringInterval` | 9 | Pause bis zum nächsten Ring in Sekunden |
| `ringIntervalHurtAllies` | 5 | dieselbe Pause, solange ein verletzter Verbündeter im Umkreis steht |

Die Pause läuft ab dem ersten Verfolgen (erster Ring also nach 9 s) und ab jedem Ring neu; Tests rechnen mit `Balance.Default`.

## Gruftwächter: Schwachpunkt am Rücken (#1802, vorläufig)

Ein Treffer in die offene Wunde am Rücken zählt wie ein Kopftreffer (Krit-Schaden des Spielers, ohne Boons ×1,5). Vorn (60 Grad zu jeder Seite) bleiben 10 %, Seite und Rücken neben der Wunde bleiben beim vollen Schaden.

| Wert | Standard | Bedeutung |
|---|---|---|
| `woundBlowMargin` | 0,05 | So viele Meter darf der Blick bei einem Schlag neben der Wunde liegen; Schüsse und Messer müssen sie treffen. 0 = Schläge auch |

**Zeit bis zum Tod, vorher → nachher** (`main` 33a6ce88 gegen #1802, 400 Lebenspunkte, ohne Boons, jede Waffe so schnell sie kann, aus 1,6 m; gemessen Tick für Tick auf dem echten Weg des Spiels). „Frei“: Der Spieler steht die ganze Zeit hinter ihm, gezählt ab dem ersten Treffer. „Im Kampf“: Er dreht sich wie im Spiel um, der Spieler steht nur je Schlag ab 0,5 s nach dem Ausholen hinter ihm, gezählt ab dem ersten Ausholen.

| Waffe | Rücken oder Seite, frei (gleich geblieben) | Wunde, frei | Treffer in die Wunde statt in den Rücken | Wunde, im Kampf |
|---|---|---|---|---|
| Klinge | 3,9 s | 3,9 → 2,6 s | 7 statt 10 | 4,7 → 3,4 s |
| Keule | 4,0 s | 4,0 → 2,8 s | 6 statt 8 | 4,7 → 3,5 s |
| Jagdaxt | 3,3 s | 3,3 → 2,5 s | 4 statt 5 | 3,9 → 3,0 s |
| Peitsche | 7,3 s | 7,3 → 5,1 s | 8 statt 11 | 8,5 → 6,1 s |
| Pistole | 8,5 s | 8,5 → 5,7 s | 8 statt 12 | 10,2 → 6,9 s |
| Gewehr | 6,7 s | 6,7 → 4,2 s | 4 statt 5 | 7,8 → 4,7 s |
| Donnerbüchse | 5,5 s | 5,5 → 3,7 s | 24 statt 34 Kugeln | 6,0 → 4,2 s |
| Pfahl-Armbrust | 6,1 s | 6,1 → 3,0 s | 2 statt 3 | 6,6 → 3,6 s |
| Wurfmesser | 5,0 s | 5,0 → 2,0 s | 3 statt 5 | 6,4 → 3,0 s |

Von vorn ändert sich nichts (41 bis 82 s). Die Wunde reicht von 1,21 bis 1,63 m, die Augen des Spielers liegen bei 1,60 m: Wer von hinten geradeaus zielt, trifft sie also schon, nur knapp unter der Oberkante.

**Kampf-Bot** (`tools/SilverAndAsh.WardenFight`, 9 Kämpfe je Waffe in den drei Wächter-Räumen, Reaktion 0,25 s, mittlere Zeit bis der Raum leer ist): Klinge 37,3 → 35,7 s, Pistole 71,8 → 68,1 s, Jagdaxt 30,9 → 29,7 s, Peitsche 56,8 → 53,7 s, Pfahl-Armbrust 73,0 → 72,7 s. Der Bot zielt nicht auf die Wunde, er trifft sie nur nebenbei; der Schaden, den er nimmt, bleibt gleich. In Räumen ohne Wächter ändert sich nichts.

## Gruftwächter: Ghule rufen und mehr Leben (#1567, vorläufig)

Dritter Angriff: Er ruft Ghule aus dem Boden seines Raums. Alle Werte stehen unter `cryptWarden` und sind Startwerte der Leitung bis zum Spieltest.

| Wert | Standard | Bedeutung |
|---|---|---|
| `maxHealth` | 400 (vorher 300) | Leben |
| `summonWindUpTime` | 2 | Ankündigung in Sekunden, immer gleich lang (Ring: 1,8, Schlag: 1) |
| `summonMax` | 3 | so viele von ihm gerufene Ghule leben höchstens zugleich; ein Ruf füllt nur auf; 0 = er ruft nie |
| `summonInterval` | 20 | Sekunden von Ruf zu Ruf; der erste kommt so lange nach dem ersten Verfolgen |
| `summonRingMin`, `summonRingMax` | 2 und 4 | Ring um den Wächter, in dem sie aufsteigen (Meter, Mitte zu Mitte) |
| `summonPlayerDistance` | 1,5 | so viele Meter bleibt jeder Spieler frei |
| `summonFirstHitDelay` | 1 | Sekunden nach dem Auftauchen, vor denen kein Schlag von ihnen trifft |

**Wo sie auftauchen** (Urteil vom 27.12.2026: „Sie sollten um ihn herum spawnen.“): gleichmäßig verteilt im Ring, wo es geht in seiner Mitte. Steht etwas im Weg, dreht sich der Ring weiter; geht es gleichmäßig nicht (Ecke, Wand im Rücken), nimmt jeder nächste die Richtung, die am weitesten von den anderen weg ist. Reicht der Platz nicht, kommen weniger. `difficulty.playerDistance` gilt für sie nicht mehr, `difficulty.emergeTime` schon. Sie greifen wie alle anderen nacheinander an (`attackTurns`, #1403) und geben weder Erfahrung noch Beute.

**Wie viel schwerer der Raum wird** (Kampf-Bot, `fight --seeds 1..20 --weapon blade,pistol,axe --reaction 0.25`, je Waffe 20 Läufe; Zeit und Schaden je betretenem Wächterraum, Zeile `WARDEN ROOMS` des Bots). „Vorher“ ist derselbe Stand mit `summonMax` 0 und 300 Leben; Zeile für Zeile gleich mit `main` (08a1a117):

| Waffe | Sekunden vorher → jetzt | Schaden vorher → jetzt | im Raum gestorben vorher / jetzt | Rufe, Ghule | Treffer gerufener Ghule |
|---|---|---|---|---|---|
| Klinge | 26,2 → 31,0 | 17,7 → 19,3 | 1 / 1 von 15 | 5, 15 | 0 |
| Pistole | 52,7 → 72,2 | 6,9 → 10,0 | 0 / 0 von 18 | 41, 123 | 2 |
| Axt | 27,1 → 31,3 | 11,3 → 11,3 | 1 / 1 von 15 | 7, 21 | 0 |

Der Raum dauert 15 bis 37 % länger. Gewonnen: 51 von 60 Läufen vorher und nachher. Mit Klinge und Axt ist der Raum oft vorbei, bevor er ruft (12 Rufe in 30 Räumen), mit der Pistole ruft er gut zweimal je Raum. Jeder Ruf brachte drei Ghule.

Mit einem langsameren Bot (`--reaction 0.4`, Seeds 1..30, je Waffe 15 Wächterräume): Pistole 45,1 → 59,0 s und 22,1 → 27,5 Schaden je Raum, 2 → 4 Tode, 13 → 11 gewonnene Läufe; Klinge 23,4 → 24,8 s und 27,3 → 35,1 Schaden, 7 → 9 Tode, gewonnen keiner. Mit der Klinge trafen gerufene Ghule 6-mal, alle in den ersten 2 s nach dem Auftauchen, frühestens nach 1,00 s: Wer nahe am Wächter steht und langsam reagiert, bekommt den Ring zu spüren. Grenze der Messung: Der schnelle Bot weicht Schlägen von Ghulen fast fehlerlos aus. Für einen Menschen ist der Raum vermutlich stärker schwerer geworden; das zeigt erst der Spieltest.

**Stand beim Einbau (30.12.2026, mit Haltung, Klang und `main` 17aa8790: Taumeln, Konter, versetzte Angriffe, Wege um Säulen).** Dieselbe Messung noch einmal (`fight --seeds 1..20 --weapon blade,pistol,axe --reaction 0.25`), beide Seiten auf diesem Stand; „ohne“ heißt `summonMax` 0 und 300 Leben:

| Waffe | Sekunden je Wächterraum ohne → mit | Schaden ohne → mit | im Raum gestorben ohne / mit | Rufe angesagt / gelungen, Ghule | Treffer gerufener Ghule | Läufe gewonnen ohne → mit |
|---|---|---|---|---|---|---|
| Klinge | 35,3 → 43,3 | 16,3 → 17,5 | 0 / 1 von 16 | 17 / 14, 42 | 1 | 18 → 17 von 20 |
| Pistole | 52,0 → 83,5 | 9,7 → 9,7 | 0 / 0 von 18 | 50 / 49, 147 | 0 | 20 → 20 von 20 |
| Axt | 29,8 → 35,6 | 11,9 → 11,9 | 1 / 1 von 16 | 13 / 10, 30 | 0 | 17 → 17 von 20 |

Der Raum dauert mit Klinge und Axt rund ein Fünftel länger, mit der Pistole 61 % (zuvor gemessen: 37 %); der Schaden bleibt fast gleich. Wer nur schießt, verbringt also am meisten Zeit mit dem Ruf: Das ist der Punkt für den Spieltest, zuerst an `summonInterval` oder `maxHealth` zu drehen. Abgebrochen hat der Bot keinen Ruf, er kontert nicht gezielt; die Rufe ohne Ghule endeten mit dem Tod des Wächters oder dem des Spielers.

**Kampf-Bot in einzelnen Räumen** (`fight --room all --depth 1 --seeds 1..5 --reaction 0,0.25 --parallel 2`) gegen `main`: Ausgabe zeilengleich. In diesen Räumen steht kein Gruftwächter; der Lauf zeigt nur, dass sich sonst nichts verschiebt. **Balance-Report** vorher → nachher: Leben aller Gegner einer Ebene 13093 → 13227 (die 100 Leben mehr je Wächter), Kampfzeit mit der Klinge 2,18 → 2,20 min, Ebene zusammen 10,99 → 11,01 min, alle übrigen Zeilen gleich. Der Report rechnet gerufene Ghule nicht mit.

## Gruftwächter: Reichweite des Hiebs (#1331, vorläufig)

Der Trefferbereich folgt dem Bild: Der Hieb trifft, wenn die Laterne den Körper des Spielers berührt. `InReach` misst flach von Mitte zu Mitte; die Laterne reicht (Eckpunkte, Film-Tick 59) höchstens 2,15 m nach vorn, der Spielerradius ist 0,35 m. Der Kegel (`swingHalfAngle` 100) bleibt. Alle Zahlen vorläufig bis zum Spieltest.

| Wert | vorher | jetzt | Begründung |
|---|---|---|---|
| `hitReach` | 3,4 | 2,5 | 2,15 m Laterne + 0,35 m Spielerradius |
| `attackReach` | 3 | 2,1 | 0,4 m unter `hitReach`, wie beim Ghul: Der Spieler kann noch einen Schritt zurück, der Wächter holt nur aus, wenn der Schlag sitzen würde |

Der Wächter läuft bis `attackReach` heran (Test `The_warden_walks_up_to_its_attack_reach_and_the_blow_lands_there`); `ringTriggerRange` (5 m) und sein Körperradius (0,5 m, zusammen 0,85 m) stehen dem nicht im Weg.

## Mehrfach-Kill (#1015, vorläufig)

Tötet ein Angriff (Hieb, Peitschenschlag, Messerwurf, Schuss mit allen Kugeln) mehrere Gegner, geben alle zusammen mehr Erfahrung. Werte unter `experience`, Stufen vom Menschen festgelegt (24.12.2026). Die Reinigende Flamme zählt nicht.

| Wert | Standard | gilt für |
|---|---|---|
| `doubleKillBonus` | 0,25 | 2 Kills mit einem Angriff |
| `tripleKillBonus` | 0,5 | 3 und 4 Kills |
| `multiKillBonus` | 0,75 | ab 5 Kills |

Zwei Ghule mit einem Hieb: 75 statt 60 EP, drei: 135 statt 90, fünf: 263 statt 150 (gerundet einmal je Angriff). Der Balance-Report rechnet die Erfahrung ohne diesen Bonus. Mit dem Bonus der Combo (#1593) wird er nicht addiert, der höhere gilt.

## Combo beider Hände (#1593, vorläufig)

Jeder Treffer mit der anderen Hand zählt eins hoch, dieselbe Hand zweimal bricht ab. Ab einer Stufe gibt jeder Kill mehr Erfahrung. Die ganze Regel: [Wiki, Waffen](wiki/waffen.md#kombo-beider-hände-ist-so). Werte unter `combo`, Stufen vom Menschen festgelegt (24.12.2026). *Die Tabelle und die Messung dieses Abschnitts sind der Stand vor #1797; die Regel von heute (mehr Schaden statt Erfahrung, neue Stufen) steht unter [Combo: früher belohnen](#combo-früher-belohnen-mehr-schaden-1797).*

| Wert | Standard | Bedeutung |
|---|---|---|
| `extraTime` | 1 | Sekunden zusätzlich zu den Wartezeiten beider Waffen in der Hand |
| `firstTierHits` / `firstTierBonus` | 5 / 0,25 | ab 5 Treffern 25 % mehr Erfahrung je Kill |
| `secondTierHits` / `secondTierBonus` | 10 / 0,5 | ab 10 Treffern 50 % |
| `thirdTierHits` / `thirdTierBonus` | 15 / 0,75 | ab 15 Treffern 75 % |

**Zeit:** Mit Klinge und Pistole sind das 0,4 + 0,7 + 1 = 2,1 s, mit Axt und Rifle 3,2 s, mit Klinge und Armbrust 1,9 s und beim Nachladen 3 s dazu. Eine Waffe mit einem Schuss (Donnerbüchse 1,8 s, Armbrust 3 s Nachladen) hält die Combo also, wenn das Nachladen gleich beginnt.

**Was wegfällt:** Bis 24.12.2026 war der zweite Treffer der anderen Hand auf denselben Gegner innerhalb von 1,5 s kritisch und machte 150 % Schaden (#1016). Wer immer abwechselte, machte damit rund 25 bis 47 % mehr Schaden; das ist ersatzlos weg, kritisch trifft nur noch, wer den Kopf trifft (Gaben dafür: #1551).

**Messung (24.12.2026, Werte oben):**

- **Balance-Report** (500 Ebenen, ohne jeden Bonus gerechnet, deshalb vorher und nachher gleich): 2646 EP je Ebene im Mittel, Stufe 9,25.
- **Kampf-Bot mit beiden Händen**, `BotRun fight --seeds 1..12 --weapon blade,axe,whip --both-hands`: Er eröffnet mit der Pistole und wechselt dann ab; während des Nachladens schlägt er weiter und bricht die Combo damit oft selbst. „Nur Kills“ und „Mehrfach-Kill“ sind der Stand vor diesem Umbau, „Combo“ kommt dazu.

| Waffe | nur Kills | + Mehrfach-Kill | + Combo | Kills auf Stufe 0 / 1 / 2 / 3 | längste Combo |
|---|---|---|---|---|---|
| Klinge | 9580 EP | 50 | 2648 (+27,5 %) | 100 / 128 / 94 / 24 | 25 |
| Jagdaxt | 10460 EP | 75 | 2483 (+23,6 %) | 122 / 160 / 78 / 18 | 27 |
| Peitsche | 11010 EP | 100 | 2695 (+24,3 %) | 138 / 144 / 97 / 19 | 32 |

- **Einordnung:** Rund ein Viertel mehr Erfahrung. Hochgerechnet auf die Ebene aus dem Report sind das etwa 3300 statt 2646 EP, also Stufe 11 statt 9 bis 10 (ab Stufe 10 kostet eine Stufe doppelt so viel). Die Obergrenze, jeder Kill auf der dritten Stufe, läge bei 4630 EP oder etwa Stufe 13. Der Bot stirbt in jedem Lauf nach 1 bis 2 Minuten (4 bis 5 geräumte Räume); wie lang die Combo in einem ganzen Lauf und bei einem Menschen hält, zeigt erst der Spieltest.

## Kisten nur in Schatz- und Geheimräumen (#1568)

Spieltest: „Kisten droppen häufig nichts und spawnen, wo sie nicht mehr spawnen sollten“. Urteil zu den Kampfräumen: „Ja, nur dort“.

- Kisten stehen nur noch in Schatz- und Geheimräumen. `combatRoomChance` und der Block `chests.combat` sind entfallen; alte Dateien bekommen dafür eine Warnung.
- `chests.equipmentChance.common` 0,3 → **1**: Jede Kiste gibt ein Stück.
- Ist im Vorrat ab der Stufe des Inhalts nichts mehr da, gibt die Kiste ein Stück aus der nächsten Stufe darunter. Leer bleibt sie nur, wenn der Vorrat bis zu ihrer höchsten Stufe ganz leer ist.

Balance-Report über die Seeds 1 bis 200 (alle Kisten geöffnet, Gorm getötet):

| Je Ebene | vorher | nachher |
|---|---|---|
| Kisten (min / Median / max, Mittel) | 3 / 5 / 9, 4,99 | 3 / 3 / 3, 3,00 |
| Stücke (Mittel; Verteilung) | 3,83; 3 Stück: 34, 4 Stück: 166 | 4,00; 4 Stück: 200 |
| Geöffnete Kisten ohne Stück | 433 von 997 (43 %) | 0 von 600 |
| Ebenen ohne Kiste | 0 von 200 | 0 von 200 |

**Schwäche:** Mit den Standardwerten hat jede Ebene gleich viele Kisten (zwei Schatzräume mit je einer und ein Geheimraum) und damit gleich viele Stücke. Mehr Streuung gäbe `treasureChestsMax`; ab der vierten Kiste deckelt aber `loot.piecesPerLevelMax` die Stücke, und eine Kiste mit Common-Inhalt bliebe leer.

## Krit-Schaden statt Kopf-Faktoren (#1551, vorläufig)

Seit #1551 haben die Waffen keine eigenen Kopf-Faktoren mehr (`headshotMultiplier`, `gorm.headMultiplier` entfallen). Ein Kopftreffer macht den Krit-Schaden des angreifenden Spielers: `player.critDamage` 1,5, plus `boons.critDamage` 0,25 je Boon „Precision“, plus `items.huntersEyeCritDamage` 0,5 mit Hunter's Eye – addiert, einmal angewandt, einmal gerundet. Alle Werte vorläufig.

**Schaden je Kopftreffer** (ohne Schadens-Boon; Donnerbüchse je Kugel):

| Waffe | Körper | Kopf vorher | Kopf 0 / 1 / 3 Boons | mit Hunter's Eye vorher → nachher |
|---|---|---|---|---|
| Pistole | 35 | 105 | 53 / 61 / 79 | 158 → 70 |
| Gewehr | 80 | 240 | 120 / 140 / 180 | 360 → 160 |
| Armbrust | 180 | 360 | 270 / 315 / 405 | 540 → 360 |
| Wurfmesser | 90 | 180 | 135 / 158 / 203 | 270 → 180 |
| Donnerbüchse | 12 | 12 | 18 / 21 / 27 | 18 → 24 |

**Kopftreffer bis zum Tod**, je Zelle: vorher → nachher mit 0 / 1 / 3 Boons:

| Waffe | Ghul (100) | Starker Ghul (250) | Gorm (3600) |
|---|---|---|---|
| Pistole | 1 → 2 / 2 / 2 | 3 → 5 / 5 / 4 | 68 → 68 / 60 / 46 |
| Gewehr | 1 → 1 / 1 / 1 | 2 → 3 / 2 / 2 | 30 → 30 / 26 / 20 |
| Armbrust | 1 → 1 / 1 / 1 | 1 → 1 / 1 / 1 | 14 → 14 / 12 / 9 |
| Wurfmesser | 1 → 1 / 1 / 1 | 2 → 2 / 2 / 2 | 27 → 27 / 23 / 18 |
| Donnerbüchse (alle 9 Kugeln am Kopf) | 1 → 1 / 1 / 1 | 3 → 2 / 2 / 2 | 23 → 23 / 20 / 15 |

Der Gruftwächter fehlt in der Tabelle: Er hat keine Kopfzone, jeder Treffer zählt als Körper (`CryptWarden.ZoneAt`). Krit-Schaden ändert an ihm nichts. (Seit #1802 gibt es einen Schwachpunkt am Rücken, siehe [Schwachpunkt](#gruftwächter-schwachpunkt-am-rücken-1802-vorläufig).)

Gorm bleibt ohne Boons genau gleich (vorher ×1,5 auf seinem Kopf, jetzt ×1,5 über den Spielerwert). Am stärksten trifft die Änderung die Pistole (Ghul zwei statt ein Kopftreffer, so gewollt) und Hunter's Eye, das vorher mit dem Kopf-Faktor malgenommen wurde.

**Messung vorher/nachher (25.12.2026, Zahlen des Testers zu PR #1645):** `main` 013a1d65 gegen PR-Stand 62620b4f, beide mit #1573. Der Balance-Report ist bis auf die Laufzeit gleich; die Änderung trifft nur den Kampf. Kampf-Bot, Seeds 1–6: Alle 72 Läufe gewonnen. Die geräumten Kampfräume sind je Seed und Waffe vorher und nachher gleich: Seed 1 bis 6 = 6/12, 5/13, 5/14, 4/14, 5/12, 6/13 (31 von 78 je Waffe).

| Waffe (6 Läufe) | Zeit vorher → nachher | erlittener Schaden | Summe Level |
|---|---|---|---|
| Klinge | 873 s → 873 s | 78 → 78 | 23 → 23 |
| Axt | 862 s → 841 s (−2,5 %) | 100 → 80 | 23 → 21 |
| Peitsche | 1055 s → 1067 s (+1,1 %) | 60 → 60 | 22 → 22 |
| Pistole | 1190 s → 1240 s (+4,2 %) | 118 → 60 | 20 → 20 |
| Gewehr | 1195 s → 1177 s (−1,5 %) | 120 → 140 | 22 → 21 |
| Armbrust | 1278 s → 1276 s (−0,2 %) | 150 → 150 | 22 → 22 |

Nahkampf macht nie kritischen Schaden; seine Abweichung (bis 2,5 %) kommt aus der anderen Boon-Auswahl (fünf statt vier im Vorrat, der Bot nimmt das erste Angebot). Darüber liegt nur die Pistole (+4,2 %), bei 6 Läufen ein schwacher Hinweis. Raumzahl und Siegquote unterscheiden die Stände nicht. Das Gewehr hat der Tester dafür in Wegwerf-Kopien ergänzt; seither wählt man es mit `--weapon rifle` (nicht in `all`).

## Armbrust-Skelett (#334, vorläufig)

Neuer Fernkämpfer, seit dem Urteil vom 2026-12-25 („Hat in dem video sehr wenig hp. es sollte elite sein.“) ein Elite. Alle Werte stehen unter `crossbowSkeleton` und sind Startwerte bis zum Spieltest; Tests rechnen mit `Balance.Default`.

| Wert | Standard | Bedeutung |
|---|---|---|
| `maxHealth` | 200 | Leben (vorher 70; Ghul 100, Elite-Ghul 250): sechs Pistolenkugeln statt zwei |
| `evadeRange`, `evadeEndRange` | 5, 7 | näher als 5 m weicht es aus, bis alle Spieler 7 m weit weg sind; dazwischen greift es nicht an |
| `evadeSpeed` | 3,6 | m/s auf der Flucht (Spieler: 6): Wer ihm nachläuft, holt es ein |
| `approachRange`, `standRange` | 12, 9 | weiter weg als 12 m geht es heran, bis 9 m |
| `windUpTime` | 1 | Ansage in Sekunden, immer gleich lang |
| `recoverTime`, `pauseTime` | 0,83, 1,15 | nach dem Schuss: etwa alle 3 s ein Bolzen |
| `boltSpeed`, `boltDamage` | 12, 20 | langsamer Bolzen: aus 8 m bleiben gut 0,6 s zum Ausweichen |
| `knockbackFactor` | 1 | schwer: höchstens ein Viertel (`weight.heavyKnockbackMax`), und nur beim Konter; die Peitsche zieht es immer heran |

Auftreten (`difficulty`): `crossbowSkeletonFromShare` 0,4 (ab den mittleren Kampfräumen), `crossbowSkeletonWeight` 0,18 neben Ghul und Fledermaus, `maxCrossbowSkeletonsPerRoom` 1, `crossbowSkeletonCost` 4. Beute: `drops.crossbowSkeletonChance` 0,25 (nur Verbrauchsgüter), `keys.crossbowSkeletonChance` 0,2 wie beim Elite-Ghul (`variants.ghoul.keyChance`), kein Silber. Erfahrung: `experience.crossbowSkeleton` 45 (zwischen Ghul 30 und Gruftwächter).

Warum seltener als zuvor: Mit 200 Leben wären zehn Schützen je Level mehr Elite als alles andere. Mit Gewicht 0,18 und höchstens einem je Raum sind es rund sechs, etwa so viele wie Elite-Ghule, und das Leben aller Gegner bleibt wie ohne Skelette. Balance-Bericht über 500 Level (Mittelwerte; „ohne“ = `crossbowSkeletonWeight` 0, „vorher“ = 70 Leben, Gewicht 0,25, höchstens zwei je Raum, 35 Erfahrung, kein Schlüssel):

| Je Level | ohne | vorher | jetzt |
|---|---|---|---|
| Armbrust-Skelette | 0 | 9,98 | 5,84 |
| Elite-Ghule (erwartet) | 8,87 | 6,47 | 7,38 |
| Gegner zusammen | 96,0 | 88,1 | 91,2 |
| Leben aller Gegner mit Gorm | 13 125 | 11 914 | 13 125 |
| Erfahrung | 2 646 | 2 499 | 2 609 |
| erreichte Stufe | 9,25 | 8,78 | 9,13 |
| Silber von Gegnern (erwartet) | 96,0 | 78,2 | 85,4 |
| Schlüssel (erwartet), bei 2,48 Schlössern | 2,47 | 1,99 | 3,34 |
| Blutfläschchen von Gegnern (erwartet) | 7,41 | 7,77 | 7,59 |
| Kampfzeit mit der Klinge (min) | 2,19 | 1,99 | 2,19 |

Diese Tabelle ist vor der neuen Verteilung der Gruftwächter (#1518) gemessen und zählt sie nicht mit.

**Zusammen mit dem Gruftwächter (#1518), 3 000 Seeds:** Er bekommt Platz und Punkte vor allen anderen. Jede Ebene behält ein bis zwei Gruftwächter (4 067 insgesamt, mit und ohne Skelette gleich viele). In allen 4 067 Räumen mit Gruftwächter dürfte auch ein Skelett stehen; in 2 498 davon stehen beide. In 893 Räumen (828 Ebenen) steht seinetwegen kein Skelett, das ohne ihn dort stünde. Je Ebene sind es 5,70 statt 5,97 Skelette.

Spürbar mehr werden nur die Schlüssel (+0,9 je Level gegenüber einem Level ohne Skelette). Sind das im Spieltest zu viele, ist `keys.crossbowSkeletonChance` die Stellschraube.

Zu prüfen im Spieltest: In einem kleinen Raum steht es oft mit dem Rücken zur Wand und schießt nicht, solange ein Spieler näher als 7 m ist. Das folgt aus der Regel „in dieser Zeit greift es nicht an“; ist es zu harmlos, sind `evadeRange` und `evadeEndRange` die Stellschrauben.

## Sprung des starken Ghuls (#1581, vorläufig)

Der starke Ghul (`variants.ghoul`) springt einen Spieler ab und zu an. Alle Werte stehen unter `ghoulLeap` und sind Startwerte bis zum Spieltest; Tests rechnen mit `Balance.Default`.

| Wert | Standard | Bedeutung |
|---|---|---|
| `minDistance`, `maxDistance` | 4, 7 | m zum Spieler, in denen er den Sprung ansagt |
| `chance` | 0,25 | je halbem Schritt (0,15 s), in dem er springen könnte; 0 = nie |
| `cooldown` | 8 | s von einer Ansage bis zur nächsten desselben Ghuls |
| `damage` | 38 | Schaden; `variants.ghoul.damageFactor` kommt nicht dazu (Hieb des starken Ghuls: 30 × 1,25) |
| `hitRadius` | 1,25 | m um den Punkt, an dem der Spieler beim Absprung stand |
| `minFlight`, `maxFlight` | 1,5, 5,5 | m Flug bis zum Ziel; steht der Spieler beim Absprung weiter weg, landet er vor ihm und trifft nicht; steht er bis zu 0,7 m näher, fliegt er die kürzeste Weite; noch näher bricht er ab |

Fest zur Bewegung gehören Ansage (42 Ticks) und Flug bis zum Treffer (24 Ticks), denn Haltungen und Klang sind darauf gebaut. Das Konterfenster ist das des Hiebs (`counter`), der Abstand zu anderen Angriffen der aus `attackTurns`.

**Wie viele Ansagen zum Sprung werden** (`dotnet run tools/leap-announcements.cs -c Release -- --seeds 100`; nur starke Ghule, `chance` 1 und `cooldown` 1 s, damit es genug zu zählen gibt; „vorher“ = Commit 4669f4ba8). Angesagt / abgesprungen / getroffen:

| Spieler | leere Halle vorher | leere Halle jetzt | Kampfräume vorher | Kampfräume jetzt |
|---|---|---|---|---|
| steht | 94 / 94 / 94 | 94 / 94 / 94 | 423 / 246 / 246 | 275 / 235 / 231 (85 %) |
| läuft seitlich | 132 / 132 / 5 | 128 / 128 / 5 | 219 / 82 / 42 (37 %) | 80 / 79 / 37 (99 %) |
| weicht zurück | 20 / 0 / 0 | 27 / 27 / 0 | 0 / 0 / 0 | 0 / 0 / 0 |
| läuft auf ihn zu | 100 / 0 / 0 | 2 / 0 / 0 | 360 / 0 / 0 | 23 / 0 / 0 |
| wechselt alle 0,5 s die Richtung | 386 / 219 / 78 (57 %) | 280 / 254 / 62 (91 %) | 373 / 73 / 30 (20 %) | 85 / 58 / 16 (68 %) |
| dasselbe mit Stehen, Sprüngen, Dashes | 416 / 223 / 98 (54 %) | 291 / 253 / 89 (87 %) | 386 / 85 / 33 (22 %) | 110 / 68 / 21 (62 %) |

Wer während der Ansage so weiterläuft, wird fast immer angesprungen. Was noch abbricht: Der Spieler läuft in ihn hinein, oder in einem engen Raum fehlt nach einem Richtungswechsel selbst für den kürzesten Flug der Platz. Dafür sagt der Ghul seltener an, denn er prüft vorher strenger.

**Bot, alle Räume nur mit starken Ghulen** (`fight --room all --depth 1 --seeds 1..20`, je 100 Kämpfe; „ohne“ = `ghoulLeap.chance` 0; „vorher“ = Commit 4669f4ba8). Die letzten beiden Spalten: angesagt / abgesprungen / getroffen. Seit #1812 braucht die Werte-Datei zum Nachstellen auch `difficulty.maxElitesPerRoom` hoch (etwa 1000), sonst sind je Raum höchstens zwei Ghule stark.

| Weg | Reaktion | geschafft ohne → mit | Kampfdauer s ohne → mit | Schaden ohne → mit | Sprünge vorher | Sprünge jetzt |
|---|---|---|---|---|---|---|
| Nahkampf | 0 | 99 → 99 % | 46,1 → 46,2 | 6,3 → 6,3 | 39 / 17 / 0 | 2 / 2 / 0 |
| Nahkampf | 0,25 s | 92 → 92 % | 40,3 → 40,3 | 29,9 → 29,9 | 25 / 9 / 0 | 0 / 0 / 0 |
| Fernkampf | 0 | 96 → 97 % | 77,1 → 76,9 | 17,4 → 16,4 | 166 / 11 / 0 | 27 / 21 / 0 |
| Fernkampf | 0,25 s | 89 → 90 % | 80,0 → 79,6 | 28,2 → 26,6 | 168 / 10 / 0 | 32 / 25 / 0 |
| beide | 0 | 97 → 97 % | 36,3 → 36,3 | 6,7 → 6,7 | 36 / 15 / 0 | 2 / 1 / 0 |
| beide | 0,25 s | 94 → 94 % | 33,7 → 33,7 | 32,8 → 31,7 | 37 / 12 / 0 | 3 / 3 / 0 |

**Bot, ganze erste Ebene** (`fight --seeds 1..10`, fünf Waffen, je 50 Kämpfe):

| Reaktion | gewonnen ohne → mit | Kampfdauer s ohne → mit | Schaden ohne → mit | Sprünge vorher | Sprünge jetzt |
|---|---|---|---|---|---|
| 0 | 49 → 49 | 321,4 → 322,7 | 12,9 → 14,4 | 26 / 6 / 0 | 14 / 11 / 0 |
| 0,25 s | 44 → 44 | 288,2 → 287,0 | 42,3 → 44,6 | 23 / 2 / 0 | 6 / 5 / 0 |

In den Räumen mit starken Ghulen führten vorher 74 von 471 Ansagen zum Sprung (16 %), jetzt 52 von 66 (79 %). Auf der ganzen Ebene ist der Sprung selten: vorher 8 Absprünge bei 49 Ansagen in 100 Kämpfen, jetzt 16 bei 20, also etwa einer in jeder sechsten Ebene.

Der Bot weicht jedem Sprung aus, auch mit 0,25 s Reaktion; Kampfdauer und Schaden ändern sich wenig (auf der ganzen Ebene höchstens 1,3 s und 2,3 Schaden). Kein Treffer davon kommt vom Sprung selbst; die Unterschiede entstehen, weil der Kampf anders verläuft. Das heißt nur: Wer auf die Ansage zur Seite läuft, verliert nichts. Wie oft ein Mensch getroffen wird, zeigt erst der Spieltest. Der Sprung gilt vor allem dem, der Abstand hält: 46 der 52 Absprünge kamen im Fernkampf. Im Nahkampf ist er fast verschwunden (vorher 26 Absprünge, jetzt 2), denn einem Spieler, der auf ihn zuläuft, sagt der Ghul ihn kaum noch an.

Stellschrauben: zu selten oder zu oft `chance` und `cooldown`, zu leicht auszuweichen `hitRadius`, zu harmlos `damage`.

## Obergrenze für Schlüssel je Ebene (#1811, vorläufig)

Urteil vom Menschen: „Zu viele Keys droppen. Cap und mindestrate?“ Eine Ebene gibt jetzt höchstens so viele Schlüssel her, wie sie Schlösser hat (verschlossene Türen und Truhen), plus `keys.maxAboveLocks` (1, Grenzen 0 bis 100; 100 schaltet die Grenze praktisch ab). Gezählt wird alles Hergegebene (liegend, aufgehoben, verbraucht) samt den gesicherten, die noch kommen. Die Mindestmenge bleibt wie bisher: ein gesicherter Schlüssel je Schloss einer Schatzkammer. Die Chancen unter `keys` sind unverändert; an der Grenze wird weiter gewürfelt, nur der Schlüssel bleibt weg. Die Regel: [Wiki, Beute](wiki/beute.md).

**Loot-Report** (`dotnet run -c Release --project tools/SilverAndAsh.LootReport -- --seeds 1000`; alle Gegner besiegt, alle Arenen geräumt; „vorher“ = derselbe Stand mit `maxAboveLocks` 100):

| Kennzahl je Ebene | vorher | nachher |
|---|---|---|
| Schlüssel: kleinste / Median / größte / Mittel | 1 / 5 / 14 / 5,64 | 1 / 3 / 6 / 3,41 |
| davon von Gegnern (Mittel, größte) | 3,26, 11 | 1,50, 2 |
| davon aus geräumten Räumen (Mittel, größte) | 2,38, 6 | 1,91, 5 |
| Schlösser: kleinste / Median / größte / Mittel | 0 / 3 / 5 / 2,48 | gleich |
| Schlüssel minus Schlösser: kleinste / Median / größte / Mittel | −1 / 3 / 10 / 3,16 | −1 / 1 / 1 / 0,93 |
| Ebenen mit weniger Schlüsseln als Schlössern | 11 von 1000 | 11 von 1000 |
| Ebenen mit weniger Schlüsseln als Schlössern der Schatzkammern | 0 | 0 |
| Silber (Mittel) / Blutphiolen (Mittel) | 214,83 / 9,55 | gleich |

Alle übrigen Zeilen des Loot-Reports sind zeilengleich: Waffen, Gegenstände, Stufen, Silber, Phiolen und Munition. Weil jede Ebene nur `min(vorher, Schlösser + 1)` Schlüssel bekommt, lassen sich genauso viele Truhen und Türen öffnen wie vorher.

**Balance-Report** (1000 Ebenen): Neu sind die Zeilen „Sure keys“ (1,86), „Most keys (cap)“ (3,48) und „Keys with sure ones and cap (expected)“ (3,41, vorher 5,75; derselbe Wert wie im Loot-Report). „Keys (expected)“ (3,99) und „Keys per lock (chances alone)“ (1,82) rechnen wie bisher nur die Chancen, ohne gesicherte Schlüssel und ohne Grenze. Leben, Heilung, Silber und Kisten sind unverändert.

**Zum Ansehen beim Spieltest:**

- Die Grenze lässt je Ebene nur ein bis zwei Zufalls-Schlüssel zu, und die ersten Würfe gewinnen: Oft ist der Platz schon vergeben, bevor ein Gruftwächter fällt.
- Ein Schloss in einem Geheimraum hat keinen gesicherten Schlüssel. 11 von 1000 Ebenen haben deshalb einen Schlüssel zu wenig, vorher wie nachher.

Stellschraube: Sind es noch zu viele, `maxAboveLocks` auf 0; sind es zu wenige, auf 2.

## Obergrenze für Elite-Gegner je Raum (#1812, vorläufig)

Urteil vom Menschen: „Elite cap – hatte 5 in einem raum“. In einem Raum stehen jetzt höchstens `difficulty.maxElitesPerRoom` (2) Elite-Gegner: starke Ghule, Armbrust-Skelette und Gruftwächter zusammen. Skelette und Wächter sind vom Level gesetzt; was darüber liegt, wird ein gewöhnlicher Ghul. Gewürfelt wird wie bisher einmal je Ghul (`variants.ghoul`), Chancen und Level-Erzeugung sind unverändert. Die Regel: [Wiki, Gegner](wiki/gegner.md).

**Welten der Seeds 1 bis 1000**, gezählt je Kampfraum (`dotnet run tools/elite-count.cs -- --balance <vorher.json>,assets/balance.json --seeds 1000`; „vorher“ = derselbe Stand mit `maxElitesPerRoom` 1000, per `BotRun prints` und Balance-Report deckungsgleich mit `main`):

| Elite-Gegner im Raum (von 12995 Kampfräumen) | vorher | nachher |
|---|---|---|
| 0 | 5362 (41,26 %) | 5362 (41,26 %) |
| 1 | 3487 (26,83 %) | 3487 (26,83 %) |
| 2 | 2633 (20,26 %) | 4146 (31,90 %) |
| 3 | 1101 (8,47 %) | 0 |
| 4 | 329 (2,53 %) | 0 |
| 5 | 72 (0,55 %) | 0 |
| 6 | 10 (0,08 %) | 0 |
| 7 | 1 (0,01 %) | 0 |
| meiste in einem Raum | 7 | 2 |
| Ebenen mit einem Raum über 2 | 782 von 1000 | 0 von 1000 |

| Je Ebene: Mittel (kleinste–größte) | vorher | nachher |
|---|---|---|
| starke Ghule | 6,82 (0–20) | 4,80 (0–14) |
| Gegnerleben mit Gorm | 20439 (18100–23610) | 20136 (17800–22650) |
| Erfahrung | 2584 (2080–3110) | gleich |
| Ghule / Skelette / Wächter | 61,29 / 5,64 / 1,35 | gleich |

Die Erfahrung bleibt gleich, weil ein starker Ghul nicht mehr gibt als ein gewöhnlicher.

**Schlüssel** (Loot-Report, 1000 Ebenen, alle Gegner besiegt, alle Arenen geräumt):

| Kennzahl je Ebene | vorher | nachher |
|---|---|---|
| Schlüssel: kleinste / Median / größte / Mittel | 1 / 3 / 6 / 3,41 | 0 / 3 / 6 / 3,38 |
| davon von Gegnern (Median, Mittel) | 2, 1,50 | 1, 1,46 |
| davon aus geräumten Räumen (Mittel) | 1,91 | 1,93 |
| Ebenen mit weniger Schlüsseln als Schlössern | 11 von 1000 | 15 von 1000 |
| Ebenen mit weniger Schlüsseln als Schlössern der Schatzkammern | 0 | 0 |

Die Grenze je Ebene (#1811) fängt fast alles auf: Aus den Chancen allein fällt die Erwartung von 3,99 auf 3,58, mit Grenze und gesicherten Schlüsseln nur von 3,41 auf 3,39 (Balance-Report). Waffen, Gegenstände, Stufen, Silber, Phiolen und Munition sind im Loot-Report zeilengleich. Ein zurückgestufter Ghul würfelt weiter um seinen Schlüssel, deshalb verschiebt sich kein anderer Wurf.

**Balance-Report** (1000 Ebenen, nachher gegen vorher): „Ghoul variants (expected)“ 4,73 statt 6,77, „Enemy health (with Gorm)“ 20127 statt 20434, „Keys with sure ones and cap (expected)“ 3,39 statt 3,41, Kampfzeit mit der Klinge 3,35 statt 3,41 Minuten. Der Report rechnet die Grenze je Raum über die Verteilung der gewürfelten Ghule.

Stellschraube: Sind zwei noch zu viele, `maxElitesPerRoom` auf 1; sind Räume zu zahm, auf 3. Unter die Zahl der gesetzten Elite-Gegner kann die Grenze nicht drücken (0 heißt: kein starker Ghul).

## Konterfenster 0,4 s und roter Blitz (#1798, vorläufig)

**Anlass:** Urteil des Menschen aus dem Spieltest vom 29.12.2026: „Ja, ist nur sehr schwer zu timen - sollte etwas infacher sein. Außerdem ist der stern nicht vollständig rot - abendern“.

| Wert | vorher | jetzt |
|---|---|---|
| `counter.window` | 0,3 s | **0,4 s** |

Die Aufladung (`counter.minCharge`) und alles Übrige bleiben. Der Blitz ist jetzt ganz rot; seine Größe, Form und Dauer (10 Ticks) sind wie vorher, nur der Punkt, der danach in den Augen bleibt, steht bis zum Ende des längeren Fensters. Wo die Ankündigung kürzer als das Fenster ist, ist das Fenster die ganze Ankündigung: Das trifft heute nur die Fledermaus (Spucken 0,4 s), bei ihr gibt es also kein „zu früh“ mehr.

**Gemessen** mit `tools/counter-duel.cs` (10 Kämpfe zu 60 s je Zelle, jeder Schlag um 0,04 s gestreut), Mittel über die zwölf Paarungen aus Ghul, starkem Ghul, Gruftwächter und den vier Nahkampfwaffen. „Reaktion“ reicht vom ersten Bild mit dem Blitz bis zum Loslassen; wer Bildschirm und Maus mit 0,05 s dazurechnet, liest eine Zeile tiefer.

| Reaktion | 0,3 s (vorher) | 0,35 s | 0,4 s (jetzt) |
|---|---|---|---|
| 0,20 s | 100 % | 100 % | 100 % |
| 0,25 s | 90 % | 100 % | 100 % |
| 0,30 s | 56 % | 90 % | 100 % |
| 0,35 s | 13 % | 56 % | 90 % |
| 0,40 s | 1 % | 13 % | 56 % |

- **Ziel** „bei 0,30 s mindestens 90 %“: 0,4 s erreicht es in jeder Paarung (99 bis 100 %), mit den 0,05 s für Bildschirm und Maus sind es 88 bis 91 %. 0,35 s läge ohne Aufschlag an der Grenze (88 bis 91 %).
- **Nichts wird schwerer:** Das Fenster wächst nur nach vorn. Wer so spät loslässt wie bisher, trifft im selben Tick und bekommt dasselbe Ergebnis. Zeigt `counter-duel` für die voll geladene Jagdaxt gegen den Gruftwächter eine längere Kampfdauer (74 → 108 s), liegt das am Werkzeug: Es lässt den Blitz aus, wenn die Axt noch nicht voll geladen ist.
- **Blind im Takt wird leichter.** Ohne auf den Blitz zu achten, halb geladen: in gleichmäßigem Takt 24 → **44 %** der Treffer (0,35 s: 32 %), in ungleichmäßigem 23 → **31 %** (26 %); voll geladen ohne Blick 19 → 31 % (22 %). In gleichmäßigem Takt fallen einzelne Paarungen fast ganz ins Fenster (Ghul mit Jagdaxt 19 → 95 %, mit Peitsche 24 → 90 %, starker Ghul mit Peitsche 29 → 90 %; vorher galt das schon für den starken Ghul mit der Keule, 95 %). Für den Spieltest im Auge behalten; die Stellschraube wäre `counter.window` 0,35 s.
- **Abstand der Angriffe:** `attackTurns.gap` (0,45 s) ist weiter länger als das Fenster, aber nur noch um 3 Ticks.

## Combo: früher belohnen, mehr Schaden (#1797)

Nach dem Spieltest („der Aufbau braucht etwas lange“) greifen die Stufen ab 3, 6 und 10 Treffern statt ab 5, 10 und 15. Dazu standen zwei Fassungen zum Ausprobieren.

**Urteil vom 2027-01-01:** „Die damage combo ist es. Der schaden sollte mict jeder stufe direkt, auch innerhalb der combo, verteilt werden.“ Fassung B (Schaden) ist damit die Regel und ab Werk eingestellt. Fassung A (Erfahrung) bleibt als Schalter (`combo.bonusIsDamage: false` in `assets/balance.json`, ohne neuen Build).

| Stufe | Treffer | Fassung A: Erfahrung | Fassung B: Schaden |
|---|---|---|---|
| 1 | ab 3 | +25 % | +10 % |
| 2 | ab 6 | +50 % | +20 % |
| 3 | ab 10 | +75 % | +30 % |

In B gilt der Zuschlag für Treffer mit Nah- und Fernwaffe an Gegnern und wird mit Krit, Boons und „Markiert“ multipliziert. Der Treffer, der eine Stufe erreicht, hat sie schon. Reinigende Flamme, Aufprall und Puppen bekommen nichts; einen Combo-Erfahrungsbonus gibt es nicht, Mehrfach-Kills bleiben.

**Treffer für Treffer** (`ComboHitSeriesTests`, echte Ticks, Klinge und Pistole im Wechsel): mit der Klinge begonnen 40, 35, 44, 39, 44, 42, 48, 42, 48, 46, 52; mit der Pistole begonnen 35, 40, 39, 44, 39, 48, 42, 48, 42, 52, 46. Der 3., 6. und 10. Treffer hat seinen Zuschlag also selbst. Das gilt auch für Geschosse mit Flugzeit (der Zuschlag steht beim Einschlag fest), für jede Kugel der Donnerbüchse (je Kugel gerundet) und für Streifschüsse (#1028) von Pistole, Gewehr, Pflock und Messer. Ausnahme durch Rundung: Gegen den Schild des Gruftwächters (10 % von vorn) bleiben Klinge (4) und Pistole (4) in Stufe 1 ohne sichtbaren Zuschlag.

**Zeit bis zum Kill** (`dotnet run tools/combo-killtime.cs`): Der Gegner steht still in Reichweite, ohne zu schaden. „Frei“ benutzt jede Hand, sobald sie bereit ist, und bricht dabei die Combo ab und zu; „im Wechsel“ wartet immer auf die Hand, die zählt. A ändert keinen Schaden, die Spalten A sind also zugleich der Stand vorher. „B, Stufe 3“ heißt: jeder Treffer schon mit +30 %, wie bei einer laufenden Combo. Sekunden:

| Gegner | Nah + Fern | frei: A | frei: B | frei: B, Stufe 3 | im Wechsel: A | im Wechsel: B | im Wechsel: B, Stufe 3 |
|---|---|---|---|---|---|---|---|
| Starker Ghul | Klinge + Pistole | 1,48 | 1,48 | 1,33 | 1,57 | 1,57 | 1,52 |
| Starker Ghul | Axt + Gewehr | 1,45 | 1,45 | 0,87 | 1,48 | 1,48 | 0,87 |
| Starker Ghul | Keule + Pflockarmbrust | 0,63 | 0,63 | 0,03 | 0,63 | 0,63 | 0,05 |
| Starker Ghul | Peitsche + Donnerbüchse | 1,85 | 1,85 | 1,50 | 1,88 | 1,88 | 1,88 |
| Armbrust-Skelett | Klinge + Pistole | 1,33 | 1,33 | 0,90 | 1,52 | 0,90 | 0,90 |
| Armbrust-Skelett | Axt + Gewehr | 0,87 | 0,87 | 0,03 | 0,87 | 0,87 | 0,05 |
| Armbrust-Skelett | Keule + Pflockarmbrust | 0,03 | 0,03 | 0,02 | 0,05 | 0,05 | 0,05 |
| Armbrust-Skelett | Peitsche + Donnerbüchse | 1,85 | 1,85 | 1,50 | 1,88 | 1,88 | 1,88 |
| Gruftwächter | Klinge + Pistole | 28,2 | 28,2 | 22,2 | 41,6 | 33,4 | 32,7 |
| Gruftwächter | Axt + Gewehr | 27,4 | 25,9 | 21,7 | 41,1 | 31,7 | 31,7 |
| Gruftwächter | Keule + Pflockarmbrust | 27,3 | 27,0 | 20,4 | 51,6 | 39,5 | 39,5 |
| Gruftwächter | Peitsche + Donnerbüchse | 38,2 | 38,2 | 23,9 | 55,1 | 33,1 | 31,2 |
| Gorm | Klinge + Pistole | 82,8 | 79,4 | 63,8 | 123,1 | 95,0 | 92,7 |
| Gorm | Axt + Gewehr | 76,6 | 74,2 | 59,0 | 113,7 | 90,3 | 90,3 |
| Gorm | Keule + Pflockarmbrust | 76,8 | 75,9 | 60,0 | 142,6 | 112,3 | 109,3 |
| Gorm | Peitsche + Donnerbüchse | 100,9 | 99,0 | 77,0 | 137,6 | 104,6 | 104,6 |

Ghul und Fledermaus fallen in allen Fassungen mit den ersten Treffern (höchstens 0,47 s).

Zu lesen: Wer im Wechsel spielt, braucht mit B gegen Wächter und Gorm rund 20 bis 40 % weniger Zeit als mit A. Wer frei mit beiden Händen spielt, merkt von B fast nichts, weil die Combo dabei selten eine Stufe hält. Und streng abzuwechseln ist auch mit B langsamer als frei zu spielen, weil man auf die langsamere Waffe wartet: B belohnt den Wechsel also erst, wo er ohnehin passt.

**Erfahrung je Ebene** (Kampf-Bot, `fight --seeds 1..4 --weapon blade,axe,whip --both-hands`, zwölf Kämpfe bis Gorm, alle gewonnen, Mittelwerte). Der Bot wechselt streng ab und weicht fast jedem Treffer aus; die Werte sind also der beste Fall der Combo:

| | Erfahrung der Kills | Mehrfach-Kill | Combo | zusammen | Combo-Anteil | erreichte Spieler-Stufe | Kills ohne Stufe / 1 / 2 / 3 |
|---|---|---|---|---|---|---|---|
| vorher (5, 10, 15) | 1056 | 12 | 276 | 1344 | +26 % | 4,3 | 134 / 147 / 115 / 33 |
| Fassung A (3, 6, 10) | 1041 | 14 | 468 | 1522 | +45 % | 5,1 | 52 / 98 / 117 / 156 |
| Fassung B (3, 6, 10) | 1049 | 10 | 0 | 1059 | 0 % | 3,3 | 43 / 93 / 143 / 147 |

Gegen den Stand vorher bringt A dem Bot rund 13 % mehr Erfahrung je Ebene (bei perfektem Wechsel), B rund 21 % weniger, weil der Combo-Bonus wegfällt. Der Balance-Report (500 Ebenen, ohne Combo und Mehrfach-Kills) rechnet unverändert mit 2585 Erfahrung je Ebene.

Gemessen auf dem Stand von `main` vor #1798 (leichterer Konter).

**Höchster Schaden eines Treffers** (Kopf, voll aufgeladen, Peitsche am Ende, markiertes Ziel, Jägerauge, 10 Boons, alle auf Krit-Schaden), ohne Combo → mit Stufe 3 in B:

| Waffe | Schaden | Waffe | Schaden |
|---|---|---|---|
| Silberklinge | 450 → 585 | Pistole | 197 → 256 |
| Keule | 563 → 731 | Gewehr | 450 → 585 |
| Jägeraxt | 900 → 1170 | Pflockarmbrust | 1013 → 1316 |
| Peitsche | 633 → 823 | Wurfmesser | 506 → 658 |
| Donnerbüchse, alle 9 Kugeln | 612 → 792 | | |

## Die Peitsche wird Legendary (#1799, vorläufig)

**Anlass:** Spieltest 0.15.0: „Peitsche sollte Legendary sein“. Die Stufe Legendary war bis dahin leer; die Peitsche ist ihr erstes und einziges Stück. Schaden, Reichweite und Tempo bleiben, ebenso alle Anteile der Stufen in Truhen, Brunnen und Bossbeute.

**Trefferchance des Statuseffekts:** `statusEffects.weaponHitChance.legendary` = **0,225** stand als Platzhalter schon in der Datei und wird jetzt zum ersten Mal benutzt. Er liegt in der Mitte zwischen Epic (0,20) und Vampiric (0,25) und bleibt; ein Test hält fest, dass er zwischen beiden liegt. Für die Peitsche heißt das (`tools/stun-uptime.cs`, 2 m Abstand) einen Ghul zu **39,8 %** der Zeit betäubt, mit 0,20 waren es 37,2 %, mit 0,25 wären es 43 %.

**Gemessen** mit `tools/loot-tiers.cs` (1000 Läufe einer Ebene, Seeds 1 bis 1000), jeder Seed einmal ohne und einmal mit Sirius’ Relief. Je Zelle: Stücke je Lauf im Mittel, dahinter der Anteil der Läufe mit mindestens einem.

| Stufe | ohne Brunnen, vorher | ohne Brunnen, jetzt | mit Brunnen, vorher | mit Brunnen, jetzt |
|---|---|---|---|---|
| Epic | 1,96 (94,4 %) | 1,88 (94,5 %) | 2,06 (94,9 %) | 1,94 (94,8 %) |
| Legendary | 0 (0 %) | **0,15 (14,9 %)** | 0 (0 %) | **0,19 (18,8 %)** |
| Vampiric | 0,58 (47,9 %) | **0,51 (43,0 %)** | 0,61 (50,0 %) | **0,54 (45,3 %)** |

Common und Rare ändern sich um weniger als 0,01 Stück.

**In wie vielen Läufen die Peitsche zu haben ist, nach Quelle:**

| Quelle | ohne Brunnen, vorher | ohne Brunnen, jetzt | mit Brunnen, vorher | mit Brunnen, jetzt |
|---|---|---|---|---|
| Schatzkammer, offene Truhe | 6,6 % | 2,4 % | 6,5 % | 2,5 % |
| Schatzkammer, verschlossene Truhe | 11,1 % | 4,5 % | 11,0 % | 4,9 % |
| Geheimraum, offene Truhe | 2,3 % | 1,4 % | 2,3 % | 1,4 % |
| Geheimraum, verschlossene Truhe | 4,2 % | 3,3 % | 4,1 % | 3,2 % |
| Gorm | 4,6 % | 3,3 % | 6,2 % | 4,2 % |
| Sirius’ Relief | – | – | 1,7 % | 2,6 % |
| **zusammen** | **28,8 %** | **14,9 %** | **31,8 %** | **18,8 %** |

- **Wie oft:** Die Peitsche ist in jedem fünften bis siebten Lauf zu haben, halb so oft wie vorher. Sie ist weder fast nie noch ständig dabei.
- **Woher:** Aus Truhen kommt sie nur noch als Aufstieg um eine Stufe (10 %) oder als geschuldete Waffe, wenn es keine Epic-Waffe mehr gibt; Gorm gibt sie nur im zweiten Fall, der Brunnen mit 2 von 35 Anteilen.
- **Vampiric wird seltener:** Der Aufstieg aus Epic übersprang die leere Stufe und führte zu Vampiric; jetzt führt er zur Peitsche. Ist sie schon gezogen, bleibt es bei Epic (Regel aus #1305). Ein Aufstieg, der dann zu Vampiric weitergeht, änderte fast nichts (Vampiric ohne Brunnen 0,511 statt 0,508) und wurde nicht eingebaut.
- **Legendary ist seltener als Vampiric** (15 % gegen 43 % der Läufe): Es gibt nur ein Stück, und keine Truhe hat einen eigenen Anteil dafür.

Stellschraube, nicht geändert: Soll Legendary häufiger sein, bekommen die verschlossenen Truhen in `chests.*.locked` einen Anteil `legendary` (etwa 0,10, abgezogen von `epic`). Für mehr als ein Legendary je Lauf braucht es weitere Stücke.

## Auf einem Prop stehen schützt nicht mehr (#1780, vorläufig)

**Anlass:** Auf Kistenstapel, Stuhl oder Kerzenständer traf der Hieb eines gewöhnlichen Ghuls nie: Er reicht 1 m hoch, gemessen ab seinem eigenen Boden. Gorms Hammerwelle (0,4 m) und der Lichtring des Gruftwächters (0,6 m) liefen schon unter einem Eimer oder einer Urne durch.

**Regel:** Wer steht, wird getroffen, wer springt, weicht aus. Die Höhe eines Angriffs zählt zusätzlich ab der Fläche, auf der ein Spieler steht oder die er zuletzt verlassen hat, solange sie höchstens `raisedStand.reach` über dem Boden des Gegners liegt.

| Wert | vorher | jetzt |
|---|---|---|
| `raisedStand.reach` | – (entspricht 0) | **1,5 m** |

1,5 m liegt über dem höchsten Prop, auf das man springen kann (Stuhl, 1,18 m), und unter dem Käfig (2,48 m, nicht erreichbar).

**Gemessen** (ein Gegner, der Spieler steht 40 s still, zwei Startplätze, echte Werte und Ticks; Treffer je Lauf):

| Platz | Ghul | starker Ghul | Gruftwächter (Hieb und Ring) | Gorm (davon Wellen) |
|---|---|---|---|---|
| Boden | 35 / 35, gleich | 35 / 35, gleich | 14 / 14, gleich | 14 (6) / 14 (6), gleich |
| Eimer 0,45 m | 36 / 32, gleich | 36 / 31, gleich | 14 / 11, gleich | 14 (6) / 5 (0) → **14 (6) / 13 (6)** |
| Fass 0,96 m | 36 / 32, gleich | 36 / 31, gleich | 11 / 8 → **14 / 11** | 14 (6) / 5 (0) → **14 (6) / 13 (6)** |
| Kerzenständer 1,06 m | 0 / 0 → **36 / 32** | 36 / 31, gleich | 11 / 8 → **14 / 11** | wie beim Fass |
| Stuhl 1,18 m | 0 / 0 → **36 / 32** | 36 / 31, gleich | 11 / 8 → **14 / 11** | wie beim Fass |

- **Der Sprung vom Boden bleibt gleich gut.** Der Hieb des gewöhnlichen Ghuls geht vorbei, wenn man 12 bis 34 Ticks vorher abspringt (0,38 s breit), mit und ohne Regel. Auch wer vom Boden auf oder über ein Prop springt, weicht so oft aus wie vorher: Streift man im Steigen dessen Kante, gilt das nicht als Stehen; erst wer oben aufkommt, steht.
- **Der Sprung vom Prop ist jetzt so gut wie der vom Boden,** nicht mehr besser. Dem gewöhnlichen Ghul entgeht man mit denselben 12 bis 34 Ticks. Dem starken Ghul (1,3 m hoch) entgeht man durch Springen vom Boden nie, vorher wie jetzt. Vom Prop ging es vorher (Absprung ab 9 Ticks vor dem Hieb vom Eimer, ab 3 vom Fass, ab 1 vom Stuhl), jetzt nicht mehr. Das ist so entschieden (vorläufig).
- **Ohne Props ändert sich nichts:** Kein Raum hat heute Podeste oder Gruben, also ist die Standfläche dort immer der Boden. Ausnahme sind die festen Körper in Gorms Halle (Sarg, Fass, Schutt): Auch auf ihnen ist man vor der Welle nicht mehr sicher. Die Bots springen nie auf Props; ihre Ausgaben sind bytegleich mit `main` (`fight` Seeds 1..6, `fight --room all --seeds 1..3 --reaction 0.25`, `hunt` 1..200, `boss` 1..6, `furnished` 1..3000 und mit Dichte 0,25 1..1000).
- **Niedrige Decke:** Unter 3,5 bis 4 m stößt man beim Sprung von einem hohen Prop an und weicht dem Ghul nicht mehr aus. Betroffen ist nur das Geheimversteck (4 m, Urne und Kerzenständer); die Räume sind 6 m hoch, in den Gängen stehen keine Props.

Stellschraube: `raisedStand.reach` 0 schaltet die Regel ab; 1,1 ließe Kistenstapel und Stuhl wieder sicher sein.

## Schonzeit nach dem Stun (#1088, vorläufig)

Auftrag vom 2026-12-09 („Ja, alle Gegner kurz“). Bisher setzte jeder Treffer mit Stun die 1,5 s neu; `MakeImmune` rief niemand auf.

**Regel:** Ein laufender Stun wird nie erneuert, und nach seinem Ende nimmt der Gegner `statusEffects.stun.graceSeconds` lang keinen neuen an. Das gilt für Ghul, starken Ghul, Gruftwächter, Skelett und Fledermaus. Gorm nicht: Der Stun verlangsamt ihn nur (#1594). Ein abgewiesener Stun meldet nichts und trifft sonst wie immer; Flamme, Grabeskälte, Markierung, Taumeln und Konter sind unverändert.

| Wert | vorher | jetzt |
|---|---|---|
| `statusEffects.stun.graceSeconds` | – (jeder Treffer erneuert) | **1,5 s** |

**Gemessen** mit `dotnet run tools/stun-uptime.cs -- --minutes 5 --details` (Seed 1, echte Welten und Ticks): ein Gegner, ein stehender Spieler, der ohne Pause und ohne Fehlgriff angreift; 20 Angriffsarten, jede Seltenheitsstufe. „Handlungsunfähig“ zählt Stun, Zurückschleudern und Taumeln zusammen. Das ist die Obergrenze eines echten Kampfs, und der gleichmäßige Takt trifft das Konter-Fenster öfter, als ein Mensch es täte.

**Beide Teile der Regel getrennt** (Mittel über alle Angriffe und Stufen ohne Gorm; Fernwaffen = reine Betäubungszeit, ohne Schub und Taumeln):

| Regel | Handlungsunfähig, Mittel aller Angriffe | Betäubt, Mittel der Fernwaffen | Längste Strecke | Donnerbüchse, höchste Stufe | Wenigste Angriffe/min bei 25 % und Fernwaffe: Ghul / Gruftwächter / Skelett / Fledermaus |
|---|---|---|---|---|---|
| vorher (jeder Treffer erneuert) | 38,5 % | 24,8 % | 12,5 s | 73 % | 6,8 / 3,0 / 4,4 / 26,6 |
| nur „nicht erneuern“ (Schonzeit 0) | 36,6 % | 24,0 % | 3,3 s | 73 % | 6,8 / 3,0 / 4,4 / 26,6 |
| Schonzeit 0,5 s | 30,2 % | 17,9 % | 2,8 s | 39 % | 32,6 / 11,8 / 11,4 / 28,8 |
| Schonzeit 1 s | 29,2 % | 17,4 % | 2,8 s | 39 % | 32,6 / 11,8 / 11,4 / 28,8 |
| **Schonzeit 1,5 s (eingebaut)** | 28,4 % | 17,1 % | 2,8 s | 39 % | 32,6 / 11,8 / 11,4 / 28,8 |
| Schonzeit 2,5 s | 25,4 % | 13,8 % | 2,8 s | 27 % | 38,6 / 14,6 / 12,2 / 29,6 |
| Schonzeit 3 s | 24,8 % | 13,3 % | 2,8 s | 27 % | 38,6 / 14,6 / 12,2 / 29,6 |

- **„Nicht erneuern“ allein** beendet die langen Strecken (12,5 → 3,3 s), nimmt aber kaum Betäubungszeit (24,8 → 24,0 %) und gibt dem Gegner keinen Angriff zurück: Der nächste Stun kommt einen Tick nach dem Ende.
- **Erst die Schonzeit** gibt ihm Zeit zum Zuschlagen (Gruftwächter gegen Fernwaffen mindestens 11,8 statt 3,0 Angriffe je Minute) und senkt die Betäubungszeit auf 17,1 %.
- **Der Stun lohnt sich weiter:** Handlungsunfähig im Mittel 28,4 % mit Stun, 15,9 % ohne; die Donnerbüchse hält auf höchster Stufe 39 % der Zeit.

**Die Länge** (vorläufig, Stellschraube `graceSeconds`):

- **1,5 s (eingebaut):** dieselbe Zahl wie beim Taumeln; nach jedem Stun bleibt mehr Zeit, als ein Hieb oder Schuss zum Ausholen braucht (höchstens 1,0 s, Gruftwächter und Skelett; Ring und Ghulruf des Gruftwächters brauchen mit 1,8 und 2 s länger).
- **0,5 s:** misst sich fast gleich (Betäubungszeit 17,9 statt 17,1 %, dieselbe längste Strecke, dieselben Mindestangriffe), weil der Takt der Waffen gröber ist als der Unterschied. Nach einem Stun ist aber nur eine halbe Sekunde sicher.
- **2,5 s:** der erste Wert, den man merkt: Donnerbüchse 27 statt 39 %, Betäubungszeit im Mittel 13,8 %, Gruftwächter 14,6 statt 11,8 Angriffe je Minute.

### Vorher (jeder Treffer erneuert): schlechtester Gegner, handlungsunfähig % / längste Strecke s

Spalte „ohne Stun“: derselbe Angriff mit einer Waffe ohne Effekt.

| Angriff | ohne Stun | 10 % | 15 % | 20 % | 22,5 % | 25 % |
|---|---|---|---|---|---|---|
| Keule, getippt | 27 / 0,2 | 39 / 3,8 | 43 / 3,8 | 50 / 5,6 | 51 / 5,6 | 53 / 5,6 |
| Keule, halb | 55 / 0,6 | 57 / 3,7 | 58 / 2,6 | 59 / 3,7 | 60 / 3,7 | 60 / 4,7 |
| Keule, voll | 25 / 0,6 | 29 / 1,5 | 31 / 1,5 | 33 / 1,5 | 33 / 1,5 | 34 / 1,5 |
| Jagdaxt, getippt | 0 / 0,0 | 18 / 3,2 | 26 / 3,2 | 37 / 3,2 | 38 / 3,2 | 41 / 4,0 |
| Jagdaxt, halb | 46 / 0,7 | 41 / 4,4 | 40 / 4,4 | 40 / 4,4 | 41 / 4,4 | 42 / 5,8 |
| Jagdaxt, voll | 18 / 0,7 | 22 / 1,5 | 25 / 1,5 | 26 / 1,5 | 27 / 1,5 | 29 / 1,5 |
| Peitsche, getippt | 39 / 0,3 | 51 / 4,7 | 57 / 4,7 | 64 / 6,9 | 65 / 6,9 | 67 / 6,9 |
| Peitsche, halb | 88 / 1,1 | 71 / 4,0 | 67 / 4,3 | 67 / 4,3 | 65 / 4,3 | 69 / 5,2 |
| Peitsche, voll | 62 / 1,1 | 54 / 1,5 | 50 / 1,5 | 47 / 1,5 | 47 / 1,5 | 47 / 1,5 |
| Gewehr | 0 / 0,0 | 8 / 2,9 | 13 / 2,9 | 17 / 4,3 | 19 / 4,3 | 22 / 5,7 |
| Donnerbüchse | 0 / 0,0 | 52 / 1,5 | 65 / 1,5 | 69 / 1,5 | 71 / 1,5 | 73 / 1,5 |
| Armbrust | 0 / 0,0 | 6 / 1,5 | 8 / 1,5 | 10 / 1,5 | 10 / 1,5 | 13 / 1,5 |
| Messer | 0 / 0,0 | 11 / 2,5 | 16 / 3,5 | 22 / 3,5 | 23 / 3,5 | 26 / 3,5 |
| Peitsche getippt + Donnerbüchse (beide Stun) | 39 / 0,3 | 66 / 5,9 | 76 / 8,8 | 82 / 12,5 | 83 / 12,5 | 85 / 12,5 |
| Peitsche halb + Donnerbüchse (beide Stun) | 88 / 1,1 | 68 / 7,0 | 79 / 8,0 | 83 / 8,8 | 82 / 8,8 | 82 / 8,8 |
| Keule getippt + Messer (beide Stun) | 27 / 0,2 | 44 / 3,5 | 52 / 3,5 | 60 / 6,7 | 61 / 6,7 | 63 / 6,7 |
| Klinge voll (Taumeln) + Donnerbüchse (Stun) | 47 / 0,7 | 60 / 2,2 | 69 / 2,1 | 73 / 2,1 | 75 / 2,2 | 77 / 2,1 |
| Klinge voll (Taumeln) + Gewehr (Stun) | 47 / 0,7 | 48 / 2,9 | 48 / 3,2 | 50 / 4,3 | 50 / 4,3 | 51 / 6,0 |
| Keule voll + Donnerbüchse (Stun) | 25 / 0,6 | 62 / 3,3 | 72 / 3,3 | 74 / 3,3 | 77 / 3,3 | 78 / 3,3 |
| Axt voll (Taumeln) + Donnerbüchse (Stun) | 18 / 0,7 | 60 / 2,1 | 71 / 2,1 | 75 / 2,1 | 76 / 2,1 | 77 / 1,8 |

### Nachher (Schonzeit 1,5 s)

| Angriff | ohne Stun | 10 % | 15 % | 20 % | 22,5 % | 25 % |
|---|---|---|---|---|---|---|
| Keule, getippt | 27 / 0,2 | 37 / 1,5 | 40 / 1,5 | 42 / 1,5 | 42 / 1,5 | 44 / 1,5 |
| Keule, halb | 55 / 0,6 | 57 / 1,5 | 58 / 1,5 | 59 / 1,5 | 59 / 1,5 | 59 / 1,5 |
| Keule, voll | 25 / 0,6 | 29 / 1,5 | 31 / 1,5 | 33 / 1,5 | 33 / 1,5 | 34 / 1,5 |
| Jagdaxt, getippt | 0 / 0,0 | 14 / 1,5 | 19 / 1,5 | 23 / 1,5 | 23 / 1,5 | 24 / 1,5 |
| Jagdaxt, halb | 46 / 0,7 | 41 / 1,7 | 39 / 1,7 | 40 / 1,7 | 40 / 1,7 | 40 / 1,7 |
| Jagdaxt, voll | 18 / 0,7 | 22 / 1,5 | 24 / 1,5 | 25 / 1,5 | 25 / 1,5 | 27 / 1,5 |
| Peitsche, getippt | 39 / 0,3 | 47 / 1,8 | 50 / 1,8 | 51 / 1,8 | 52 / 1,8 | 52 / 1,8 |
| Peitsche, halb | 88 / 1,1 | 72 / 1,8 | 68 / 1,5 | 69 / 1,8 | 69 / 1,8 | 66 / 1,5 |
| Peitsche, voll | 62 / 1,1 | 56 / 1,5 | 52 / 1,5 | 51 / 1,5 | 51 / 1,5 | 51 / 1,5 |
| Gewehr | 0 / 0,0 | 8 / 1,5 | 12 / 1,5 | 14 / 1,5 | 14 / 1,5 | 16 / 1,5 |
| Donnerbüchse | 0 / 0,0 | 34 / 1,5 | 36 / 1,5 | 37 / 1,5 | 38 / 1,5 | 39 / 1,5 |
| Armbrust | 0 / 0,0 | 6 / 1,5 | 8 / 1,5 | 10 / 1,5 | 10 / 1,5 | 13 / 1,5 |
| Messer | 0 / 0,0 | 11 / 1,5 | 15 / 1,5 | 17 / 1,5 | 17 / 1,5 | 19 / 1,5 |
| Peitsche getippt + Donnerbüchse (beide Stun) | 39 / 0,3 | 55 / 1,8 | 58 / 1,8 | 58 / 1,8 | 58 / 1,8 | 59 / 1,8 |
| Peitsche halb + Donnerbüchse (beide Stun) | 88 / 1,1 | 65 / 2,8 | 63 / 2,8 | 63 / 2,8 | 63 / 2,8 | 65 / 2,8 |
| Keule getippt + Messer (beide Stun) | 27 / 0,2 | 39 / 1,7 | 45 / 1,7 | 46 / 1,7 | 47 / 1,7 | 48 / 1,7 |
| Klinge voll (Taumeln) + Donnerbüchse (Stun) | 47 / 0,7 | 52 / 2,2 | 52 / 2,2 | 55 / 2,2 | 56 / 2,2 | 56 / 2,2 |
| Klinge voll (Taumeln) + Gewehr (Stun) | 47 / 0,7 | 48 / 2,2 | 48 / 2,2 | 48 / 2,2 | 48 / 2,2 | 48 / 2,2 |
| Keule voll + Donnerbüchse (Stun) | 25 / 0,6 | 48 / 2,1 | 51 / 2,1 | 53 / 2,1 | 53 / 2,1 | 53 / 2,1 |
| Axt voll (Taumeln) + Donnerbüchse (Stun) | 18 / 0,7 | 45 / 2,1 | 47 / 2,1 | 48 / 2,1 | 48 / 2,0 | 49 / 2,1 |

### Je Gegner auf höchster Stufe (25 %): handlungsunfähig % / längste Strecke s / Angriffe je Minute

Unberührt greift ein Ghul 54,6-mal je Minute an, der Gruftwächter 23,4-mal, das Skelett 20,2-mal, die Fledermaus 37,6-mal, Gorm 20,2-mal. „-“: Die Waffe erreichte den Gegner nicht.

Vorher:

| Angriff | Ghul | starker Ghul | Gruftwächter | Skelett | Fledermaus | Gorm |
|---|---|---|---|---|---|---|
| Keule, getippt | 44 / 1,5 / 15,6 | 52 / 2,1 / 17,8 | 53 / 5,6 / 9,0 | 53 / 5,6 / 8,0 | 9 / 1,5 / 33,4 | - |
| Keule, halb | 28 / 1,5 / 22,8 | 60 / 1,5 / 0,6 | 35 / 4,7 / 8,6 | 0 / 0,6 / 20,0 | 7 / 1,5 / 34,4 | - |
| Keule, voll | 26 / 1,5 / 14,4 | 34 / 1,5 / 27,6 | 30 / 1,5 / 13,0 | 0 / 0,6 / 20,0 | 3 / 1,5 / 36,2 | - |
| Jagdaxt, getippt | 41 / 4,0 / 30,6 | 41 / 4,0 / 30,6 | 41 / 4,0 / 12,4 | 41 / 4,0 / 10,4 | 7 / 3,2 / 34,0 | - |
| Jagdaxt, halb | 42 / 4,4 / 17,0 | 35 / 5,8 / 32,0 | 32 / 5,8 / 13,0 | 4 / 4,4 / 19,2 | 5 / 4,4 / 35,4 | - |
| Jagdaxt, voll | 28 / 1,5 / 33,0 | 29 / 1,5 / 35,4 | 29 / 1,5 / 14,2 | 4 / 1,5 / 19,2 | 5 / 1,5 / 35,4 | - |
| Peitsche, getippt | 67 / 6,9 / 15,8 | 46 / 6,6 / 28,2 | 46 / 6,6 / 11,4 | 46 / 6,6 / 10,0 | 63 / 6,6 / 13,6 | 0 / 0,0 / 20,2 |
| Peitsche, halb | 56 / 5,2 / 22,2 | 51 / 5,2 / 25,2 | 36 / 5,2 / 11,8 | 43 / 5,2 / 8,6 | 69 / 5,2 / 9,0 | 2 / 0,2 / 20,2 |
| Peitsche, voll | 46 / 1,5 / 26,4 | 45 / 1,5 / 27,4 | 31 / 1,5 / 12,4 | 47 / 1,5 / 7,2 | 45 / 1,5 / 20,6 | 4 / 0,2 / 20,2 |
| Gewehr | 22 / 5,7 / 42,0 | 22 / 5,7 / 42,0 | 22 / 5,7 / 17,6 | 22 / 5,7 / 15,2 | 22 / 5,7 / 28,6 | 0 / 0,0 / 20,2 |
| Donnerbüchse | 73 / 1,5 / 6,8 | 73 / 1,5 / 6,8 | 73 / 1,5 / 3,0 | 68 / 1,5 / 4,4 | 27 / 1,5 / 26,6 | 0 / 0,0 / 20,2 |
| Armbrust | 13 / 1,5 / 46,6 | 13 / 1,5 / 46,6 | 13 / 1,5 / 19,4 | 13 / 1,5 / 17,2 | 13 / 1,5 / 32,2 | 0 / 0,0 / 20,2 |
| Messer | 26 / 3,5 / 39,4 | 26 / 3,5 / 39,4 | 26 / 3,5 / 15,8 | 26 / 3,5 / 14,4 | 8 / 2,5 / 34,2 | 0 / 0,0 / 20,2 |
| Peitsche getippt + Donnerbüchse (beide Stun) | 85 / 8,8 / 3,4 | 85 / 8,8 / 3,4 | 85 / 8,8 / 1,0 | 84 / 12,5 / 1,4 | 83 / 11,7 / 4,8 | 0 / 0,0 / 20,2 |
| Peitsche halb + Donnerbüchse (beide Stun) | 82 / 5,3 / 4,6 | 81 / 5,4 / 4,8 | 81 / 5,3 / 1,4 | 81 / 5,2 / 1,2 | 78 / 8,8 / 6,4 | 2 / 0,2 / 20,2 |
| Keule getippt + Messer (beide Stun) | 58 / 3,5 / 10,8 | 63 / 3,8 / 13,4 | 61 / 6,7 / 6,8 | 61 / 6,7 / 6,8 | 13 / 3,6 / 31,6 | 0 / 0,0 / 20,2 |
| Klinge voll (Taumeln) + Donnerbüchse (Stun) | 77 / 2,1 / 4,8 | 76 / 1,8 / 5,2 | 75 / 2,1 / 2,8 | 56 / 1,8 / 7,2 | 32 / 1,7 / 24,8 | 0 / 0,0 / 20,2 |
| Klinge voll (Taumeln) + Gewehr (Stun) | 51 / 6,0 / 9,4 | 35 / 5,7 / 32,4 | 33 / 6,0 / 12,4 | 22 / 5,7 / 15,0 | 23 / 5,7 / 27,6 | 0 / 0,0 / 20,2 |
| Keule voll + Donnerbüchse (Stun) | 51 / 3,3 / 8,8 | 78 / 3,3 / 3,0 | 74 / 1,6 / 3,2 | 56 / 1,6 / 7,6 | 25 / 1,6 / 27,0 | 0 / 0,0 / 20,2 |
| Axt voll (Taumeln) + Donnerbüchse (Stun) | 75 / 1,8 / 6,2 | 77 / 1,8 / 5,0 | 76 / 1,8 / 2,6 | 62 / 1,8 / 5,8 | 37 / 1,8 / 22,4 | 0 / 0,0 / 20,2 |

Nachher:

| Angriff | Ghul | starker Ghul | Gruftwächter | Skelett | Fledermaus | Gorm |
|---|---|---|---|---|---|---|
| Keule, getippt | 32 / 1,5 / 22,4 | 44 / 1,5 / 23,2 | 28 / 1,5 / 15,6 | 28 / 1,5 / 13,8 | 9 / 1,5 / 33,4 | - |
| Keule, halb | 28 / 1,5 / 22,8 | 59 / 1,5 / 0,6 | 28 / 1,5 / 10,8 | 0 / 0,6 / 20,0 | 7 / 1,5 / 34,4 | - |
| Keule, voll | 26 / 1,5 / 14,4 | 34 / 1,5 / 27,6 | 25 / 1,5 / 13,8 | 0 / 0,6 / 20,0 | 3 / 1,5 / 36,2 | - |
| Jagdaxt, getippt | 24 / 1,5 / 40,0 | 24 / 1,5 / 40,0 | 24 / 1,5 / 16,4 | 24 / 1,5 / 14,6 | 5 / 1,5 / 35,6 | - |
| Jagdaxt, halb | 40 / 1,7 / 15,6 | 29 / 1,7 / 35,4 | 25 / 1,7 / 15,2 | 2 / 1,5 / 19,6 | 5 / 1,5 / 35,6 | - |
| Jagdaxt, voll | 26 / 1,5 / 34,4 | 26 / 1,5 / 38,2 | 27 / 1,5 / 13,6 | 11 / 1,5 / 18,6 | 5 / 1,5 / 35,0 | - |
| Peitsche, getippt | 52 / 1,8 / 24,6 | 23 / 1,5 / 41,2 | 23 / 1,5 / 17,2 | 23 / 1,5 / 15,0 | 48 / 1,8 / 19,8 | 0 / 0,0 / 20,2 |
| Peitsche, halb | 47 / 1,5 / 26,8 | 46 / 1,5 / 27,6 | 30 / 1,5 / 12,2 | 36 / 1,5 / 10,4 | 66 / 1,5 / 10,4 | 2 / 0,2 / 20,2 |
| Peitsche, voll | 44 / 1,5 / 27,8 | 43 / 1,5 / 28,2 | 28 / 1,5 / 13,8 | 51 / 1,5 / 4,8 | 42 / 1,5 / 21,4 | 4 / 0,2 / 20,2 |
| Gewehr | 16 / 1,5 / 45,2 | 16 / 1,5 / 45,2 | 16 / 1,5 / 19,0 | 16 / 1,5 / 16,4 | 16 / 1,5 / 30,8 | 0 / 0,0 / 20,2 |
| Donnerbüchse | 39 / 1,5 / 32,6 | 39 / 1,5 / 32,6 | 39 / 1,5 / 11,8 | 38 / 1,5 / 11,4 | 20 / 1,5 / 28,8 | 0 / 0,0 / 20,2 |
| Armbrust | 13 / 1,5 / 46,6 | 13 / 1,5 / 46,6 | 13 / 1,5 / 19,4 | 13 / 1,5 / 17,2 | 13 / 1,5 / 32,2 | 0 / 0,0 / 20,2 |
| Messer | 19 / 1,5 / 43,2 | 19 / 1,5 / 43,2 | 19 / 1,5 / 18,0 | 19 / 1,5 / 15,8 | 6 / 1,5 / 35,2 | 0 / 0,0 / 20,2 |
| Peitsche getippt + Donnerbüchse (beide Stun) | 39 / 1,5 / 32,4 | 39 / 1,5 / 32,4 | 39 / 1,5 / 12,0 | 39 / 1,5 / 11,2 | 59 / 1,8 / 15,4 | 0 / 0,0 / 20,2 |
| Peitsche halb + Donnerbüchse (beide Stun) | 57 / 2,4 / 22,4 | 47 / 2,2 / 29,6 | 49 / 2,2 / 6,0 | 53 / 2,6 / 6,4 | 65 / 2,8 / 11,6 | 2 / 0,2 / 20,2 |
| Keule getippt + Messer (beide Stun) | 43 / 1,7 / 16,8 | 48 / 1,7 / 21,2 | 31 / 1,5 / 14,8 | 31 / 1,5 / 13,2 | 11 / 1,7 / 31,4 | 0 / 0,0 / 20,2 |
| Klinge voll (Taumeln) + Donnerbüchse (Stun) | 56 / 2,2 / 8,8 | 49 / 2,2 / 25,4 | 47 / 2,2 / 10,0 | 34 / 1,7 / 12,4 | 23 / 1,7 / 26,8 | 0 / 0,0 / 20,2 |
| Klinge voll (Taumeln) + Gewehr (Stun) | 48 / 2,2 / 8,6 | 29 / 1,9 / 35,0 | 28 / 1,9 / 14,0 | 16 / 1,5 / 16,2 | 17 / 1,6 / 30,0 | 0 / 0,0 / 20,2 |
| Keule voll + Donnerbüchse (Stun) | 40 / 2,0 / 12,4 | 53 / 2,0 / 16,6 | 44 / 2,1 / 10,8 | 35 / 2,1 / 12,0 | 18 / 1,6 / 29,6 | 0 / 0,0 / 20,2 |
| Axt voll (Taumeln) + Donnerbüchse (Stun) | 47 / 2,0 / 24,0 | 49 / 2,1 / 26,6 | 47 / 2,0 / 10,2 | 35 / 1,7 / 12,0 | 24 / 1,7 / 28,0 | 0 / 0,0 / 20,2 |

### Offen: Der Konter allein kann Angriffe ganz verhindern

Im gleichmäßigen Takt kommen Ghul und Fledermaus gegen die halb geladene Peitsche, das Skelett gegen die voll geladene und der starke Ghul gegen die halb geladene Keule (0,6 je Minute) nicht mehr zum Angriff, **auch ganz ohne Stun**. Die längste Strecke am Stück bleibt dabei bei 1,1 s: Der Gegner handelt, aber jedes Ausholen wird gekontert. Das ist der Konter (#1087), nicht der Stun oder das Taumeln im Wechsel; an ihm ist hier nichts geändert. Wie viel davon mit menschlicher Streuung übrig bleibt, ist hier nicht gemessen.
