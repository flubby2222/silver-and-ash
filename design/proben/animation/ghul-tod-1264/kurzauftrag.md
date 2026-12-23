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

## Dateien

- `GhoulDeathPlan.cs`: Zeiten, Bahnen und Ziele beider Fassungen. Hier wird gestimmt.
- `GhoulDeathFall.cs`: der Löser. `GhoulDeathBody.cs`: Umriss der Körperteile, erzeugt von `koerperdaten.py`.
- `GhoulDeathAstra.cs`: Astras Fassung als Bildfolge für den Vergleich, erzeugt von `astra_export.py`.
- `GhoulDeathScenes.cs`: Clip-Szenen. Fassung über `SILVER_GHUL_TOD` = `A`, `B`, `Astra` oder `heute`.
- `messung/`: misst jeden Tick unabhängig vom Löser; `--gegenprobe` zeigt, dass die Messung anschlägt. Ergebnis: `messung.txt`.
- `clips.sh`, `filme.py`: nehmen die Clips verborgen auf und schneiden Filme und Phasenblatt.
