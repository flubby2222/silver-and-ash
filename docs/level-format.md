# Level-Format

Level sind einfache Textdateien in `assets/levels/`. **Ein Zeichen = eine Zelle** (2 × 2 m), **eine Zeile = eine Reihe**.

## Zeichen

| Zeichen | Zelle | Boden | Decke |
|---|---|---|---|
| `#` | Wand | – | – |
| ` ` (Leerzeichen) | Wand (praktisch für unregelmäßige Formen) | – | – |
| `.` | Boden | 0 m | 3,5 m |
| `P` | Boden mit **Spielerstart** – genau einmal pro Level | 0 m | 3,5 m |
| `1` | Podest, niedrig | 0,25 m | 3,5 m |
| `2` | Podest, mittel | 0,5 m | 3,5 m |
| `3` | Podest, hoch | 0,75 m | 3,5 m |
| `_` | Grube | −1 m | 3,5 m |
| `D` | Boden mit **Trainingspuppe** in der Mitte (beliebig oft) | 0 m | 3,5 m |
| `G` | Boden, auf dem ein **Ghul** startet (beliebig oft); er schaut zum Spielerstart | 0 m | 3,5 m |
| `B` | Boden, über dem eine **Vampirfledermaus** schwebt (beliebig oft), ca. 2,2 m hoch und immer mit Abstand zur Decke | 0 m | 3,5 m |
| `T` | Boden, auf dem **Gorm** (der Troll, Boss) startet; er schaut zum Spielerstart | 0 m | 3,5 m |

### Props

