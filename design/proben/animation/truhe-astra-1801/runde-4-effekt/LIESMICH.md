# Truhen-Enthüllung · Runde 4: nur der Effekt vor jedem Schlag · #1801

Urteil zu Runde 3 (31.12.): „Nachbessern. Soundtechnisch passt es, aber der effekt passt nciht zum art style“. Der weiche, addierte Kegel ist weg. Alles hier ist deckend, ohne Verlauf und ohne Addieren, aus Zellen von 1,8 cm (wie die Strahlen) in Stufenfarbe und deren helleren Mischungen.

Klang unverändert aus `../runde-3-mix/mix-*.wav`. Unverändert auch Schlag-Ticks, Atemdauern (14, 17, 20, 23, vor dem letzten 29 Ticks), Strahlen beim Schlag, Schalenbruch, Aufsteigen und die Modelle. Elf Vampiric-Bilder auf den Schlägen und 12 bis 16 Ticks danach (beim letzten auch 34) sind in E1, E2 und E3 pixelgleich mit dem heutigen Stand (0 abweichende Pixel). Anders als heute ist, wie lange die Strahlen stehen: E1 und E3 ziehen sie wie Runde 3 schon vor dem Atem in 5 Ticks zurück, E2 zieht sie während des Atems ein.

## Die drei Fassungen

| | Was vor dem Schlag passiert |
|---|---|
| **E1 Pixelkegel** | Ein geschlossenes Bündel aus Strahlen (3, 5, 5, 7, 7) wächst aus der Truhe und wird dann kürzer und schmaler zurückgezogen; Lücken laufen die Strahlen hinab. Zwei Ketten einzelner Zellen kreisen hinein. |
| **E2 Rücklaufende Strahlen** | Kein Kegel. Die vorhandenen Strahlen werden von der Spitze her in die Truhe gezogen und zerfallen dabei in Striche; 5 bis 13 grobe Funken kreisen mit hinab. Vor dem ersten Schlag kommen nur Stücke herein. |
| **E3 Funkenwirbel** | Keine Strahlen. 12 bis 24 Funken und Glutstücke fallen auf einer Spirale immer schneller in die Truhe. |

Alle drei: Die Leuchtfläche in der Truhe springt bei 70 % des Atems in einem Schritt auf die helle Mischung. Common hat nur einen Schlag mit kleinen Strahlen und bekommt deshalb nur die Stärke 2 (Runde 3: 5), damit der Atem den Schlag nicht überragt; Dauer und Klang bleiben.

## Empfehlung

**E2.** Es sind die Strahlen, die ohnehin im Bild stehen, nur rückwärts: Es kommt keine neue Form dazu, und „Licht geht in die Truhe“ liest sich an den Strichen. E1 ist aus demselben Stoff, wächst aber erst und wirkt dadurch wie ein zweiter Strahlenstoß vor dem Schlag. E3 ist am gröbsten, hat aber mit den Strahlen am wenigsten zu tun.

## Messwerte

| Vampiric, je Schlag 1 bis 5 | E1 | E2 | E3 |
|---|---|---|---|
| Elementbreite bei 2,4 m (Median) | 3 bis 4 px | 3 bis 4 px | 8 bis 9 px |
| Elementbreite bei 4 m (Median, unteres Viertel) | 3 px, 1 bis 2 px | 3 px, 2 px | 5 bis 6 px, 3 bis 4 px |
| Größte Effektfläche im Atem, 2,4 m | 2 774 bis 9 749 px | 2 183 bis 25 487 px | 1 788 bis 4 404 px |
| Einzelblitze | 12 bis 21 % | 9 bis 29 % | 61 bis 68 % |

Zelle: 1,8 cm, wie bei den Strahlen. Atem: 0,23 bis 0,48 s. E3 hat 12, 15, 18, 21, 24 Teile, E2 5, 7, 9, 11, 13 Funken. Die 4-m-Werte von E2 stammen von einem Stand, in dem die Striche vor dem 1. Schlag noch sofort da waren statt in 4 Ticks hereinzukommen.

