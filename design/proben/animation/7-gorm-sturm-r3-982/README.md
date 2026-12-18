# Gorm Sturmangriff, Runde 3 (#982 / #1231)

Ursache des Gewichtsverlusts in Runde 2 (gemessen, nicht vermutet): Mein Fussverankerungs-IK hielt den Rumpf auf konstanter Hoehe. Wurzel-Hub im Lauf: Astra R1 0,215 m (Rumpf springt je Schritt, sackt beim Aufsetzen), Runde 2 nur 0,10 m. Dazu bei 16 m/s kaum Bodenkontakt, eine Anlauframpe, die das Laden wegblendet, und ein Aufbaeumen (A/B), das als eigener Zeitraffer-Einschub neben dem Bruellen lief.

## Was Runde 3 anders macht
- **Lauf:** etwas weitere Spruenge: Zyklus 34 Ticks, Doppelschritt 9,1 m (Runde 2 nach der Schrittformel ~29 Ticks, ~7,7 m), Flug ~87 % der Zeit, Bodenkontakt ~3 Ticks je Fuss. Die Frequenz war also nur ein kleiner Teil der Ursache; der grosse ist der Rumpf-Hub.
- **Aufsetzen:** Rumpf sackt 0,15 m nach (schnell hinunter, ueber 13 Ticks langsam wieder hoch), Rumpf kippt 4 Grad nach vorn, Kopf folgt verzoegert, Arme/Keule fallen mit; im Flug hebt sich die Huefte um 0,11 m (stilisiert, physikalisch laege es bei ~0,05), Scheitel frueh im Flug. Wurzel-Hub 0,19 m bei 16 m/s (R1 0,215).
- **Fussrutschen** bleibt klein (max 0,46 m, nur 4 Ticks Kontakt): die Fuesse stehen im Stand fest im Weltraum, der Eindruck kommt aus Hub und Flug, nicht aus Schlittern.
- **Lesetempo:** Die Figur ist nicht auf 10-12 m/s gedrosselt, sie laeuft mit 16 m/s; die Spruenge sind so weit (9 m), dass es wuchtig statt hektisch liest. Auf 10 m/s gerechnet sieht es mehr nach Schritten aus (Kontakt 4,5 Ticks, Hub 0,22 m); wenn der Code auf 10-12 m/s geht, passt es unveraendert.
- **Ankuendigung = Bruellen** (kein A/B mehr): meine angenommene Variante B (Ducken, Aufrichten mit Ueberschwung, Setzen, Halten mit Beben 12 Hz abklingend), Schlusspose = Astras READY, dann SIGHT, LOAD, Anlauf mit der Rampe (36 Ticks).

## Zeiten (Ticks, 60/s)
- **Erster Ansturm (Phasenwechsel), 138 Ticks = 2,3 s:** Ducken 30 (io), Aufrichten 15 (abgebremst, Ueberschwung), Setzen 10 (io), Halten/Bruellen 35 (Beben), Uebergang READY 22 (abgebremst), SIGHT 14, LOAD 10 (io, +2). Davon ist das Bruellen 90 Ticks (1,5 s), der Rest die Warnung.
- **Spaetere Anstuerme, Kurzbruellen (ganze Dauer = Warnung):** 1,5 s = 90 Ticks: Ducken (80 %) 25, Aufrichten 10, Halten 25 (Beben), Abstieg in READY 16, LOAD 14. 1,2 s = 72 Ticks mit denselben Anteilen (je 0,8 mal).
- **Mindestlaenge:** 1,2 s reicht noch, aber nur eben: Aufrichten 8 Ticks, Halten 20 Ticks (0,33 s) sind die kuerzesten Zeiten, die als Anticipation plus Halten oben lesbar bleiben. Darunter (1,0 s) wird das Halten unter 0,3 s und das Aufrichten unter 8 Ticks, dann wirkt es wie Zeitraffer. Empfehlung: **1,5 s**; 1,2 s als Untergrenze.

## Einbaubedarf
- **Warnzeit im Code:** erster Ansturm 138 Ticks (2,3 s, Code hat 0,8 s), spaetere 90 Ticks (1,5 s). Das Bruellen geht in der Warnung auf, ein extra "Laden" bleibt nur als die letzten 24 Ticks. Die Leitung muss die Warnzeit (Balance, nicht meine Sache) entsprechend entscheiden; ist 0,8 s fix, passt nur eine gekuerzte Fassung (~48 Ticks, wirkt wie Zeitraffer, das Urteil des Menschen sagt, das will er nicht).
- Haltungen als `GormPose`-Tabelle: Bruell-Posen (`P_REST, P_DUCK, P_AUF, P_HALT`), Astras READY/SIGHT/LOAD/Lauf/Treffer/Fehlschlag, siehe `sturm_r3.py`. Rumpfhoehe (Wurzel) je Tick aus Fussplan: Nachsacken 0,15 m, Hub 0,11 m. Fuesse im Stand: IK-Ziel im Weltraum; im Code reicht eine Naeherung (Fusshoehe aus Hub + Beinwinkel nach Zyklusphase).
- Gorm braucht fuer das Ducken eine Wurzelabsenkung bis 0,20 m.
- Tempo-Vorgaben wie Runde 2 (16 m/s, max 30 Grad/s Lenken, Erholung 2 s, Lauf bis 40 m).

## Dateien
- `uebersicht.png`: Astra R1 / Runde 2 / Runde 3 (Lauf, Aufsetzen), Bruellen, Kurzbruellen in 1,2 s und 1,5 s.
- `sturm-erster-ansturm.gif`, `sturm-kurz-treffer.gif`, `sturm-kurz-leer.gif` (Spielersicht), `sturm-astra-gegen-r3.gif` (Seite an Seite, Astra links).
- `messtabelle.md`, `messdaten.json`, `sturm_r3.py` (`--teil probe|mess|stills|gif|gifastra`, `--r2` fuer das Runde-2-Gangmodell), `sturm-gif.ps1`, `uebersicht-blatt.ps1`.

## Ehrliche Einschaetzung
Gewicht von R1 ist beim Lauf in den Zahlen wieder da (Hub 0,19 gegen 0,215, weite Spruenge, Nachsacken), im Standbild kaum zu sehen. Ob es bewegt genauso wuchtig liest, entscheidet der Mensch am GIF. Schwaechen: IK-Fehler bis 0,11 m (0,21 bei Fehlschlag-Bremsen) kurz vor dem Aufsetzen (Fuss landet knapp spaeter), 1,8 cm Boden-Einsinken. Das Bruellen-Beben und die Keule oben nicht neu gezeichnet, Brust/Kiefer nur uebernommen; Spreizen der Oberschenkel im Bruellen 8/10 statt 14 Grad.

## Hinweis zur Ablage auf main
Schlank abgelegt (CLAUDE.md, Abschnitt Design): `sturm-kurz-treffer.gif` und `sturm-kurz-leer.gif` sowie die Zwischen-GIFs, Messdaten und Einzelansichten der Runden 1 und 2 liegen nur auf den Arbeits-Branches (`chore/gorm-bruellen-animation-1230`, `chore/gorm-sturm-astra-982`). Die Skripte aller Runden sind erhalten und erzeugen sie neu.