Großbuchstaben sind Figuren, **Kleinbuchstaben sind Props** (Issue #1007). Die Zelle ist normaler Boden (0 m, Decke 3,5 m), der Prop steht darauf:

| Zeichen | Prop | Grundfläche, Höhe | Platz in der Zelle | Zerbricht |
|---|---|---|---|---|
| `b` | Fass | rund, Ø 0,72 m, 0,96 m | Ecke | ja |
| `p` | Kürbis | rund, Ø 0,58 m, 0,51 m | frei | ja |
| `c` | Kistenstapel aus drei einzelnen Kisten | 0,7 × 0,7 × 0,7 m, 0,62 × 0,63 × 0,61 m, oben 0,58 × 0,58 × 0,46 m | Ecke | ja, jede für sich |
| `t` | Tisch | 1,5 × 0,77 m, 0,78 m | Wand | ja |
| `s` | Stuhl | 0,48 × 0,53 m, 1,18 m | Wand | ja |
| `e` | Eimer | rund, Ø 0,36 m, 0,45 m | frei | ja |
| `u` | Urne | rund, Ø 0,4 m, 0,65 m | Ecke | ja |
| `k` | Kerzenständer | rund, Ø 0,48 m, 1,06 m | Ecke | nein |
| `w` | Wand mit Ketten | 2 × 0,2 m, 2,87 m | Wand | nein |
| `f` | Kerkerkette mit Kugel (Trefferkörper nur die Kugel) | rund, Ø 0,31 m, 0,31 m | frei | nein |
| `r` | Strohbett (Trefferkörper ohne Saum der Decke) | 1,96 × 1,02 m, 0,54 m | Wand | noch nicht (#1533) |
| `i` | Eisenkäfig | rund, Ø 1,08 m, 2,48 m | frei | nein |
| `h` | Hängekette mit Haken | rund, Ø 0,17 m, 2,15 m | hängt von der Decke | nein |
| `g` | Gittertür, fest verschlossen (Trefferkörper von Wand zu Wand, das Türblatt ist 1,84 m breit) | 2 × 0,3 m, 3,2 m | quer im Durchgang | nein |
| `v` | Betbank mit Rückenlehne, Kniebrett und Gesangbuch, nach zwei Treffern zerbrochen, nach dem ersten angeschlagen | 1,88 × 0,82 m, 1,3 m | frei | ja |
| `y` | Grabkreuz mit Sockel (Trefferkörper ohne den Hügel davor) | 1,18 × 0,38 m, 1,73 m | frei | nein |
| `m` | Alter Teppich, flach: hält nichts auf | 2,77 × 1,64 m, 0,03 m | frei | nein |
| `j` | Tonkrug (bisher nur in Gorms Halle, dort als `breakable`) | rund, Ø 0,42 m, 0,49 m | Ecke | ja |

- **Wand:** Der Prop dreht den Rücken zur ersten Wand neben seiner Zelle (Reihenfolge Norden, Westen, Süden, Osten; Norden ist die Zeile darüber) und steht direkt davor. **Ecke:** Er rückt zusätzlich an die zweite Wand. **Frei:** Er steht in der Mitte. Ohne Wand steht jeder Prop in der Mitte; in einem Gang von einer Zelle Breite rückt auch ein freier an die Wand, damit man vorbeikommt. **Quer im Durchgang:** Er steht in der Mitte und hat die Wände des Durchgangs links und rechts. **Hängend:** Er hängt in der Mitte der Zelle von der Decke und fällt nie.
- **Trefferkörper:** ein stehender Zylinder oder Quader je Prop, etwas gröber als das Modell. Er hält Körper, Schüsse und Sicht auf; beim Tisch bleibt frei, was auf der Platte liegt. Über niedrige Props schießt man hinweg und springt darauf.
- **Teppich** (`m`): Er ist breiter als eine Zelle und ragt links und rechts je 0,39 m in die Nachbarzelle. Nur seine eigene Zelle muss frei sein; an einer Wand läuft der Rand darunter. Auf seinen Zellen startet kein Gegner und liegt keine Beute, wie auf anderen Props auch.
- **Betbank und Grabkreuz** (`v`, `y`): frei stehend, an der Biegung eines eine Zelle breiten Gangs kommt ein Gruftwächter nicht daran vorbei. Dort gehören sie nicht hin.
- **Gitter** (`i`, `g`) sind ein einziger Trefferkörper, Stäbe und Lücken zusammen: Man sieht hindurch, aber kein Schuss und kein Hieb kommt durch, auch keiner eines Gegners. Durch die **Hängekette** und die **Kugel der Kerkerkette** (`f`) laufen und schlagen Spieler und Gegner hindurch, nur Schüsse und Würfe enden an ihnen.
- **Die Gittertür lässt sich nicht öffnen.** Sie darf nie der einzige Weg sein; ein Gegner dahinter bleibt am Gitter stehen. Über ihr bleiben bis zur Decke eines normalen Durchgangs (3,5 m) 30 cm offen, wie man es am Modell sieht: Ein steil nach oben geworfenes Messer kommt dort hindurch.
- **Nicht in Gänge oder Knicke von einer Zelle Breite** gehören Strohbett, Eisenkäfig und Gittertür: Ein Gruftwächter (1 m breit) kommt dort nicht an ihnen vorbei.
- **Gegner** gehen um Props herum. Damit das geht, muss neben einem Prop ein Weg von mindestens 1,2 m Breite bleiben (im Bossraum 2 m, Gorm ist breiter). Eine Reihe von Props quer durch einen Gang schließt ihn, und die Gegner bleiben davor stehen. Zwei Plätze sind deshalb auch für einen einzelnen Prop heikel, und dort gehört keiner hin: die Mitte einer **T-Kreuzung** aus Gängen von einer Zelle Breite (dort gelten keine zwei gegenüberliegenden Wände, ein freier Prop bleibt also in der Mitte stehen) und die **Zelle direkt vor einem Durchgang**. Ein Gegner, der geradeaus vorbei will, kann davor stehen bleiben. Liegt der nächste Wegpunkt in einem Prop oder führt der Weg dorthin durch einen, etwa in der letzten freien Zelle zwischen anderen Props und einer Wand, sucht ein Gegner am Boden auf einem Raster von 10 cm einen Weg, durch den sein Körper passt (Issue #1510, `FittedWay`, höchstens 10 m weit).
- **Neuer Prop:** eine Zeile in [`PropLibrary.Kinds`](../src/SilverAndAsh.Core/World/PropLibrary.cs) (Modell, Trefferkörper, Ausrichtung, Material, was er aufhält) und eine in `PropLibrary.Sets` (Zeichen). Mehr Code braucht er nicht.
- **Genauer gesetzt** (jeder Ort, Vierteldrehungen, jede Höhe) wird ein Prop im Code: `Level.WithProps([new Prop(kind, x, z, foot, turns)])`.
- **Raum-Vorlagen** nehmen dieselben Zeichen (Issue #1443), nur der Bossraum lehnt sie ab; dort setzt die feste Ausstattung zerbrechliche Stücke genau (Wort `breakable`, unten). Große Props stehen in jedem Lauf, kleine (`p`, `e`, `u`, `j`) mit der Häufigkeit `props.smallChance` aus `balance.json`. Kein Prop gehört an eine Tür, neben eine Truhe oder auf den Platz eines Teleporters: Im Startraum und in `treasure/vault.txt` steht deshalb keiner bzw. kein großes Stück mitten an der Wand (Tests `PropRoomPlacementTests`, `PropNeighbourTests`).
- **Kleine Stücke stehen nicht im Weg** (Issue #1815): Kürbis, Eimer, Urne, Stuhl und Kerzenständer (`p`, `e`, `u`, `s`, `k`) stehen weder in den zwei Zellen gerade vor einer Türstelle noch **frei im Raum**. Frei heißt: Rand zu Rand mehr als 1 m von jeder Wand (auch ein Säulenblock zählt) und von jedem großen Stück, das selbst so nah an einer Wand steht; an ein anderes kleines Stück, das fehlen kann, lehnt nichts. Kürbis und Eimer bleiben in der Zellmitte, außer in einem schmalen Durchgang; neben einer Wand bliebe dort eine Lücke von 0,7 m, die die Wege-Regel verbietet. Sie stehen deshalb nur in Durchgängen mit Wänden an zwei Seiten, wo sie an eine Wand rücken (Test `SmallPropPlacementTests`).
- **Gruppen mit Grund** statt je ein Stück pro Ecke (Issue #1815): Lager (Kisten, Fass, Kerze), Wachplatz (Tisch, Stuhl, Kerze), Urnen mit Kerze; dazwischen leere Fläche. Auch in einer Gruppe gilt die Wege-Regel: zwischen zwei Zellen mit Props höchstens 5 cm oder mindestens 1,2 m; echte Sitzgruppen und gemeinsames Auswürfeln kommen mit den neuen Räumen (#1406).

## Regeln

- Kürzere Zeilen werden mit Wand aufgefüllt. Alles außerhalb des Levels gilt als Wand.
- Leere Zeilen am Ende werden ignoriert.
- Fehler (unbekanntes Zeichen, fehlendes oder doppeltes `P`, leeres Level) werden mit **Zeile und Spalte** gemeldet.
- **Trainingspuppen** (`D`) stehen auf normalem Boden (0 m). Man läuft nicht durch sie hindurch; liegt eine am Boden, kann man über sie hinweggehen.

## Was der Spieler mit Höhen machen kann

Die Physik kommt aus [Entscheidung 0002](entscheidungen/0002-spiellogik-von-anfang-an-3d.md) und Issue #21:

- **Stufen bis 0,4 m** steigt man einfach hinauf → eine Treppe `.123` ist begehbar (je 0,25 m).
- **Höhere Kanten** blockieren wie eine Wand – außer man springt hoch genug (Sprunghöhe ca. 1 m).
- **Gruben** blockieren nicht: Man fällt hinein und kann wieder herausspringen (1 m tief, Sprung ca. 1 m).

## Beispiel

```
##########
#P..123..#
#........#
#..___...#
#........#
##########
```
Eine kleine Treppe nach oben (`123`) und eine Grube (`___`).

## Ein Level starten

**Standard ist ein Durchlauf auf Ebene 0** („THE CATACOMBS“): eine aus den Raum-Vorlagen erzeugte Ebene (siehe unten), bei jedem Start und nach jedem Tod mit **neuem Seed**, also neuem Grundriss. Der Seed steht im Log. Mit `--seed` spielt man einen bestimmten Grundriss; gleicher Seed = gleiche Ebene, gleiche Gegner:

```
dotnet run --project src/SilverAndAsh.Game -- --seed 123
```

**Sieg:** Im Bossraum wartet **Gorm, the Chained** (ADR 0007). Er greift nah mit Hammer (Schockwelle: **springen**) oder Rundumschwung (Kette auf Brusthöhe: **Dodge**) an, aus der Ferne mit dem Kettenwurf (**zur Seite** oder hinter eine Säule). Jeder Angriff wird angekündigt, danach ruht er kurz. Verfehlt der Hammer, steckt die Keule fest und Gorm nimmt doppelten Schaden. Alle Werte in `balance.json` unter `gorm`. Ist er tot, ist der Bossraum geräumt: In 3 s fährt eine **Wendeltreppe** aus dem Boden, in der großen Halle durch das Loch im Gewölbe (Zeile `stairs`, siehe „Feste Ausstattung“), sonst in der Raummitte. **„[F] Climb the stairs“** gewinnt den Durchlauf.

**Ende eines Durchlaufs:** Nach dem Tod (2 s später) bzw. dem Sieg (2 s später) erscheint „YOU DIED“ / „VICTORY“ mit der Statistik des Durchlaufs und der Wahl „New run“ / „Title“. Die Statistik wird außerdem als Zeile in `%LOCALAPPDATA%\SilverAndAsh\runs.log` geschrieben.

Die alten **handgebauten Level** aus `assets/levels/` startet man mit `--level <name>` (Dateiname ohne `.txt`). Sie haben keine Räume und Türen, alle Gegner sind von Anfang an wach, und nach dem Tod beginnt dasselbe Level von vorn:

```
dotnet run --project src/SilverAndAsh.Game -- --level test
```

```
dotnet run --project src/SilverAndAsh.Game -- --level heights
```

**Waffen und Items ausprobieren**, bevor man sie finden kann: Mit `--give <waffe>` oder `--give <item>` beginnt jeder Durchlauf mit dieser Waffe oder diesem Item. Eine Nahkampfwaffe kommt in die Hand, eine Fernwaffe auf den ersten freien Platz (ist keiner mehr frei, tauscht sie wie F mit der Waffe in der Hand, Issue #1576), ein Item zu den Items (Issue #791). Die Namen sind die englischen ohne Leer- und Satzzeichen, Groß- und Kleinschreibung egal: Waffen `silverblade`, `club`, `pistol` …, Items `huntersboots`, `ironflask`, `silverrosary`, `quickdrawholster`, `bladeparry`, `hunterseye`, `leech`, `ashenheart`. Ein unbekannter Name bricht mit „Unknown weapon '…'. Known: …“ und der vollständigen Liste ab. Das geht auch mehrfach und lässt sich mit `--seed` kombinieren. Es wirkt **nur in der Debug-Version** (`dotnet run`), nicht im Release:

```
dotnet run --project src/SilverAndAsh.Game -- --give club
dotnet run --project src/SilverAndAsh.Game -- --give leech --give ashenheart
```

Eine Waffe kann gleich mit **Statuseffekt** beginnen (Issue #884): `--give <waffe>:<effekt>`, etwa `--give rifle:stun`. Sonst trägt eine Waffe nur dann einen Effekt, wenn man sie findet und es auswürfelt (30 %). Die Effektnamen sind die englischen aus dem Code, Groß- und Kleinschreibung egal: `marked`, `cleansingflame` (auch `flame`), `gravechill` (auch `chill`), `stun`, `leech`. Einen Effekt tragen können `club`, `rifle`, `blunderbuss`, `huntersaxe`, `whip`, `stakecrossbow` und `throwingknives`; die Startwaffen `silverblade` und `pistol` tragen nie einen, ebenso kein Item. Ein unbekannter Effekt oder ein Effekt an so einem Stück bricht ab: „Unknown effect '…' in '--give …'. Known: …“ bzw. „'…' cannot carry an effect in '--give …'. Weapons that can: …“. Der Effekt löst bei einem Treffer mit der Trefferchance der Stufe der Waffe aus (`weaponHitChance` in `assets/balance.json`), wie bei einer gefundenen Waffe. Nennt man dieselbe Waffe mehrmals, gilt die letzte Angabe (`--give rifle:stun --give rifle` gibt das Gewehr ohne Effekt). Ohne `:effekt` bleibt alles wie vorher. Auch das gilt nur in der Debug-Version:

```
dotnet run --project src/SilverAndAsh.Game -- --give rifle:stun
dotnet run --project src/SilverAndAsh.Game -- --give club:flame --give whip:chill
```

**Eine einzelne Raum-Vorlage begehen** (Issue #528), etwa um eine neue Vorlage zu prüfen: `--room <datei>` baut ein geschlossenes Level aus genau dieser Datei aus `assets/rooms/`. Der Ordner bestimmt die Raumart wie im Generator. Um die Vorlage läuft ein Ring aus Wand. Man steht im **ersten Türplatz** (`+`, in Leserichtung zuerst) und blickt in den Raum; alle anderen Türplätze sind Wand. Gegner und Kisten werden nach denselben Regeln wie auf Ebene 0 verteilt. Ein Kampfraum versiegelt sich beim Betreten, seine Gegner kommen hervor, ein Bossraum hat Gorm. Nach dem Tod beginnt derselbe Raum von vorn. Die Option geht auch im Release; mit `--seed` und `--give` lässt sie sich kombinieren, nicht mit `--level` oder `--showroom`. Das Spiel startet dann **ohne Titelmenü direkt im Raum** (über Esc → Titel kommt man trotzdem hin) und lädt **nur diese eine Vorlage**: Eine kaputte andere Vorlage in `assets/rooms/` hält die Vorschau nicht auf (Issue #534).

Zwei Unterschiede zum Lauf auf Ebene 0: Die Vorschau zeigt **immer die leichteste Besetzung**. Sie hat nur einen Raum, sein Abstands-Anteil ist 0, also gelten die Werte für den Kampfraum nahe am Start. Und weil der Türplatz hier keine Tür ist, **versiegelt sich ein Kampfraum schon, wenn die Körpermitte die erste Raumzelle erreicht**; im Spiel erst, wenn der ganze Körper aus der Tür heraus ist.

```
dotnet run --project src/SilverAndAsh.Game -- --room assets/rooms/combat/l-hall.txt
```

Mit `--no-enemies` bleibt der Raum **ohne Gegner** (Kisten gibt es trotzdem), um ihn in Ruhe anzusehen:

```
dotnet run --project src/SilverAndAsh.Game -- --room assets/rooms/combat/l-hall.txt --no-enemies
```

Das **Foto vom Eingang** (nur Debug-Version, siehe [foto-skript.md](foto-skript.md)) zeigt das erste Bild im Türplatz und heißt nach der Vorlage, hier `room-combat-l-hall.png`:

```
dotnet run --project src/SilverAndAsh.Game -- --room assets/rooms/combat/l-hall.txt --photo entrance --out tmp\fotos\lauf-1
```

Der Ordner von `--out` muss leer oder neu sein; für den nächsten Lauf also einen neuen Ordner nehmen (`lauf-2` …), unter `tmp\` im eigenen Arbeitsordner, und nie committen.

Die beiden `--` trennen die Optionen für `dotnet` von denen für das Spiel. Erlaubt sind Namen aus Kleinbuchstaben, Ziffern und `-`. `--level generated` ist dasselbe wie gar kein `--level`.

## Im Code

- Einlesen: [`src/SilverAndAsh.Core/World/LevelParser.cs`](../src/SilverAndAsh.Core/World/LevelParser.cs)
- Datenmodell: [`Level.cs`](../src/SilverAndAsh.Core/World/Level.cs), [`Cell.cs`](../src/SilverAndAsh.Core/World/Cell.cs)

## Raum-Vorlagen

Ab v0.8 werden Ebenen aus **Raum-Vorlagen** zusammengesetzt (siehe [Entscheidung 0005](entscheidungen/0005-ebenen-raeume-durchlauf.md)). Eine Vorlage ist eine Textdatei im selben Format wie oben, abgelegt in `assets/rooms/<raumart>/`, z. B. `assets/rooms/combat/pillars.txt`. **Der Ordner bestimmt die Raumart:**

| Ordner | Raumart | Decke ohne Angabe | Besonderheit |
|---|---|---|---|
| `start` | Startraum | 6 m | genau ein `P` |
| `combat` | Kampfraum | 6 m | groß und verwinkelt (10–18 Zellen je Richtung), mind. 30 freie Felder abseits der Türen |
| `corridor` | Gang | 3,5 m | schmal, gern mit Knick |
| `boss` | Bossraum | 6 m | **genau ein** Türplatz (gilt später für alle Räume mit nur einem Eingang) |

**Eigene Deckenhöhe (Issue #1405):** Jede Vorlage kann ihre Höhe selbst nennen, mit einer Zeile **über** der ersten Rasterzeile:

```
ceiling: 4.5
#+#
#.#
#+#
```

- Der Wert steht in **Metern mit Punkt** (`4.5`, nicht `4,5`) und gilt für alle Bodenfelder der Vorlage, auch gedreht und gespiegelt. Ohne die Zeile gilt der Wert der Tabelle.
- Erlaubt sind **3,5 bis 8 m**, im Bossraum **6 bis 8 m** (Gorms erhobene Keule reicht fast an 6 m).
- Türen behalten ihre Höhe (3,5 m, das Boss-Portal 6 m); darüber steht in der höheren Halle Wand. Fallgitter hängen in der Tür und ändern sich nicht.
- Säulen im Bossraum, die Wendeltreppe und die Fledermäuse richten sich nach der Decke. Die Säulen- und Treppenmodelle sind für eine Decke bei 6 m gebaut und werden darüber in die Höhe gestreckt. Die Treppe reicht 2 m weiter hinauf (Issue #1813): in das Loch im Gewölbe, unter einer geschlossenen Decke sieht man das Stück nicht.
- Falsche Angaben nennen Datei und Zeile, z. B. `combat/hall.txt, line 1: A ceiling of 9 m is not allowed in a combat room: between 3.5 m and 8 m.` Abgelehnt werden auch ein unlesbarer Wert, eine zweite `ceiling`-Zeile, eine unbekannte Einstellung und eine Einstellung unterhalb der ersten Rasterzeile.
- Zum Ansehen gibt es Testräume unter `tests/rooms/` (nicht Teil des Spiels), etwa `--room tests/rooms/combat/height-80.txt`, und die Fotos `height-35`, `height-45`, `height-60`, `height-80` und `height-stairs-80` ([foto-skript.md](foto-skript.md)).

**Layout-Art und Konzept (Issue #1011):** Ebenfalls über der ersten Rasterzeile, in beliebiger Reihenfolge, steht, worum sich der Raum dreht:

```
layout: nodes
concept: breach
idea: Two halves meet in a single gap 2 m wide: hold it, or break through it.
```

- `layout` ist `symmetric`, `concentric`, `nodes`, `field` oder `none` (die vier Arten erklärt [levelbaukasten.md](design/levelbaukasten.md#die-vier-layout-arten)).
- `concept` ist ein kurzer Name aus Kleinbuchstaben und `-`, `idea` sagt dasselbe in einem Satz. Verglichen wird nur der Name: Zwei Kampfräume mit demselben `concept` stehen nie nacheinander.
- Kampf- und Bossräume nennen alle drei. Start-, Schatz- und Geheimräume und Gänge haben `layout: none` und `concept: none`, ohne `idea`; etwas anderes lehnt der Parser dort ab.
- Der Parser nimmt auch eine Vorlage ohne diese Zeilen an (Testräume); für sie gilt die Regel nicht. Dass jede Vorlage des Spiels sie hat, prüft `RoomConceptTests`.

Den **Vorraum** (`RoomKind.Antechamber`, Issue #565) gibt es nicht als Ordner: Seine Form ist fest eingebaut ([`Antechamber.cs`](../src/SilverAndAsh.Core/World/Antechamber.cs)), ein Ordner `antechamber` wird abgelehnt.

Zusätzlich zu den Zeichen oben gibt es:

| Zeichen | Bedeutung |
|---|---|
| `+` | **Türplatz** in der Außenwand. Der Generator setzt hier eine Tür, wenn er einen Raum anschließt; ungenutzte Türplätze bleiben Wand. |

Regeln für Vorlagen:

- Der **äußere Rand** einer Vorlage ist immer **Wand oder Türplatz** – nie Boden. So grenzt ein Raum nie offen nach außen, und zwei verbundene Räume treffen sich immer Wand an Wand.
- Jede Vorlage hat **mindestens einen Türplatz**. Ein Türplatz liegt **am Rand**, **nicht in einer Ecke**, und **dahinter (nach innen) ist Boden**.
- In **Räumen** (nicht in Gängen) ist auch **links und rechts** dieses Bodenfelds Boden: Eine Tür sitzt nie bündig an einer Seitenwand, man läuft also nie direkt an einer Wand entlang hinein.

  ```
  erlaubt:   verboten:
  ###+###    #####+#
  #.....#    #.....#
  ```
- `G` und `B` sind die **Punkte für Gegner** (Issue #1012), von Hand gesetzt: `G` für alles, was am Boden steht (Ghul, Armbrust-Skelett, Gruftwächter), `B` für Fledermäuse. Nur Kampfräume brauchen welche. Ein Punkt heißt nach seinem Zeichen und seiner Nummer in Leserichtung (`G1`, `G2`, `B1`, …; `C1` für Beute); der Name bleibt am Punkt, wenn der Generator den Raum dreht oder spiegelt ([`RoomPoint`](../src/SilverAndAsh.Core/World/RoomPoint.cs)). Welche Punkte ein Durchlauf nutzt, entscheidet der Seed (siehe „Arenen und Schwierigkeit“). Regeln, die Tests für alle Vorlagen prüfen:
  - Kein Punkt liegt in der **Eingangszone** eines Türplatzes: 6 m breit und 4 m tief direkt hinter der Tür ([`EntranceZone`](../src/SilverAndAsh.Core/World/EntranceZone.cs)).
  - Zwei Punkte liegen mindestens `difficulty.spacing` auseinander, also nie direkt nebeneinander (schräg geht).
  - Welche Türplätze der Raum auch benutzt: Es bleiben zusammen genug Punkte für das größte Budget (heute 12), darunter 3 für Fledermäuse.
  - Kein Punkt liegt auf der Zelle, auf der in der Raummitte ein Teleporter stehen kann: Breite Gegner dürfen dort nicht beginnen (#1611).
- `entrance: short` über den Zeilen sagt: **Der Raum ist zu klein**, um alle Gegnerpunkte aus der Reichweite eines Spielers in der Eingangszone zu halten (weitester Weg in `difficulty.emergeTime` plus `difficulty.playerDistance`, zusammen rund 15 m ab dem Rand der Zone). Dort ziehen Gegner beim Zufallen der Gitter weiter um (#987). Ein Test verlangt die Zeile genau dann, wenn sie stimmt; heute steht sie in allen vier Kampfräumen.
- `C` ist ein **Kistenplatz** (Boden), nur in Kampf-, Schatz- und Secret-Räumen. Kisten stehen nur in Schatz- und Secret-Räumen (seit #1568, siehe „Kisten“); der Platz in Kampf-Vorlagen bleibt frei. Jede Kampf-Vorlage hat einen, jede Schatz-Vorlage einen oder zwei.
- **Schatzräume** (`assets/rooms/treasure/`) und **Secret Rooms** (`assets/rooms/secret/`) haben **genau einen** Türplatz, **keine** Gegnerplätze und **mindestens einen** Kistenplatz.
- Sie sind **Schutzräume**: Gegner betreten sie nie, auch nicht ihre Tür, und sehen keinen Spieler darin. Für Bewegung, Sicht und Wegsuche der Gegner sind diese Felder Wand (`GameWorld.EnemyLevel`).
- `P` gibt es **nur im Startraum**, Trainingspuppen (`D`) gar nicht.
- `T` ist **Gorms Platz** und nur im Bossraum erlaubt, höchstens einmal. Fehlt er, steht Gorm auf dem Feld nahe der Raummitte. Der Platz der Treppe bleibt frei: die Raummitte oder die Ecke aus der Zeile `stairs` der Ausstattung.
- Der Boden muss **zusammenhängen** – kein Bodenfeld darf abgeschnitten sein.
- Auf Ebene 0 gibt es noch **keine Höhenunterschiede** (keine `1`/`2`/`3`/`_`), auch wenn der Parser sie schon versteht.
- Der Generator darf Vorlagen **drehen** (in Vierteldrehungen) und **spiegeln** – Türplätze drehen sich mit. Eine Vorlage muss also nicht in jeder Ausrichtung angelegt werden.
- Fehler werden mit **Datei, Zeile und Spalte** gemeldet, z. B. `combat/pillars.txt, line 3: Door slot '+' in column 1 sits in a corner; a door needs a side.`
- Ein Test liest **alle** mitgelieferten Vorlagen ein – eine kaputte Vorlage fällt also schon in der CI auf.

Beispiel (Gang mit Knick, `assets/rooms/corridor/bend.txt`):

```
#+####
#.####
#.####
#.####
#....+
######
```

Im Code: [`RoomTemplateParser.cs`](../src/SilverAndAsh.Core/World/RoomTemplateParser.cs), [`RoomTemplate.cs`](../src/SilverAndAsh.Core/World/RoomTemplate.cs).

### Feste Ausstattung eines Raums (Issue #1585)

Neben einer Vorlage kann eine Datei gleichen Namens mit der Endung `.fittings` liegen, etwa `assets/rooms/boss/great-hall.fittings` neben `great-hall.txt`. Sie nennt, was in diesem Raum **immer an derselben Stelle** steht: Bodenmuster, Nischen, Wandstücke, Pfeiler, Löcher, Modelle, Flammen, Lichter und Schmutz. Räume ohne so eine Datei bleiben, wie sie waren.

- **Eine Zeile je Stück:** erst das Wort, dann seine Werte, durch Leerzeichen getrennt. `#` beginnt einen Kommentar.
- **Zellen** (Spalte, Zeile) zählen ab 0 von der nordwestlichen Ecke der Vorlage, die Außenwand mitgezählt. **Metermaße** (x, y, z) zählen von derselben Ecke; x nach Osten, z nach Süden, y nach oben ab Boden. Eine Zelle ist 2 m breit.
- **Seite** ist `north`, `east`, `south` oder `west` und meint die Wand an dieser Seite der Zelle.

| Wort | Werte | Bedeutung |
|---|---|---|
| `look` | Wand Boden Decke `[Zelle Zelle]` | Texturen des Raums (Buchstaben wie im Musterraum). Mit zwei Zellen, Nordwest und Südost, gilt die Zeile nur für dieses Rechteck und geht dort dem Look des Raums vor; die letzte passende Zeile zählt. Ohne `look`-Zeile würfelt der Raum seine Texturen wie jeder andere. Statt eines Buchstabens geht in einem Geheimraum auch `earth` (Issue #1416, Absatz „Erde“ unten). |
| `gate` | Zelle Zelle | die Türfelder, um die herum der Plan gezeichnet ist |
| `stairs` | x z | nur im Bossraum, höchstens einmal: Hier steigt die Wendeltreppe auf (Issue #1813). Die Stelle ist eine Ecke von vier offenen Feldern; über ihnen fehlt die Decke, das Gewölbe und der Ring (`gewoelbe_loch_*`) schließen sie. Ohne die Zeile: Raummitte, geschlossene Decke. |
| `group`, `group gate` … `end` | | Stücke, die zusammengehören: Fällt eines weg, fallen alle weg. `group gate` rückt mit der wirklichen Tür mit. |
| `body` | Modell `round` Radius unten oben, oder Modell `box` x0 z0 x1 z1 unten oben | macht jedes Modell dieses Namens fest, in Metern um seinen Ursprung |
| `tile` | Stück Zelle Seite | ein Wandstück, das es sonst per Zufall gibt (`WallTileKind`) |
| `niche` | Form Füllung Zelle Seite `[lit]` | eine Nische (`WallNicheForm`, `WallNicheFilling`); `lit` stellt ein Kerzenlicht davor |
| `pillar` | x z Seite | ein Wandpfeiler, in Metern |
| `hole` | Zelle Seite unten oben `[von bis]` | ein Loch in der Wand für ein eingesetztes Modell |
| `model` | Modell x y z Grad | ein Modell aus `assets/models/`, das zum Stein gehört |
| `masonry` | Modell x y z Grad | die Kante einer aufgebrochenen Mauer (Issue #1416): ein Modell je Wandmuster, `<Modell>_a` bis `<Modell>_d`. Gezeichnet wird das Muster der Wand, aus der es hinausblickt (`MasonryLook`); es wird nie gespiegelt, weil auch die Steine der Ebene es nie sind |
| `prop` | Modell x y z Grad | dasselbe für Dinge, die jemand hingestellt hat |
| `breakable` | Prop x y z Grad | ein Prop aus `PropLibrary.Kinds` mit seinem Namen dort (`barrel`, `bucket`, `urn`, `jug`; nur runde, die zerbrechen): Er steht frei gedreht wie die übrige Ausstattung, zerbricht wie überall und hat Silber wie seine Art (Issue #1855, Gorms Halle) |
| `flame` | Modell x y z Grad | eine Flamme: leuchtet selbst und bewegt sich (`FlameMotion`) |
| `light` | Art x y z | ein festes Licht (`RoomLightKind`) |
| `moss`, `earth` | x y z Reichweite Stärke `[Gewicht]` | Moos und Erde rund um einen Punkt; das Gewicht sagt, wie viel ein Meter Höhe gegen einen Meter am Boden zählt (mehr: bleibt flach, weniger: klettert) |
| `damp` | x y z Reichweite Stärke `[Gewicht]` | ein feuchter Fleck auf Boden oder Decke; er endet bei etwa vier Fünfteln der Reichweite |
| `soot`, `water` | x y z Seite Länge Breite | Ruß- und Wasserspur an einer Wand |

- **Drehen und spiegeln** macht der Generator mit der Vorlage zusammen; die Datei beschreibt nur die Lage, in der die Vorlage gezeichnet ist.
- **Schichten** (`moss`, `earth`, `damp`, `soot`, `water`) liegen nur auf Stein: auf Boden, Wand, Decke, Säulen, Nischen und allem, was mit `model` gesetzt ist, nie auf `prop` und `flame` (`SurfaceLayerLook`, Issue #1545). **Eine Schicht liegt nur auf Flächen ihres eigenen Raums** und seiner Türen, auch wenn sie weiter reicht: nie im Raum hinter der Wand und nie in dessen Nischen. Je Zelle zählen höchstens 8 runde Flecken und 4 Streifen, die stärksten.
- **Türen gehen vor:** Was in einer Tür, in ihrer Wand oder fest direkt vor ihr stünde, fällt mit seiner ganzen Gruppe weg. Bodenplatten und was ab 3,5 m Höhe hängt, bleiben.
- **Fest** ist nur, was eine `body`-Zeile hat. Bis zur Stufenhöhe (0,4 m) steigt man darüber. Feste Ausstattung zerbricht nie; was zerbrechen soll, steht als `breakable` (seine Trefferkörper kommen aus `PropLibrary`, nicht aus `body`). Zerbrechliche Stücke stehen in `Level.Props` hinter allen anderen: So bleiben Silber und Plätze der übrigen Props bei gleichem Seed, wie sie waren.
- **Höhe in Bossräumen** (Entscheidung zu #1758): In Räumen mit einem Boss gibt es keine Stelle mit 1,0 bis 1,8 m lichter Höhe, unter die ein Spieler passt. Dort bliebe er nach dem Ausweichen geduckt, und Gorms Kette und Haken gingen über ihn hinweg. Was höher hängt, lässt ihn stehen; was tiefer hängt oder am Boden steht, hält ihn draußen (geprüft in `RoomFittingsWaysTests`).
- **Zufall:** Es wird nichts gewürfelt, alle anderen Räume bleiben bei gleichem Seed gleich. Im Raum selbst fallen die zufälligen Wandstücke weg.
- **Bodenplatten** enden in den Fugen des Halbmeter-Rasters von Boden D und liegen nur auf Boden D; sonst passen die Fugen nicht. Liegt eine auf der anderen, trennen sie mindestens 3 mm, sonst flimmert es.
- **Erde** (`look earth earth earth`, Issue #1416) gibt es nur in Geheimräumen; jede andere Raumart lehnt der Parser ab, gewürfelt wird sie nie. Ihre Kachel ist 8 m breit (512 × 512) und liegt im Raum statt im Raster der Ebene: Der Raum zeigt dasselbe Bild, egal wie er gedreht oder gespiegelt ist (`RoomPlan`, `EarthTexturing`). Gegenüberliegende Wände sind Spiegelbilder, so wie angenommen; die Vergleichsfassung läuft einmal rund um den Raum (`EarthLayout.Around`, Kacheln 6,4 m breit, nur in Fotoszenen). Die Türzelle bleibt Stein; darin stehen die Bruchkante der Mauer (`masonry`) und der gegrabene Gang (`model erde_stollen`), verdeckt, solange die rissige Wand steht. Ihr Ursprung liegt 16 cm im Raum: Was näher als 5 cm an einer Tür beginnt, gilt als Teil der weggebrochenen Wand und fällt weg. Schichten liegen nicht auf Erde. Beispiel: `assets/rooms/secret/nook.fittings`, mit `ceiling: 4`, weil der Holzverbau für 4 m gebaut ist.
- **Fehler** nennen Datei und Zeile, z. B. `boss/great-hall.fittings, line 12: There is no model assets/models/barrel.glb.` Abgelehnt werden unbekannte Wörter, fehlende Modelle, Plätze außerhalb des Raums, ein Wandfeld mit zwei Stücken, eine Gruppe ohne `end` und eine Datei ohne Vorlage.

Im Code: [`RoomFittingsParser.cs`](../src/SilverAndAsh.Core/World/RoomFittingsParser.cs) (lesen), [`RoomFittings.cs`](../src/SilverAndAsh.Core/World/RoomFittings.cs) (Daten), [`RoomFittingsPlacement.cs`](../src/SilverAndAsh.Core/World/RoomFittingsPlacement.cs) (ins Level setzen), [`RoomFittingsView.cs`](../src/SilverAndAsh.Game/Rendering/RoomFittingsView.cs) (zeichnen).

## Wie der Generator eine Ebene baut

Der [`LevelGenerator`](../src/SilverAndAsh.Core/World/LevelGenerator.cs) setzt aus den Vorlagen per Seed eine Ebene zusammen:

1. **Startraum** hinlegen (zufällige Vorlage, gedreht/gespiegelt). Er bekommt **genau eine Tür**: Sobald der erste Raum an ihm hängt, bleiben seine übrigen Türplätze Wand. So liegt der Ausgang je Seed in einer anderen Richtung, und durch den Startraum führt keine Schleife.
2. **Kampfräume** an freie Türplätze anhängen, bis die Zahl aus `balance.json` (`layout.combatRoomsMin` … `combatRoomsMax`) erreicht ist. Mit der Chance `layout.corridorChance` liegt ein **Gang** dazwischen, sonst teilen sich die Räume eine Wand mit Tür. Bei `0` gibt es gar keine Gänge.
3. **Schleifen** (höchstens `layout.maxLoops`): Der Generator sucht gezielt Stellen, an denen ein neuer Raum – oder ein Raum plus Gang, oder nur ein Gang – zwei freie Türplätze verbindet. So gibt es einen zweiten Weg herum. Zwei Räume, die schon verbunden sind (Tür oder Gang), werden nicht ein zweites Mal verbunden. **Jede Ebene hat mindestens eine** (Issue #1013): Bringt ein Anlauf zu wenige, beginnt der Generator neu (siehe unten). Der erste Anlauf muss alle `maxLoops` bringen, jeder weitere darf eine weniger bringen, aber nie keine. Nur wenn 25 Anläufe an den Räumen scheitern (etwa bei einem einzigen Kampfraum), gilt auch eine Ebene ohne Schleife.
4. **Vorraum und Bossraum** hinter einem der Räume, die am weitesten vom Start liegen (Issue #565). Der **Vorraum** ist immer gleich: 4 × 5 Zellen (8 × 10 m), 6 m hoch, ohne Gegner, ohne Truhe, ohne Brunnen, nie eine Arena. Sein **Eingang** sitzt mittig an einer langen Seite (5 Zellen), die **Bosstür** an der anstoßenden kurzen Seite (4 Zellen) auf dem mittleren Feld, das näher am Eingang liegt, und dem zweiten mittleren Feld daneben (zwei Zellen breit, Issue #566) – der Weg zum Boss knickt also einmal. Der Vorraum wird gedreht und gespiegelt, bis er passt; dafür wird keine Zufallszahl gezogen. Direkt dahinter (nie über einen Gang) liegt der **Bossraum**. Er ist damit **immer der entfernteste Raum** und hat **genau einen Eingang**. Passt hinter keinen der entferntesten Räume ein Vorraum samt Bossraum, scheitert der Versuch und der Generator beginnt neu (siehe unten); klappt das 50-mal nicht, bricht er mit `InvalidOperationException` ab.
5. **Secret Rooms** (`layout.secretRooms`, Standard 1): direkt an einem **Kampfraum**, nie über einen Gang, näher am Start als der Boss. Ihr Zugang ist keine Tür, sondern eine **rissige Wand** (`DoorKind.Cracked`).
6. **Schatzräume** zuletzt: `layout.treasureRooms` Stück (Standard 2), jeder hinter einer **Eisentür**. Ob sie verschlossen ist, würfelt der Seed nach dem Raumbau für jede Tür einzeln (`layout.treasureDoorLockedChance`, vorläufig 50 %, Issue #1009). Schatzräume sind **Sackgassen**, hängen **nie am Startraum** und liegen immer **näher am Start als der Boss**. Hinter einem Schloss liegt so nie etwas Wichtiges: Der Boss ist immer ohne Schlüssel erreichbar.

Regeln, die immer gelten (und über viele Seeds getestet werden):

- Räume **überlappen nicht**. Sie dürfen sich eine Wand teilen, aber Boden berührt nie Boden eines anderen Raums – auch nicht über Eck.
- Zwei **Kampfräume**, die direkt oder über einen Gang verbunden sind, haben nie dasselbe **Konzept** (Issue #1011). Gewürfelt wird wie ohne die Regel; nur ein Wurf, der sie verletzt, wird unter den übrigen passenden Räumen wiederholt. Eine Schleife, die zwei gleiche Konzepte verbinden würde, entsteht nicht.
- Räume sind **nur über Türen** verbunden; jede Tür verbindet **genau zwei Räume**.
- **Alles ist erreichbar.**
- Ein **Gang** führt immer von einem Raum zu einem anderen, nie ins Leere und nie direkt in einen weiteren Gang.
- Räume mit **nur einem Eingang** (Boss, Schatz und Secret, später Händler, Altar) bekommen nie eine zweite Tür.
- Der **Vorraum** hat genau zwei Türen (Eingang und Bosstür) und bekommt keine Schleife.
- Jede Ebene hat **drei Teleporter**, manche einen vierten ([`TeleporterPlacement`](../src/SilverAndAsh.Core/World/TeleporterPlacement.cs), ohne Würfeln):
  - **Startraum** (Issue #979): in der **Ecke rechts vom Ausgang**, aus Sicht eines Spielers im Startraum, der auf den Ausgang schaut: das letzte Feld rechts an der Wand des Ausgangs, mit der Schauseite schräg in den Raum (45° zu den Wänden, zur Seite der Raummitte). Der Startraum hat genau eine Tür. Ist die Ecke nicht frei (Truhenplatz, Spielerstart, andere Tür), nimmt er das freie Feld rechts vom Ausgang, das ihr am nächsten ist (bei gleichem Abstand das nähere an der Ausgangswand), sonst dasselbe links; zuletzt das Feld nahe der Raummitte, dort nicht gedreht.
  - **Mitte** (Issues #979 und #1809, **vorläufige Entscheidung der Leitung**): auf halbem Weg zwischen dem Teleporter im Startraum und dem am Bosstor. Gemeint ist der kürzeste Weg in gegangenen Feldern (ohne Diagonalen; verschlossene Türen und rissige Wände zählen als Wand, es braucht also weder Schlüssel noch Geheimnis). Er steht in dem Kampfraum, durch den ein solcher Weg der Hälfte am nächsten führt. Hat keiner dieser Räume Platz, nimmt er den Kampf- oder Schatzraum, der am wenigsten Räume daneben liegt und dessen Abzweig der Hälfte am nächsten ist (bei Gleichstand die kleinere Raumnummer). Im Raum steht er auf dem freien Feld nahe der Mitte, nie auf oder neben einer Truhe oder dem Brunnen. Seine Schauseite zeigt zum Eingang des Raums: zu der Tür, durch die der kürzeste Weg vom Spielerstart hereinführt (Issue #1575).
  - **Bosstor** (nächster Punkt).
  - **Abseits** (Issue #1825, „Far Hall“, **vorläufige Entscheidung der Leitung**): ein vierter, wenn eine zusammenhängende Gruppe von mindestens **fünf Kampfräumen** (`FarGroupRooms`) weiter als **einen Raum** (`FarRooms`) vom nächsten der drei anderen weg ist. Gezählt wird durch jede Tür außer verschlossenen und rissigen Wänden, **Gänge zählen nicht als Räume**. Zusammen gehören zwei ferne Kampfräume, wenn man vom einen zum anderen nur durch Türen und Gänge kommt, und so weiter in der Kette. Er steht in dem Raum der Gruppe, der die Wege der Gruppe zum nächsten Teleporter zusammen am stärksten verkürzt; eine Sackgasse nur, wenn kein anderer Raum der Gruppe Platz hat (bei Gleichstand die kleinere Raumnummer). Von mehreren Gruppen bekommt ihn die größte, bei gleicher Größe die mit der kleinsten Raumnummer. Höchstens einer je Ebene, ohne Würfeln. Er kommt zuletzt, nach Props und Einbauten, und hält sich von allem fern: kein Gegner startet in seinem Feld, dort sitzt kein Wandstück, Prop oder Einbau, und sein Feld schneidet keinen Weg ab – weder in der Ebene noch bei geschlossenen Türen in seinem Raum (im Kampf fallen die Gitter, der Weg außen herum ist dann weg). Im Raum wählt er das Feld wie der mittlere und schaut zum Eingang; steht in dieser Richtung gleich eine Wand (L-Hallen), dreht er sich wie eine Truhe zur besten der vier Richtungen mit Boden davor.
- Der **Boss-Tor-Teleporter** steht im Vorraum in der Ecke gegenüber der Bosstür (das erlaubte Feld, das am weitesten von ihr weg ist) und ist zur Raummitte gedreht. Das ist eine **vorläufige Entscheidung der Leitung** (Issue #565).
- Ungenutzte Türplätze bleiben Wand. Türen sind 3,5 m hoch, auch in hohen Räumen (das Boss-Portal 6 m).
- Bleibt der Generator stecken (kein Raum passt mehr) oder fehlen Schleifen, versucht er es mit den nächsten Zufallszahlen **desselben** Seeds noch einmal – das Ergebnis bleibt also gleich.

Zu jeder erzeugten Ebene gibt es neben den Zellen eine Liste der **Räume** (Art, Fläche, Abstand zum Start in Räumen) und der **Türen** (Lage, welche zwei Räume). Die Gegner setzt danach [`EnemyPlacement`](../src/SilverAndAsh.Core/World/EnemyPlacement.cs) mit dem Spawn-Budget (siehe „Arenen und Schwierigkeit“).

## Türen im Spiel

Jede Tür des Generators wird im Spiel zu einer echten Tür ([`Door.cs`](../src/SilverAndAsh.Core/Gameplay/Door.cs)):

- **Alle Türen starten geschlossen.** Eine geschlossene Tür füllt ihre Türzelle aus. Die Welt behandelt diese Zelle dann als Wand, deshalb blockiert sie Laufen, Sicht der Gegner, Schüsse, Blutgeschosse und die Wegsuche der Gegner, ganz ohne Sonderregeln.
- **F** öffnet die Tür, auf die man schaut, aus höchstens 2 m (von den Augen bis zur Türfläche). Dafür erscheint der Hinweis „[F] Open“. Offen bleibt offen; ein neuer Durchlauf beginnt wieder mit geschlossenen Türen.
- **Arten:** normal (Holz), Boss (die Tür zum Bossraum), Eisen ohne Schloss (`DoorKind.Iron`, Tür eines Schatzraums, F öffnet sie) und verschlossen (`DoorKind.Locked`, Eisen mit Vorhängeschloss: F öffnet sie nur mit Schlüssel und verbraucht einen).
- **Rissige Wand** (Zugang zum Secret Room): sieht aus wie Wand mit feinen Rissen und ist in jeder Hinsicht Wand. F wirkt nicht, die Arena vergittert sie nicht, und die Karte zeigt sie nicht. Nur ein **voll aufgeladener Klingenhieb** aus Klingenreichweite bricht sie auf; danach ist die Öffnung frei. Normale Hiebe und Schüsse tun nichts.
- **Gitter:** Jede Tür kann zusätzlich **vergittert** sein (Arena, siehe unten). Dann blockiert sie, auch wenn sie offen ist, und F wirkt nicht.
- F ist die **eine** Interaktionstaste. Alles, womit man interagieren kann, ist ein `IInteractable` (heute Türen und Kisten, später Personen).

## Kisten

Kisten setzt [`ChestPlacement`](../src/SilverAndAsh.Core/World/ChestPlacement.cs) nach den Gegnern auf die Kistenplätze `C` (ADR 0006):

- Kisten stehen **nur in Schatz- und Secret-Räumen** (seit #1568), nie in Kampfräumen und nie im Start-, Händler- oder Bossraum.
- **Schatzräume** bekommen `chests.treasureChestsMin` … `treasureChestsMax` Kisten (Standard 1), **Secret Rooms** **eine**; sie stehen von Anfang an.
- **Stufe des Inhalts:** Common, Rare, Epic, Legendary oder Vampiric (Legendary steht in den Anteilen aller Kisten mit 0: Die Peitsche, das einzige Stück, kommt als Bonusstufe über Epic). Es gibt nur eine Art Kiste (seit #1306): Jede würfelt erst, ob sie verschlossen ist (`lockedChance`), dann die Stufe nach den Anteilen ihrer **Raumart** und ihres **Schlosses** (`open` / `locked` unter `chests.treasure`, `secret`). Vampiric gibt es nur aus verschlossenen Kisten. Der Abstand zum Start spielt keine Rolle.
- **Richtung** (#990, vorläufig): Die Vorderseite zeigt in die der vier Achsenrichtungen, die am ehesten zum **Eingang** des Raums weist, das ist die Tür, die vom Start aus auf dem kürzesten Weg erreicht wird. Steht direkt davor Wand, Fels oder eine Stufe, die höher ist als ein Schritt, nimmt sie die nächstbeste freie Richtung. Bei seitlicher Richtung drehen sich Körper und Trefferfläche mit. Die Richtung wird nicht gewürfelt: Plätze und Inhalt hängen nur am Seed ([`ChestFacing`](../src/SilverAndAsh.Core/World/ChestFacing.cs)).
- Höchstens `chests.goodChestsMax` Kisten (3) je Ebene liegen über Common; überzählige werden zu Common, die Kiste im Secret Room nie.
- **Verschluss und Inhalt** (ein Ausrüstungsstück, seit #1568 aus jeder Kiste; Chance je Stufe unter `chests.equipmentChance`; Blutfläschchen kommen von Gegnern, Silber von Gegnern und aus zerbrochenen Props, seit #1304 und #1814) werden gleich beim Bauen der Ebene gewürfelt: **gleicher Seed = gleiche Kisten**, egal wie man spielt.
- **Öffnen** mit F (aus der Nähe auf die Kiste schauen). Eine verschlossene Kiste braucht einen Schlüssel. Der Inhalt springt zum Spieler heraus und wird durch Drüberlaufen aufgenommen; die offene Kiste bleibt leer stehen.
- Alle Werte stehen in `balance.json` unter `chests`, pro Raumart ein eigener Block.

## Arenen und Schwierigkeit

**Gegner aufstellen** ([`EnemyPlacement`](../src/SilverAndAsh.Core/World/EnemyPlacement.cs)):

- Nur **Kampf-** und **Bossräume** bekommen Gegner. Startraum, Gänge, Schatz- und Secret-Räume bleiben leer.
- **Spawn-Budget:** Jeder Kampfraum bekommt ein Budget. Es steigt mit dem **Abstand zum Start**: `budgetNear` im nächsten Kampfraum, `budgetFar` im entferntesten, dazwischen gleichmäßig. Der Bossraum hat sein eigenes (`budgetBoss`, Standard 0: Gorm kämpft allein).
- Der Raum **kauft** davon Gegner: Ein Ghul kostet `ghoulCost`, eine Fledermaus `batCost`. Welche Art als Nächstes kommt, entscheiden **Gewichte**, die ebenfalls von „near“ nach „far“ gleiten; weiter hinten gibt es mehr Fledermäuse.
- **Plätze:** Jeder Gegner steht auf einem der von Hand gesetzten Punkte `G`/`B` seines Raums (Issue #1012), mindestens `doorDistance` (4 m) vor und `sideDoorDistance` (10 m) neben jeder Tür, die der Raum wirklich hat, und `spacing` (2,5 m) von anderen Gegnern entfernt. Die Auswahl hat einen eigenen Seed-Strom (`SeedStream.EnemyPoints`); Anzahl und Art kommen weiter aus `SeedStream.Enemies`, ein neuer Punkt in einer Vorlage ändert also nur die Plätze. Sind alle Punkte eines Raums belegt oder hat er keine (Bossraum, Testräume), nimmt er ein zufälliges freies Bodenfeld; gibt es auch keins mehr, endet der Einkauf.
- So sieht derselbe Raum in jedem Durchlauf anders aus. Jeder Kampfraum bekommt **mindestens einen** Gegner. **Gleicher Seed = gleiche Gegner.**
- Alle Werte stehen in `balance.json` unter `difficulty`; der Balance-Report zeigt Budget und Gegner pro Kampfraum.

**Arena** ([`RoomState`](../src/SilverAndAsh.Core/Gameplay/RoomState.cs), Logik in `GameWorld`):

1. Gegner in **Kampfräumen** sind vor dem Verriegeln **noch nicht da** (Issue #424): Sie warten auf ihrer Startzelle im Boden (Ghule) bzw. in der Decke (Fledermäuse), werden nicht gezeichnet, sind kein Ziel und kein Hindernis. Durch die offene Tür kann man also niemanden treffen oder herauslocken. Ihre Startzellen hält die Platzierung `difficulty.doorDistance` von den Türen fern. Beim Verriegeln sind die Plätze der Spieler bekannt (Issue #445): Könnte irgendein Spieler einer Startzelle näher als `difficulty.playerDistance` kommen, bevor der Gegner draußen ist (Abstand plus der weiteste Weg in `difficulty.emergeTime`: zwei Dashes, die übrige Zeit im Sprung mit Höchsttempo, zusammen rund 12 m; `GameWorld.ReachWhileEmerging`), kommt der Gegner auf der nächsten freien Zelle des Raums heraus, die diesen Abstand zu allen Spielern und `doorDistance` zu den Türen hält; gibt es keine, auf der freien Zelle, die am weitesten von allen Spielern entfernt ist. Umgesetzt wird nur in diesem Tick, solange noch kein Gegner zu sehen ist; danach bleibt jeder, wo er auftaucht (#1573). „Frei“ heißt nur, dass keine andere Figur des Raums auf der Zelle steht. Unter den Zellen, die weit genug weg sind, haben die Vorrang, die `difficulty.spacing` zu den anderen Gegnern halten; gibt es keine solche, zählt nur der Abstand zu den Spielern. Gegner im **Bossraum** (Gorm) **schlafen** wie bisher: Sie stehen still, bis der Raum betreten wird; trifft man einen, wacht der Raum auf, wird aber nicht versiegelt.
2. **Betreten** heißt: mit dem **ganzen Körper** im Raum, nicht mehr in der Türzelle. Sonst würde das Gitter auf den Spieler fallen.
3. Beim **ersten Betreten** eines Kampf- oder Bossraums mit lebenden Gegnern fallen an **allen** seinen Türen Gitter herunter, die Gegner erwachen (Ereignis `RoomSealed`). Im Kampfraum **erscheint** dabei die erste **Welle** (Ereignis `WaveEmerged`, noch ohne Geräusch): Ghule wachsen aus dem Boden, Fledermäuse sinken aus der Decke, in `difficulty.emergeTime` Sekunden. Solange greifen sie nicht an und nehmen keinen Schaden. Ein Kampfraum hat eine Liste von Wellen; heute genau eine mit allen seinen Gegnern. Ist eine Welle tot und eine weitere übrig, erscheint die nächste.
   - **Gegner im Durchgang:** Steht beim Versiegeln ein Gegner (jeder Art) ganz oder teilweise in einer Türzelle des Raums, wird er unverletzt knapp hinter die Tür in den Raum geschoben (`GameWorld.PushOutOf`). Quer zum Durchgang bleibt er, wo er war, aber innerhalb der Breite der Türzelle, damit er nicht in einer Wand landet.
   - **Vorläufige Entscheidung der Leitung (Issue #572, Urteil beim Spieltest):** Das gilt auch für **fremde** Gegner, etwa einen Ghul aus dem Gang oder dem Startraum, der einem Spieler bis in den Durchgang gefolgt ist. Er landet in der Arena und kämpft dort mit, zählt aber nicht zu ihren Gegnern und hält das Räumen nicht auf.
4. Sind alle Gegner des Raums tot (alle Wellen), ist er **geräumt** (`RoomCleared`). Die Gitter heben sich, die Tür, durch die man kam, ist wieder frei, **sobald ihr Gitter über `grates.blockHeight` hängt** (eine Tür ohne Gitter sofort); die anderen lassen sich mit F öffnen.
5. Ein geräumter Raum versiegelt sich **nie wieder**. Ein Kampfraum ohne Gegner gilt beim Betreten sofort als geräumt.

## Karte

Ein Raum (auch ein Gang) gilt als **entdeckt**, sobald ein Spieler auf einem seiner Bodenfelder steht – die Türzelle allein reicht nicht. Die **Karte auf M** zeigt nur entdeckte Räume, dazu die Türen, die an einen entdeckten Raum grenzen, **liegen gelassene Blutphiolen** in entdeckten Räumen (roter Punkt, `GameWorld.KnownBloodVials`) und die eigene Position mit Blickrichtung. Ein neuer Durchlauf beginnt ohne Entdeckungen. Handgebaute Level haben keine Räume, also auch keine Karte.
