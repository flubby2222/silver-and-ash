# Wenn die XP-Leiste umspringt · #1262

Jede Folge beginnt mit dem Aufstieg allein, dann kommt der Skillpunkt allein. Nach jeweils einer Sekunde Pause folgt als drittes Beispiel die direkte Abfolge beider Dateien ohne zusätzliche Lücke.

## Wann die Klänge zusammenfallen

In [Player.AddExperience](../../../../src/SilverAndAsh.Core/Gameplay/Player.cs#L291) wird die XP-Schwelle abgezogen. Überschüssige XP bleiben stehen. Auf `LevelUp` folgt im selben Schleifendurchlauf `GainSkillPointAt`. Bei einem Vielfachen von [levelsPerPoint = 3](../../../../assets/balance.json#L531) erhöht sich der Punktestand und unmittelbar danach kommt `SkillPointGained`. Das gilt also auf Stufe 3, 6, 9 und so weiter, auch wenn ein XP-Gewinn mehrere Stufen bringt.

[SoundCues.cs](../../../../src/SilverAndAsh.Core/Audio/SoundCues.cs) ordnet derzeit `LevelUp` den Klang `SkillPoint` zu. Die Probe setzt für eine spätere Einbindung voraus, dass der zweite Klang auf das Ende des ersten wartet. Ein gleichzeitiger Start wäre ein anderer Test. Der Spielcode bleibt unverändert.

## [J · Oktavsprung](satz-j-folge.wav)

Der Lauf E5–G5–H5–D6–E6 zieht das Tempo bis zum oberen E an und springt beim Reset eine Oktave zurück. Der Punkt antwortet mit der Gegenbewegung H4–H5. Vorbild ist der gestaffelte Aufstieg der Kistenfanfare B2 (E4–A4–C5–A5) und das ansteigende Brunnen-Glück. Der Teiltonbaustein aus `brunnenklang.py` bekommt hier nur ganzzahlige Frequenzverhältnisse. Die oberen Teiltöne klingen zuerst ab. Die hohe Lage hält Abstand zum Bass der Bossmusik.

## [K · Gewölbe](satz-k-folge.wav)

E3–H3–D4–E4–G4–E4 beginnt tief, beschleunigt und kehrt nach dem kurzen G zum Grundton zurück. G3–H3–E4 setzt neu an. Die Register aus `musik_klang.organ` geben dem Ton mehr Körper und halten ihn länger als bei J. Die 21 ms Anstieg orientieren sich am warmen C4–E4–A4 der Kistenfreischaltung F3. Vom bisherigen Skillpunktklang kommt die tiefe Lage, vom Gorm-Kopftreffer die Gewichtung von Tiefen und Mitten. Nach der ersten Rückmessung wurden die Startphasen je Tonhöhe festgelegt, damit die erste Oberwelle den Grundton nicht verdrängt.

## [L · Doppelte Quinte](satz-l-folge.wav)

E4–H4 und G4–D5 markieren zwei Stufen im Rhythmus kurz–lang, H4–E5 schließt die Bewegung ab. G4–D5–H4 nimmt die zweite Quinte auf und biegt nach unten ab. Die schnellen 110 ms stammen vom Schlüssel-Aufheben in `paket1/paket1.py`. Ungerade Teiltöne aus dem Brunnenbaustein und ein längerer Tonkörper ergeben eine hohle Klangfarbe. Wie beim Peitschenschlag liegt fast die gesamte Energie zwischen 300 und 3000 Hz.

## Klang und Prüfung

Die Töne stammen aus dem natürlichen e-Moll der Katakomben- und Bossmusik. Wie bei der Musik führt der Weg über 22 050 Hz, ADPCM und Gauß-Interpolation in `ps1_klang.py` zurück zu 44 100 Hz, hier mono und 16 Bit. Kein Echo, kein zusätzlicher Hall. Die Kistenreferenzen stammen aus `bauen.py` auf `chore/kisten-klaenge-astra-1310`.

Sieben [Kampfeffekte](pruefung.md) reichen von −30,1 bis −18,2 dBFS RMS. Die −22 dBFS für den Aufstieg liegen nahe dem Peitschenschlag (−22,9) und unter dem Pistolenschuss (−19,7). Der Punkt bleibt mit −24 dBFS darunter. Der Mittenbereich ist bei den tonalen Signalen bewusst stärker als beim breitbandigen Treffer. Die Pegel werden mit einem konstanten Faktor pro Datei eingestellt.

Im Probeordner mit Python 3.12 und ffmpeg im Suchpfad ausführen.

```powershell
python -B bauen.py
python -B pruefen.py
```

[Messwerte](messwerte.md) · [Prüfung mit Musik und Direktfolge](pruefung.md)

Die Musikmischungen entstehen nur im Speicher. Die Messung belegt den Pegelabstand an zwei Stellen. Ob der Aufstieg im Kampf auffällt und der Punkt als zweite Belohnung erkennbar ist, bleibt der Hörprobe überlassen.

## Gedämpfte Fassungen von J (Urteil: „A, aber etwas gedämpft“)

Auslegung der Leitung: weniger Höhen, weicherer Anschlag, eventuell etwas leiser; Tonfolge, Rhythmus und Länge wie J. Bau: `python -B bauen.py ja jb jc`, Prüfung: `python -B pruefen.py ja jb jc` (hängt an `pruefung.md` und `messwerte.md` an), Vergleich: `python -B vergleich.py`.

- [J-a leicht](satz-ja-folge.wav): Teiltöne 2 bis 4 auf 70 %, Grenzfrequenz 3800 statt 5300 Hz, Anstieg 12 statt 9 ms, 0,5 dB leiser.
- [J-b mittel](satz-jb-folge.wav): Teiltöne 2 bis 4 auf 45 %, 2800 Hz, 16 ms, 1 dB leiser.
- [J-c stärker](satz-jc-folge.wav): Teiltöne 2 bis 4 auf 25 %, 2000 Hz, 22 ms, 2 dB leiser.
- [Vergleich](vergleich-j-ja-jb-jc.wav): nur der Aufstieg, J, J-a, J-b, J-c, je 1 s Pause.
