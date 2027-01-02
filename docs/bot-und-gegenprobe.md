# Bot und Gegenprobe

Zwei Werkzeuge für Tester und Reviewer (Issue #573), damit niemand für jeden PR einen eigenen Bot oder ein eigenes Mutations-Skript schreibt:

- **`tools/SilverAndAsh.BotRun`** spielt Ebene 0 ohne Fenster durch: Arena-Türen, Tod und Neustart, der Weg zum Boss, und prüft viele Seeds auf Bau-Fehler.
- **`tools/gegenprobe.sh`** macht eine Stelle im Code absichtlich kaputt, lässt gefilterte Tests laufen, zählt die roten und setzt die Datei zurück. Das ist die *Gegenprobe* aus CLAUDE.md: Ein Test ist nur etwas wert, wenn er rot wird, sobald die geprüfte Stelle nicht mehr stimmt.

## Bot (`tools/SilverAndAsh.BotRun`)

**Wohin der Bot schreibt (Issue #1295):** Er schreibt nichts, nur auf die Konsole; die Tests arbeiten in eigenen Ordnern unter `Path.GetTempPath()`. `LogFolderSourceTests` wird rot, sobald eine `.cs`-Datei unter `tests/` oder `tools/` den Datenordner des Spiels (`%LOCALAPPDATA%\SilverAndAsh`) nennt; die Skripte (`tools/spiel-fahren.lib.ps1`, `tools/spielzeit.ps1`, `tools/audio/quelle.py`) prüft das nicht, sie benutzen den Ordner. Spielläufe mit `--smoke`, `--photo`, `--bench` und `--clip` loggen nach `%TEMP%\SilverAndAsh-tools\logs`; `--room`, `--showroom`, `--course`, `--level` und ein Start ohne Option loggen weiter in den echten Ordner (siehe `docs/foto-skript.md`).

Windows PowerShell 5.1 und Git Bash, aus dem Repository-Ordner:

```
dotnet run --project tools/SilverAndAsh.BotRun -c Release -- arena --seeds 1..6
```

```
dotnet run --project tools/SilverAndAsh.BotRun -c Release -- all --seeds 1..6
dotnet run --project tools/SilverAndAsh.BotRun -c Release -- seeds --seeds 1..1000
```

Aufbau: `<modus> [--seeds VON..BIS] [--repo ORDNER]`. Ohne `--seeds` laufen die Seeds 1 bis 6; `7` oder `1-6` gehen auch. Ohne `--repo` sucht der Bot vom aktuellen Ordner aufwärts nach `assets/rooms` und nimmt Raumvorlagen und Balancing (`assets/balance.json`, wie das Spiel) von dort. Bei einer Balancing-Runde spielt er also schon mit den neuen Werten. Gibt die Datei beim Lesen eine Warnung (unbekannter Name, Wert außerhalb seines Bereichs, `chargedKnockback` unter `knockback` …), spielt der Bot nicht, sondern nennt die Warnungen auf der Fehlerausgabe und endet mit Exit-Code `3` (Issue #688): Das Spiel nähme dann Standardwerte statt der Werte aus der Datei, und der Lauf prüfte etwas anderes, als in der Datei steht.

| Modus | Was er spielt | Dauer (Seeds 1–6) |
|---|---|---|
| `arena` | Für jede Tür eines Kampfraums: hineingehen, das Gitter muss fallen und der Raum versiegeln; vier Fluchtversuche (sofort, sofort mit Sprint, nach 6 Ticks mit Sprint, nach 14 Ticks) müssen drinnen enden; Raum leeren, die Gitter gehen einmal hoch, hinausgehen. Zwei Kampfräume nebeneinander nacheinander. Die Bosstür hat kein Gitter: Sie schwingt zu und muss spätestens ab `doors.bossShutTick` (Balancing) sperren; der Spieler läuft sofort zurück und darf nicht in den Vorraum kommen (#566, #567). | etwa 2 min |
| `death` | Tod in jeder versiegelten Arena und im Bosskampf, danach Neustart: keine Tür verriegelt, kein Raum versiegelt, die Arena versiegelt beim Betreten wieder (#560, #578); nach dem Bosskampf ist der Vorraum frisch und ein zweiter Lauf erreicht den Boss wieder. | etwa 30 s |
| `boss` | Der ganze Weg: Vorraum, Boss-Tor-Teleporter freischalten und hin- und herreisen, Bosstür mit F öffnen, Bossraum versiegelt, die Bosstür sperrt spätestens ab `doors.bossShutTick`, Gorm besiegen, Treppe hinauf, gewonnen. | etwa 5 s |
| `slam` | Die Bosstür schlägt zu, während ein Körper in ihrem Durchgang steht (#629): nacheinander ein Spieler, ein Ghul, eine Fledermaus und Gorm, jeweils an jeder Stelle quer zum Durchgang alle 5 cm. Die Tiefe längs des Durchgangs ist die erste freie Stelle; wo der Körper nirgends frei steht, zählt der Bot die Stelle als übersprungen. Der Körper wird jeden Tick neu an seinen Platz gestellt, bis die Tür sperrt; danach darf er nicht im Stein des Portals stecken. Dass er im Tick des Zuschlagens wirklich in der Türbox stand, prüft der Bot daran, wohin die Tür ihn geschoben hat: genau Radius + `GameWorld.ThresholdGap` (1 cm) hinter ihre Box (`GameWorld.OnThreshold`), sonst ein Befund „not in the doorway at the slam“ (#647). **Mit Schwung** (#647): Spieler, Ghul und Fledermaus starten alle 10 cm quer zum Durchgang eine Körperbreite (zweimal ihr Radius aus `BodySizes`) vor der Türbox; der Spieler läuft los, Ghul und Fledermaus (vorher in ihrer Arena geweckt) fliegt ein aufgeladener Keulenschlag hinein. Ein Probelauf misst, wann der Körper im Durchgang ist und wann die Tür sperrt; der echte Lauf lässt ihn so spät los, dass er im Tick des Zuschlagens im Durchgang ist. **Der Schlag muss ihn tragen** (#676): Wache Ghule und Fledermäuse laufen auch von selbst in den Durchgang. Erreicht ein Körper den Durchgang im Probelauf erst, wenn sein Rückstoß vorbei ist (der Stein des Gewändes hat ihn aufgehalten, oder der Stoß ist kürzer als der Anlauf), zählt die Stelle als übersprungen, und zwar in einer eigenen Zeile „not carried into the doorway, it walked in after its knock (skipped)“ mit gemessener Zahl (#688): seit #1342 keine bei allen Körpern (bis dahin genau 5 je Seite beim Ghul, ±1,0 bis ±1,4 m: Dort hielt ihn der Sockel auf, den das Modell nicht mehr hat). Jede Abweichung ist ein Befund („the reason skips other places than measured“); so fällt eine Kollision auf, die geschlagene Körper einmal zu früh stoppt. Ist der Rückstoß im echten Lauf beim Zuschlagen vorbei, ist das ein Befund („not carried into the doorway“). Die Prüfung „getragen“ prüft sich im Probelauf selbst: Im Tick des Loslassens muss sie wahr sein, nach dem Ende des Stoßes (`club.knockbackTime`) falsch – sonst „still carried … - the check of the run cannot tell a knock from walking in“. Für die Fledermaus ist sie die einzige Wache. Der Anlauf hängt am Körper, nicht an der Keule: Ein Anlauf, der mit dem Rückstoß schrumpft, ließe einen zu kurzen Stoß nie auffallen. Wird `club.chargedKnockback` kleiner als eine Körperbreite (heute 0,6 bis 0,8 m) oder wirkt der Rückstoß nicht mehr, fallen die Plätze unter die Untergrenze. Für eine solche Probe `club.knockback` mitsenken: Liegt `chargedKnockback` darunter, nimmt der Lader beide Standardwerte, und der Bot endet mit Exit-Code `3`. Gorm läuft nicht mit Schwung hinein (kein Rückstoß, und seine eigenen Schritte hingen vom Starttick ab) – eine bekannte Lücke. | etwa 1,5 min |
| `bat` | Eine wache Fledermaus am Bossportal (#627, #629): an jeder freien Stelle eines Rasters vor und hinter dem Portal in acht Richtungen weggeschlagen; um einen Spieler herum geflogen, der an vier Stellen im Portal steht; tot neben jedem Strebepfeiler auf den Boden und von oben auf jede Deckplatte fallen gelassen, bis sie verschwunden ist (#1342). | etwa 25 s |
| `stuck` | In jeder Arena und im Bossraum erst an der Tür und in der Raummitte still stehen, dann sich dort bewegen (laufen, springen, ausweichen): kein Gegner (Ghul, Fledermaus, Gorm), der einen Spieler jagt, darf länger als das Doppelte seiner längsten erlaubten Pause aus der Balance kein neues Gelände erreichen, ohne anzugreifen (#591, #670, siehe [Hängende Gegner](#hängende-gegner-stuck)). | etwa 3 min; 40 Seeds etwa 15 min |
| `seeds` | Baut jede Ebene zweimal und vergleicht sie (gleicher Seed muss gleiche Ebene geben) und zählt, wie viele Versuche der Generator brauchte. | etwa 3 s; 1 000 Seeds etwa 100 s |
| `knives` | Ein Spieler mit den Wurfmessern steht am Start und in der Mitte jedes Raums, dreht sich einmal im Kreis und wirft Hand um Hand, waagrecht, nach unten und nach oben, und lädt dazwischen nach (#816, #821, #822). Nach jedem Tick gilt: nie stecken mehr Messer, als `stuckMax` aus der Balance erlaubt; kein Messer fliegt im Stein oder länger, als seine Reichweite trägt; ein Messer in einem Gegner steckt in einem, der getroffen werden kann; kein Messer prallt öfter ab, als `knifeFlight.ricochets` erlaubt, jeder Abpraller zählt um eins weiter, und der Zähler am Messer stimmt mit den gemeldeten Abprallern überein (#822); die Hand hält nie mehr Messer, als sie fasst. Am Ende ist jedes geworfene Messer gelandet oder ausgeflogen. | wenige Sekunden |
| `prints` | Je Seed eine Zeile mit einem Fingerabdruck der Räume, wie der Generator sie legt (`rooms`: ohne Gegner, Kisten und Brunnen), eine mit dem der fertigen Ebene (`level`) und einer mit dem ihrer Beute (`loot`: das Spiel des Beute-Berichts, alle Kisten geöffnet, alle Räume geräumt, jeder zerbrechliche Behälter zerschlagen, Sirius' Relief bespielt, bis er leer ist; danach jedes liegende Stück mit Nummer, Art, Menge und Ort). Gedacht für Umbauten ohne Verhaltensänderung (#484): auf `main` und auf dem Branch mit denselben Seeds laufen lassen und die Ausgaben vergleichen (`fc`); jede abweichende Zeile nennt den Seed. Prüft selbst nichts, findet also keinen Fehler. | wenige Sekunden; 1 000 Seeds etwa 85 s |
| `furnished` | Je Seed eine Halle mit zufälligen Props, darin jeder Gegner (Ghul, Fledermaus, Gruftwächter, Armbrust-Skelett, Gorm) für sich, ein stehender Spieler: Keiner darf trotz vorhandenem Weg ausbleiben oder dauernd wenden (#1509, siehe [Hallen mit Props](#hallen-mit-props-furnished)). | wenige Sekunden; 3 000 Seeds mit `--parallel 2` etwa 100 s |
| `hunt` | Jagd um einen festen Körper: der Teleporter einer erzeugten Ebene, der Spieler stehend und erst weglaufend; kein Gegner darf ausbleiben, der ohne Teleporter ankommt (#1509, siehe [Jagd um den Teleporter](#jagd-um-den-teleporter-hunt)). | etwa 5 s; 200 Seeds mit `--parallel 2` etwa 25 s (stark belasteter Rechner: über 2 min) |
| `run` | Ganze Ebenen vom Start bis zur Treppe: Schlüssel, Schlösser, Silber, Brunnen, Truhen, Beute je Stufe, Erfahrung, Dauer (#1859, siehe [Ganze Ebenen](#ganze-ebenen-run)). | 30 Seeds mit `--parallel 2` auf einem ausgelasteten Rechner: alle Räume etwa 9 min, kürzester Weg etwa 4 min |
| `fight` | Ein **sterblicher** Spieler mit einer echten Waffe kämpft sich vom Start bis zu Gorm (#803, siehe [Kampf-Bot](#kampf-bot-fight)). Nicht in `all`. Mit `--weapon blade\|pistol\|axe\|whip\|crossbow\|all` (Standard `all`). Mit `--room` kämpft er stattdessen [einzelne Räume in drei Arten](#räume-vergleichen-fight---room). | etwa 4 min für Seeds 1..6 und alle fünf Waffen (30 Läufe), auf einem ausgelasteten Rechner mehr |
| `gorm` | Ein Spieler stellt sich vor Gorm und zieht die Combo durch, verglichen mit dem Bot, der sich bewegt (#1877, siehe [Vor Gorm stehen](#vor-gorm-stehen-gorm)). Eine Messung, keine Prüfung. Nicht in `all`. | 20 Seeds mit `--parallel 2` etwa 10 min (2 560 Kämpfe) |
| `all` | alle zwölf nacheinander, in der Reihenfolge der Tabelle (auch `stuck`, aber nicht `fight` und `gorm`) | etwa 11 min (davon `run` etwa 3 min) |

Nebenbei prüft der Bot nach **jedem Tick**, dass weder ein Spieler noch ein Gegner (Ghul, Fledermaus, Gorm) in einer geschlossenen Tür oder im Stein eines Bossportals steckt und kein Spieler in einer festen Zelle. Für den Stein prüft er bei jedem Körper die Achse und 24 Punkte 5 mm innerhalb seines Rands (für jeden Körper gleich, auch für Gorm), in Höhen von den Füßen bis zum Kopf (`BossPortal.Contains`); ein Körper, der den Stein nur berührt, ist kein Befund. Der Abstand der Höhen folgt aus `BossPortalShape.Blocks`: vier Fünftel des dünnsten Blocks (heute die Deckplatte, 0,15 m, also 0,12 m). `slam` und `bat` prüfen zu Beginn selbst, dass für keine ihrer Körperhöhen ein Block zwischen zwei Messhöhen durchrutscht („the stone check misses the block …“, #647) – bekommt das Portal einen dünneren Block, rücken die Höhen von selbst enger. Auch eine tote Fledermaus zählt, solange sie noch fällt oder liegt.

**Übersprungene Plätze:** `slam` und `bat` lassen Plätze aus, an denen der Körper nicht frei stehen kann, und zählen sie als „… (skipped)“. Jeder solche Zähler hat einen Gegenzähler der gespielten Plätze (`Report.Tally`): Werden je Seed und Körperart (bei `bat` je Teil) auf einer Seite der Portalmitte weniger Plätze gespielt als die Untergrenze, ist das ein Befund („fewer than N place(s) played on a side of the middle“). So endet ein Modus, der nach einer Änderung am Portal nichts mehr prüft, nicht still mit „0 finding(s)“, und ein halb so feines Raster fällt auf. Die Untergrenzen sind gemessen (#647, neu seit #1342): drei Viertel dessen, was die Seeds 1–6 heute je Seite spielen (aufgerundet).

| Modus, Teil | heute je Seed und Seite (Seeds 1–6) | Untergrenze |
|---|---|---|
| `slam` stehend: Spieler / Ghul / Fledermaus / Gorm | 21 / 20 / 21 / 6 | 16 / 15 / 15 / 4 |
| `slam` mit Schwung: Spieler / Ghul / Fledermaus | 17 / 17 / 17 | 13 / 13 / 13 |
| `bat` Schläge | 36 | 27 |
| `bat` tote Fledermaus neben dem Pfeiler / über der Deckplatte | 2 / 2 | 2 / 2 |

Bis #1342 waren es für Spieler, Ghul und Gorm weniger: Vor dem Gewände stand ein Sockel, den das Modell seit #1335 nicht mehr hat, und hielt sie auf. An je fünf Stellen lief der Ghul deshalb erst nach dem Stoß von selbst hinein; solche Stellen zählt seit #688 eine eigene Zeile mit fester Zahl (`DoorSlam.Bodies`, Feld `NotCarried`, siehe oben), heute 0.

Ändert sich das Portal so, dass weniger Plätze frei sind, die Zähler neu messen und die Untergrenzen im selben PR anpassen (`DoorSlam.Bodies`, `PortalBat` in `tools/SilverAndAsh.BotRun/BossPortalRuns.cs`).

**Ein neuer Modus ist eine Zeile** in der Tabelle `modes` oben in `Program.cs` (Name, eine Zeile Hilfe, was er je Seed spielt), kein weiterer Zweig. Hilfe, Aufruf-Prüfung und `all` lesen dieselbe Tabelle.

**Ausgabe** (Englisch): Jeder Befund steht sofort als eigene Zeile da, damit man ihn bei langen Läufen früh sieht:

```
FINDING [death] seed 3 door 12 death: restarted level does not seal again
```

Am Ende stehen die Zähler, sortiert und ohne Zeiten, und eine Zusammenfassung:

```
  arena: cleared: walked out: 152
  arena: sealed on walking in: 760
SUMMARY mode arena, seeds 1..6: 0 finding(s)
```

Wirft das Spiel in einem Szenario eine Ausnahme, wird daraus ein Befund mit Szenario-Angabe; die übrigen Szenarien laufen weiter.

**Exit-Code:** `0` keine Befunde, `1` Befunde, `2` falscher Aufruf oder das Werkzeug passt nicht mehr zum Core (siehe unten), `3` `assets/balance.json` gab eine Warnung, nichts wurde gespielt (Issue #688). `tools/gegenprobe.sh --bot` meldet Exit-Code `3` des Bots wie jeden anderen Code außer 0 und 1: „the bot could not run with the change (bot exit code 3) - no statement“, Exit-Code `2`, dazu die letzten Zeilen des Bots mit der Warnung – nicht mehr SURVIVED.

### PR gegen `main` vergleichen

Dafür gibt es `python tools/core_vergleich.py`: Es baut beide Stände, spielt sie mit dem Bot und meldet, ob sich etwas unterscheidet. Beschrieben im Abschnitt „Alt gegen neu vergleichen“ am Ende dieser Datei. Einen zweiten Arbeitsordner braucht es dafür nicht.

### Hallen mit Props (`furnished`)

Für die QC-Runde und vor Aufstellungen mit Props (#1479):

```
dotnet run --project tools/SilverAndAsh.BotRun -c Release -- furnished --seeds 1..3000 --parallel 2
```

Gemessen auf `main` (e3520334): 3 000 Hallen in etwa 45 s (stark belasteter Rechner: 100 s), 2 Befunde (Seeds 1706 und 1963, Gorm, #1510).

- **Halle:** ummauertes Quadrat mit 6 bis 12 Zellen Seite, 3 bis 12 % der Zellen mit einem Prop, ein Spieler und die Startzelle des Gegners. Gleicher Seed gibt die gleiche Halle, dieselbe wie im Test `In_random_halls_every_enemy_comes_through`.
- **Ablauf:** Ein Treffer weckt den Gegner, dann hat er 40 s. Ghul, Fledermaus und Wächter müssen den Spieler treffen, Gorm muss in seiner Halte-Entfernung stehen. Gorm läuft nur, ohne Ansturm und Wurf. Das Armbrust-Skelett (#334) muss mit einem Bolzen treffen oder 3 s lang mit dem Rücken zur Wand stehen, weil der Spieler zu nah ist; als Weg genügt ihm eine Stelle mit Sicht in seiner Schussweite (`standRange`).
- **Weg:** Gemeldet wird nur, wenn der Körper (mit 5 cm Luft je Seite) zu Fuß zum Spieler käme. Das rechnet der Modus selbst, ohne die Wegsuche des Spiels. Hallen ohne Weg stehen als „no way (skipped)“ im Zähler. Bei der Fledermaus zählt nur der Weg am Boden.
- **Wenden:** mehr als 4 Kehrtwenden (über 120 Grad) auf dem Weg. Die Fledermaus kreist und zählt nicht.
- **Übersprungen:** Hallen ohne Weg nennt eine `NOTE`-Zeile mit Seed.
- **Befund:** nennt Seed, Gegner, Halle (Zeilen durch `/` getrennt, `E` = Gegner) und den Aufruf zum Nachstellen.

| Schalter | Bedeutung | ohne Angabe |
|---|---|---|
| `--density 0.25` | Anteil der Zellen mit Prop, für alle Hallen. Gleicher Seed, andere Dichte: andere Halle gleicher Größe. | je Halle 0,03 bis 0,12 |
| `--hall datei.txt` | statt der Zufallshallen eine eigene im Level-Format: genau ein `P` und ein Gegner `E`, `G` oder `T`; alle fünf Arten werden nacheinander dort eingesetzt. | |
| `--walk 12` | Der Spieler läuft erst so viele Sekunden (alle 40 Ticks in eine neue Richtung) und bleibt dann stehen, meist an einem Prop oder an der Wand. Treffer, Weg und Wenden zählen erst ab da, Geschosse, die dann schon fliegen, nicht (#1728). | er steht von Anfang an |
| `--parallel N` | Hallen nebeneinander (1 bis 32), Ausgabe gleich | `1` |

**Gegenprobe (#1509):** `PropWays.cs`, `BoxDetour.cs` und `EnemySteering.cs` auf den Stand 85979659 (vor der Korrektur aus #1507) gesetzt: `--hall` meldet beide Räume des Testberichts (Ghul zittert, Gorm pendelt). `PropWays.Reach` von 6 auf 1: 39 statt 2 Befunde in 3 000 Hallen. Für `--walk` (#1728): `BoxDetour.cs` auf den Stand davor gesetzt, meldet `--seeds 1..15000 --walk 12` fünf Hallen, mit der Korrektur drei. Weg sind 7146 (der Ghul kommt nie an, 2392 Wenden) und 2481 (Gruftwächter, 403 Wenden). Es bleiben 7606 und 10528 (Ghul, 5 und 10 Wenden) und 10977 (Gorm, 5 Wenden): kurzes Hin und Her, der Gegner kommt an. Ohne `--walk` findet der Bot den Fehler in diesen Hallen nicht.

### Jagd um den Teleporter (`hunt`)

```
dotnet run --project tools/SilverAndAsh.BotRun -c Release -- hunt --seeds 1..200 --parallel 2
```

- **Ablauf:** In der erzeugten Ebene eines Seeds startet ein Gegner (Ghul, starker Ghul, Gruftwächter, Armbrust-Skelett, Fledermaus) 2 bis 4,5 m vom Teleporter, der Spieler höchstens 1,6 m davon, mit den Truhen der Ebene. Jeder Start wird zweimal gespielt: Der Spieler steht, oder er läuft erst 4 s (alle 20 Ticks in eine neue Richtung) und steht dann. Ein Tick liest die Mausbewegung der Eingabe nicht; der Bot dreht den Blick deshalb in jedem Modus vor dem Tick, wie das Spiel (`Play.Tick`). Bis #1775 fehlte das bei `hunt`: Der Spieler lief immer geradeaus, und der Seed änderte an seinem Weg nichts.
- **Befund:** Der Gegner trifft in 90 s nicht, oder er wendet danach mehr als 4 Mal (Fledermaus zählt nicht) – und derselbe Start ohne Teleporter gelingt. Sonst zählt er als „fails without the teleporter too (skipped)“. Beim laufenden Spieler kann der Teleporter auch den Lauf ablenken; der Vergleich ist dort nur ungefähr.
- **Armbrust-Skelett (#334):** Steht es am Ende mit dem Rücken zur Wand, weil der Spieler zu nah ist, zählt es als „stands at bay“ und ist kein Befund. Seeds 1..200 (Stand #1775): 975 Treffer, 225-mal gestellt, nichts übersprungen, kein Befund. Bis Commit 56cb0c3c waren es 23 Befunde: Es sah den Spieler, aber seine Armbrust sitzt tiefer und seitlich vom Auge, und jeder Bolzen blieb im Teleporter (16) oder an einer Mauerecke (7) stecken. Seitdem spannt es nur bei freier Bolzenbahn und sucht sonst einen Platz (`CrossbowBoltLine`, `ShootingPlace`).
- **Plätze:** nie hinter einer Mauer vom Teleporter aus (sonst stünde der Gegner im Nachbarraum). Was übersprungen wird, nennt eine `NOTE`-Zeile mit Seed.
- **Grenze:** Gorm jagt nicht mit, er passt nicht neben jeden Teleporter.
- **Gemessen (#1775):** Seeds 1..200 ohne Befund, mit drehendem Spieler wie vorher mit geradeaus laufendem. Ghul, starker Ghul, Gruftwächter und Fledermaus treffen in allen je 1 200 Läufen; nur beim laufenden Spieler und dem Armbrust-Skelett verschieben sich die Zahlen (553 Treffer, 46-mal gestellt, 1 übersprungen → 534, 66, 0).

| Schalter | Bedeutung | ohne Angabe |
|---|---|---|
| `--tries 10` | Starts je Ebene und Gegnerart | `3` |
| `--site Start\|BossGate\|Midway\|Far` | welcher Teleporter | `Midway` |
| `--parallel N` | Ebenen nebeneinander (1 bis 32), Ausgabe gleich | `1` |

**Gegenprobe (#1509):** `ColumnDetour.cs` und `EnemySteering.cs` auf den Stand vor der Teleporter-Korrektur (#1611) gesetzt: 410 statt 13 Befunde in 200 Ebenen (Stand 47e9afb8; mit der Korrektur aus #1655 sind es 9, alle Fledermaus). Diese Zahlen stammen aus der Zeit vor #1775, mit geradeaus laufendem Spieler.

### Ganze Ebenen (`run`)

Für Balancing-Runden (Issue #1859): Der Bot spielt je Seed eine ganze Ebene 0 und sagt, was ein Lauf hergibt.

```
dotnet run --project tools/SilverAndAsh.BotRun -c Release -- run --seeds 1..20 --order all --parallel 2
```

| Option | Bedeutung |
|---|---|
| `--order all` (Standard) | Jeder Raum, auch Neben-, Schatz- und Geheimräume; Gorm zuletzt. |
| `--order shortest` | Nur die Räume auf dem kürzesten Weg vom Start zu Gorm (ohne verschlossene Türen und Geheimwände, wenn es so einen Weg gibt). |
| `--weapon NAME` | Nur diese Waffe. Ohne die Option kämpft der Bot mit Silberklinge und Pistole und wechselt für die Combo die Hand. |
| `--mortal` | Der Spieler kann sterben. Ohne die Option nicht: So läuft jeder Seed zu Ende, und die Spalte *damage taken* sagt, was ein echter Spieler aushalten müsste. |
| `--parallel N` | So viele Läufe nebeneinander (1 bis 32). |

**Wie er spielt.** Gekämpft und ausgewichen wird wie im [Kampf-Bot](#kampf-bot-fight), und alles geschieht über echte Ticks und die Eingabe eines Spielers (bis auf den Blick, siehe unten): Beute sammelt er durch Darüberlaufen, Truhen, Türen, Gegenstände, Brunnen und Treppe bedient er mit F, Behälter und Geheimwände schlägt er mit der Klinge. Dazwischen sucht er sich das nächste Vorhaben: erst das im selben Raum, sonst das hinter den wenigsten Türen.

**Wo er abkürzt** (steht auch in der ersten Zeile der Ausgabe):

- Er kennt die ganze Karte und alles, was in ihr liegt: Er sucht nichts.
- Er geht zu Fuß, Teleporter benutzt er nicht. Die Dauer ist deshalb eher lang.
- Er wartet nicht, liest nichts, vergleicht keine Gegenstände: Er nimmt jeden Gegenstand, behält seine Waffen und wählt immer den ersten Segen.
- Er zerschlägt jeden zerbrechlichen Prop, den ein Schlag erreicht, auch leere. Was niemandem im Weg steht (eine hängende Kette), lässt die Klinge durch; das bleibt stehen.
- Einen Schlüssel gibt er am ersten Schloss aus, zu dem er kommt.
- Sein Silber wirft er in den Brunnen (*Sirius' Relief*), wenn er in dessen Raum ist, und vor Gorm, wenn sonst nichts mehr offen ist.
- Er dasht nie in der Luft und kann die Keule nicht führen (wie der Kampf-Bot).
- Den Blick dreht er nicht über die Eingabe: Er sieht sein Ziel sofort an (wie der Kampf-Bot). Zielen und Umdrehen kosten ihn keine Zeit.
- Ohne `--mortal` hat er 1 000 000 Leben und damit mehr als `boons.healthCap`: Der Segen *Health* wird ihm nie angeboten. Die anderen Segen kommen dafür öfter, auch *Experience*; die Erfahrung liegt rund 0,7 % höher.

Die Dauer ist damit keine Spielzeit eines Menschen, sondern ein Vergleichswert zwischen zwei Ständen.

**Hänger** werden gemeldet, nie still übersprungen: `NOTE [run] HANG seed N: …` mit Raum und Zelle. Ein Vorhaben gibt der Bot auf, wenn er 20 s daran arbeitet, ohne dass in der Ebene etwas geschieht oder er ihm um eine Tür näher kommt (Pendeln zwischen zwei Räumen zählt also weiter), alle Vorhaben eines Raums nach 5 min darin; ein Lauf endet als `stuck`, wenn sich 45 s nichts tut, er 10 s nichts mehr findet, wohin er kann, oder ein Raum voller Gegner nach 5 min nicht geräumt ist, und als `tick limit` nach 30 min. Hänger sind keine Befunde (Zähler `run: hangs`); Befunde sind wie überall Fehler des Spiels.

**Ausgabe.** Je liegen gebliebenem Stapel und je ungeöffneter Truhe eine Zeile mit Seed, Raum, Zelle und Grund (`UNREACHED seed 3: silver 12 | room 4 (Treasure) cell 20,31 | room not on the way`). Volle Blutphiolen, die bei vollem Leben liegen bleiben, und Waffen zählen nicht dazu. Am Ende eine Tabelle in Markdown, je Seed eine Zeile und eine Zeile mit dem Mittel. **Das Mittel rechnet nur über gewonnene Läufe:** Ein Lauf, der mit Tod, als `stuck` oder an der Tick-Grenze endet, steht in seiner Zeile, geht aber in kein Mittel ein. Unter der Tabelle steht, wie viele Läufe zählen und wie viele warum fehlen (`The mean counts only the 2 won run(s) of 5. Left out: 1 died, 1 stuck, 1 tick limit.`); ist keiner gewonnen, gibt es keine Mittelzeile, sondern `No mean: …`.

| Spalte | Bedeutung |
|---|---|
| `rooms` | betretene / vorhandene Räume |
| `keys found/used/left` | aufgesammelte, an Schlössern verbrauchte und übrige Schlüssel |
| `locks opened/all` | geöffnete / vorhandene verschlossene Türen und Truhen |
| `silver found/spent/left/lying` | aufgesammelt, in den Brunnen geworfen, in der Tasche, liegen geblieben (ungeschlagene Behälter zählen nicht) |
| `found C/R/E/L/V` | Ausrüstung, die im Lauf erschien, je Stufe aus `ItemTier` (Common, Rare, Epic, Legendary, Vampiric; eine neue Stufe bekommt ihre Spalte von selbst); Waffen, die beim Tauschen wieder fallen, zählen nicht |
| `items taken`, `props broken`, `vials` | genommene Gegenstände, zerschlagene Props, getrunkene Blutphiolen |
| `experience`, `level` | gesamte Erfahrung und Stufe am Ende |
| `damage taken`, `health left` | Schaden im Lauf; Leben am Ende nur mit `--mortal` |

Gleicher Seed, gleiche Werte, gleiches Ergebnis; `--parallel` ändert nichts daran (`LevelRunTests`). Was die Tabelle zählt und mittelt, prüft `LevelRunTableTests`.

**Neben dem Balance-Report lesen:** Dessen Zeile *Silver / Total* zählt nur, was Gegner fallen lassen. `silver found` enthält dazu das Silber aus Props und Gorms Haufen (`gorm.silverMin` bis `silverMax`); zu vergleichen ist deshalb die Zeile *All sources, all taken* (#1886), die davon ausgeht, dass man alles einsammelt. Gorms Silber kommt erst am Ende, vor ihm ist es nicht auszugeben. Seine *Experience* ist die ohne Mehrfach- und Combo-Bonus. Er rechnet außerdem ab Seed 0, `run` üblicherweise ab 1.

### Vor Gorm stehen (`gorm`)

Der Modus `gorm` (Issue #1877) misst, ob man sich im Bossraum (`boss/great-hall`) vor Gorm stellen und die Schadens-Combo durchziehen kann. Je Spielweise, Waffenpaar, Reaktionszeit und Seed gibt es zwei Kämpfe: einen mit dem sterblichen Spieler aus `balance.json` (wer gewinnt?) und einen mit unsterblichem (wie sieht der ganze Kampf aus?).

```
dotnet run --project tools/SilverAndAsh.BotRun -c Release -- gorm --seeds 1..20 --parallel 2
dotnet run --project tools/SilverAndAsh.BotRun -c Release -- gorm --seeds 1 --ways stand --sets blade+pistol --reaction 0 --trace
```

| `--ways` | Spielweise |
|---|---|
| `stand` | Geht an Gorm heran (1,1 m vor seinem Körper), bleibt stehen, schlägt und schießt abwechselnd, weicht nie aus. |
| `inplace` | Wie `stand`, springt aber über die Welle des Hammers und weicht der Kette mit dem Ausweichschritt **auf der Stelle** aus (der Schritt geht gegen Gorm, dessen Körper ihn aufhält). Gegen Ansturm und fallende Steine tut er nichts. |
| `step` | Wie `inplace`, macht aber einen Schritt aus dem Kreis eines fallenden Steins und schlägt weiter. |
| `late` | Wie `inplace`, liest den Hammer aber erst an der rollenden Welle, so wie `bot` – zum Vergleich der beiden bei gleicher Reaktionszeit. |
| `bot` | Der Bot von `fight --room boss/great-hall` mit beiden Händen (umkreist, geht zurück, weicht aus). |
| `strict` | Derselbe Bot, der die Combo nicht abreißen lässt: kein Schlag, solange die Fernkampf-Hand dran ist. |

Optionen: `--sets blade+pistol,axe+pistol,whip+pistol,blade+crossbow` (Standard: diese vier), `--reaction 0,0.25,0.4` (Standard; `stand` hat keine), `--trace` schreibt für den ersten Kampf (unsterblich) jeden Tick mit Tastendruck oder Ereignis und sonst jede Sekunde eine Zeile – damit prüft man, dass der Bot wirklich vor Gorm steht und die Hände wechselt. Bei `inplace` und `step` läuft die Reaktionszeit beim Hammer ab dem erhobenen Kolben, bei `late`, `bot` und `strict` erst ab der rollenden Welle; bei 0,4 s sind die beiden Gruppen deshalb nicht vergleichbar.

**Grenzen:** Der Bot kennt Zeiten und Reichweiten genau und drückt ohne Streuung; er zielt auf die Körpermitte (keine Kopftreffer), lädt keine Schläge auf, hat nur die Startausrüstung und steht im Vorschau-Raum, nicht am Ende eines Laufs.

### Kampf-Bot (`fight`)

Der Modus `fight` (Issue #803) misst, wie weit ein sehr einfacher Spieler kommt, wenn er **sterblich** ist: Er spielt mit den Werten aus `assets/balance.json` (nicht mit dem unsterblichen `Play.Balance` der anderen Modi), mit echten Waffen und echten Gegnern, vom Start durch die Räume in der Reihenfolge der Route bis zu Gorm.

```
dotnet run --project tools/SilverAndAsh.BotRun -c Release -- fight --seeds 1..6 --weapon whip
```

**Ausgabe:** je Seed und Waffe eine Zeile (gewonnen oder verloren, Dauer in Spielzeit, Stufe, geräumte Kampfräume, Todesort mit Raum oder Gorm, wer den letzten Schaden verursacht hat, erlittener und ausgeteilter Schaden), darunter eine Zeile `circle turns` mit den Seitenwechseln beim Umkreisen je Regel (Boden zu Ende, Rücken, offeneres Gelände) und wie viele höchstens 12 Ticks auf den vorigen folgten, am Ende je Waffe eine Zeile `WIN RATE`. Gleicher Seed und gleiche Waffe geben dieselbe Ausgabe. Ein Lauf endet nach spätestens 20 Minuten Spielzeit mit „TICK LIMIT“, oder nach 30 Sekunden ohne jede Veränderung (keine neue Zelle, kein Gegnerschaden, kein Raum, keine Tür) mit „STUCK (no progress)“. Beides ist kein Befund; ein Befund ist nur ein Fehler der Spiel-Regeln, den der Bot nebenbei findet (die Prüfungen nach jedem Tick laufen mit).

**Mit beiden Händen (`--both-hands`, #1593):** Ein Bot mit Nahkampfwaffe eröffnet jeden Kampf mit der Pistole und schießt immer, wenn die Combo als Nächstes die Fernkampf-Hand will; während die Pistole nachlädt, schlägt er weiter. Jede Zeile und das Ende (`EXPERIENCE`) nennen dazu die Erfahrung der Kills, was Mehrfach-Kill und Combo dazugeben (ohne Erfahrungs-Gabe), die Kills je Stufe und die längste Combo. Ohne den Schalter spielt und schreibt `fight` wie vorher.

#### Räume vergleichen (`fight --room`)

Für die Balancing-Runde und den Nachweis der Combo (#1404): Jeder Kampfraum wird für sich gekämpft, in drei Arten über dieselben Seeds.

```
dotnet run --project tools/SilverAndAsh.BotRun -c Release -- fight --room all --seeds 1..5 --reaction 0,0.25 --parallel 2
```

| Schalter | Bedeutung | ohne Angabe |
|---|---|---|
| `--room all` oder `--room combat/pillars,boss/great-hall` | `all` = jede Vorlage unter `assets/rooms/combat/` und `boss/` | (ohne `--room`: der Lauf zu Gorm) |
| `--seeds 1..5` | je Seed ein Kampf pro Raum, Art und Reaktionszeit | `1..6` |
| `--melee blade\|axe\|whip` | Nahkampfwaffe für `melee` und `both` | `blade` |
| `--ranged pistol\|crossbow\|rifle` | Fernkampfwaffe für `ranged` und `both` | `pistol` |
| `--reaction 0,0.25` | Reaktionszeiten in Sekunden, jede wird gespielt | `0` |
| `--depth 0..1` | Budget und Gegnermischung eines Kampfraums: 0 wie der nächste Kampfraum von Ebene 0, 1 wie der fernste, Armbrust-Skelette wie im Spiel ab `crossbowSkeletonFromShare`; Boss-Räume haben ihr eigenes Budget | `0` |
| `--parallel N` | höchstens so viele Kämpfe nebeneinander (1 bis 32); Tabellen und Zähler sind dieselben. Nur die `FINDING`-Zeilen schreibt jeder Kampf sofort, ihre Reihenfolge ist dann nicht fest | `1` |

**Laufzeit:** `--room all --depth 1 --seeds 1..20 --reaction 0,0.25 --parallel 2` (600 Kämpfe) braucht gebaut rund 75 s. Für Werte-Entscheidungen `--depth 1` nehmen: Bei 0 überlebt der Bot alles, und die Arten unterscheiden sich kaum im Schaden. Diese Schalter und `--room` gelten nur für `fight`; ein anderer Modus lehnt sie ab.

**Die drei Arten:** `melee` kämpft nur mit der Nahkampfwaffe, `ranged` nur mit der Fernkampfwaffe, `both` wechselt für die Combo (wie `--both-hands`). Gleicher Seed heißt in allen drei Arten dieselben Gegner mit derselben Aufstellung (beim Verriegeln kann das Spiel einen zu nahen noch umsetzen, je nachdem, wo der Bot dann steht).

**Der Raum** wird gebaut wie mit `--room` im Spiel (`RoomPreview`): Der Bot steht in der ersten Tür, die Gegner kommen nach dem Budget von Ebene 0, Truhen stehen wie im Spiel. Ein Kampf endet, wenn der Raum geräumt ist, der Bot stirbt, 30 Sekunden nichts geschieht oder nach 5 Minuten.

**Die Tabellen** sind Markdown und lassen sich in ein Issue kopieren. Eine Zeile je Raum, Art und Reaktionszeit, darunter `all rooms` über alle Räume zusammen:

| Spalte | Bedeutung |
|---|---|
| `survived` | Kämpfe ohne Tod, Anteil in Prozent (hängende Kämpfe zählen als überlebt) |
| `cleared` | Kämpfe, in denen der Raum geräumt wurde; die Differenz zu `survived` hing |
| `time s` | mittlere Sekunden vom Verriegeln bis zum geräumten Raum, **nur geräumte Kämpfe**; `-` ohne einen |
| `damage taken` | mittlerer erlittener Schaden je Kampf, alle Kämpfe (ein Tod zählt das ganze Leben) |
| `longest combo` | längste Combo in einem der Kämpfe |
| `fights with tier 1/2/3` | Kämpfe, die die Combo-Stufe 1, 2, 3 erreichten |
| `kills at tier 0/1/2/3` | getötete Gegner nach der Stufe im Augenblick des Todes, über alle Kämpfe (Gorm zählt hier nicht mit, im Boss-Raum steht also 0/0/0/0) |
| `attacks announced/hit` (zweite Tabelle) | je Angriffsart: wie oft angesagt und wie oft Schaden |
| `between attacks landing` (dritte Tabelle, #1403) | Sekunden zwischen zwei Angriffen, die beim Spieler aufkommen, getroffen oder ausgewichen: kleinster / mittlerer Abstand / Anteil unter `attackTurns.gap` von der Zahl der Abstände. Bei Geschoss und Sturzflug zählt der Augenblick, in dem sie einen stehenden Spieler träfen; Gorm ist nicht dabei |
| `between hits taken` | dasselbe nur für Treffer, die Leben kosten |
| `ghoul in reach until its blow` | wie lange ein Ghul in Schlagweite stand, bevor er ausholte: im Mittel / am längsten |
| `bat past due until its spit` | wie lange eine Fledermaus nach Ablauf ihrer Pause noch kreiste, bevor sie glühte (auch ohne Sicht): im Mittel / am längsten |
| `skeleton past its pause until it spans` | wie lange ein Armbrust-Skelett nach Ablauf der Pause seit seinem letzten Schuss noch brauchte, bis es wieder spannte (auch ohne Sicht oder auf dem Weg zu einem Platz; nach einer Flucht zählt es nicht): im Mittel / am längsten |

**Kampf gegen Gorm (#1803):** Ist Gorm dabei (`--room boss/great-hall` oder `all`), folgt eine vierte Tabelle. Der Lauf zu Gorm schreibt dasselbe je Seed in eine Zeile und am Ende je Waffe in zwei Zeilen `GORM`. Gezählt ab dem Beginn des Bosskampfs, Mittel über die Kämpfe mit dem Wert:

| Spalte | Bedeutung |
|---|---|
| `Gorm fell`, `fight s` | gewonnene Kämpfe und ihre Dauer bis zu seinem Tod |
| `phase 2 at s` | der Drop der Bossmusik, mit dem Phase 2 beginnt |
| `columns broken` | im Mittel gebrochene Säulen der gewonnenen Kämpfe, von wie vielen |
| `all columns broke`, `at s` | Kämpfe (auch verlorene), in denen die letzte Säule brach, und wann (die Zeit nur aus gewonnenen) |
| `fight after that s (share)` | was danach noch vom Kampf kam, in Sekunden und als Anteil |
| `sections in phase 1` | begonnene Abschnitte der Musik in Phase 1 (Anfang, Schlagzeug, Schleife) |
| `passes of phase 2` | begonnene Durchläufe der 16-s-Schleife von Phase 2 |
| `changes off the bar` | Abschnittswechsel, die nicht auf einem Takt lagen, von allen (alle Kämpfe) |

**Tabellen aus der Ausgabe (`tools/fight-table.py`):** Aus ganzen Läufen macht das Skript je Waffe eine Zeile mit Siegen, Zeit, Schaden und „lost to“, aus dem Räume-Vergleich zwei Tabellen. Seit #708 zählt jeder Lauf mit: Ein Lauf, der als `STUCK (no progress)` oder `TICK LIMIT` endet, steht in „lost to“ als `stuck` oder `tick limit` (vorher ließ das Skript ihn weg, und die Zahl der Läufe stimmte nicht). Dazu kommen aus den `GORM`-Zeilen eine Tabelle über die Kämpfe gegen Gorm und aus den `WARDEN ROOMS`-Zeilen eine über die Räume des Gruftwächters. Eine `GORM`- oder `WARDEN`-Zeile, die es nicht lesen kann, beendet das Skript mit einem Fehler.

**Beim Lesen:** Zeit und Schaden verschiedener Arten nur vergleichen, wenn alle drei den Raum gleich oft geräumt haben. Wenige Seeds streuen stark; für eine Werte-Entscheidung mehr Seeds nehmen. Die Zahlen sagen, was *dieser* Bot schafft (siehe unten). **Nicht dabei:** Der Gruftwächter kommt nur in Ebenen mit Boss-Raum vor, in einem einzelnen Kampfraum also nie; Gaben und Stufenaufstiege aus früheren Räumen fehlen.

#### Reaktionszeit (`--reaction`)

Sekunden, die eine Drohung auf dem Bildschirm stehen muss, bevor der Bot ihr ausweicht oder vor ihr zurücktritt: Ausholen, Kreischen, Geschoss, Gorms Kette, Sturm, Wellen, Haken und Steine. Gehen, Zielen und Angreifen verzögern sich nicht. Bei Geschoss und Haken läuft die Zeit erst, wenn sie fliegen, nicht schon ab dem sichtbaren Ausholen (Spucken der Fledermaus, Wurfarm von Gorm): Ein Mensch sieht diese Ansage früher. Ohne Angabe 0 – der Bot spielt wie bisher, alte Zahlen bleiben vergleichbar. Im Lauf zu Gorm nimmt `--reaction` einen Wert, mit `--room` auch mehrere. `0.25` entspricht etwa einem aufmerksamen Menschen.

#### Angriffe angesagt und getroffen

`fight` schreibt je Seed und Waffe eine Zeile `attacks announced/hit` und am Ende je Waffe eine Zeile `ATTACKS`: `ghoul 12/3` heißt zwölfmal ausgeholt, dreimal Schaden. Arten: `ghoul`, `bat dive`, `bat spit`, `skeleton shot`, `warden swing`, `warden ring`, `Gorm swing`, `Gorm wave` (Hammer und Aufprall nach dem Sturm), `Gorm charge`, `Gorm hook`, `Gorm stone`. Angesagt ist, was der Gegner zeigt – auch wenn er vorher betäubt wird oder stirbt; der Rest ist also ausgewichen, außer Reichweite oder abgebrochen. Ausnahme `Gorm charge`: Gezählt wird der Start jedes Sturms, nicht seine Warnung – ein Folgesturm hat keine (#1239).

**Kein Maß für das Spiel und keine untere Schranke:** Der Bot spielt einfach und immer gleich (`FightPolicy`, seit #805 mit `FightRetreat`): gehen oder zielen, angreifen, nachladen, umkreisen und ausweichen (seit #1514), heilen (unter der Hälfte des Lebens und mit einer Flasche in 25 m, solange kein Gegner in Schlagweite steht), den nächsten Gegner in Sicht bekämpfen (seit #809 nur, was er sieht), sonst zur zuletzt gesehenen Stelle gehen oder den Raum absuchen, sonst durch den nächsten Raum der Route zu Gorm. Er wechselt die Waffe nicht, besucht keine Nebenräume und wählt bei einem Stufenaufstieg immer die erste Gabe. Was er gewinnt oder verliert, sagt, was *dieser* Bot schafft. Ohne `--reaction` reagiert er ohne Verzögerung, und er kennt Reichweiten und Zeiten genau: Seine Siegquote ist damit keine untere Schranke mehr für das, was ein Mensch schafft; sie zeigt, was mit sauberem Ausweichen möglich ist. Die Ausgabe nennt das selbst („NOTE … no lower bound“).

**Abstand halten (#805):** Eine Nahkampfwaffe tritt aus der Reichweite zurück, sobald ein Gegner einen Schlag ansagt (Ghul oder Gruftwächter im Ausholen, Fledermaus im Kreischen) und näher als 3 m steht. Eine Schusswaffe hält mindestens 4,5 m Abstand zum Ziel und schießt im Rückwärtsgehen; Nachladen läuft beim Zurückweichen weiter. Wohin er tritt, entscheidet `FightRetreat` aus 16 Richtungen: größerer Abstand zu den Körpern, weg vom nächsten Gegner und seit #1514 auch offenes Gelände statt Ecke. Wege gegen eine Wand zählen nicht; ist keiner frei, kämpft er stehend. Ob der Rückzug reicht oder mehr nötig ist, entscheidet danach das Ausweichen.

**Umkreisen (#1514):** Kämpft oder lädt er mit einem Ziel in Sicht, geht er um das Ziel herum (`FightCircle`): mit der Nahwaffe knapp innerhalb der Angriffsweite, mit der Schusswaffe 6 m vom Körper des Ziels. Die Seite wechselt er, wo der Boden endet oder die andere Seite deutlich offener ist (Ecken), beim Gruftwächter in Richtung seines Rückens (von vorn nimmt er kaum Schaden). Führt die Seite schon weit hinter ihn, behält er sie, und offeneres Gelände dreht ihn dort nie zurück nach vorn. Nach jedem Wechsel hält er die neue Seite 30 Ticks (0,5 s), egal welche Regel gedreht hat (`CircleCourse`): Die Regeln beurteilen den Boden 2 m voraus und können ihn einen Schritt weiter schon anders sehen, an einer Wand wechselten sie sich sonst Tick für Tick ab. Endet der Boden der gehaltenen Seite in dieser Zeit, bleibt er stehen, statt zurückzudrehen.

**Props (#1443):** Der Bot kennt die Props im Raum (`FightProps`). Ein Weg in ein Prop hinein gilt nicht als frei, weder beim Zurückweichen noch beim Umkreisen und Ausweichen; auf dem Weg zu einem Ziel geht er außen herum, mit derselben Rechnung wie die Gegner (`BoxDetour`). Verdeckt ein Prop die Mitte eines Gegners, genügt ihm der Kopf darüber, und er zielt dorthin. Hängt er trotzdem fest, zerschlägt er mit der Nahkampfwaffe, was vor ihm steht und zerbrechen kann. In einem Level ohne Props rechnet er wie vorher.

**Ausweichen (#1514):** `FightThreats` liest, was auf dem Bildschirm kommt, und macht daraus Gefahren (`FightDangers`); `FightEvasion` prüft für jede Art zu gehen, wann sie getroffen würde. Die Reihenfolge:

1. Wird das, was er ohnehin tun will, nicht getroffen, ändert er nichts.
2. Sonst geht oder steht er dort, wo nichts trifft – das kostet keine Ausdauer.
3. Reicht Gehen nicht, wartet er, bis der Treffer höchstens 0,35 s entfernt ist, und bezahlt erst dann: ein Sprung (1 Abschnitt), nur gegen Schockwellen und den Lichtring, sonst ein Ausweichschritt (2 Abschnitte). Unter der Schwinge von Gorms Kette duckt er sich mit dem Ausweichschritt durch.
4. Kommt nichts frei und will die Grundregel ausweichen, geht der Ausweichschritt in die Richtung des Rückzugs. Ohne Richtung drückt er ihn nie nach vorn zum Gegner.

Ein Weg in einen Gegner hinein zählt nicht als frei. Höhen (Bolzen, Haken, Fledermaus, Lichtring) zählen ab dem Boden, auch während er in der Luft ist.

**Lichtring auf Stufen und Props (#708):** Der Bot rechnet nach derselben Regel wie das Spiel seit #1780 – wer steht, wird getroffen, wer springt, weicht aus. Die Ringhöhe zählt ab dem Boden des Gruftwächters und ab dem, worauf der Bot steht oder wovon er abgesprungen ist (Stufe, Prop). Sicher ist das Stehen nur, wenn diese Fläche mehr als `raisedStand.reach` über dem Gruftwächter liegt. Vorher hielt er schon eine Stufe von Ringhöhe für sicher und blieb stehen. **Grenze:** Gorms Wellen rechnet er weiter ab dem Boden der Zelle, ohne Sprünge von Props oder Stufen.

**Gorms Sturm:** Solange Gorm warnt, dreht er sich mit dem Ziel und läuft erst dann dorthin, wo es beim Start steht. Der Bot rechnet so: Während der Warnung geht er weg von ihm, den Ausweichschritt zur Seite bezahlt er frühestens 0,15 s vor dem Start. Von ganz nah (unter etwa 2,5 m beim Start) reicht auch der Schritt nicht.

Ausdauer geht damit nur ins Ausweichen, wenn Gehen nicht genügt: bei Ghulen reicht Gehen, der Schritt bleibt in Reserve. Unter gleich guten Wegen gewinnt der mit mehr offenem Boden (8 Richtungen), mehr Abstand zu Gegnern und zur Gefahr und näher an dem, was er wollte.

| Angriff | Was der Bot sieht | Was er tut |
|---|---|---|
| Schlag des Ghuls (auch des großen) | Ausholen, Blickrichtung, Größe | aus der Zone gehen |
| Sturzflug der Fledermaus | Kreischen; sie stürzt auf die Stelle, an der er beim Kreischen stand | zur Seite gehen |
| Blutbolzen, Gorms Haken | das fliegende Ding | zur Seite gehen, sonst ducken |
| Schlag des Gruftwächters | Ausholen, Blickrichtung | aus der Zone gehen, sonst Ausweichschritt |
| Lichtring | Ankündigung und Fortschritt | hinausgehen oder springen |
| Gorms Hammer und Aufprall | die Welle am Boden | weggehen, dann springen |
| Gorms Kettenschwung | Ausholen, die Kette | ducken (Ausweichschritt) oder hinter die Kette |
| Gorms Sturm | Ankündigung, sein Lauf | während der Warnung Abstand, beim Start quer aus der Bahn, auch aus dem Keulenarm links |
| Gorms fallende Steine | die Schatten am Boden | aus dem Kreis gehen |

Seit #1514 sieht der Bot auch den **Gruftwächter** als Gegner (vorher griff er ihn nicht an und wich ihm nicht aus).

**Grenzen:** Er reagiert ohne Reaktionszeit und kennt Reichweiten und Zeiten aus den Balancing-Werten genau – ein Mensch schätzt sie. Die Gefahren-Rechnung ist eine Näherung (kein Nachlauf beim Richtungswechsel außer einem kurzen Anlauf, gerader Flug der Geschosse). Ghule, die gleichzeitig ausholen, fangen ihn manchmal noch.

**Was der Bot liest** (seit #809 nur, was ein Mensch am Bildschirm sieht – jede Größe einzeln):

| Größe | Quelle im Bot | Sieht der Mensch sie? |
|---|---|---|
| Lage, Größe, Zustand der Gegner (Haltung und wie weit sie ist, Blickrichtung) | `FightMemory.Look` → `Seen`, `FightThreats` | Ja, aber nur für Gegner mit freier Sichtlinie von den Augen zur Körpermitte, über einem Prop auch zum Kopf (`LineOfSight`, `FightProps`). Das gilt für jeden Gegner, auch im selben Raum; außerhalb des Raums bis 12 m. |
| Blutbolzen, Haken, Schatten fallender Steine (#1514) | `GameWorld.Projectiles`, `Gorm.Hook`, `Gorm.Stones` | Ja, mit freier Sichtlinie. |
| Restlebenszeit eines Bolzens (#1514) | `Projectile.TicksLeft` | Nein, keine Anzeige: Ein Mensch schätzt, wie weit ein Bolzen fliegt. **Grenze:** macht den Bot eher stärker. |
| Dauer von Gorms Warnung (#1514) | `Gorm.StateSeconds` | Nicht als Zahl: Der Mensch sieht die Haltung und lernt ihre Dauer. **Grenze:** der Bot kennt sie genau. |
| Schockwelle und Aufprallwelle (#1514) | `Gorm.Shockwave`, `Gorm.CrashWave` | Ja, der Ring am Boden. |
| Stelle, wo ein Gegner zuletzt stand | `FightMemory.LastSeenSpot` | Ja, der Mensch merkt sie sich. Der Bot vergisst sie, sobald er daneben steht (1 m) oder der Gegner tot ist. |
| Schlüssel (Lage, Id) | `FightMemory.KnowsKey` | Nur mit freier Sichtlinie oder einmal gesehen. Core kennt kein `KnownKeys` wie `KnownBloodVials`; der Bot merkt sie sich selbst. |
| Blutflaschen | `GameWorld.KnownBloodVials` | Ja: die Karte zeigt sie, sobald der Raum entdeckt ist. |
| Eigenes Leben, Ausdauer, Munition, Nachladen, Schlüssel, Gabenangebot, Stufe, am Boden | `Player` | Ja, Anzeige am Bildschirm. |
| Worauf er zuletzt stand (#708) | `Player.LastStoodAt` | Ja, es ist sein eigener Stand. |
| Raum: Zellen, Art, „geräumt“ | `RoomState` | Ja: Grundriss und Karte; dass ein Kampfraum nicht geräumt ist, zeigen die verschlossenen Türen und Gitter. **Wo** der Gegner darin steht, liest der Bot nicht. |
| Türen (offen, Art, kann man bedienen, Lage, Räume dahinter), Treppe | `GameWorld.Doors`, `Stairs` | Ja, sichtbar. Der Weg über die Türen zum Bossraum ist die dokumentierte Route (unverändert). |
| Raster der Zellen für freie Wege | `Pathfinder` | Grundriss ja; **Grenze:** der Wegfinder kennt auch Zellen jenseits der Sicht (eine Vereinfachung, die den Bot eher stärker macht). |
| Ereignisse, Ticks | `DamageSource` u. a. | Nur Ausgabe (wer hat zuletzt getroffen), nie Eingabe der Entscheidung. |

Sonst werden innere Zeitgeber der Gegner nicht gelesen (nur der gezeigte Fortschritt einer Haltung), ebenso wenig Zufallswerte und die Lage von Gegnern, die der Bot nicht sieht. **Grenze der Sicht:** Sie ist eine reine Sichtlinie ohne Blickkegel; ein Gegner hinter dem Bot gilt als gesehen (ein Mensch dreht sich um oder hört ihn). Eine Flasche, zu der er 3 s lang nicht näher kommt, gibt er auf.

**Gedächtnis und Suche (#809):** Der Zustand gehört dem Lauf (`FightMemory`, vom `FightBot` gehalten), nie einem `static`-Feld. Sieht der Bot keinen Gegner, geht er zur zuletzt gesehenen Stelle (`FightGoal.Approach`). Gibt es keine, und der Raum ist ein Kampf- oder Bossraum, der nicht geräumt ist, sucht er ihn (`FightGoal.Search`) nach einer festen Regel ab: erst die Mitte des Raums, dann die nächste Zelle, die er weder gesehen noch erreicht hat; alle 10 Ticks gelten die Zellen in Sicht (auf 0,9 m Höhe) als abgesucht, eine Zelle gilt als erreicht ab 1 m, nach 300 Ticks gibt er sie auf, unerreichbare Zellen zählt er als abgesucht, und sind alle abgesucht, fängt er von vorn an. Die Reihenfolge am Weg: Schlüssel in Reichweite, Suche, Route zu Gorm. Konstanten stehen oben in `FightMemory` (`SightRange`, `ArriveDistance`, `LookEvery`, `SearchPatience`, `LookHeight`); jede hat eine Gegenprobe (siehe PR #809). Die Stufe `Search` kennt `FightView.HasSearch`; `FightView.TargetDistance` ist ohne Ziel in Sicht der Abstand zur gemerkten Stelle.

**Messung #805** (Seeds 1..20, Median geräumter Kampfräume): SilverBlade 0 → 3, Pistol 2 → 2, HuntersAxe 0 → 3,5, Whip 0 → 3,5, StakeCrossbow 1 → 2. Das Ziel (mindestens drei Waffen mit Median 4) ist nicht erreicht. Offen: mehrere Ghule, die gleichzeitig ausholen, drängen den Bot in Ecken; Fernkampf-Läufe endeten teils als STUCK (seit #807 behoben, siehe unten); Geschosse (Fledermäuse) sind bei der Axt die häufigste letzte Schadensquelle. Der Kern kennt keine Unverwundbarkeit im Ausweichschritt, keinen Block und keinen sichtbaren Ausholzeitgeber.

**Wie er handelt:** Nur über `PlayerInput` im Tick (ADR 0003). Das Zielen ist die Ausnahme der Form halber: Im Spiel dreht `Player.Look` je Bild außerhalb des Ticks, darum dreht der Bot wie die übrigen Modi mit `PhotoStudio.Face` (`Play.Face`) zum Ziel. Der Weg führt über den Wegfinder (`Pathfinder`); Türen öffnet er mit `Interact`, Treppen ebenso. Steht er beim Gehen still (etwa an einem Sockel), weicht er 40 Ticks zur Seite aus.

**Was gesetzt wird:** nichts außer der Start-Waffe. Sie kommt auf dem Weg von `--give` ins Spiel (`GiveOptions.GiveTo`); die beiden Start-Waffen (Silberklinge, Pistole) hat der Spieler schon. Kein erhöhtes Leben, kein Sonderschaden.

**Was Core für den Bot nicht hergibt** (nicht gebaut, nur genannt): kein Ereignis, das bei einem Treffer die Quelle nennt (`PlayerHit` hat nur den Schaden, der Bot liest sie aus den Ereignissen desselben Ticks); keine Abfrage „wohin muss ich als Nächstes“ (der Bot sucht den Weg selbst über `Doors` und `Rooms`); keine Abfrage, ob ein Gegner den Spieler gerade treffen würde (der Bot schätzt es seit #1514 selbst, `FightDangers`); Hindernisse im Raum (Sockel, Kisten) kennt der Wegfinder nicht, darum das Ausweichen zur Seite.

**Warum Schusswaffen hingen (#807):** Alle 12 STUCK-Läufe aus den Seeds 1..40 (Pistole 4, Armbrust 8; Klinge, Axt und Peitsche keiner) hatten dieselbe Ursache, nicht Sockel oder Truhen: Ein lauernder Ghul stand 4,6 bis 4,9 m entfernt hinter genau einer Wandzelle im selben Raum (Raum 1, 2, 3, 8 oder 9). Der Bot sieht ihn dort nicht, hält ihn aber für das Ziel (`Visible` nimmt jeden Gegner im Raum). Eine Schusswaffe wich bei weniger als 4,5 m zurück, auch ohne Sicht; dort war der Abstand wieder über 4,5 m, das Ziel nicht in Sicht, also ging er hin, und so fort, bis die STUCK-Erkennung nach 30 s ohne Veränderung griff. Seitdem weicht eine Schusswaffe nur noch vor einem Ziel zurück, das sie sieht (`FightPolicy.ShouldStepBack` verlangt `TargetInSight`); ohne Sicht geht sie über den Wegfinder um die Wand herum, bis sie es sieht. Gelesen wird dafür nichts Neues: `TargetInSight` (Sichtlinie von den Augen zur Mitte des Ziels, `LineOfSight`) las der Bot schon für `Approach`. Die STUCK-Erkennung ist unverändert (30 s, `Progress`). Bleibt ein Ziel ohne Weg unerreichbar, hängt der Lauf weiter und endet als STUCK.

**Messung #807** (Seeds 1..40, vorher → nachher, alle fünf Waffen): STUCK-Läufe Pistole 4 → 0, Armbrust 8 → 0, die drei Nahwaffen 0 → 0 (ihre Ausgabe ist Zeile für Zeile gleich geblieben). Median geräumter Kampfräume Pistole 2 → 3, Armbrust 3 → 3. Gewonnen hat weiterhin keiner. Die Zahlen von Pistole und Armbrust sind damit nicht mehr durch Hänger verzerrt.

**Messung #809** (Seeds 1..40, vorher → nachher; STUCK, TICK LIMIT und Siege waren vorher und nachher bei allen fünf Waffen 0): Median geräumter Kampfräume SilverBlade 3 → 3, Pistol 3 → 3, HuntersAxe 3,5 → 3, Whip 3,5 → 3, StakeCrossbow 3 → 2,5; Median der Dauer 60,5 → 64,5 s, 65,2 → 59,7 s, 68,2 → 63,4 s, 71,4 → 65,6 s, 83,3 → 65,0 s. Die Zahlen sind eine Messung, kein Ziel. Der Bot weiß jetzt weniger als zuvor (nichts über Gegner hinter Wänden) und kommt im Median gleich weit oder eine halbe Raumstufe kürzer; die Läufe enden weiter nur durch den Tod.

**Messung #1514** (Seeds 1..40, alle fünf Waffen, vorher `main` bd02ddf0 → nachher; vorher und nachher 0 Befunde, 0 STUCK, 0 TICK LIMIT; nachher neu gemessen am 25.12.2026 mit beiden Korrekturen der Umkreis-Seite; die Vorher-Werte stammen von bd02ddf0, das Spiel hat sich dazwischen geändert, die Spalten sind daher nur grob vergleichbar):

| Waffe | Kampfräume zusammen | Median | Siege (von 40) | Gorm erreicht | Schaden je geräumtem Raum |
|---|---|---|---|---|---|
| Silberklinge | 125 → 235 | 3 → 6 | 0 → 39 | 4 → 39 | 42,0 → 1,2 |
| Pistole | 108 → 237 | 3 → 6 | 0 → 40 | 0 → 40 | 42,0 → 3,8 |
| Jägeraxt | 115 → 237 | 3 → 6 | 0 → 40 | 1 → 40 | 41,6 → 0,9 |
| Peitsche | 105 → 237 | 3 → 6 | 0 → 40 | 0 → 40 | 42,6 → 2,3 |
| Pflockarmbrust | 90 → 235 | 2 → 6 | 0 → 39 | 0 → 39 | 48,6 → 3,3 |
| **zusammen** | **543 → 1181** | | **0 → 198 (von 200)** | **5 → 198** | **43,1 → 2,3** |

Letzte Schadensquelle der nicht gewonnenen Läufe: vorher Ghul 114, Geschoss 78, unbekannt 3, Gorm 4, Fledermaus 1; nachher Ghul 2 (Seed 15, Pflockarmbrust; Seed 17, Silberklinge). Von Gorms 196 angesagten Stürmen traf in der früheren Messung (vor den Korrekturen der Umkreis-Seite) keiner. Die Dauer eines Laufs steigt mit (Median je Waffe 50–62 s → 146–223 s), weil er viel weiter kommt. Gorms Kettenschwung meldet `GormSwung` erst am Ende des Schwungs, nicht im Tick des Treffers; dafür liest der Bot Gorms sichtbare Haltung und nennt „Gorm (swing)“.

### Hängende Gegner (`stuck`)

Der Modus `stuck` (Issue #591, geschärft in #670) sucht Gegner, die einen Spieler jagen, aber weder zu ihm kommen noch angreifen – etwa weil sie an einer Säule, Kiste oder Stufe festhängen. Der Bot betritt jede Arena (versiegelt) und den Bossraum und bleibt dort in drei Abschnitten: still an der Tür, still in der Mitte des Raums, dann von der Mitte aus in Bewegung. Er schlägt und schießt nicht, damit die Gegner frei handeln.

**Der bewegte Spieler** (#670): Er läuft ein kleines Quadrat (je Seite 30 Ticks), springt zu Beginn der zweiten und weicht zu Beginn der vierten Seite aus; ist er mehr als 3 m vom Ausgangspunkt weg, läuft er zurück. Kein Zufall: Gleicher Seed, gleicher Weg.

**Grenzen:**

- Der bewegte Spieler bleibt nahe an seinem Platz. Wer erst hängt, wenn ein Spieler weit flieht, etwa beim Umweg um eine Säule quer durch den Raum, fällt hier nicht auf.
- Pendeln: Gemessen wird neues Gelände. Ein Gegner, der zwischen Orten hin und her läuft, die er schon kennt, hängt. Wandert aber die Mitte seines Pendelns oder wächst der Ausschlag (mehr als ein Körperradius über alles Bisherige hinaus), zählt jeder solche Schritt als Fortschritt, und die Messung beginnt neu.
- Ein Armbrust-Skelett mit dem Rücken zur Wand (`Cornered`) steht nach seiner Regel still, solange ein Spieler nahe ist; das zählt nicht als Hängen, der Modus zählt es am Ende jedes Abschnitts gesondert (#334).
- Gruftwächter beobachtet der Modus nicht; ein hängender Wächter wird nicht gemeldet. Er kennt sie nur als Gegner, hinter dem ein Ghul warten darf, wenn der Wächter im Fenster angegriffen hat.

**Wann ein Gegner hängt:** Er lebt, ist treffbar, schläft nicht und jagt (Ghul, Fledermaus und Armbrust-Skelett nicht mehr lauernd und nicht im Rückstoß; Gorm immer). Er sieht einen lebenden Spieler nach seiner eigenen Sichtregel oder steht mit ihm im selben Raum. Und er erreicht `N` Ticks lang kein neues Gelände (flach gemessen: jeder Ort liegt höchstens einen eigenen Körperradius von einem Ort entfernt, an dem er seit dem letzten Angriff schon war) und löst keines seiner Angriffsereignisse aus (#670; davor zählte nur die Entfernung zum letzten Ankerpunkt, wer einen Meter hin und her lief, fiel nicht auf). Jeder Befund nennt Seed, Raum, Ticks, Gegner mit Nummer, Zustand, Ort mit Zelle, den Abstand zum Spieler und zum nächsten Gegner.

**Die Schwelle `N` kommt aus der Balance:** das Doppelte der längsten Pause, in der ein Gegner zu Recht stillsteht. Ändert jemand die Werte in `assets/balance.json`, wandert die Schwelle mit.

| Gegner | Längste erlaubte Pause (Balance) | `N` bei den aktuellen Werten |
|---|---|---|
| Ghul | `WindUpTime` + `RecoverTime` + `RepathTime` | 192 Ticks |
| Fledermaus | `SpitInterval` + `SpitWindUpTime` + `ScreechTime` + `CircleHeightMax` / `ClimbSpeed` + `RepathTime` | 472 Ticks |
| Gorm | `HammerWindUp` + `ShockwaveRadius` / `ShockwaveSpeed` + `StuckTime` + `PauseTime` + `RoarTime` + `RepathTime` | 960 Ticks |

**Anstehende Ghule:** Ghule drängen sich vor einem Spieler; wer hinter einem anderen wartet, hängt nicht. Steht ein Ghul bei Erreichen der Schwelle an einen anderen lebenden Gegner (Ghul, Fledermaus, Gorm oder Gruftwächter) gedrückt, gilt das nur dann als Warten, wenn dieser andere im selben Fenster selbst angegriffen hat oder näher am Spieler steht (#670, `HangingEnemies.Justifies`). „Näher am Spieler“ zählt nur bei Gegnern, die der Modus selbst beobachtet (Ghul, Fledermaus, Gorm): Hängt der Vordermann, wird er gemeldet. Ein Gruftwächter zählt erst, wenn er angegriffen hat; sonst blieben ein hängender Wächter und der Ghul hinter ihm beide ungemeldet. Dann zählt der Bot „pressed against another enemy (not counted as hanging)“ und misst neu. Bleiben zwei Ghule an derselben Kante hängen, meldet er den vorderen; der hintere wartet auf ihn. Fledermaus und Gorm haben keine solche Ausnahme.

**Untergrenzen:** Wird in einem Seed kein jagender Ghul oder kein Gorm beobachtet, oder über alle Seeds keine Fledermaus, ist das ein Befund – sonst könnte der Modus unbemerkt nichts mehr prüfen. Dasselbe gilt, wenn der bewegte Spieler in einem Seed nie mit Laufeingabe von seinem Platz wegkommt (Ausweichen und Schubser allein zählen nicht), nie springt oder nie ausweicht.

**Längster Stillstand** (#699): Am Ende steht je Gegnerart, wie viele beobachtet wurden und wie lange der längste Stillstand ohne Angriff unter der Schwelle war – mit Gegner und Nummer, Seed und Ort (Raum, an der Tür, in der Mitte oder in der Mitte in Bewegung), der Schwelle und wie viele Ticks bis zu ihr fehlten. Liegt eine Gegnerart knapp darunter, lässt sich der Fall so ohne Suchen mit genau diesem Seed nachspielen:

```
stuck: ghoul: 2653 watched, longest still without an attack 185 ticks (ghoul 39, seed 6, room 15 in the middle), hangs from 192 ticks (7 short)
```

Hat der Gegner in diesem Stillstand gedrückt hinter einem anderen gewartet, steht hinter der Zahl, wie viele der Ticks das waren (#708): `185 ticks, 120 of them pressed against another enemy`.

Gleich lange Stillstände nennen den ersten, also den kleinsten Seed des Laufs. Gedrückte Ticks zählen in die Länge eines Stillstands mit und werden getrennt ausgewiesen; nur **solange** ein Ghul im obigen Sinn hinter einem Gegner wartet, wird sein Stillstand nicht als längster festgehalten. Ein Ghul, der sich erst kurz vor dem Ende seines Stillstands vom Nachbarn löst, steht also mit der ganzen Länge da. So einer war beim Stand von #699 der Ghul von Seed 11: Mit der Schwelle auf 182, 144 oder 96 Ticks herabgesetzt stand er beim Erreichen gedrückt und wurde kein Befund (#699). Ausgewertet wird in `LongestStillSpells` (`src/SilverAndAsh.Core/Diagnostics/`), getestet in `LongestStillSpellsTests`.

**Die Ghul-Schwelle ist knapp:** In den Seeds 1..40 liegt der längste Stillstand eines Ghuls unter der Schwelle bei 185 Ticks, 7 unter den 192. Eine Änderung an Ghul oder Level kann daraus einen Befund machen; dann zuerst den genannten Seed nachspielen und den Ort ansehen, nicht `Margin` erhöhen.

**Dauer:** etwa 25 Sekunden je Seed (40 Seeds etwa 15 min; mit zwei Läufen über je 20 Seeds nebeneinander etwa 8 min).

Gegenproben (Issue #591; nach jeder neu bauen):

| Änderung | Aufruf | Ergebnis |
|---|---|---|
| Ghul kriecht nicht (`Ghoul.cs`: `Move(level, Facing * _ghoul.Speed, …)` → `Vector3.Zero`) | `stuck --seeds 1` | gefangen |
| Fledermaus kreist, spuckt und stößt nicht (`Bat.cs`, Zustand `Circling`) | `stuck --seeds 1..3` | gefangen |
| Gorm greift nie an (`Gorm.cs`: `ChooseAttack(…) ?? ChaseThrow(…)` → `null`) | `stuck --seeds 1` | gefangen |
| Bot beobachtet nie einen jagenden Gegner (`HangingEnemies.cs`, `Observe`: `var hunting = …` → `false`) | `stuck --seeds 1` | gefangen (Untergrenzen: kein Ghul, kein Gorm, keine Fledermaus) |
| Schwelle herabgesetzt (`HangingEnemies.cs`: `Margin` 2 → 0,3, beim Ghul 29 statt 192 Ticks, bei Gorm 144 statt 960; #699) | `stuck --seeds 11` | gefangen (80 Befunde, jeder mit „seed 11“) |
| Bewegter Spieler steht still (`Moving` gibt immer `PlayerInput.None` zurück; #670) | `stuck --seeds 1` | gefangen (nie gesprungen, nie ausgewichen) |
| Bewegter Spieler läuft nicht, springt und weicht aber aus (`Moving`: `Move = move` → `Move = default`; #670) | `stuck --seeds 1` | gefangen (nie weggekommen) |
| Gruftwächter zählen nicht als Gegner (`Everyone` ohne `world.CryptWardens`; #670) | `stuck --seeds 1` | gefangen: Ghul 37 in Raum 11 gilt wieder als hängend (siehe unten) |

Gegenproben zu #670 an den Tests (`dotnet test tests/SilverAndAsh.Core.Tests --filter "FullyQualifiedName~HangingEnemies"`, 13 Tests; Änderungen in `HangingEnemies.cs`):

| Änderung | Rote Tests |
|---|---|
| `Justifies` → `true` (alte Regel: jede Berührung entschuldigt) | 5, darunter `TwoGhoulsCaughtAtOneEdge_…` |
| `Justifies` nur `otherAttacked >= since` | 2, darunter `TwoGhoulsCaughtAtOneEdge_…` |
| `Justifies` nur `otherDistance < ownDistance` | 2 (`Justifies`: ferner, hat angegriffen; `AGhoulBehindACryptWardenThatStrikes_Queues`) |
| `Justifies` → `false` (keine Ausnahme) | 5, darunter beide `…_Queues` |
| `Watch.Walk` misst nur zum letzten Ort (alte Regel) | `AnEnemyGoingToAndFro_Hangs` |
| `Watch.Walk` setzt `Since` bei neuem Ort nicht | `AnEnemyThatKeepsReachingNewGround_DoesNotHang` |
| `Everyone` ohne `world.CryptWardens` | `AGhoulBehindACryptWardenThatStrikes_Queues` |
| `Nearness`: auch der Gruftwächter entschuldigt durch seine Nähe | `AGhoulBehindACryptWardenThatOnlyStands_Hangs` |
| `Moving` gibt immer `PlayerInput.None` zurück | `WithAMovingPlayer_…`, `TheMovingPlayer_…` |
| `Moving`: `Move = move` → `Move = default` (springt und weicht aus, läuft nicht) | `TheMovingPlayer_…` |

**Ghul 37, Seed 1, Raum 11** (vor #670 als Befund gemeldet): kein Hänger im Spiel. Er stand hinter einem Gruftwächter an, der den Spieler angriff; der Modus kannte die Wächter nicht. Gegner weichen einander auf dem Weg nicht aus (`Core`), deshalb läuft ein Ghul genau von hinten gegen den Vordermann, bis der sich bewegt.

### Warum Reflection

Der Bot ändert nichts am Spielcode. Zwei Dinge sind im Core aber `internal` und werden per *Reflection* aufgerufen (Zugriff auf nicht öffentliche Teile über ihren Namen zur Laufzeit):

- `Player.PlaceAt` und `Player.AddKeys` – den Spieler vor eine Tür stellen und ihm Schlüssel geben, wie es auch das Foto-Studio tut.
- `IEnemy.PlaceAt(Vector3)` – einen Ghul, eine Fledermaus oder Gorm an eine Stelle setzen (`slam`, `bat`).
- Für die Zahl der Generator-Versuche (`seeds`) die Innereien von `LevelGenerator`. Der Bot prüft dabei selbst, dass die so gebaute Ebene genau der von `LevelGenerator.Generate` gleicht.

Ändert jemand diese Stellen im Core, bricht der Bot laut ab (Exit-Code `2`, Meldung „… is not in SilverAndAsh.Core any more“) statt still etwas anderes zu prüfen. Nur die Versuchszählung fällt weich aus: Dann fehlt die Verteilung, und auf der Fehlerausgabe steht ein Hinweis.

Das Projekt steht in `SilverAndAsh.slnx`, damit die CI es gegen den aktuellen Core baut. Ins Spieler-Paket kommt es nicht, weil das Release nur `src/SilverAndAsh.Game` veröffentlicht.

## Gegenprobe (`tools/gegenprobe.sh`)

Ein Bash-Skript, also in **Git Bash**:

```
tools/gegenprobe.sh src/SilverAndAsh.Core/Gameplay/GameWorld.cs \
  'GameWorld Restarted() => new(_levelWithOpenDoors,' 'GameWorld Restarted() => new(Level,' GrateTests
```

Aus **Windows PowerShell 5.1** über die Bash von Git for Windows (einfache Anführungszeichen, damit PowerShell nichts ersetzt):

```
& "$env:ProgramFiles\Git\bin\bash.exe" tools/gegenprobe.sh src/SilverAndAsh.Core/Gameplay/GameWorld.cs 'GameWorld Restarted() => new(_levelWithOpenDoors,' 'GameWorld Restarted() => new(Level,' GrateTests
```

Aufbau: `tools/gegenprobe.sh [optionen] <datei> <suchen> <ersetzen> <testfilter>`

- `<suchen>` wird wörtlich gesucht und muss **genau einmal** vorkommen (`--all`: jede Stelle; `--regex`: Perl-Ausdruck). Kommt er ohne `--all` mehrmals vor, endet das Skript mit Exit-Code `2`, ohne etwas zu ändern. Die Quelldateien haben CRLF-Zeilenenden: Ein Suchtext über mehrere Zeilen findet wörtlich nichts (das Skript bricht dann mit „not found“ ab); dafür `--regex` nehmen und die Zeilen mit `\r?\n` verbinden.
- `<ersetzen>` wird wörtlich eingesetzt. Mit `--regex` setzen `$1`, `$2` … oder `${1}` die Gruppen (Klammern) aus `<suchen>` ein; `$0` den ganzen Treffer, eine nicht getroffene Gruppe gibt leeren Text; `\$` schreibt ein einfaches `$`, `\\` einen einfachen Backslash, jeder andere Backslash bleibt stehen (`"\n"` bleibt `"\n"`) (Issue #604). Verweist `<ersetzen>` auf eine Gruppe, die es nicht gibt, bricht das Skript vor dem Kontrolllauf mit Exit-Code `2` ab. Beispiel – dieselbe Probe wie oben, der Anfang der Zeile bleibt per `${1}` stehen:

  ```
  tools/gegenprobe.sh --regex src/SilverAndAsh.Core/Gameplay/GameWorld.cs \
    '(GameWorld Restarted[(][)] => new[(])_levelWithOpenDoors,' '${1}Level,' GrateTests
  ```

  Aus PowerShell 5.1 `<ersetzen>` in einfache Anführungszeichen setzen, sonst ersetzt PowerShell `$1` selbst. Klassen wie `[(]` und `[.]` statt `\(` und `\.` sind dort sicherer, weil Backslashes beim Weiterreichen an `bash.exe` verloren gehen können.

  Den Ersetzungsschritt erledigt `tools/gegenprobe-replace.pl`. Der Selbsttest `tools/gegenprobe.tests.sh` (Git Bash, ohne dotnet, etwa fünf bis sechs Minuten: 309 Fälle am 2026-12-29, Issue #749; bei voll ausgelastetem Rechner reichten 15 Minuten nicht) prüft ihn an kleinen Dateien: wörtlicher Modus, `$1`, `${1}`, `$0`, `\n`, `\$`, `\\`, nicht getroffene und fehlende Gruppe, `--all`, CRLF, und dass `--regex` Treffer zählt, nicht Gruppen (ein Treffer mit zwei Gruppen ist einer, Issue #676). Dazu spielt er die Sperre und mit einem Ersatz-`dotnet` jeden Ausgang des ganzen Laufs durch, auch mit `--bot` und `--message` (Meldung entschlüsselt, erster roter Test der Liste, 30-Zeilen-Grenze, keine Meldung, Abbruch zusammen mit `--bot`) und `--timeout` (Vorgabe 120 s und eigener Wert an beiden Läufen, Vorgabe in der Hilfe, `0` ohne Grenze, hängender Test mit englischer und deutscher Meldung, ohne Ablaufdatei, ohne Ergebnisdatei, mit roten Tests davor, hängender Kontrolllauf, falsche Werte, Abbruch zusammen mit `--bot`), Optionen ohne Wert, `kill -TERM` nur an das Skript und `--list` (Zählung und Exit-Code, Kommentare, CRLF und BOM, leeres `<ersetzen>`, Optionen je Zeile und für alle, Abbruch, falsche Listen). Nach jeder Änderung an einem der Skripte laufen lassen; Exit-Code `0` heißt alles bestanden. **Jede neue Option und jeder neue Ausgang von `gegenprobe.sh` bekommt einen Fall im Selbsttest** (Issue #660), mit Gegenprobe im PR: Der Fall wird rot, wenn man die Stelle im Skript ausbaut. Solche Gegenproben macht man an einer Kopie der Werkzeuge in einem Scratch-Ordner (`perl -0pi -e 's/…/…/'`). Vorsicht: `s///` ohne `/g` ändert nur die erste Fundstelle, und das kann ein gleichlautender Kommentar sein statt des Codes – den Unterschied zum Original mit `diff` ansehen, bevor man das Ergebnis liest. Fällt im Selbsttest ein Warte-Haken der Sperre aus, wartet ein Fall höchstens 10 s statt 60 s (`GEGENPROBE_TEST_WAIT_SECONDS`).
- `<testfilter>` ist ein Klassen- oder Testnamen-Teil (wird zu `FullyQualifiedName~<filter>`) oder ein vollständiger Filter für `dotnet test`, wenn er `=`, `~`, `|`, `&` oder `!` enthält.
- `--project <pfad>` wählt ein anderes Testprojekt (Standard `tests/SilverAndAsh.Core.Tests`), `--name <text>` den Namen in der Ausgabe, `--help` zeigt die Hilfe. Fehlt der Wert einer Option (`--timeout`, `--project` oder `--name` als letztes Argument, bei `--project` und `--name` auch ein leerer Wert), endet das Skript mit Exit-Code `2` und „… needs … after it“, bevor etwas läuft (Issue #733). Früher kam hier Exit-Code `1`, der in einer Liste wie „überlebt“ aussah.
- `--bot` prüft mit einem Bot-Lauf statt mit Tests (#647); das vierte Feld sind dann die Argumente des Bots, siehe [Den Bot gegenprüfen](#den-bot-gegenprüfen).
- `--message` zeigt bei CAUGHT zusätzlich die Fehlermeldung des ersten roten Tests der Liste (Issue #682), so wie sie in der Ergebnisdatei steht: höchstens 30 Zeilen, danach „... and N more line(s)“, Pfade gekürzt wie bei den Baufehlern. Damit sieht man, ob die Meldung eines neuen Tests im Fehlerfall verständlich ist, ohne den Fehler von Hand einzubauen. Mit `--bot` bricht das Skript mit Exit-Code `2` ab; der Bot zeigt seine Befunde ohnehin.
- `--list <datei>` arbeitet viele Proben nacheinander ab, siehe [Mehrere Gegenproben aus einer Liste](#mehrere-gegenproben-aus-einer-liste).
- `--timeout <sekunden>` begrenzt, wie lange ein einzelner Test laufen darf (Issue #712, Vorgabe `120`, bis #733 `60`). Das Skript reicht den Wert als `--blame-hang-timeout <n>s --blame-hang-dump-type none` an beide Testläufe weiter; `dotnet test` beendet dann einen hängenden Test samt Testlauf, statt ewig zu warten. `--timeout 0` schaltet die Grenze ab, wie vor #712. Ein Abbild des Testprozesses (Dump) entsteht nicht. Nur ganze Sekunden; mit `--bot` bricht das Skript mit Exit-Code `2` ab, denn der Bot-Lauf kennt keine solche Grenze (warum, steht unter [Den Bot gegenprüfen](#den-bot-gegenprüfen)). Siehe Punkt 9 unten.

Was man kaputt macht: nicht nur eine Bedingung entfernen (`&& player.IsDead` anhängen, einen Aufruf streichen), sondern auch einen Schwellwert abschwächen, etwa `>= x` zu `>= 0` oder eine Grenze auf einen offensichtlich falschen Wert. Ein Test, der nur „die Regel gibt es“ prüft, bleibt dabei grün; erst wenn er auch beim abgeschwächten Schwellwert rot wird, prüft er die Grenze selbst. Prüft ein Test eine Eigenschaft nur an Nachbarzellen (etwa die Decke vor und hinter einer Tür), nimmt die Gegenprobe die Zellen selbst aus (Issue #603: `!doorCells.Contains((cell.X, cell.Z)) &&` in die Auswahl der Zellen). Jede neue Toleranz oder Rundungsgrenze im Code wird mit Wert 0 und einmal mit verschobener Grenze gegengeprüft (etwa der Rand, ab dem ein Strahl kurze Schritte macht: `IsNear(point, StepLength)` zu `IsNear(point, 0f)`, Issue #642). Bei gekürzten Meldungen (die ersten N Einträge vollständig, der Rest gezählt) gehört die Grenze N/N+1 in den Test: genau N Einträge ohne Zusatz, N+1 mit „... and 1 more“ – sonst überlebt `>` zu `>=` (Issue #682). Das gilt auch für die Werkzeuge: Jede Kürzung bekommt im Selbsttest einen Fall genau auf der Grenze N und einen auf N+1 (bei `--message` 30 und 31 Zeilen).

Ablauf und Schutz:

1. **Nur ein Lauf je Arbeitsordner** (Issue #604): Läuft im selben Arbeitsordner schon eine Gegenprobe, bricht ein zweiter Lauf sofort mit Exit-Code `2` und der Meldung „another gegenprobe is already running in this working folder“ ab – sonst hielte er die gerade kaputte Datei für das Original. Proben also nacheinander starten; verschiedene Worktrees stören sich nicht. Die Sperre ist der Ordner `gegenprobe.lock` im Git-Ordner des Arbeitsordners (bei einem Worktree `.git/worktrees/<name>/`), `git status` zeigt sie nicht. Die Meldung über eine liegengebliebene Sperre nennt deren absoluten Pfad mit Absicht, damit man ihn löschen kann; diesen Pfad nicht in einen PR-Kommentar oder ein Issue kopieren. Das Skript entfernt sie am Ende, auch bei Strg+C. Bleibt sie nach einem harten Abbruch liegen, erkennt der nächste Lauf am fehlenden Prozess, dass sie veraltet ist, und übernimmt sie (Issue #639, [`tools/gegenprobe-lock.sh`](../tools/gegenprobe-lock.sh)). Die Übernahme gelingt genau einem Lauf, auch wenn zwei gleichzeitig starten: Wer übernimmt, benennt den Sperrordner zuerst mit `mv` um – das schafft nur einer –, prüft im umbenannten Ordner, dass es wirklich die veraltete Sperre ist, und löscht ihn erst dann. Hat er versehentlich eine frische Sperre erwischt, gibt er sie zurück und bricht mit Exit-Code `2` ab. Der Selbsttest `tools/gegenprobe.tests.sh` spielt diesen Wettlauf mit zwei Läufen nach; die beiden warten dabei über Dateien aufeinander, nicht über feste Wartezeiten, damit der Fall auch auf einem ausgelasteten Rechner hält (Issue #657). Hat inzwischen ein anderes Programm dieselbe Prozessnummer bekommen, greift die Sperre weiter: Läuft sicher keine Gegenprobe, den Ordner aus der Meldung löschen (`rm -rf '<pfad>'`), dann neu starten. **Bekannte Grenze:** Treffen sich drei Läufe genau in der Lücke der Übernahme, kann der dritte eine frische, noch leere Sperre (ohne `pid`) mit `mv -T` ersetzen; dann laufen zwei Proben im selben Ordner. Ohne neues Werkzeug lässt sich das nicht schließen, denn eine leere Sperre muss als gehalten gelten (Issue #651) – Proben deshalb nacheinander starten, nicht zu dritt.
2. Bei **unsauberem Arbeitsordner** startet das Skript nicht – sonst könnte das Zurücksetzen fremde Änderungen treffen. Vorher committen.
3. **Kontrolllauf** ohne Änderung: Die gefilterten Tests müssen existieren und grün sein.
4. Die Stelle wird ersetzt, die Tests laufen noch einmal; rote Tests werden mit Namen aufgezählt.
5. Die Datei wird **bytegleich zurückgesetzt** – auch bei Strg+C, Fehler oder Abbruch. Danach prüft das Skript, dass der Arbeitsordner wieder sauber ist.

   **Arbeitsordner (Issue #1563):** Das Skript arbeitet in `tmp/t/gegenprobe.*` des eigenen Arbeitsordners, auch die Protokolle von dotnet landen dort, nicht in `%TEMP%` auf C:. Er wird auch nach einem Abbruch entfernt, nur nicht, wenn der Prozess hart beendet wird.

6. **Die gebaute DLL enthält danach noch die kaputte Stelle.** Wurde die Änderung gebaut, sagt das Skript am Ende „the build output still holds the changed code - build again before running anything with --no-build“. Vor dem nächsten Lauf mit `--no-build` (Tests, Bot) also `dotnet build -c Release`; sonst meldet er auf der alten DLL fälschlich Grün (Issue #639). Nach Exit-Code `3` kam kein Ergebnis heraus. Das hat drei Ursachen: Die Änderung kompiliert nicht (dann wurde nichts mit ihr gebaut), eine gebaute Datei ließ sich nicht ins Testprojekt kopieren (von einem anderen Prozess gesperrt), oder das Testprojekt (bei `--bot` der Bot) baut nicht – in den beiden letzten Fällen ist die Änderung zumindest teilweise schon gebaut. Das Skript nennt darum alle drei und rät auch dann zum Neubau (Issue #657); welche es war, zeigen die Fehlerzeilen darüber (`error CS…` für den Code, `error MSB3021`/`MSB3027` für eine gesperrte Datei). Absolute Pfade in diesen Zeilen kürzt das Skript auf `...\<name>` (Issue #660), damit kein Temp-Ordner und kein Benutzername in einen PR-Kommentar gerät. Zuerst ersetzt es die bekannten Wurzeln wörtlich (`$TEMP`, `$TMP` durch `<temp>`, `$USERPROFILE`, `$HOME` durch `~`, jeweils auch in den Schreibweisen von `cygpath`), so greift die Kürzung auch bei einem Benutzernamen mit Leerzeichen. **Nicht gekürzt** werden: ein Pfad mit Leerzeichen außerhalb dieser Wurzeln (der Teil ab dem Leerzeichen bleibt stehen), ein Pfad direkt nach `,` `:` oder `<`, und ein Benutzername außerhalb der Wurzeln (Ordner eines anderen Benutzers, UNC-Freigabe). Vor dem Einfügen in einen Kommentar die Ausgabe darum trotzdem ansehen.
7. Auch eine **früh geschlossene Ausgabe** (`… 2>&1 | head`) bricht das Aufräumen nicht ab: Datei und Sperre werden trotzdem zurückgesetzt (Issue #651).
8. **Abgebrochener Testlauf** (Issue #657): Laufen mit der Änderung weniger Tests als im Kontrolllauf, meldet das Skript „ABORTED - only 0 of 25 test(s) ran with the change“ und endet mit Exit-Code `4`, nicht mit „SURVIVED“. So sieht es aus, wenn die Änderung den Testprozess abstürzen lässt (etwa durch Endlosrekursion): `dotnet test` schreibt dann eine Ergebnisdatei mit `total="0"`. Die grünen Tests sagen in diesem Fall nichts; rote, die es vor dem Abbruch gab, zählt das Skript mit auf, dazu die Ursache und das Ende der Testausgabe. Weil nach einem Absturz am Ende nur Stackzeilen stehen, greift es die Zeilen mit `Stack overflow`, `crashed`, `abgebrochen` oder `aborted` von weiter oben heraus (Issue #660); den Pfad der Ergebnisdatei kürzt es auf `...\results.trx`. Dasselbe Ergebnis kommt, wenn die Änderung Tests wegnimmt oder die Zahl der Testfälle absichtlich verschiebt (etwa Testdaten einer `Theory` aus `MemberData`) – dann ist Exit-Code `4` kein Absturz, sondern die Probe zählt anders; eine Probe wählen, die die Zahl der Fälle gleich lässt.
9. **Hängender Test** (Issue #712): Macht die Änderung aus einer Schleife im Test eine Endlosschleife (etwa `while (player.IsDodging)`, wenn der Ausweich-Countdown nicht mehr zählt), beendet `dotnet test` den Test nach dem Zeitlimit (`--timeout`, Vorgabe 120 s). Das Skript meldet dann „TIMED OUT - a test ran longer than 120 s with the change and was ended (endless loop?)“, nennt den Test, zählt rote Tests von davor auf und endet mit Exit-Code `4`: Die Tests nach dem hängenden liefen nicht, das Ergebnis sagt also nichts über sie. **Für die Frage der Gegenprobe heißt TIMED OUT praktisch „bemerkt“:** Die CI hat kein Zeitlimit und bliebe an dieser Stelle hängen, die Änderung käme also nicht unbemerkt durch. Exit-Code `4` bleibt trotzdem, weil das Skript nicht weiß, ob der Test nur länger braucht. Wurde nach dem Zeitlimit keine Ergebnisdatei geschrieben, bleibt es TIMED OUT (nicht „does not compile“), nur die Zahl der fertigen Tests ist dann unbekannt (Issue #733). **Am echten Lauf** (2026-12-27, Issue #749) ließ sich dieser Fall nicht auslösen: `dotnet test` schrieb beide Male eine Ergebnisdatei, beim hängenden einzigen Test (`--timeout 20`, „0 of 1 test(s) finished before“, Test genannt, 60 s) und bei einer Endlosschleife schon beim Sammeln der Testfälle (`MemberData`, `--timeout 30`, „0 of 30“, statt des Namens `?`, 101 s). Geprüft ist „ohne Ergebnisdatei“ also nur mit dem Ersatz-`dotnet` des Selbsttests. Dass es das Zeitlimit war und kein Absturz, liest das Skript aus der Ausgabe von `dotnet test` (englisch „inactivity time“ oder deutsch „Inaktivitätszeit“); welcher Test hing, aus der Ablaufdatei des Blame-Sammlers (`Sequence_*.xml`, der Test mit `Completed="False"`). Fehlt sie, steht dort `?`. Bei einer anderen Sprache von `dotnet` kommt statt „TIMED OUT“ das „ABORTED“ aus Punkt 8 – auch dann endet der Lauf. Hängt schon der Kontrolllauf, endet das Skript mit Exit-Code `2`, bevor es etwas ändert. Braucht ein Test nur länger als 120 s, die Grenze anheben (`--timeout 300`). Datei, Sperre und Arbeitsordner werden wie bei jedem anderen Ausgang zurückgesetzt. Ohne Zeitlimit (`--timeout 0`) blockiert ein hängender Test die Probe wie früher, bis man sie mit Strg+C abbricht.

   **Warum 120 s** (Issue #733): Der langsamste Test, `EmergenceTests.After_sealing_every_enemy_of_the_room_comes_out_in_the_room_away_from_its_doors_and_the_room_can_be_cleared`, braucht allein 43 bis 46 s (drei Läufe mit engem Filter), im vollen Lauf laut Review von PR #732 78 s. Mit einem engen Filter läuft er fast allein, und bei belastetem Rechner konnten 60 s reißen – das kostete einen Lauf mit falschem „TIMED OUT“. 120 s sind mehr als das Doppelte seiner Dauer allein und liegen über dem Wert aus dem vollen Lauf. Der Preis: Ein echter Hänger kostet bis zum Ende Zeitlimit plus Bau und Kontrolllauf (mit 60 s waren es gemessen 85 s, mit 120 s also etwa zweieinhalb Minuten). **Für Gegenproben an Schleifen**, bei denen man einen Hänger erwartet, darum `--timeout 20` nehmen, wenn kein Test im Filter so lange braucht.

   **Abbruch von außen:** Strg+C im Terminal trifft die ganze Prozessgruppe, also auch `dotnet test`; das Skript räumt auf, sobald `dotnet test` darauf geendet hat – nicht zwingend sofort, denn auch hier läuft der Trap erst nach dem Befehl im Vordergrund. Ein `kill -TERM` nur an das Skript wirkt dagegen erst, wenn der laufende `dotnet test` endet, denn Bash führt den Trap erst nach dem Befehl im Vordergrund aus. Bei einem hängenden Test ist das nach dem Zeitlimit; mit `--timeout 0` endet er nie, und solange bleiben Datei geändert und Sperre liegen. Darum zum Abbrechen Strg+C im Terminal nehmen; sobald `dotnet test` endet, räumt das Skript wie gewohnt auf. **Am echten Lauf geprüft** (2026-12-27, Issue #749): `kill -TERM` an das Skript, während ein Test hing (`--timeout 45`): 5 s danach lief es weiter, die Sperre lag und `Player.cs` war noch geändert; 94 s nach dem Signal (Rest von Bau und Zeitlimit) endete es mit Exit-Code `130`, die Datei war zurückgesetzt und die Sperre weg.

Ausgabe, gekürzt:

```
   control run: 25 test(s), all green
   result: CAUGHT - 2 of 25 test(s) red:
     ...GrateTests.A_player_who_dies_in_the_sealed_arena_leaves_it_sealed_and_the_restart_brings_the_grates_up
     ...GrateTests.An_arena_next_to_another_seals_again_the_same_way_after_death_and_restart
```

**Exit-Code:** `0` gefangen (mindestens ein Test rot), `1` überlebt (alle grün – die Tests prüfen die Stelle nicht), `2` konnte nicht laufen (falscher Aufruf, etwa eine Option ohne Wert, anderer Lauf im selben Arbeitsordner, Arbeitsordner unsauber, Text nicht gefunden oder ohne `--all` mehrmals gefunden, Kontrolllauf rot oder über dem Zeitlimit, der Bot endete mit einem anderen Code als 0 oder 1 …), `3` kein Ergebnis mit der Änderung (sie kompiliert nicht, eine gebaute Datei ließ sich nicht kopieren, oder das Testprojekt baut nicht – das Ergebnis sagt nichts über die Tests), `4` der Testlauf mit der Änderung brach ab (weniger Tests als im Kontrolllauf, etwa weil der Testprozess abstürzte, oder ein Test lief länger als `--timeout` – ebenfalls keine Aussage über die Tests).

### Mehrere Gegenproben aus einer Liste

Sollen viele Stellen geprüft werden, gehören sie in eine Listendatei statt in einzelne Aufrufe von Hand oder ein Wegwerf-Skript (Issue #749). Eine Zeile je Probe, die Felder durch **Tabulatoren** getrennt: Datei, Suchen, Ersetzen, Testfilter und, wenn gebraucht, ein fünftes Feld mit Optionen nur für diese Probe (`--regex`, `--all`, `--bot` …; an Leerzeichen getrennt). Leere Zeilen und Zeilen mit `#` am Anfang zählen nicht. Ein leeres `<ersetzen>` (Stelle löschen) sind zwei Tabulatoren hintereinander.

```
tools/gegenprobe.sh --list tmp/proben.tsv
```

In Git Bash legt man die Datei etwa so an (oder schreibt sie mit einem Editor, Tabulatoren, keine Leerzeichen):

```
mkdir -p tmp
printf '%s\t%s\t%s\t%s\n' \
  src/SilverAndAsh.Core/Gameplay/GameWorld.cs \
  'GameWorld Restarted() => new(_levelWithOpenDoors,' 'GameWorld Restarted() => new(Level,' GrateTests \
  > tmp/proben.tsv
```

**Die Liste liegt unter `tmp/` im eigenen Arbeitsordner** (Issue #1442). `tmp/` steht in der `.gitignore`, deshalb bleibt der Arbeitsordner sauber; eine neue Datei an anderer Stelle im Repository macht ihn unsauber, und jede Probe bricht mit Exit-Code `2` ab („the working folder is not clean“). Der Pfad der Liste gilt ab dem Ordner, aus dem man aufruft; `<datei>` in der Liste wie beim einzelnen Aufruf ab der Repository-Wurzel.

- Jede Probe läuft als eigener Lauf des Skripts, mit Kontrolllauf, Sperre und Zurücksetzen; die Proben laufen **nacheinander**.
- Die ganze Liste wird geprüft, **bevor** die erste Probe startet: falsche Zahl der Felder, leeres Feld (außer `<ersetzen>`) oder keine Probe enden mit Exit-Code `2`, ohne dass etwas läuft.
- Optionen vor `--list` gelten für jede Probe (`--timeout 20 --list …`); die im fünften Feld kommen danach und gehen vor. `--name` gehört ins fünfte Feld (ohne Leerzeichen).
- Eine Option vor `--list` lässt sich in einer Zeile **nicht abschalten**: Mit `--timeout 20 --list …` oder `--message --list …` endet eine Zeile mit `--bot` mit Exit-Code `2`. Bei gemischten Listen solche Optionen in die Zeilen schreiben, die sie brauchen.
- `-h` oder `--help` im fünften Feld lehnt das Skript vor dem Start mit Exit-Code `2` ab: Der Einzellauf zeigte nur die Hilfe und endete mit `0`, die Liste hätte die Probe als `caught` gezählt.
- Am Ende steht je Probe eine Zeile mit Urteil und Exit-Code (`caught`, `SURVIVED`, `could not run`, `no result`, `aborted`).
- **Exit-Code der Liste:** `0` alle gefangen, `1` mindestens eine überlebt, `2` falsche Liste oder mindestens eine Probe ohne Ergebnis (ihr Exit-Code `2`, `3` oder `4`; die übrigen laufen trotzdem), `130` abgebrochen. Nach einem Abbruch startet keine weitere Probe.

Exit-Code `1` einer Probe heißt überlebt – siehe nächster Abschnitt.

Auch Wegwerf-Testdateien (ein Test nur für eine Probe) erst anlegen, **nachdem** alle Gegenproben gelaufen sind – sonst ist der Arbeitsordner unsauber und jede Probe endet mit Exit-Code `2`.

### Überlebt? Erst breit wiederholen

Eine überlebende Gegenprobe ist erst dann eine **Lücke**, wenn sie auch mit einem breiten Filter überlebt. Der enge Filter (eine Testklasse) trifft oft nicht die Tests, die die Stelle wirklich prüfen: In PR #623 überlebte `break;` statt des Aufrufs von `PushedAcross` mit dem Filter der neuen Testklasse, obwohl andere Tests die Stelle fingen. Darum vor dem Wort „Lücke“ dieselbe Probe noch einmal mit einem breiten Filter laufen lassen, etwa dem Namensraum (`SilverAndAsh.Core.Tests.Gameplay`) oder allen Tests (`FullyQualifiedName~SilverAndAsh`, dauert einige Minuten). Erst wenn sie auch dann überlebt, ist es eine Lücke; im PR beide Läufe mit Filter nennen.

### Pflichtfall bei Kollisionsregeln

Ändert ein PR eine Kollisionsregel (was einen Körper aufhält, hinauf- oder hinunterlässt), braucht er einen Test **für jede Körperart mit ihrer echten Stufenhöhe**: gehende Körper (Spieler, Ghul, Gorm) mit `BodySizes.Player.StepHeight` (0,4 m; `CharacterCollision` nimmt sie als Vorgabe), fliegende (Fledermaus) mit unendlicher Stufenhöhe. Ein Test nur mit dem Spieler reicht nicht: In PR #623 hing es an `CharacterCollision.StepOntoStone`, ob eine Fledermaus mit ihrer unendlichen Stufenhöhe auf den Stein des Portals steigt; ein Test nur mit der Stufenhöhe des Spielers sieht diesen Zweig nie. Die Stufenhöhe nicht als Zahl in den Test schreiben, sondern aus `BodySizes` holen: `BodySizes.Player.StepHeight` für die Gehenden, `BodySizes.Bat.StepHeight` (unendlich) für die Fledermaus (#647).

### Testlisten zweier Stände vergleichen

Verschiebt oder benennt ein PR Tests um, sagt die gleiche Anzahl allein nicht, dass keiner verloren ging. `tools/diff-umbenennung.py` (Issue #749) nimmt zwei Listen und zeigt nur neue (`new`), entfallene (`gone`) und umbenannte (`renamed`) Namen:

```
dotnet test tests/SilverAndAsh.Core.Tests -c Release --list-tests > tmp/alt.txt     # auf dem alten Stand
dotnet test tests/SilverAndAsh.Core.Tests -c Release --list-tests > tmp/neu.txt     # auf dem neuen Stand
python tools/diff-umbenennung.py tmp/alt.txt tmp/neu.txt
```

Eine Liste ist die Ausgabe von `dotnet test --list-tests`, wie sie ist (es zählen die um vier Leerzeichen eingerückten Zeilen), oder eine Datei mit einem Namen je Zeile; UTF-8 und UTF-16 (`>` in PowerShell 5.1) gehen. Als umbenannt gilt ein Paar, wenn Methode und Argumente gleich sind und nur Klasse oder Namensraum wechseln, oder wenn Klasse und Argumente gleich sind und die meisten Wörter des Methodennamens. Das ist aus den Namen geschlossen, darum stehen beide da. Eine geänderte Datenzeile einer `Theory` erscheint als entfallen und neu. **Exit-Code:** `0` dieselben Tests, `1` Unterschiede, `2` kein Vergleich (Datei fehlt oder enthält keine Testnamen).

Die Liste des alten Stands braucht eine vollständige Kopie davon unter `tmp/`, ohne zweiten Worktree (`core_vergleich.py` hilft hier nicht, es kopiert `tests/` nicht). `design/` bleibt weg, es ist groß und wird dafür nicht gebraucht (Git Bash, aus dem eigenen Arbeitsordner):

```
git fetch origin
mkdir -p tmp/alt
git archive -o tmp/alt.tar origin/main -- . ":(exclude)design"
tar -xf tmp/alt.tar -C tmp/alt
dotnet test tmp/alt/tests/SilverAndAsh.Core.Tests -c Release --list-tests > tmp/alt.txt
dotnet test tests/SilverAndAsh.Core.Tests -c Release --list-tests > tmp/neu.txt
python tools/diff-umbenennung.py tmp/alt.txt tmp/neu.txt
rm -rf tmp/alt tmp/alt.tar
```

Ist `main` seit dem Abzweigen weitergegangen, steht statt `origin/main` der gemeinsame Stand da (`git merge-base origin/main HEAD` nennt ihn).

### Den Bot gegenprüfen

Den Bot kann man genauso gegenprüfen: eine Spielregel im Core (oder eine Stelle im Bot selbst) kaputt machen, den passenden Modus laufen lassen, er muss `FINDING`-Zeilen und Exit-Code `1` liefern. Das erledigt `tools/gegenprobe.sh --bot` (#647) mit demselben Schutz wie bei Tests (Sperre, sauberer Arbeitsordner, bytegleiches Zurücksetzen); das vierte Feld sind die Argumente des Bots:

```
tools/gegenprobe.sh --bot tools/SilverAndAsh.BotRun/BossPortalRuns.cs \
  'PortalSite.Steps(-1.95f, 1.95f, 0.05f)' 'PortalSite.Steps(-1.95f, 1.95f, 0.1f)' 'slam --seeds 1'
```

Das Skript baut `tools/SilverAndAsh.BotRun` (mit dem Core) in Release und startet den Bot. Der Kontrolllauf muss ohne Befund enden, sonst Exit-Code `2`. Mit der Änderung heißt ein Befund „CAUGHT“ (Exit-Code `0`, die ersten zehn `FINDING`-Zeilen), keiner „SURVIVED“ (Exit-Code `1`). Den Exit-Code des Bots selbst nennt die Ausgabe dazu („bot exit code 1“ bei Befunden, Issue #660), weil er sich vom Exit-Code des Skripts unterscheidet. Baut schon der Kontrolllauf des Bots nicht, endet das Skript mit `2`, bevor es etwas ändert. Endet der Bot selbst mit Exit-Code `2` (falscher Aufruf, Werkzeug passt nicht zum Core) oder mit einem anderen Code als 0 oder 1 (etwa `134` nach einem Absturz), endet auch das Skript mit `2` und nennt den echten Code („bot exit code 134“) samt den letzten fünf Zeilen der Bot-Ausgabe; kompiliert die Änderung nicht, mit `3`. Die Argumente werden an Leerzeichen getrennt, Anführungszeichen darin gibt es nicht.

**Kein Zeitlimit für den Bot** (Issue #733): `--timeout` gilt nur für `dotnet test`. Der Bot braucht kein eigenes, denn jede seiner Schleifen über Ticks ist begrenzt (`Play.Ticks(n, …)`, `Play.TicksUntil(max, …)`, `Until` in `KnifeThrows.cs`, die `for`-Schleifen mit fester Obergrenze etwa in `BossPortalRuns.cs`, `ArenaDoors.cs`, `BossRun.cs`, `HangingEnemies.cs`, `HuntMode.cs`, `FurnishedMode.cs` und `WaitingSides.cs`, und die `while (true)` in `FightMode.cs` und `RoomFights.cs` enden spätestens an ihrem `TickLimit`); eine Änderung, nach der eine Tür nie sperrt oder ein Gegner nie stirbt, wird so ein Befund und kein Hänger. Hängen kann er nur, wenn die Änderung einen einzelnen Tick im Core endlos laufen lässt – eine solche Stelle prüft man mit Tests, deren Zeitlimit sie fängt. Ein festes Limit müsste außerdem je Modus und Seed-Zahl anders sein (`boss` etwa 5 s, `all` etwa 6 min, `stuck` mit 40 Seeds etwa 6 min). Hängt ein Bot-Lauf doch, mit Strg+C abbrechen (wie oben unter Punkt 9: ein `kill -TERM` nur an das Skript wirkt erst, wenn der Bot endet).

**Nach jeder Änderung neu bauen**, bevor man mit `--no-build` startet – auch nach dem Zurücksetzen und nach einem fehlgeschlagenen Build (etwa einer Probe, die nicht kompiliert). Sonst läuft die alte DLL und meldet fälschlich Exit-Code `0`.

Belegte Proben für #647, jeweils mit `--bot`, alle gefangen (Exit-Code `0`). Die Suchtexte kommen in ihrer Datei genau einmal vor und lassen sich so übernehmen:

| Datei, was | `<suchen>` → `<ersetzen>` | Bot | Befunde |
|---|---|---|---|
| `tools/SilverAndAsh.BotRun/BossPortalRuns.cs`, Raster stehend halb so fein | `PortalSite.Steps(-1.95f, 1.95f, 0.05f)` → `PortalSite.Steps(-1.95f, 1.95f, 0.1f)` | `slam --seeds 1` | Untergrenze: Spieler 11, Ghul 10, Fledermaus 11, Gorm 3 je Seite |
| `BossPortalRuns.cs`, Raster mit Schwung halb so fein | `PortalSite.Steps(-1.9f, 1.9f, 0.1f)` → `PortalSite.Steps(-1.9f, 1.9f, 0.2f)` | `slam --seeds 1` | Untergrenze: Spieler, Ghul und Fledermaus je 9 je Seite |
| `BossPortalRuns.cs`, Schläge halb so fein | `PortalSite.Steps(-2.6f, 2.6f, 0.4f)` → `PortalSite.Steps(-2.6f, 2.6f, 0.8f)` | `bat --seeds 1` | Untergrenze: 21 und 15 statt 27 |
| `BossPortalRuns.cs`, stehender Körper 2 m vor seinem Platz | `var at = body.Place(play.World.Level, site.At(across, along));` → `var at = body.Place(play.World.Level, site.At(across, along - 2f));` | `slam --seeds 1` | „not in the doorway at the slam“ |
| `BossPortalRuns.cs`, Körper mit Schwung 20 Ticks zu spät losgelassen | `var hold = shut - (inDoorway ?? shut);` → `var hold = shut - (inDoorway ?? shut) + 20;` | `slam --seeds 1` | „not in the doorway at the slam“ |
| `src/SilverAndAsh.Core/Gameplay/GameWorld.Rooms.cs`, die Tür schiebt 1 cm zu weit | `const float Gap = ThresholdGap;` → `const float Gap = ThresholdGap * 2f;` | `slam --seeds 1` | „not in the doorway at the slam“ |
| `tools/SilverAndAsh.BotRun/Play.cs`, Messhöhen doppelt so weit | `block.Top - block.Bottom) * 0.8f;` → `block.Top - block.Bottom) * 1.6f;` | `slam --seeds 1` | „the stone check misses the block 5.300..5.450“ (Deckplatte) |
| `Play.cs`, Messhöhen ohne 1 cm Abstand zu den Füßen | `var y = body.Position.Y + PortalStoneInset + up;` → `var y = body.Position.Y + up;` | `bat --seeds 1` | 4 × „dead bat in the stone“ auf der Deckplatte |

Belegte Proben für #688, jeweils `--bot` mit `slam --seeds 1`:

| Datei, was | `<suchen>` → `<ersetzen>` | Ergebnis |
|---|---|---|
| `assets/balance.json`, nur der aufgeladene Rückstoß gesenkt | `"chargedKnockback": 6,` → `"chargedKnockback": 0.5,` | Exit `2`, „bot exit code 3“ mit der Warnung „'club.knockback' is above 'club.chargedKnockback'“ (vorher SURVIVED) |
| `assets/balance.json`, beide Rückstöße gesenkt (`--regex`) | `"knockback": 1\.5,([^\n]*\n\s*)"chargedKnockback": 6,` → `"knockback": 0.5,${1}"chargedKnockback": 0.5,` | gefangen: Untergrenze bei Ghul und Fledermaus, „not carried“ beim Ghul 14 und bei der Fledermaus 13 statt 0 je Seite |
| `BossPortalRuns.cs`, der Filter „nicht getragen“ schluckt ±0,9 m | `carried = running.Carried(probeEnemy);` → `carried = running.Carried(probeEnemy) && MathF.Abs(across) is < 0.85f or > 0.95f;` | gefangen: Spieler, Ghul und Fledermaus je 1 statt 0 je Seite |
| `BossPortalRuns.cs`, Fledermaus immer „getragen“ | `"bat", report), KnockIn, IsKnocked, KnockTicks)` → `"bat", report), KnockIn, _ => true, KnockTicks)` | gefangen: „still carried 66 ticks after it was let go, its knock lasts 15“ |

Den Abstand selbst (`GameWorld.ThresholdGap`) liest der Bot aus dem Core: Wird er absichtlich geändert, bleibt der Bot still; nur eine Tür, die anders schiebt als dieser Wert sagt, ist ein Befund.

Dazu ohne `--bot`: `BodySizes.Bat.StepHeight` von unendlich auf `0.4f` macht 4 von 137 Tests mit Filter `Bat` rot (`BossPortalNeighbourTests`).

Belegte Proben für `slam` (#629), jeweils `slam --seeds 1`:

| Änderung in `src/SilverAndAsh.Core/Gameplay/GameWorld.Rooms.cs` | Ergebnis |
|---|---|
| In `PushedAcross`: `return portal.PushedAcross(across, radius);` → `_ = portal;` (das Portal wird nicht beachtet) | Exit `1`, 2 Befunde „player in the stone of the boss portal“ |
| In `PushOutOf`, Zweig der Gegner: `enemy.PlaceAt(PushedInto(…, enemy.Body.Radius));` → `enemy.PlaceAt(PushedInto(…, enemy.Body.Radius) + new Vector3(0.6f, 0f, 0.6f));` | Exit `1`, „in the stone of the boss portal“: Gorm 7, Ghul 13, Fledermaus 15; dazu Ghule und Fledermäuse in der sperrenden Tür |

Überlebt die Probe, zuerst das Raster prüfen: Ein Fehler, der nur an einer schmalen Stelle auftritt (etwa am Rand eines Bogens, #629), fängt der Bot nur, wenn sein Raster bis dorthin reicht. `slam` geht deshalb quer zum Durchgang alle 5 cm und nimmt die erste freie Tiefe, statt feste Punkte abzulaufen. Dass das Raster fein genug bleibt, sichern die Untergrenzen (siehe *Übersprungene Plätze*).

## Alt gegen neu vergleichen (`tools/core_vergleich.py`)

Die Frage „Verhält sich das Spiel ohne die neue Funktion genauso wie vorher?“ beantwortet ein Aufruf aus dem eigenen Arbeitsordner (Issue #1496):

```
git fetch origin
python tools/core_vergleich.py
```

Er vergleicht `origin/main` (*alt*) mit dem **Arbeitsstand** (*neu*: alles, was gerade auf der Platte liegt, auch Nicht-Committetes). Beide Stände werden als Kopie unter `tmp/vergleich/` gebaut, also ohne zweiten Worktree, ohne die `bin`-Ordner des Repositorys anzufassen und ohne etwas nach `C:` zu schreiben (`TEMP` zeigt während des Laufs in den Arbeitsordner).

**Das Werkzeug holt selbst nichts:** `origin/main` ist der Stand vom letzten `git fetch`, auch von dem einer anderen Sitzung im selben Repository. Hat er Commits, die der Arbeitsstand nicht hat, sagt das Werkzeug das gleich zu Beginn; dann ist `--alt merge-base` richtig.

Auf einem Rechner mit vielen Sitzungen gehört der Aufruf wie jeder schwere Lauf in die Warteschlange: `python -X utf8 <Pfad>/schwerlauf.py -- python -X utf8 tools/core_vergleich.py …`.

**Ergebnis:**

```
gleich: 837 Laeufe (Modus x Seed: fight 1, prints 200, boss 6, death 6, furnished 600, hunt 24)
```

```
UNTERSCHIED in 1 von 28 Auftraegen; verglichen: 837 Laeufe (...)
  fight seed 1, Zeile 1 (3 Zeilen verschieden):
    alt: seed 1 Pistol: LOST after ...
    neu: seed 1 Pistol: WON after ...
Einzelheiten: ...\tmp\vergleich\bericht.txt
```

| Exit-Code | Bedeutung |
|---|---|
| `0` | gleich |
| `1` | Unterschied, mit den abweichenden Zeilen |
| `2` | keine Aussage: nicht baubar, Bot endet mit einem anderen Code als 0 oder 1 oder ohne `SUMMARY`, Ausnahme aus dem Spiel in einem Lauf, Zeitgrenze, Abbruch, falscher Aufruf |

Die Einzelheiten stehen in `tmp/vergleich/bericht.txt` (höchstens 200 KB, je Aufruf neu). Fängt der Bot eine Ausnahme aus dem Spiel („`… threw …Exception`“), ist das nie „gleich“, auch wenn beide Stände dieselbe werfen: Der Rest des Szenarios ist dann nicht gespielt worden.

**Abbruch:** Der Arbeitsordner wird am Ende entfernt, auch nach einem Fehler oder Strg+C. Der Vergleich läuft in einem eigenen Prozess unter einem Aufpasser. Wird der Vergleich hart beendet (Task-Manager, `taskkill`, `Stop-Process`), meldet der Aufpasser `2` statt des Codes, den der Beender setzt (oft `1`). Wird der Aufpasser selbst hart beendet, enden alle Prozesse darunter mit, aber seinen Exit-Code bestimmt dann allein der Beender; es fehlt die Zeile `gleich:` oder `UNTERSCHIED`. In beiden Fällen bleibt der Arbeitsordner liegen, und der nächste Aufruf entfernt ihn. Gelöscht wird nur, was das Werkzeug an seiner Sperrdatei `lauf-*.lock` als eigenen Ordner erkennt.

| Option | Wirkung |
|---|---|
| `--alt <commit>` | Vergleichsstand, Standard `origin/main`. `--alt merge-base` nimmt den gemeinsamen Stand mit `origin/main`: richtig, wenn `main` seit dem Abzweigen weitergegangen ist (das Werkzeug weist darauf hin). |
| `--neu <commit>` | Statt des Arbeitsstands ein Commit, ohne Checkout. Einen PR prüfen: `git fetch origin pull/<nr>/head`, dann `--neu FETCH_HEAD --alt merge-base`. |
| `--modi a,b` / `--modi alle` | Bot-Modi. Standard: `fight,prints,boss,death,furnished,hunt`, `fight` dabei nur mit Seed 1. `alle` nimmt jeden Modus des Bots, auch `fight`. Kennt der Bot eines Stands einen davon nicht, endet der Aufruf vor dem Bauen mit `2`. |
| `--seeds 1..20` | Seeds für alle gewählten Modi; sonst hat jeder Modus seine eigenen (Tabelle unten). |
| `--waffe whip` | Nur diese Waffe im Modus `fight`; ohne `fight` in `--modi` ein falscher Aufruf. |
| `-- <Schalter>` | Was hinter `--` steht, bekommt der Bot beider Stände, z. B. `--modi furnished -- --walk 12` oder `--modi fight -- --room all`. Der Bot lehnt Schalter ab, die nicht zum Modus passen (Exit-Code `2`). Pfade darin (etwa `--hall <datei>`) gelten vom Ordner des jeweiligen Stands aus; für eine Datei unter `tmp/` den absoluten Pfad angeben. |
| `--setze name=wert` | Ändert einen Wert der `balance.json` **nur in der Kopie des neuen Stands**, mehrfach möglich. So fragt man „gleich wie vorher, wenn der neue Wert auf 0 steht?“, ohne eine Datei anzufassen. Ob der Vergleich eine Änderung überhaupt bemerkt, zeigt `--modi fight --seeds 1 --setze ghoul.speed=4` (Ghul langsamer als die heutigen 5): `UNTERSCHIED`. |
| `--bot alt` / `--bot neu` | Beide Stände mit demselben Bot spielen. Standard: jeder mit seinem eigenen; ändert der PR den Bot, weist das Werkzeug darauf hin. |
| `--prozesse 2` | Läufe nebeneinander (Standard 2). Gebaut wird immer mit `-m:2`. |
| `--zeitlimit 900` | Sekunden je Lauf. |
| `--repo <ordner>` | Der Arbeitsstand eines anderen Ordners. Die Arbeitsdateien bleiben trotzdem unter `tmp/` des Ordners, aus dem der Aufruf kommt. |

**Was „gleich“ heißt:** Die **Ausgaben des Bots** sind gleich, nicht mehr. Er spielt jede Ebene immer gleich; was er nie erreicht, ist damit nicht belegt. Und auch was er erreicht, fällt nur auf, wenn es sich in der Ausgabe zeigt: Manche Modi geben Gemessenes aus, andere nur, wie oft etwas geschah.

Gemessen am 02.01.2027 mit `--modi alle` (`fight` nur Seed 1, sonst die Seeds der Tabelle unten), je einmal mit dem Ghul 0,2 % (`--setze ghoul.speed=4.99`) und 20 % (`ghoul.speed=4`) langsamer als die heutigen 5:

| Modus | Die Ausgabe enthält | 0,2 % | 20 % |
|---|---|---|---|
| `fight` | je Lauf Ticks, Schaden, Angriffe, Gorm-Zeiten | bemerkt | bemerkt |
| `run` | Zeit auf 0,1 s, Silber, Erfahrung, Schaden | bemerkt | bemerkt |
| `stuck` | längste Pausen in Ticks, Befunde mit Position | bemerkt | bemerkt |
| `knives` | Zähler mit großen Zahlen (Abpraller, Treffer) | bemerkt | bemerkt |
| `gorm` | Zeiten auf 0,1 s, Anteile in ganzen Prozent; nur der Kampf gegen Gorm | kein Ghul | kein Ghul |
| `hunt`, `arena`, `furnished`, `boss`, `death` | nur Zähler: Treffer am Spieler, Tür zu, Boss erreicht, Weg gefunden | **gleich** | **gleich** |
| `slam` | nur Zähler: wer beim Zuschlagen der Bosstür wo stand | **gleich** | **gleich** |
| `bat` | nur Zähler zur Fledermaus am Bossportal | kein Ghul | kein Ghul |
| `prints`, `seeds` | Fingerabdrücke von Ebene und Beute, Generator-Versuche; kein Spielablauf | **gleich** | **gleich** |

`hunt`, `arena`, `furnished`, `boss`, `death`, `slam` und `bat` bemerken eine Änderung nur, wenn sie kippt, ob oder wie oft etwas geschieht. `prints` und `seeds` sind bei Ebene und Beute genau (Fingerabdruck), sehen vom Spielablauf aber nichts. Bei Gorm ebenso: `--setze gorm.maxHealth=5400` fällt in `gorm` auf, in `boss` nicht. Läuft keiner der ersten fünf (`fight`, `run`, `stuck`, `knives`, `gorm`), sagt das Werkzeug das unter `gleich:`. `gorm` rundet; wenige Ticks Unterschied können dort verschwinden. Der Standard-Aufruf misst fein nur mit `fight` Seed 1: Wer etwas ändert, das dort nicht vorkommt, oder `fight` weglässt, nimmt `run` oder `stuck` dazu oder stellt eigene Fragen (`--frage`).

### Laufzeit je Modus

Gemessen am 01.01.2027 mit `--modi alle` bei 100 % CPU-Last (gleiche Stände, `--prozesse 2`), Wandzeit je Modus (etwa die Summe der Prozesszeiten beider Stände, geteilt durch 2). Auf einem freien Rechner deutlich weniger (nicht gemessen).

| Modus | Seeds | Sekunden | im Standard |
|---|---|---|---|
| `fight` | 1..6 | 1461 | nur Seed 1 |
| `prints` | 1..200 | 84 | ja |
| `boss` | 1..6 | 12 | ja |
| `death` | 1..6 | 41 | ja |
| `furnished` | 1..600 | 45 | ja |
| `hunt` | 1..24 | 79 | ja |
| `run` | 1..2 | 80 | |
| `knives` | 1..6 | 183 | |
| `arena` | 1..6 | 190 | |
| `slam` | 1..6 | 140 | |
| `bat` | 1..6 | 40 | |
| `stuck` | 1..6 | 265 | |
| `gorm` | 1 | 37 | |
| `seeds` | 1..200 | 23 | |

Der Standard-Aufruf (`fight` Seed 1, `prints`, `boss`, `death`, `furnished`, `hunt`) brauchte unter derselben Last 463 s Laufen. Dazu kommt das Bauen beider Stände (69 s). `--modi alle` brauchte 44 Minuten Laufen (noch ohne `gorm`). Wer etwas an Wurfmessern, Arenatüren, Bosstür, Fledermaus oder hängenden Gegnern ändert, nennt den passenden Modus in `--modi`.

### Eigene Fragen an beide `Core.dll` (`--frage`)

Für Fragen, die der Bot nicht stellt (Lauf, Strahl, Sicht, Wegfindung …), schreibt man ein kleines C#-Programm. Das Werkzeug baut es zweimal, gegen die alte und die neue `Core.dll`, lässt beide laufen und vergleicht die Ausgabe Zeile für Zeile:

```
python tools/core_vergleich.py --frage tools/core_vergleich_beispiel.cs -- 1 50
```

Was hinter `--` steht, bekommt das Programm als Argumente. Vorlage mit den Regeln (Arbeitsverzeichnis ist der jeweilige Stand, keine Zeiten ausgeben, bei Millionen Fragen Prüfsummen je Seed): `tools/core_vergleich_beispiel.cs`. `--frage` nimmt auch einen Ordner mit mehreren `.cs`-Dateien. Das Programm darf auch lesen, was `Core` für sich behält (`internal`). Eigene Programme liegen unter `tmp/`; was wiederkehrt, kommt nach `tools/`. Fragt das Programm etwas, das es nur in einem der beiden Stände gibt, scheitert dessen Bau (Exit-Code `2`).

**Prüfung des Werkzeugs:** `python tools/core_vergleich.tests.py` (läuft nicht in der CI; wer das Werkzeug oder die Bot-Modi ändert, führt sie selbst aus).
