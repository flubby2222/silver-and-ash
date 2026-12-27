# Props zerbrochen (#1418): Probestück, angenommen

Urteil des Menschen (23.12.2026, nach Ansicht von `blaetter/r2_uebersicht.png` und `blaetter/r2_paare_2m.png`): „Die Zerbrochenen Gegenstände sind abgenommen.“ Das gilt für alle sieben.

Angenommen ist der Stand nach Runde 2: Fass, Tisch und Eimer aus `modell/`, Kürbis, Kistenstapel, Stuhl und Urne aus `modell_r2/`. Die vier abgelösten Modelle und die Blätter der Runde 1 liegen nur auf dem Arbeits-Branch `chore/props-zerbrochen-probe-1418`; die Skripte bauen die Modelle neu.

Sieben zerbrochene Zustände zu den angenommenen Props aus #1399; der Kerzenständer bleibt heil. Alles außerhalb des Spiels. **Alle Raumbilder sind ein Nachbau in Blender** (Katakomben-Texturen, 854 × 480, ohne Filterung, Nebel, 15-Bit-Punktmuster) und kein Spielbild.

## Kurzauftrag

1. Was: die Reste von Fass, Kürbis, Kistenstapel, Tisch, Stuhl, Eimer und Urne nach einem Schlag oder Schuss.
2. Wo: an derselben Stelle wie das heile Stück, in seiner Grundfläche.
3. Wer: dieselben Stücke; zerschlagen von einem Jäger (vorläufig nicht von Gegnern).
4. Alter: alt wie vorher; nur die Bruchkanten sind frisch und heller.
5. Stimmung: verwüstet und verlassen, der Weg ist frei, die Form bleibt erkennbar (was war das).
6. Dazu (nur gedacht, nicht gebaut): Teile fliegen und bleiben liegen, Staub, Holzkrachen oder Tonklirren.

## Aufbau

- Ein gemeinsames Muster: **hinten steht ein gezackter Rest, vorn ist offen** (Fass, Eimer, Urne). So bleibt der Umriss lesbar, ohne dass etwas im Weg steht.
- Holz bricht in Fasern (gezackte Enden, helle Splitterkante), Ton in Scherben mit heller Bruchkante, der Kürbis in Schale, drei Keile und Deckelkappe.
- Urne und Kürbis haben neu geschnittene Netze, die übrigen sind aus Teilen des heilen Aufbaus neu gelegt.
- Die Teile fallen im Skript: senkrecht bis zur ersten Berührung, dann so lange kippen, wie der Schwerpunkt sinkt. Reihenfolge zählt, was zuerst liegt, trägt das Spätere.
- Knoten und Drehpunkte heißen und liegen wie beim heilen Stück (P10).
- `tools/models/prop_bausteine.py` hat dafür einen Malraum bekommen (`f["mal"]`): Bewegte Teile behalten die Maserung des heilen Stücks. Die heilen Props bauen damit weiter bitgleich.

## Zahlen (Runde 1)

| Stück | Maße B × H × T (m) | heil H | Dreiecke (heil) | Textur | Farben |
|---|---|---|---|---|---|
| Fass | 0,67 × 0,60 × 0,63 | 0,96 | 1060 (576) | 256 × 128 | 16 |
| Kürbis | 0,52 × 0,40 × 0,55 | 0,51 | 696 (304) | 128 × 128 | 20 |
| Kistenstapel | 1,36 × 0,62 × 0,70 | 1,16 | 1304 (1000) | 256 × 128 | 18 |
| Tisch | 1,50 × 0,56 × 0,77 | 1,02 | 916 (604) | 256 × 128 | 31 |
| Stuhl | 0,48 × 0,40 × 0,53 | 1,18 | 296 (264) | 64 × 64 | 14 |
| Eimer | 0,41 × 0,29 × 0,37 | 0,44 | 1090 (378) | 128 × 64 | 17 |
| Urne | 0,39 × 0,28 × 0,36 | 0,65 | 560 (372) | 128 × 64 | 12 |

Die Dreiecke liegen über dem Richtwert für Requisiten (100 bis 400, seit 2026-12-10 kein hartes Maß). Splitter beim Fallen kämen im Spiel dazu.

## Eigenes Urteil zu Runde 1

- Gut: Fass, Eimer, Tisch, Kürbis (aus der Nähe und aus 2 m).
- Schwächstes Stück: der Stuhl. Nur Giebel und Kreuz sagen, was es war; aus 2 m ein kleiner Haufen Leisten.
- Die Urne verliert ihr Schmuckband fast ganz und liest sich aus 2 m als Stachelbüschel.
- Der Kistenstapel ist unruhig; weniger, dafür größere Bretter wären der nächste Versuch.
- Kürbis: Die Bruchkante ist gedämpft, wirkt im Raum aber noch blass; die Palette hat kein helles Orange.
- Aus 10 m trägt nur die Höhe (heil hoch, zerbrochen flach); Eimer und Urne sind dort, heil wie kaputt, kaum zu sehen.

## Runde 2 (Auftrag der Leitung, vor dem ersten Urteil des Menschen)

Fass, Tisch und Eimer unverändert. Die Modelle der Runde 2 liegen in `modell_r2/`, die Blätter heißen `blaetter/r2_*.png`; Runde 1 bleibt vollständig erhalten.

