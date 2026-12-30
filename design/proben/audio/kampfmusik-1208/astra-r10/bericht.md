# Zwei Kampfstücke · #1208 · Runde 10

**Meine Wahl ist A.** Der Wechsel aus kurzen Doppelschlägen, nachziehendem Bass und den Lücken vor dem Tomwirbel vermittelt mir beim Einstieg schneller Gefahr. B führt weicher zurück in die Katakomben. Den deutlichsten Unterschied hört man ab 32 s der einzelnen Schleifen. A dünnt die Zupfer aus, B gibt den Toms zwölf Sekunden lang die Führung.

## Vorbilder und Bau

- A übernimmt aus der Jagd die dreistimmige, zeitlich versetzte Fläche (choir_raw), Kick und geschlossene Hat aus r31, den gedämpften arp38 und die Bauart des kurzen Obertonbasses. Die dunkle Aschestimme der Jagd erhält ein anschwellendes Resonanzfilter nach der Pumpe aus r39. Der Akzent öffnet sich pro Note. Die Tomwirbel folgen der Funktion der Jagd-Fills und nutzen die Fellklänge des Hub. Wie bei der Jagd laufen 22,05-kHz-Mischung, Hochpass, sieben Reflexionen und Tiefpass ohne ps1_loop, hier mit 44,1 kHz Ausgabe.
- B verwendet die acht verstimmten Stimmen aus r18-b, den kurzen 235-Hz-Hann-Tick aus r15/17, kick3, tom3, die gefilterte Hat und den Subbass des Hub-Kits. Der Tomabschnitt stammt als Idee aus r26-4. Die Fläche verwendet den Chorklang der Nachtstücke. Wie in bauen_par7 durchläuft die Summe aus Fläche, Schlagwerk und Bass ps1_loop. Der Motivchor wird anschließend zugemischt. Für B habe ich den Raum vereinfacht und die kurzen Reflexionen der Jagd auch für den Hub-Satz verwendet. Die getrennten Hallwege und die vollständige Dynamikbearbeitung aus r14 sind nicht nachgebaut.
- Eigene Akkordfolgen, Rhythmen, Bassbewegungen und Motive in vier achttaktigen Abschnitten. Keine zusätzliche Klangrolle, keine Ausschnitte in den Kompositionen. Die fertige Katakombenaufnahme erscheint nur in den Hörproben. Kreisförmiger Vorlauf von vier Sekunden für den Raum, umlaufende Stimmen, kurze weiche Schnittfenster an den Taktgrenzen.

## Hören

Ich konnte intern hören. Die Vorbilder liefen vollständig in Abschnitten mit 8 kHz mono. Die Vergleiche, Ausstiege und Effektproben habe ich mit 16 kHz mono gehört. Hohe Frequenzen und Stereobreite lassen sich damit nur eingeschränkt bzw. gar nicht beurteilen. In beiden Runden pro Fassung je zehn Sekunden Jagd ab 6 s, Hub ab 24 s, neue Schleife ab 0 s, Spiel-Boss ab 37 s und Katakomben ab 10 s, auf −23 LUFS je Ausschnitt gebracht.

**Runde 9.** A klang neben der Jagd vertraut, der Bass brachte aber wenig zusätzlichen Druck. Bei B rückte der Chor vor die tiefen Schläge und machte den Einsatz weicher als gewollt. Deshalb habe ich A zusätzliche Doppelschläge und eine bewegte Filterkurve gegeben, B kürzere, akkordbezogene Rufe und kräftigere Tomantworten.

**Runde 10.** A wirkt auf mich im Direktvergleich drängender als die Jagd, ohne Gorms lange Basswelle zu übernehmen. B klingt für mich nach dem Hub, mit mehr Bewegung in den Fellen, erreicht den Druck der Jagd aber vor allem im Tomabschnitt. Bei A tritt die erste Stufe des Auslaufs deutlicher hervor, bei B gehen die letzten Stimmen fast unmerklich in die Katakomben über.

## Messungen

Ogg Vorbis, Stereo, 44 100 Hz, 120 BPM, e-Moll, 4/4. Je 32 Takte mit 2 822 400 Frames und drei Auslauftakte mit 264 600 Frames. Die Naht ist die größte absolute Differenz zweier benachbarter Abtastwerte über den Dateischnitt, gemessen nach Dekodierung. Die Klangfarbenwerte dienen dem Vergleich.

| Runde und Stück | s | Hz | über 2 kHz (dB) | LUFS | Spitze dBFS | Naht dBFS |
|---|---:|---:|---:|---:|---:|---:|
| 9 A | 64 | 684 | −32,1 | −23,2 | −10,4 | −70,91 |
| 9 B | 64 | 516 | −35,1 | −23,2 | −10,5 | −69,40 |
| 10 A | 64 | 655 | −32,7 | −23,2 | −10,7 | −71,86 |
| 10 B | 64 | 567 | −35,6 | −23,2 | −8,4 | −64,33 |
| A Auslauf | 6 | 218 | −36,7 | −30,2 | −16,2 | – |
| B Auslauf | 6 | 246 | −38,7 | −28,0 | −12,6 | – |
| A Hörprobe | 54,23 | – | – | −30,4 | −17,6 | – |
| B Hörprobe | 54,23 | – | – | −30,3 | −16,5 | – |

Beide Ausläufe behalten die Verstärkung der Schleife. Letzte 50 ms A −73,5 und B −70,6 dBFS Spitze. Alle 32 Wechsel je Fassung gemessen, größter Sprung A −63,74 und B −60,05 dBFS. Nach Takt 4, 11, 15, 23, 31 und 32 und über die Schleifennaht habe ich zusätzlich gehört. Mir fielen keine Knackser oder störenden Tonsprünge auf. Die Auflösung nach e-Moll ist teils deutlich.

Die Hörproben verwenden −7,1 dB Spielabsenkung. Entdeckung bei 8 s, eine Sekunde Kreuzblende ab 8,23 s. Ab 38,23 s entfällt das Schlagwerk, ab 40,23 s der Bass. Gleichzeitig beginnen die Katakomben mit vier Sekunden Einblendung. Ab 42,23 s bleiben Fläche und Raum, ab 44,23 s zehn Sekunden Katakomben allein.

In separaten Testmischungen hörte ich Ghul und Fledermaus beim Ausholen, Pistole und Axttreffer über beiden Stücken deutlich (Effektdateien je −12 dB). Keine Prüfung im laufenden Spiel mit Entfernung und mehreren Gegnern.

## Neubau

Vom Repository aus je ein Aufruf mit Python 3.12 und ffmpeg.

```
python -B design/proben/audio/kampfmusik-1208/astra-r10/a/bauen.py
python -B design/proben/audio/kampfmusik-1208/astra-r10/b/bauen.py
```

Gemeinsame Quellen sind partitur.py und farben.py im Rundenordner, tools/audio und die lokale Kopie messung.py von klangfarbe.py. farben.py enthält die benötigten Synthesefunktionen aus den Vorlagen. Der Cache tmp/astra-zehn-neubau wird bei Bedarf neu aufgebaut. Die Vorbilder werden zum Bauen nicht benötigt.

Beide Aufrufe wurden mit zunächst leerem Cache geprüft. Alle sechs dekodierten Tonspuren stimmten laut ffmpeg-Prüfsummen mit der gehörten Fassung überein.