Elementbreite: Median der waagrechten Pixelläufe des Effekts gegen ein Bild ohne Effekt, 1280×720. Einzelblitz: Anteil der Effektpixel, die nur einen Tick lang anders sind als davor und danach. Zum Vergleich die heutigen Strahlen: 3 bis 4 px, 4 bis 8 %.

## Bilder

- `vergleich.png`: je Fassung der Atem vor dem 5. Schlag neben den heutigen Strahlen beim 4. Schlag (gleiche Stufenfarbe, gleicher Ausschnitt, gleiche Vergrößerung).
- `schraeg.png`: dasselbe aus 45 Grad.
- Film (nicht im Repository): `vorlagen/offen/1801-truhen/89-truhen-effekt.mp4`, Vampiric in E1, E2, E3, dann jede Fassung an Common.

## Schwächen

Alle drei:
- Die Leuchtfläche schaltet bei 70 % des Atems hart auf die helle Mischung; das liest sich als Umschalten, nicht als Aufladen.
- Der erste Atem (0,23 s) ist klein und steht vor dem Deckel; auf 4 m leicht zu übersehen, dünne Teile haben dort nur noch 1 bis 2 px.
- In der kurzen Zeit lässt sich kaum eine einzelne Kreisbahn verfolgen.
- Die Effekte liegen vor dem aufblitzenden Modell, wo sie es kreuzen.

E1:
- Kein Kegel im Sinn von Runde 3, sondern ein Büschel aus Strahlen. Es liegt flach in der Truhenebene und ist aus 45 Grad schmaler (wie die heutigen Strahlen).
- Die Lücken teilen das Büschel in drei bis vier Ringe, die wie Stufen wirken.
- Im Standbild nah an E2.
- Die Spuren aus Einzelzellen sind dünn und auf 4 m fast weg.
- 12 bis 21 % Einzelblitze gegen 4 bis 8 % bei den heutigen Strahlen: Die Punkte flimmern beim Schrumpfen.

E2:
- Vor dem ersten Schlag nur kurze Striche; an Common bleibt der Atem insgesamt klein.
- Vor dem 5. Schlag ist der Effekt so groß wie die Strahlen beim Schlag (25 487 gegen 25 839 px): Der Schlag ist dadurch ein kleinerer Sprung.
- Die Funken (2 und 3 Zellen Kante) sind gröber als die Striche.
- Vor Schlag 1 und 2 blitzen 29 % der Effektpixel nur einen Tick (vor allem die Funken).

E3:
- Die Funken springen je Tick weiter, als sie breit sind (61 bis 68 % Einzelblitze): in Bewegung vermutlich eher Gestöber als Spirale.
- Kleinste Fläche, unter 0,5 % des Bildes, und die Steigerung ist schwach (1 788 bis 4 404 px).
- Kein Punktraster: Die Glutkreuze sehen nicht nach den Strahlen aus.

## Nicht geprüft

- In Bewegung nicht gesehen: beurteilt sind Einzelbilder und Folgen aufeinanderfolgender Bilder, nicht der laufende Film. Nicht gehört.
- Rare, Epic und Legendary, der erste Fund (Schalenbruch), andere Fundstücke, dunkle Räume, Blick von oben oder aus der Nähe.
- Schräg nur Vampiric; 4 m nur Vampiric.
- Rechenzeit.

## Nachbauen

Ab Projektwurzel, `src/` sauber und auf dem Stand von `main`, mit .NET, Python 3 und FFmpeg (drawtext):

```powershell
python -B design/proben/animation/truhe-astra-1801/runde-4-effekt/film.py --capture
```

`--keep` behält die Einzelbilder, `--messen` nimmt zusätzlich 4 m und den Stand ohne Effekt auf, `--nur e2:common` nimmt nur das neu auf. `szenen.patch` sind nur die Aufnahme-Szenen (ein Bild je Tick, 45 Grad, 4 m), `e1.patch` bis `e3.patch` je eine Fassung, `leer.patch` der Stand ohne Atem-Effekt als Messgrundlage. Gemessen mit `messen.py <ordner-leer> <ordner-fassung>` (Blenders Python wegen numpy).
