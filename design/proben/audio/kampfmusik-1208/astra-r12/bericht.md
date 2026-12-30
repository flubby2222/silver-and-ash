# Runde 12 · Kampfmusik #1208

**Ich würde A nehmen.** Schon beim zweiten Takt höre ich, wo die nächste Eins landen wird. Die drei Bassanschläge lassen die zusätzlichen Kicks deutlich hervortreten. B hat die für mich schönere Rückkehr in die Katakomben, wirkt aber durch die langen Vokale etwas weniger dringlich.

## Partitur

Sechzehntel ab 0 gezählt. Wie in Runde 10 setzt der Bass nach dem jeweiligen Schlag leicht verzögert ein.

- **A** · Kick 0/2/6/8/11/14 und 0/3/6/8/11, Bass 0/6/11 · Em–Em–C–G–Em–C–Am–Hm · acht Zupfer H–G–E–H–E–G–H–G, Schlusswendung auf Am und Hm.
- **B** · Kick 0/3/6/8/10/14, Bass 0/6/10/14 · Em–Em–C–G · Chor H–E–D / H / G–C–H / G.

Vier Abschnitte zu acht Takten. A beginnt mit dem Zupfer über der tiefen Aschestimme. Bei 16 s pausiert die Asche. Bei 32 s übernimmt sie, der Zupfer antwortet nur auf zwei und vier mit je zwei Achteln. Bei 48 s kommt das volle Motiv zurück. Die Toms schließen jeden Achter ab, dafür lässt der Zupfer die letzte Zählzeit frei.

B beginnt mit dem Chor. Bei 16 s wechselt die Hat auf Achtel. Bei 32 s geht sie wieder auf Sechzehntel und die Toms übernehmen die Melodie vom Chor. Das sind an dieser Grenze drei Einzeländerungen, weil die gleichmäßige Unterteilung den Fellen Halt gibt. Ihre Figur E–H–E–H wiederholt sich achtmal, mit einem Schlusswirbel im letzten Takt. Bei 48 s kehrt der Chor zurück und die Toms schweigen wieder.

## Hörvergleich

Ich konnte die Musik intern hören. Vor dem Umbau habe ich beide Fassungen aus Runde 10 zweimal vollständig gehört und die Beobachtungen in ../astra-r11/hoerprotokoll.md festgehalten. Danach habe ich A und B jeder Runde vollständig in Abschnitten mit 12 kHz mono gehört. Die drei ganzen Referenzen liefen mit 8 kHz mono, die Effektproben mit 16 kHz mono. Die Stereobreite und feinste Höhen kann ich damit nicht beurteilen.

Für jede Fassung und Runde habe ich je zehn Sekunden aus Jagd, Hub, neuer Schleife, Spiel-Boss und Katakomben auf −23 LUFS abgeglichen. Direkt danach folgten jeweils Sekunden 12–22 von Runde 10 und der neuen Fassung. Dieser Ausschnitt enthält den ersten Abschnittswechsel.

**Runde 11.** Die wiederkehrenden Achtel und drei festen Bassnoten geben A im Vergleich zu Runde 10 einen klareren Puls, aber ohne Zupfer lässt der Druck ab 32 s nach. B ist mit getrennten Chor- und Tomteilen übersichtlicher, doch der vorgezogene Schlag vor der Drei lässt mich kurz stolpern. Die Nähe von A zur Jagd und von B zum Hub bleibt hörbar.

**Runde 12.** Bei A halten die beiden kurzen Zupferpaare die Bewegung im Mittelteil aufrecht, ohne die Asche zu verdecken. B hat mit der Kick auf eins und drei und dem dichteren Anfang wieder mehr Nachdruck, die Tomfigur bleibt auch beim Wechsel zurück zum Chor nachvollziehbar. Beide wirken geordneter als Runde 10, bei A sitzt für mich der Puls am sichersten und bei B höre ich die größere Nähe zum ruhigen Hub.

## Messungen

Ogg Vorbis, 44,1 kHz stereo. Beide Schleifen haben exakt 2 822 400 Frames, entsprechend 32 Takten bei 120 BPM im 4/4-Takt. Die Ausläufe haben je 264 600 Frames. Die Naht ist die größte absolute Differenz zwischen letztem und erstem Abtastwert beider Kanäle nach Dekodierung. Schwerpunkt und Hochpassanteil stammen aus klangfarbe.py.

| Runde und Datei | Sekunden | LUFS | Spitze dBFS | Hz | über 2 kHz dB | Naht dBFS |
|---|---:|---:|---:|---:|---:|---:|
| 11 A | 64 | −23,2 | −10,7 | 701 | −32,3 | −62,45 |
| 11 B | 64 | −23,2 | −9,0 | 608 | −35,4 | −64,03 |
| 12 A | 64 | −23,2 | −10,7 | 700 | −32,2 | −62,45 |
| 12 B | 64 | −23,2 | −9,2 | 575 | −35,7 | −64,13 |
| A Auslauf | 6 | −30,4 | −15,5 | 231 | −36,0 | – |
| B Auslauf | 6 | −28,0 | −14,3 | 250 | −38,3 | – |
| A Hörprobe | 54,23 | −30,5 | −17,6 | – | – | – |
| B Hörprobe | 54,23 | −30,3 | −17,6 | – | – | – |

Alle 32 Ausstiege pro Fassung gemessen. Maximaler Sprung A −60,19 dBFS und B −62,61 dBFS. Nach Takt 4, 11, 15, 23, 31 und 32 und über die Schleifennaht habe ich zusätzlich gehört. Mir fielen keine Knackser oder störenden Tonsprünge auf. Die letzten 50 ms des Auslaufs bleiben bei A unter −72 und bei B unter −70 dBFS.

Die Hörproben setzen die Entdeckung bei 8 s, den Einsatz bei 8,23 s mit einer Sekunde Blende und das Ende des Schlagwerks bei 38,23 s. Bei 40,23 s endet der Bass und die Katakomben beginnen von vorn mit vier Sekunden Einblendung. Bei 42,23 s bleiben Chorfläche und Raum. Ab 44,23 s folgen zehn Sekunden Katakomben allein. Die Ausläufe behalten die Verstärkung des jeweiligen Kampfstücks.

Ghul- und Fledermauswarnung, Pistole und Axttreffer waren in beiden separaten Testmischungen bei −12 dB gegenüber den Effektdateien deutlich zu hören. Die räumliche Dämpfung und gleichzeitige Gegner im Spiel habe ich nicht geprüft.

## Neubau

Aus dem Repository mit Python 3.12 und ffmpeg je ein Aufruf.

```
python -B design/proben/audio/kampfmusik-1208/astra-r12/a/bauen.py
python -B design/proben/audio/kampfmusik-1208/astra-r12/b/bauen.py
```

Die gemeinsamen Module liegen im Rundenordner. Die Klangquellen, der Cache unter tmp/astra-zehn-neubau, der viersekündige kreisförmige Vorlauf, die Raum- und Pegelverarbeitung entsprechen Runde 10. A nutzt die Echokette der Jagd, B verarbeitet die Kernmischung mit ps1_loop und fügt danach den Motivchor hinzu. Die Vorbilder werden beim Neubau nicht benötigt.
