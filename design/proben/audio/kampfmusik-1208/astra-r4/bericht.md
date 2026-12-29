# Unter dem Gewölbe · Astra 4 · #1208

Vom Repository aus mit Python 3.12 und ffmpeg im Suchpfad ausführen.

`python design/proben/audio/kampfmusik-1208/astra-r4/bauen.py`

Der Aufruf erzeugt die drei OGG-Dateien und gibt Messwerte aus. Der Hörbericht ist handgeschrieben. Python 3.13 entfernt das verwendete Standardmodul audioop.

## Musik

32 Takte in e-Moll. Die Kick hält die Viertel, während kurze Bassgruppen Lücken für die Akkordanschläge lassen. Alle vier Takte wechselt die Bassfigur, nach acht Takten dreht sich die Richtung der Oberstimme. Die Stereofläche schwillt zwischen den Schlägen an. Alle Klänge sind neu synthetisiert. Die Katakombenaufnahme kommt ausschließlich in der Hörprobe vor.

Die Hörprobe setzt die Entdeckung bei 8 s an. Ab 8,23 s läuft eine lineare Kreuzblende von einer Sekunde. Nach 15 Kampftakten bei 38,23 s entfällt das Schlagwerk, bei 40,23 s der Bass, bei 42,23 s die rhythmische Akkordfigur. Die Katakomben starten bei 40,23 s von vorn und erreichen nach vier Sekunden ihren vollen Pegel. Danach folgen zehn Sekunden Ruhe-Musik. Beide Musikquellen sind um 7,1 dB abgesenkt.

## Hörprotokoll

Ja, ich konnte die Dateien wirklich hören, intern als heruntergerechnete Mono-Audios ohne Lautsprecher. In den ersten drei Runden habe ich Ausschnitte gehört, in Runde 4 drei aufeinanderfolgende Durchläufe in Abschnitten mit beiden Nahtstellen (8 kHz), fünf Ausstiege und die Übergänge der Hörprobe. Eine Beurteilung der Stereobreite und feinster Höhen bei 48 kHz ist damit nicht möglich.

**1** Der Einsatz hat einen klaren Puls, aber die hohen Tupfer klingen wie ein freundliches Holzspiel und stehen zu weit vorn. Im Rückweg hört man den Bass wegfallen, danach hält die Fläche recht starr. Für Runde 2 bekommt der Bass mehr Biss, die Akkorde kürzere, rauere Striche und die Schleife einen weicheren Anschluss.

**2** Der Bass schiebt jetzt stärker, die kurzen Akkordtöne verzahnen sich besser mit ihm. Der Rim klingt noch hohl und springt auf zwei und vier heraus, besonders kurz vor dem Ausstieg. In Runde 3 wird er kürzer und leiser, die Fläche soll mehr atmen.

**3** Der Rim tritt zurück, die Akkorde sind im Einstieg besser eingebettet. Die schnellen Bassnoten laufen ineinander, ich höre vor allem den Viertelpuls. Ich kürze den Bass und lasse zwischen den Schlägen mehr Luft.

**4** Die kürzeren Bässe machen die schnellen Gruppen einzeln hörbar, der gleichmäßige Viertelschlag bleibt klar. Die Rückkehr über die letzten beiden Akkordanschläge in den ruhigen Dauerton wirkt schlüssig, an den Schnitten hörte ich weder Knacken noch einen unvermittelten Tonsprung. Nach drei Durchläufen fällt die wiederkehrende Bassfigur deutlich auf.

## Dekodierte Dateien

Alle Dateien sind Ogg Vorbis, 48 kHz, Stereo. Integrierte Lautheit nach EBU R128, höchste Abtastspitze beider Kanäle.

| Datei | Sekunden | Frames | LUFS | dBFS |
|---|---:|---:|---:|---:|
| kampf.ogg | 64 | 3 072 000 | −23,1 | −9,13 |
| kampf-auslaufen.ogg | 6 | 288 000 | −27,1 | −14,31 |
| hoerprobe.ogg | 54,23 | 2 603 040 | −30,2 | −17,66 |

120 BPM aus 24 000 Frames pro Viertel, 30 Spielticks pro Schlag, 4/4. Die Hallreflexionen und überstehenden Stimmen werden zyklisch zurückgefaltet. Kurze weiche Hüllkurven an jeder Taktgrenze ermöglichen den direkten Wechsel. Größte absolute Differenz zwischen letztem und erstem Sample an der Schleife −59,59 dBFS. Alle 32 Ausstiege gemessen, ungünstigster Wert −57,89 dBFS. Hörtests nach Takt 4, 15, 23, 31 und 32 mit −66,16 / −60,92 / −58,68 / −60,92 / −64,12 dBFS. Letzte 50 ms des Auslaufs maximal −75,17 dBFS. Der Auslauf behält absichtlich die Instrumentenpegel der Schleife, damit beim Wegfallen von Stimmen die übrigen nicht lauter werden.

## Vergleich und Grenzen

Gegen „Jagd im Ascheregen“ mit identischer eigener Messung an beiden Dateien. 10-ms-RMS steigt gegenüber dem Minimum der drei vorigen Fenster um mindestens 6 dB, Mindestabstand 70 ms. Neu 6,53 gegenüber 5,45 Einsätzen/s. Abstand 95. zu 5. Perzentil 16,73 gegenüber 15,08 dB. Mittlerer spektraler Schwerpunkt links mit ffmpeg aspectralstats (2048, 50 % Überlappung) 2248 gegenüber 559 Hz. Diese Definitionen weichen von den nicht vollständig beschriebenen Messungen im Auftrag ab.

In einer separaten Testmischung waren Ghul und Fledermaus (p1-Ankündigungen jeweils bei −12 dB relativ zur Quelldatei) deutlich über der Hörprobe zu hören. Keine Prüfung im laufenden Spiel mit Entfernung, mehreren Gegnern, Schüssen und Treffern. Keine Garantie für sämtliche Spielsituationen oder für die Abwesenheit sehr leiser Störgeräusche.
