# Tod des Ghuls, dritter Anlauf (#1264)

## Was an Astras Fassung nicht überzeugt

Beide Arme und beide Beine tun dasselbe, der Körper bleibt spiegelgleich: Das liest sich als Verbeugung, nicht als Zusammenbruch.
Rund 20 Ticks geschieht fast nichts, danach gleitet der Körper gleichmäßig nach vorn; kein Teil schlägt auf.
Am Ende liegt er nicht: Bauch und Becken hängen als Brücke über dem Boden, getragen von Stirn, Händen und Knien.
Von vorn ist das fast dieselbe Silhouette wie im Lauern, er sieht kauernd aus, nicht tot.
Der Anfang ist die alte Ruhehaltung; Kriechen und Ausholen führen nicht hinein.

## Kurzauftrag

1. Was: Der Ghul stirbt am Treffer und liegt danach als Leiche da, bis er nach 2 s verschwindet.
2. Wo: Gruftboden, vom Spieler in 1,5 bis 6 m, meist von vorn und von oben gesehen.
3. Wer: ausgezehrter Kriecher, Körper eines Menschen; der starke Ghul mit 1,3-facher Größe und Buckel.
4. Alter: lange tot, nur die Gier hielt ihn aufrecht. Fällt sie weg, trägt kein Muskel mehr.
5. Stimmung: schwer, kurz, ohne Pose. Erst reißt die Kraft, dann holt der Boden ihn Teil für Teil.
6. Was gehört dazu: der vorhandene Sterbelaut beim Tod; der dumpfe Moment ist das Aufschlagen des Rumpfs. Kein neuer Effekt.

## Der Ansatz

Beide Fassungen beginnen in genau der Haltung, in der der Ghul stirbt, und lassen den Körper ungleich fallen.

- **A, letzter Griff:** Ein Arm gibt nach, der andere greift noch einmal nach vorn. Brust, Hüfte, dann Kopf kommen an. Er liegt flach auf dem Bauch.
- **B, weggeschlagen:** Eine Seite knickt ein, der Körper kippt darüber auf die Flanke, der obere Arm fällt vor die Brust, der Kopf sackt nach.

Der Rumpf folgt einer festen Bahn. Hände und Füße stehen, bis sie loslassen, und liegen, sobald sie ankommen. Für Ellbogen und Knie
sucht `GhoulDeathFall.cs` einmal beim Tod unter allen Wegen den, der die Gelenke am wenigsten quält und nichts durchdringt.

## Runde 2: alle drei Tode

Urteil des Menschen: alle drei kommen ins Spiel.

- **Astra, zusammengesackt:** Bleibt spiegelgleich (Arme und Beine geben zusammen nach, der Kopf hängt), beginnt jetzt aber in der
  Haltung des Treffers, hat keine Pause mehr und liegt am Ende auf Brust und Becken statt als Brücke.
- **A und B** beginnen weicher. In B lässt der obere Arm früh los und fliegt hoch, statt über Hals und Brust zu streifen.
  Der Kopf liegt am Ende auf dem Arm; vorher schwebte er 5 bis 7 cm darüber.
- **Tabelle statt Löser:** Der Löser braucht viele Sekunden je Tod. `ghoul_deaths.bin` hält deshalb fertige Stürze für bis zu 45
  Starthaltungen je Fassung und Ghul. Gespielt wird der ähnlichste Sturz; der Rest des Unterschieds klingt in 12 Ticks aus, und eine
  Hand oder ein Fuß am Boden behält ihren eigenen Platz, bis sie loslässt.

**Offen:** Der Körper bleibt beim Tod stehen, sein Schwung geht nicht in den Fall über. Bei A und Astra (und manchem B) liegt die
Ferse auf, die Fußspitze steht 5 bis 6 cm hoch. In einzelnen Haltungen streift ein Arm im Fall durch den Körper (am Ende nie).

### Wann welcher Tod kommt

1. **Vorläufig Zufall** mit eigenem Zufallsstrom aus dem Seed des Laufs, alle gleich oft, nie dreimal derselbe nacheinander
   (`GhoulDeathChoice.cs`; im Einbau ein Eintrag `DeathLooks` in `SeedStreams`).
2. **Später nach der Lage gewichten**, die Regel gegen die Wiederholung bleibt: stirbt er im Ausholen oder Schlag, eher A (der Griff
   geht weiter); bei schwerem oder seitlichem Treffer eher B; sonst Astra.

## Dateien

- `GhoulDeathPlan.cs`: Zeiten, Bahnen und Ziele der drei Fassungen. Hier wird gestimmt.
- `GhoulDeathFall.cs`: der Löser. `GhoulDeathBody.cs`: Umriss der Körperteile, erzeugt von `koerperdaten.py`.
- `GhoulDeathTable.cs`: die vorberechneten Stürze, Lesen, Schreiben und Abspielen. `GhoulDeathChoice.cs`: welcher Tod kommt.
- `runde2/`: Tabelle, Filme, Phasenblatt und Messung der zweiten Runde.
- `GhoulDeathAstra.cs`: Astras Fassung aus Runde 1 als Bildfolge für den Vergleich, erzeugt von `astra_export.py`.
- `GhoulDeathScenes.cs`: Clip-Szenen. Fassung über `SILVER_GHUL_TOD` = `A`, `B`, `Astra`, `Wahl`, `Astra-Runde-1` oder `heute`.
- `messung/`: misst jeden Tick unabhängig vom Löser; `--gegenprobe` zeigt, dass die Messung anschlägt. Ergebnis: `messung.txt`.
- `clips.sh`, `filme.py`: nehmen die Clips verborgen auf und schneiden Filme und Phasenblatt.