| Stück | Änderung | Maße B × H × T (m) | Dreiecke R1 → R2 |
|---|---|---|---|
| Kürbis | Bruchkante in Fruchtfleisch (Akzent Stufe 5), Kerne nicht mehr fast weiß | 0,52 × 0,40 × 0,55 | 696 → 696 |
| Kistenstapel | eine eingedrückte Kiste mit Loch, dazu wenige Bretter, Leisten und das Seil | 1,30 × 0,73 × 0,70 | 1304 → 680 |
| Stuhl | Lehne und Sitz ganz, als ein Stück nach vorn eingesackt; Beine gebrochen | 0,48 × 1,03 × 0,52 | 296 → 320 |
| Urne | Fuß und großer Bauch mit Fries und Henkel, drei gewölbte Scherben, Deckel | 0,40 × 0,56 × 0,36 | 560 → 704 |

Eigenes Urteil: In allen vier Stücken ist Runde 2 besser als Runde 1 und meine Empfehlung, weil aus 2 m wieder zu sehen ist, was es war. Schwächen:

- Stuhl: Die Neigung nach vorn sieht man von vorn kaum; aus 10 m steht fast ein heiler, niedrigerer Stuhl. Liegen kann er in der Grundfläche von 0,48 × 0,53 m nicht.
- Urne: liest sich eher als gesprungener Krug; die Scherben sind klein und liegen halb unter dem Bauch.
- Kistenstapel: Das Eindrücken ist schwach, die Kiste wirkt stellenweise wie ein offener Rahmen; die beiden anderen Kisten gehen fast unter.
- Kürbis: ohne weißen Saum hat der Bruch aus 2 m weniger Kontrast und trägt vor allem über den Umriss.

## Offene Deutung

„Ragt nicht aus der Zone“ ist streng ausgelegt: Die Trümmer bleiben in der Grundfläche des heilen Stücks. Sollen Scherben weiter fliegen dürfen, ist das eine Entscheidung über die Kollision.

## Nachbauen und prüfen

    blender --background --python zerbrochen.py                      # modell/, alle sieben der Runde 1
    blender --background --python zerbrochen.py -- --runde 2         # modell_r2/, die vier geänderten
    blender --background --python bilder_zerbrochen.py -- --runde 2  # blaetter/r2_*.png
    blender --background --python ../../../../tools/models/truemmer_pruefen.py -- --heil ../props-paket1-1399/modell --kaputt modell_r2 --gegenprobe

Der erste Befehl legt in `modell/` auch die vier abgelösten Modelle der Runde 1 an (nicht einchecken); die Blätter brauchen sie für die Vergleichsspalte. Mit `-- --nur fass,eimer,tisch` entstehen nur die drei angenommenen. Für diese drei läuft `truemmer_pruefen.py` mit `--kaputt modell`.

`truemmer_pruefen.py` misst je Stück: kein Punkt außerhalb der Hülle des heilen Stücks, keiner unter dem Boden, jedes Teil liegt auf oder berührt ein aufliegendes. Die Gegenprobe hebt, schiebt und versenkt im Speicher je ein Teil und verlangt, dass die passende Prüfung anschlägt. Anlehnen an die Seite eines Teils zählt als Berührung.

## Bruchbewegung, Splitter, Klang (Notiz für später, nicht gebaut)

- Bewegung: 8 bis 12 Ticks vom heilen zum zerbrochenen Modell, dazwischen 4 bis 8 einfache Splitter mit Schwerkraft, die liegen bleiben oder verschwinden; kein Zwischenmodell nötig.
- Holz: kurzes Krachen (Fass dumpf und hohl, Stuhl und Tisch trocken), etwas Staub. Ton: helles Klirren, Scherben rieseln nach. Kürbis: weiches, nasses Platzen.
- Silber liegt selten obenauf in der offenen Vorderseite.

## Was nicht geprüft ist

- Nichts davon lief im Spiel: weder Licht und Nebel dort noch Kollision oder der Wechsel der Modelle.
- Durchdringungen zwischen den Trümmern sind nicht gemessen (in einem Haufen liegen Teile bewusst ineinander).

## Runde 3: gekürzt (2026-12-26, Issue #1443)

Urteil des Menschen auf die Tabelle der Dreieckszahlen: „Kürzen“. Aufruf mit `--runde 3`, Ziel ist `assets/models/`. 

| Stück | vorher | jetzt | gespart an |
|---|---:|---:|---|
| Eimer | 1090 | 600 | stehender Rest als eine Schale, Reifen als Blechband |
| Fass | 1060 | 576 | wie Eimer |
| Tisch | 916 | 592 | glatte Bretter-Enden ungeteilt, Geschirr wie beim heilen Tisch |
| Urne | 704 | 584 | Bauch innen zwei statt fünf Reihen |
| Kürbis | 696 | 576 | Schale innen eine schräge Fläche |
| Kistenstapel | 680 | 596 | glatte Bretter-Enden ungeteilt, drei Latten der großen Kiste fehlen |
| Stuhl | 320 | 308 | nicht zu groß, nur deutlicher kaputt |

- **Form geändert:** Beim Stuhl ist der rechte Holm auf halber Höhe abgebrochen und der Giebel hängt schräg; der großen Kiste fehlt die obere Vorderkante mit dem rechten Pfosten.
- **Falle:** Das Spiel sucht Trümmer nach Dreieckszahl und Lage (`Rendering/Breaking/PropBreak.*.cs`). Lag der Keil des Tischs auf einem Brett statt am Boden, brach das Spiel mit einer Ausnahme ab. Nach jeder Änderung die Szenen `props-…-broken` fotografieren.
- **Falle:** `holz()` malt Fugen je Teilfläche. Wird eine Fläche nicht mehr geteilt, verschwindet die Maserung; `v_teile` an der Fläche hält sie fest.
