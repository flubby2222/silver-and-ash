# Musik-Architektur – wie Stücke ineinander übergehen

**Stand:** 2026-12-15, Entwurf zu Issue #1202, überarbeitet nach Review und Entscheidung des Menschen zum Auslösen der zweiten Phase. Nach diesem Konzept werden alle weiteren Stücke gebaut und eingebaut. Was mit „Vorschlag“ markiert ist, ist noch nicht entschieden (Liste in Abschnitt 8).

Auftrag des Menschen vom 2026-12-15: Stücke sollen nahtlos ineinander übergehen, und die Bossmusik soll in Phasen zerschnitten werden, die rechtzeitig ausgelöst werden, um die zweite Phase einzuläuten.

## Kurzfassung

1. **Raster:** Jedes Stück hat einen Eintrag in einer Tabelle in Core: Tempo, Schläge je Takt, Länge in Takten, Abschnitte. Jeder Wechsel geschieht an einer Taktgrenze.
2. **Schichten:** Katakomben und Kampf sind zwei gleich lange Dateien auf demselben Raster, die immer zusammen laufen. Der Kampf blendet nur die Lautstärke der Kampf-Schicht hoch, ab der nächsten Taktgrenze, über einen Takt.
3. **Abschnitte:** Die Bossmusik besteht aus Abschnitten (Einstieg, Phase-1-Schleife, Spannungs-Abschnitt, Drop, Phase-2-Schleife, Ausklang). Core legt fest, welcher Abschnitt an welchem Tick beginnt; Game hängt ihn ohne Lücke an.
4. **Auslösen (entschieden):** Kurz vor der halben Lebensenergie (Schwelle in `assets/balance.json`, Vorschlag 60 %) wechselt die Musik an der nächsten Taktgrenze in den Spannungs-Abschnitt, eine Schleife, die sich wiederholt, bis Gorm die Phase wechselt. Gorms Phasenwechsel bei 50 % rastet auf den nächsten Schlag ein (höchstens 29 Ticks, knapp 0,5 s bei 120 BPM); Drop und Phase 2 beginnen auf diesem Schlag. Gorms Brüllen bleibt wie heute (1,5 s).
5. **Eine Uhr: Core.** Core zählt Takte und Schläge in Ticks aus seinem eigenen Zustand, nie aus der Wiedergabe. Game rechnet Core-Ticks in Frames um und zieht seinen Mischer nach, in beide Richtungen.
6. **Game spielt mit einem eigenen Mischer:** Die Messung zeigt, dass zwei Raylib-Musik-Streams nicht verlässlich gemeinsam starten (gelegentlich 10 ms Versatz) und dass ein Stream nicht lückenlos an den nächsten anschließt (140 bis 170 ms Stille). Ein eigener `AudioStream`, den Game selbst füllt, schafft beides auf den Abtastwert genau (0 Frames Versatz, 0 Frames Lücke).

## Begriffe

- **Takt:** die Einheit, in der Musik zählt. Bei 120 Schlägen je Minute (BPM) und vier Schlägen je Takt (4/4) dauert ein Takt 2,0 s.
- **Taktgrenze:** der Anfang eines Taktes. Wechsel dort klingen gewollt, Wechsel mitten im Takt klingen wie ein Fehler.
- **Raster:** die Taktgrenzen eines Stücks, gezählt ab seinem Anfang.
- **Schicht** (englisch *layer* oder *stem*): ein Teil der Musik als eigene Datei, der mit anderen Schichten gleichzeitig läuft, etwa Trommeln über einer Grundfläche.
- **Abschnitt:** ein zusammenhängendes Stück einer Datei von Taktgrenze zu Taktgrenze, etwa die Phase-1-Schleife des Bosses.
- **Riser:** ein Klang, der über einige Takte anschwillt und Spannung aufbaut, bei `boss-r43` ein Chor.
- **Spannungs-Abschnitt:** eine kurze Schleife auf dem Höhepunkt des Risers, die so lange läuft, bis Gorm die Phase wechselt.
- **Drop:** der Moment nach dem Riser, an dem die volle Musik einsetzt.
- **Schlag:** ein Viertel eines 4/4-Taktes, bei 120 BPM 0,5 s = 30 Ticks.
- **Frame:** ein Abtastzeitpunkt aller Kanäle; bei 44 100 Hz dauert ein Frame 0,023 ms.
- **Puffer-Unterlauf** (englisch *underrun*): Das Spiel liefert nicht rechtzeitig neue Abtastwerte nach, die Soundkarte spielt Stille.

## 1. Raster

Jedes Stück bekommt einen Eintrag in einer **Tabelle in Core** (keine Datei neben dem Stück: Core muss das Raster ohnehin kennen, und eine Tabelle prüft der Compiler). Ein Eintrag nennt:

| Feld | Beispiel `boss-r43` | Bedeutung |
|---|---|---|
| Datei | `musik-boss-kampf.ogg` | im Ordner `assets/audio` |
| Tempo | 120 BPM | aus dem Bau-Skript |
| Schläge je Takt | 4 | aus dem Bau-Skript |
| Takte | 34 | Länge der Datei in Takten |
| Abschnitte | siehe Abschnitt 3 | Name, erster Takt, Zahl der Takte, Folge-Abschnitt |

**Regeln für das Raster:**

1. Jede Datei, die schleift (sich wiederholt), ist ein ganzes Vielfaches eines Taktes lang, auf den Frame genau. Das prüft `tools/audio/musik_raster.py`.
2. Jeder Wechsel – anderes Stück, Schicht an oder aus, nächster Abschnitt – beginnt an der nächsten Taktgrenze des laufenden Stücks. Wartezeit höchstens ein Takt (2,0 s bei 120 BPM, 4,0 s bei 60 BPM).
3. **Neue Stücke mit Abschnitten oder Schichten** wählen ein Tempo, bei dem ein Takt eine ganze Zahl von Ticks dauert (ein Tick ist 1/60 s): Dann kann Core die Taktgrenzen selbst zählen, ohne Rundung. Das gilt für 60, 90, 96 und 120 BPM (240, 160, 150 und 120 Ticks je 4/4-Takt), nicht für 92 oder 108 BPM. **Stücke, die auf den Schlag reagieren** (heute nur der Bosskampf), brauchen zusätzlich eine ganze Zahl Ticks je Schlag: 60, 90 und 120 BPM (60, 40 und 30 Ticks), nicht 96 BPM (37,5 Ticks). Ruhige Stücke ohne Abschnitte dürfen jedes Tempo haben.
4. Ein Stück ohne Tempo im Bau-Skript (heute nur `musik-haendler`) hat kein Raster. Es wird nur überblendet, nie an andere Stücke angeschlossen.

### Bestand: alle vorhandenen und abgenommenen Stücke

Tempo und Taktart stammen aus den Bau-Skripten. Die Länge hat `tools/audio/musik_raster.py` gemessen: Es zählt die dekodierten Frames (nicht die gerundete Angabe im Dateikopf) und teilt bei Dateien mit zwei Durchläufen (`-2x`) durch zwei. „Passt“ heißt: Die Länge eines Durchlaufs ist ein ganzes Vielfaches des Taktes, auf 1 ms genau.

| Stück | Wo | Tempo | Taktlänge | Länge eines Durchlaufs | Takte | Passt zum Raster |
|---|---|---|---|---|---|---|
| `musik-hauptmenue` | im Spiel (Titel) | 60 BPM | 4,000 s (4/4 nicht belegt) | 72,000 s | 18 | ja, Taktart nicht belegt |
| `musik-katakomben` | im Spiel (Ebene) | 60 BPM | 4,000 s (4/4 nicht belegt) | 64,000 s | 16 | ja, Taktart nicht belegt |
| `musik-boss` | im Spiel (Bosskampf, soll in den Vorraum) | 96 BPM | 2,500 s | 40,000 s | 16 | ja |
| `musik-haendler` | im Spiel (Händler) | kein Tempo | – | 40,000 s | – | nein, kein Raster |
| `hub-r18-b` | abgenommen | 120 BPM | 2,000 s | 96,000 s | 48 | ja |
| `ruhig-r21-3` „Marsch“ | abgenommen | 92 BPM | 2,609 s | 104,348 s | 40 | ja (Takt keine ganze Zahl Ticks) |
| `ruhig-r22-4` „Puls“ | abgenommen | 108 BPM | 2,222 s | 106,667 s | 48 | ja (Takt keine ganze Zahl Ticks) |
| `ambience-r25-1` | abgenommen als Grundlage | 60 BPM | 4,000 s | 96,000 s | 24 | ja |
| `ambience-r25-2` | abgenommen als Grundlage | 60 BPM | 4,000 s | 96,000 s | 24 | ja |
| `ambience-r25-3` | abgenommen als Grundlage | 60 BPM | 4,000 s | 96,000 s | 24 | ja |
| `song-r26-1` „Wiegen“ | abgenommen | 90 BPM | 2,667 s | 96,000 s | 36 | ja |
| `song-r26-4` „Hub“ | abgenommen | 120 BPM | 2,000 s | 96,000 s | 48 | ja |
| `song-r27-3-c` „Markt“ | abgenommen | 120 BPM | 2,000 s | 96,000 s | 48 | ja |
| `boss-r43` | abgenommen (Bosskampf) | 120 BPM | 2,000 s | 68,000 s | 34 | ja, aber ein Durchlauf ohne Schleife (siehe Abschnitt 3) |
| Kampf-Schicht (#907) | nicht abgenommen | – | – | – | – | offen |

Anmerkungen:

- `musik-hauptmenue` und `musik-katakomben` (`tools/audio/musik_erzeugen.py`) zählen „60 Schläge/min“ und setzen Akkorde auf Blöcke von 16 Schlägen. Ob ein Takt 4 Schläge hat, sagt das Skript nicht. Die Länge geht in 4-s-Takten auf, aber auch in 1-s-Schlägen; der Takt ist **nicht belegt**.
- `musik-haendler` (`tools/audio/musik_boss_haendler.py`) setzt seine Stimmen in Sekunden ohne Tempo. Die 40 s gehen rechnerisch in 4-s-Takten auf, das ist aber Zufall der runden Länge, kein Raster.
- Die abgenommenen Stücke liegen nur auf dem Branch der Soundtrack-Probe (PR #910, Ordner `design/proben/audio/soundtrack-beat-907/`), noch nicht auf `main`.
- Die Kampf-Schicht über den Katakomben ist noch nicht abgenommen (zuletzt `codex-r4` am 2026-12-15 abgelehnt). Für sie gilt: gleiches Tempo, gleiche Takte und gleiche Länge wie das Stück, über dem sie liegt (heute `musik-katakomben`: 60 BPM, 64 s). Hat die neue Kampf-Schicht ein anderes Tempo, braucht sie eine eigene Grundschicht im selben Tempo, und beide ersetzen `musik-katakomben`.

## 2. Schichten

**Schichten-Paar:** Die Ebenen-Musik besteht aus zwei Dateien gleicher Länge auf demselben Raster: Grundschicht (heute `musik-katakomben`) und Kampf-Schicht. Beide laufen **immer**, vom Anfang der Ebene an, Frame für Frame gemeinsam. Ohne Kampf ist die Kampf-Schicht stumm (Lautstärke 0), sie läuft aber mit. Dadurch kann sie jederzeit passend einsetzen, ohne gesucht oder neu gestartet zu werden.

**Ablauf eines Kampfes:**

1. Core meldet „Kampf beginnt“ (Regel siehe unten).
2. Game wartet bis zur nächsten Taktgrenze und blendet die Kampf-Schicht über einen Takt von 0 auf ihre Lautstärke.
3. Core meldet „Kampf vorbei“.
4. Game wartet bis zur nächsten Taktgrenze und blendet die Kampf-Schicht über einen Takt aus. Vorschlag: frühestens zwei Takte nach dem letzten Kampf-Ereignis, damit kurze Pausen im Kampf die Schicht nicht flackern lassen.

**Wann ist Kampf?** Das entscheidet Core aus dem Spielzustand, nicht Game. Vorschlag: Kampf ist, solange irgendein Gegner einen Spieler bemerkt hat (verfolgt oder angreift); vorbei ist er, wenn das seit einer Nachlaufzeit nicht mehr so ist. Die Nachlaufzeit steht in `assets/balance.json` (Ticks). Ob „bemerkt“ der richtige Auslöser ist oder erst der erste Treffer, ist eine Entscheidung (Liste am Ende).

## 3. Abschnitte (Bossmusik)

### Schnittplan für `boss-r43`

Die Zeiten stammen aus den Bau-Skripten (`runde31/bauen_r31.py`: 120 BPM, 2,0-s-Takt, 34 Takte; `runde42/bauen_r42.py`: Riser von 16 s bis 32 s, Drop bei 32 s, Trommelpause 30–32 s, Hallfahne des Chors bis 41 s; `runde38/bauen_r38.py`: Schlussakkord ab Takt 33, Ausblenden ab 64,5 s; `runde43/bauen_r43.py`: r42-a mit lauterem Chor). Takte zählen ab 1.

| Abschnitt | Takte | Zeit in der Datei | Inhalt | Folge |
|---|---|---|---|---|
| Einstieg (neu, Vorschlag) | 1 neuer Takt | – | ein Takt mit Schlag auf die Eins für den Wechsel aus dem Vorraum (Abschnitt 5); ohne Vorraum entfällt er | Phase-1-Schleife |
| Phase-1-Schleife | 1–8 | 0–16 s | volles Phase-1-Stück ohne Chor | sich selbst, bis Core „Spannung“ sagt; Ausgang an jeder Taktgrenze |
| Spannungs-Abschnitt (neu) | 1 oder 2 neue Takte, aus dem Stoff von Takt 15–16 | um 28–32 s | Chor auf dem Höhepunkt, ausgedünnte Trommeln; schleift | sich selbst, bis Core „Drop“ sagt; Ausgang **nach jedem Schlag** |
| Drop | 17–24 | 32–48 s | Einsatz Phase 2 mit Hallfahne des Chors bis 41 s | Phase-2-Schleife |
| Phase-2-Schleife | 25–32 | 48–64 s | Phase 2 ohne Chor | sich selbst, bis Gorm fällt |
| Ausklang | 33–34 | 64–68 s | Schlussakkord und Ausblenden | Ende (Stille) |

Wichtig für den Schnitt:

- **Nicht aus der fertigen OGG schneiden, sondern aus dem Bau-Skript ausspielen.** Hall und Ausklingen eines Abschnitts reichen in den nächsten hinein; beim harten Schnitt wären sie abgeschnitten, und eine Schleife hätte an der Naht einen Sprung. Das Bau-Skript rendert jeden Abschnitt mit seiner Hallfahne und legt die Fahne einer Schleife auf ihren eigenen Anfang (wie `musik_pruefen.py` es für die heutigen Schleifen prüft).
- **Ob die Phase-1-Schleife (Takte 1–8) und die Phase-2-Schleife (Takte 25–32) nahtlos schleifen, ist nicht belegt.** Das Stück wurde als ein Durchlauf gebaut. Der Audiodesigner prüft es beim Schnitt; der Mensch hört die Nähte ab.
- Der **Spannungs-Abschnitt** ist kein bloßer Ausschnitt: Takt 15–16 schwellen noch an, eine Schleife daraus hätte an der Naht einen Pegelsprung. Er wird als eigene Schleife gebaut, die auf dem Höhepunkt stehen bleibt (gleicher Pegel am Anfang und am Ende). Vorschlag: ein Einstiegstakt, in dem der Chor aus der Phase-1-Schleife heraus anschwillt, dann die Schleife.
- **Ausgang nach jedem Schlag:** Der Drop beginnt mit seinem ersten Takt auf dem Schlag, an dem Gorm wechselt, egal an welcher Stelle der Spannungs-Schleife das ist. Dafür darf die Schleife auf keinem Schlag einen Klang haben, der beim Abbrechen hörbar abreißt (etwa ein über den Schlag gebundener Ton ohne Ausklang), oder Game blendet sie beim Ausgang kurz aus (Vorschlag: 20 ms), während der Drop voll einsetzt. Ob das gut klingt, ist **nicht belegt**; der Audiodesigner prüft es beim Bau mit einer Probe, in der der Drop nach jedem der vier Schläge einsetzt, der Mensch hört sie ab.
- Der lange Riser (Takt 9–16) wird nicht mehr gebraucht; er bleibt im Bau-Skript als Option.
- Nach dem Drop zählt Core das Raster **ab dem Drop neu**: Takt 1 des Drops liegt auf dem Wechsel-Schlag, alle späteren Taktgrenzen (Phase-2-Schleife, Ausklang) zählen ab dort.
- `boss-r43` beginnt heute direkt mit der Phase-1-Schleife (10 ms Einblenden). Ein eigener Einstieg lohnt nur für den Wechsel aus dem Vorraum (Abschnitt 5).

### Wer entscheidet was

Core führt für die Bossmusik einen **Abschnitts-Plan**: welcher Abschnitt an welchem Tick beginnt. Core rechnet den Tick selbst aus seinem Raster (nächste Taktgrenze, beim Drop nächster Schlag) und meldet ihn, bevor er erreicht ist oder spätestens in diesem Tick. Game spielt nach diesem Plan; es entscheidet keinen Wechsel selbst. Die Folge-Spalte der Tabelle sagt, was ohne neuen Eintrag kommt.

Die Phase-1-Schleife darf an jeder Taktgrenze in den Spannungs-Abschnitt wechseln, nicht nur an ihrem Ende; sonst wartet die Spannung bis zu 16 s. Ob der Einstieg in die Spannung nach jedem Takt der Schleife musikalisch passt (Harmonie, Phrase), ist **nicht belegt**; das prüft der Audiodesigner beim Schnitt.

## 4. Die zweite Phase auslösen

Heute fällt Gorm bei halber Lebensenergie (`phase2Health` 0,5 von `maxHealth` 3600) sofort in Phase 2: `Gorm.TakeDamage` setzt `IsInPhase2`, bricht seinen Angriff ab, brüllt 1,5 s (`roarTime`) und schickt `GormRoared`.

### Entscheidung: Spannungs-Abschnitt und Phasenwechsel auf dem Schlag

Der Mensch hat am 2026-12-15 entschieden („Oder lässt sich ein zwischenpart bauen, der je nach timing auf gorm wartet“, „Wie du empfielst“):

1. **Schwelle:** Fällt Gorms Lebensenergie auf die Spannungs-Schwelle (Wert in `assets/balance.json`, Vorschlag 0,6 von `maxHealth`), legt Core den Spannungs-Abschnitt auf die **nächste Taktgrenze** seines Rasters. Am Spiel ändert sich dabei nichts.
2. **Spannung hält:** Der Spannungs-Abschnitt schleift, bis Gorm die Phase wechselt. Wie lange das dauert, hängt vom Spieler ab (wenige Sekunden bis über eine Minute, im Koop kürzer); die Musik wartet, nicht das Spiel.
3. **Phasenwechsel rastet ein:** Erreicht Gorm 50 % in Tick T, wechselt er nicht sofort, sondern im **nächsten Schlag-Tick P** seines Rasters (P ≥ T; liegt T genau auf einem Schlag, ist P = T). Bei 120 BPM wartet er höchstens 29 Ticks (0,48 s). Bis P bleibt er in Phase 1, greift weiter an und nimmt Schaden wie bisher.
4. **Drop auf P:** In Tick P geschieht alles, was heute bei 50 % geschieht (`IsInPhase2`, Angriff abbrechen, Brüllen 1,5 s, `GormRoared`), und der Drop beginnt auf genau diesem Tick.
5. Das lange Brüllen und die Frage nach Schaden während des Brüllens entfallen.

**Randfälle (Vorschläge):**

- **Großer Treffer über beide Schwellen:** Fällt Gorm in einem Treffer von über 60 % unter 50 %, ist der Spannungs-Abschnitt noch nicht gelaufen. Der Drop beginnt trotzdem auf P, direkt aus der Phase-1-Schleife. Dafür braucht auch die Phase-1-Schleife einen Ausgang nach jedem Schlag in den Drop (prüft der Audiodesigner, **nicht belegt**). Die Alternative, Gorm bis zur Taktgrenze warten zu lassen (bis 2 s), widerspräche Punkt 3.
- **Gorm fällt vor P:** Stirbt Gorm in den höchstens 29 Ticks bis P, gibt es keine Phase 2; Core legt den Ausklang auf die nächste Taktgrenze.
- **Koop:** Alles hängt nur am Spielzustand und am Tick; jeder Rechner kommt auf dasselbe P.

### Verworfene Wege

- **(a) Langer Riser ab einer Schwelle**, Drop auf die Taktgrenze nach dem Phasenwechsel: Der 16-s-Riser endet fast nie zum Phasenwechsel, weil die Zeit von 60 % bis 50 % vom Spieler abhängt. Die Halteschleife, die das retten müsste, ist im Grunde der gewählte Spannungs-Abschnitt.
- **(b) Gorm brüllt, bis ein kurzer Riser endet:** Drop sicher auf dem Wechsel, aber mehrere Sekunden ohne Angriff und die offene Frage, ob Gorm dabei Schaden nimmt. Der Mensch hat zuerst „Gorm wartet auf den drop“ gewählt und dann durch den Spannungs-Abschnitt ersetzt.
- **(c) Kurzer Riser erst nach dem Phasenwechsel:** Spiel unverändert, aber der Drop kommt erst Sekunden nach dem Wechsel und läutet ihn nicht ein.

## 5. Übergänge zwischen Räumen

Zwei Arten von Übergang:

- **Überblenden auf dem Raster:** Das neue Stück beginnt an einer Taktgrenze des alten mit seinem ersten Takt; das alte blendet über einen Takt aus. Geht nur zwischen Stücken mit Raster; klingt gut, wenn die Tempi gleich oder verwandt sind.
- **Freies Überblenden** (wie heute): Das alte Stück blendet aus (`MusicFadeOutSeconds` 1,5 s), das neue beginnt von vorn und blendet ein (`MusicFadeInSeconds` 3 s). Für Stücke ohne Raster und für Wechsel, bei denen ohnehin ein Schnitt im Bild ist (Laden, Tod).

| Wechsel | Was gilt | Warum |
|---|---|---|
| Titel → Katakomben | frei überblenden (wie heute) | Zwischen Titel und Ebene liegt ein Ladeschnitt; ein Musik-Schnitt fällt dort nicht auf. |
| Katakomben ↔ Kampf | Schicht ein-/ausblenden (Abschnitt 2) | gleiches Raster, kein Stückwechsel |
| Katakomben → Händler | frei überblenden, aber Beginn an der nächsten Taktgrenze der Katakomben | Der Händler hat kein Raster; der Start auf der Taktgrenze verhindert nur, dass die Katakomben mitten im Takt abreißen. |
| Händler → Katakomben | frei überblenden; die Katakomben (beide Schichten) beginnen von vorn | wie heute; Fortsetzen an der alten Stelle wäre möglich, bringt aber nichts Hörbares |
| Katakomben → Boss-Vorraum (`musik-boss`, 96 BPM) | auf dem Raster überblenden: Vorraum beginnt an einer Taktgrenze der Katakomben, Katakomben blenden über einen Takt aus | Der Mensch will `musik-boss` im Vorraum („Läuft in der Jetzigen form im Vorraum“). Ob das Spiel einen Vorraum als eigenen Bereich kennt, ist offen (siehe Liste). |
| Boss-Vorraum → Bosskampf (`boss-r43`, 120 BPM) | Schnitt an der Taktgrenze mit Einsatz: an der nächsten Taktgrenze von `musik-boss` beginnt der Einstieg von `boss-r43`, `musik-boss` endet dort mit einem Takt Ausblenden | Der Mensch will, dass es „in eine intensivere … Version über[geht]“. Das Tempo wechselt (96 → 120), ein gleitender Übergang ist nicht möglich; ein Wechsel auf der Eins mit dem Schließen der Tür klingt gewollt. Vorschlag: Das Bau-Skript gibt dem Einstieg einen Schlag auf die Eins. |
| Bosskampf → Sieg | Ausklang an der nächsten Taktgrenze, dann Stille; die Ebenen-Musik kehrt erst beim Verlassen des Bossraums frei überblendet zurück | Der Schlussakkord von `boss-r43` ist schon gebaut. |
| Tod / Rückkehr zum Titel | frei überblenden (wie heute) | Schnitt im Bild |

Ein **kurzes Übergangsstück** (eigene Datei zwischen zwei Stücken) braucht nach diesem Plan kein Wechsel. Kommt eines dazu, ist es ein weiterer Abschnitt mit Folge in der Tabelle.

## 6. Aufteilung Core und Game

**Core entscheidet, Game spielt** (ADR 0003: alles, was das Spiel verändert, kommt als Eingabe in den Tick; Klang folgt Ereignissen aus Core).

**Core:**

- Die **Stück-Tabelle** (Abschnitt 1) mit Abschnitten und Folge-Abschnitten, als Tabelle, nicht als Zweige in einer Methode.
- Der **Musik-Wunsch** wächst: Stück, Lautstärke je Schicht, Abschnitts-Plan (Abschnitt und Start-Tick). `MusicMixer` und `RunMusic` bleiben die Stellen, die aus Ereignissen den Wunsch bilden; neue Ereignisse (Kampf beginnt/endet, Spannung, Drop, Gorm fällt) kommen als Einträge in die bestehende Ereignis-Tabelle.
- Die **Musik-Uhr** (unten) im Spielzustand, ohne Zufall und ohne `static`.
- Werte in `assets/balance.json`: Nachlaufzeit des Kampfes, Spannungs-Schwelle, Einblend- und Ausblend-Längen in Takten.

**Game:**

- Ein **eigener Musik-Mischer**: ein einziger Raylib-`AudioStream`, den Game Block für Block selbst füllt. Er dekodiert die Abschnitte beim Laden in den Speicher (`LoadWave`, `LoadWaveSamples`; etwa 0,35 MB je Sekunde Stereo, also rund 24 MB für `boss-r43` und 45 MB für das Katakomben-Paar), mischt die Schichten selbst und hängt Abschnitte auf den Frame genau aneinander.
- Die heutigen Raylib-`Music`-Streams bleiben für Geräusch-Schleifen (`SoundLoops`), dort stört weder Versatz noch Lücke.
- Puffer: Vorschlag 4096 Frames je Teilpuffer (zwei Teilpuffer, zusammen 186 ms).

### Welche Uhr den Schlag vorgibt

**Core ist die einzige Uhr.** Gezählt wird `GameWorld.Ticks`: Der Zähler steigt nur in Ticks, die wirklich laufen (in der Pause kehrt `GameWorld.Tick` vorher zurück). Core speichert für das laufende Stück den **Start-Tick S** und für jeden Abschnitt seinen Start-Tick. Taktgrenzen liegen bei S + k × Takt-Ticks, Schläge bei S + k × Schlag-Ticks (bei 120 BPM 120 und 30). Core liest nie die Wiedergabe-Position, und keine Spielregel wartet auf Game. Damit hält ADR 0003: Im Koop rechnet jeder Rechner aus demselben Zustand denselben Schlag.

**Game folgt Core.** Ein Tick dauert bei 44 100 Hz genau 735 Frames (bei 48 000 Hz genau 800). Game rechnet in jedem Bild die **Soll-Position** des Mischers: (aktueller Tick − S) × 735 Frames, dazu der Bruchteil des angebrochenen Ticks (`TickAccumulator.Alpha`). Beim Füllen eines Blocks vergleicht es, wo es nach seinem eigenen Zählen weiterschreiben würde, mit der Soll-Position für den Zeitpunkt, an dem dieser Block hörbar wird (Soll-Position plus die Frames, die noch im Puffer warten). Liegt die Abweichung über einer Toleranz (Vorschlag 20 ms = 882 Frames), springt Game an der nächsten Schlag-Grenze auf die Soll-Position, mit einer kurzen Überblendung (Vorschlag 5 ms). Kleinere Abweichungen bleiben stehen; so springt die Musik nicht bei jedem Ruckeln.

Die vier Abläufe:

- **Startpunkt des Boss-Stücks:** Core legt S selbst fest. Beim Wechsel aus dem Vorraum ist S die nächste Taktgrenze von `musik-boss` nach Core-Zählung (das Vorraum-Stück hat 150 Ticks je Takt und damit ebenfalls einen Start-Tick in Core); ohne Vorraum ist S der Tick, in dem der Bosskampf beginnt (harter Schnitt mit dem Einstiegs-Takt). Game startet das Stück, wenn der Tick S erreicht ist, und setzt die erste Soll-Position auf 0. Was zwischen dem Melden und dem Hörbarwerden liegt (Puffer, Gerät), holt die Nachführung oben ein.
- **Stockung:** Beide Richtungen kommen vor. Hängt das Bild, verwirft `TickAccumulator` alles über 5 Ticks je Bild (nach 300 ms Hänger läuft Core nur rund 83 ms weiter); dann liegt **Core hinter der Musik**, wenn die Musik weiterlief. Läuft der Puffer leer (gemessen: 300 ms Stockung → 162 bis 255 ms Aussetzer), spielt die Musik danach verzögert weiter; dann liegt **die Musik hinter Core**. Wie beides zusammen ausgeht, hängt davon ab, wie lang der Hänger ist und ob die Soundkarte in dieser Zeit noch Puffer hatte; nach einem Hänger von 300 ms verliert Core rund 217 ms und die Musik 162 bis 255 ms, der Unterschied läge rechnerisch zwischen 55 ms (Core hinten) und 38 ms (Musik hinten). Das ist **nicht belegt**: Die beiden Zahlen stammen aus getrennten Rechnungen, die Messung hat Core-Ticks und Mischer nicht zusammen laufen lassen. In beiden Fällen gilt: Game springt an der nächsten Schlag-Grenze auf Core. Musik vor Core heißt, Game wiederholt nichts, sondern springt zurück; Musik hinter Core heißt, Game überspringt Frames.
- **`--speed`** (Testwerkzeug aus Issue #1032): Core läuft schneller als die echte Zeit, die Musik nicht. Die Nachführung springt dann bei jeder Schlag-Grenze, die Musik klingt zerhackt. Das ist für ein Testwerkzeug hinnehmbar; Vorschlag: Bei `--speed` ungleich 1 spielt Game die Musik ohne Nachführung oder gar nicht. Für `--speed` gibt es keine Zusage.
- **Pause im Esc-Menü:** Core tickt nicht (`GameWorld.Tick` kehrt bei `Paused` vorher zurück, `Ticks` steht), und Game hält den Mischer an, wie es heute den `Music`-Stream anhält (`MusicMix.Paused`). Beim Weiterspielen laufen beide vom selben Stand weiter; die Blöcke, die beim Anhalten im Puffer standen, spielen zuerst. Ob `PauseAudioStream` den Puffer verlustfrei hält, ist **nicht belegt** (nicht gemessen); wenn nicht, holt die Nachführung es ein. Im Koop steht die Welt erst, wenn alle pausieren; solange einer weiterspielt, läuft die Musik weiter (leiser, wie heute im Menü).

**Was zugesichert ist und was nicht:**

- **Zugesichert, durch Tests in Core prüfbar:** Spannung beginnt genau auf einer Taktgrenze, Phasenwechsel und Drop genau auf einem Schlag des Core-Rasters, auf den Tick. Das hängt nicht an der Wiedergabe und ist auf jedem Rechner gleich.
- **Ziel, nicht belegt:** Nach dem Nachführen liegt der hörbare Schlag höchstens um die Toleranz (Vorschlag 20 ms) plus die Unsicherheit, wann ein Block wirklich hörbar wird, neben dem Core-Schlag. Diese Unsicherheit ist höchstens ein Teilpuffer (4096 Frames = 93 ms) plus die Latenz des Geräts, die niemand gemessen hat. Kleinere Teilpuffer verkleinern sie, erhöhen aber die Gefahr von Aussetzern; beides misst die Game-Sitzung beim Einbau.
- **Ohne Zusage:** der Zeitraum zwischen einer Stockung und der nächsten Schlag-Grenze (bis 0,5 s), und `--speed`.

## 7. Messung: Was kann Raylib?

**Aufbau** (Ordner `design/proben/audio/musik-architektur-1202/`, nicht Teil der Solution): ein kleines C#-Programm mit Raylib-cs 8.1.0 (dieselbe Fassung wie das Spiel, kein neues Paket). Es öffnet kein Fenster, setzt die Gesamtlautstärke auf 0 und schneidet mit `AttachAudioMixedProcessor` den gemischten Ausgang mit, bevor die Gesamtlautstärke wirkt. Hörbar war nichts. Die Testsignale erzeugt es selbst (WAV, dazu OGG über ffmpeg):

- Klick-Spuren: alle 0,5 s ein kurzer Impuls, eine Datei nur links, eine nur rechts. Der Abstand der Impulse im Mitschnitt ist der Versatz der beiden Streams.
- Abschnitte: 2,0 s gleichbleibender Pegel 0,5 (A) und 0,3 (B). Die Frames mit Stille zwischen A und B sind die Lücke; Frames mit beiden zugleich wären Überlappung.

Je Versuch 10 Durchläufe mit zufälligem Startzeitpunkt (Versuch 3c: 3 Durchläufe), die Hauptschleife läuft wie im Spiel etwa 60-mal je Sekunde. Gerät: 44 100 Hz. Die Zahlen unten stammen aus den zwei Läufen, deren Rohausgabe beiliegt (Lauf 2 und 3, siehe unten). Ein erster Lauf vor einer Korrektur der Auswertung ist nicht gespeichert; seine Zahlen sind nicht nachprüfbar und hier nicht verwendet.

| Versuch | Ergebnis |
|---|---|
| Zwei `Music`-Streams im selben Bild gestartet (WAV / OGG / mit 300 ms Stockung) | meist 0 Frames Versatz, aber in 5 von 60 Durchläufen genau 441 Frames = **10 ms**. Deutung (nicht geprüft): Das Gerät mischt zwischen den beiden `PlayMusicStream`-Aufrufen einen Block. |
| Zweiter `Music`-Stream später zugeschaltet, per `SeekMusicStream` auf die Position des ersten | **2,0 bis 22,0 ms** Versatz, je Durchlauf anders |
| Abschnitt an Abschnitt mit zwei `Music`-Streams, B startet, wenn A fertig ist | **140 bis 170 ms** Stille (WAV und OGG gleich) |
| dasselbe, B startet, wenn `GetMusicTimePlayed(A)` das Ende erreicht | in 15 von 20 Durchläufen startete B nicht (gemessen ist nur das); sonst 130 ms Stille. Deutung (nicht geprüft): A meldet sein Ende über `GetMusicTimePlayed` nie. |
| Abschnitt an Abschnitt im eigenen `AudioStream` (OGG dekodiert) | **0 Frames** Lücke, 0 Überlappung, in allen 20 Durchläufen |
| dasselbe mit 300 ms Stockung kurz vor der Grenze | 0 Frames Lücke an der Grenze, in allen 20 Durchläufen; die Stockung selbst gibt 7 163 bis 11 259 Frames (162 bis 255 ms) Aussetzer, danach läuft die Musik verzögert weiter |
| Zwei Schichten im eigenen `AudioStream` gemischt, mit 300 ms Stockung | **0 Frames** Versatz, in allen 6 Durchläufen |
| Länge nach dem Dekodieren (OGG, 2-s-Abschnitt) | 88 200 Frames, genau wie geschrieben |

**Ergebnis:** Raylibs `Music`-Streams taugen für ein einzelnes Stück, aber weder für zwei synchrone Schichten (bis 10 ms Versatz, beim Zuschalten bis 22 ms) noch für lückenlose Abschnitte (130 bis 170 ms Stille, oder B startet gar nicht). Der Ausweg ist der eigene Mischer über einen `AudioStream`, ohne neues Paket; er schafft beides auf den Frame genau. Eine Lehre aus dem Versuch: Blöcke, die vor `PlayAudioStream` in den Stream geschrieben wurden, gingen verloren (8192 Frames); erst starten, dann füllen.

Die Rohausgaben stehen in `design/proben/audio/musik-architektur-1202/messung-ausgabe-lauf2.txt` und `messung-ausgabe-lauf3.txt`; alle Zahlen der Tabelle lassen sich dort nachzählen.

**Nicht belegt:** wie Core-Uhr und Mischer nach einer Stockung zueinander stehen (Abschnitt 6), die Latenz des Geräts, ob `PauseAudioStream` den Puffer hält, wie der eigene Mischer mit echter Musik klingt (die Messung nutzt Testsignale; die Leitung kann nicht hören), ob die Schleifen von `boss-r43` nahtlos sind, wie viel Rechenzeit das Mischen im Spiel kostet (geschätzt gering: zwei Additionen je Frame), und ob ein Gerät mit 48 000 Hz anders reagiert (gemessen nur mit 44 100 Hz).

## 8. Offene Entscheidungen für den Menschen

1. **Wann ist „Kampf“ für die Kampf-Schicht?** Vorschlag: sobald ein Gegner einen Spieler bemerkt hat, bis eine Nachlaufzeit ohne Gegner-Aufmerksamkeit vergangen ist. Alternative: erst ab dem ersten Treffer.
2. **Boss-Vorraum:** Soll `musik-boss` in einem eigenen Vorraum laufen (wie im Urteil gewünscht)? Dann braucht das Spiel einen Vorraum als Bereich, das ist ein eigenes Issue.
3. **Tempo der Kampf-Schicht:** Sie muss das Tempo ihrer Grundschicht haben. Bleibt `musik-katakomben` (60 BPM) die Grundschicht, oder wird beides neu gebaut?

Die Spannungs-Schwelle (Vorschlag 60 %) ist ein Balancing-Wert; die Leitung setzt ihn vorläufig, der Mensch beurteilt ihn im Spieltest.

## 9. Vorschlag für die Einbau-Issues

In dieser Reihenfolge; 2 und 3 können parallel laufen, weil sie verschiedene Dateien anfassen.

1. **Core: Stück-Tabelle, Musik-Uhr und Musik-Wunsch mit Schichten und Abschnitts-Plan.** Tabelle der Stücke mit Raster und Abschnitten, Start-Tick je Stück und Abschnitt, Wunsch um Schicht-Lautstärken und Abschnitts-Plan erweitert, Ereignisse für Kampf beginnt/endet. Tests treiben den Wunsch tickweise, auch über eine Pause. Risikoklasse mittel.
2. **Game: eigener Musik-Mischer über `AudioStream`, der Core folgt.** Ersetzt den einen `Music`-Stream im `SoundPlayer` für die Musik; dekodiert beim Laden, mischt Schichten, spielt den Abschnitts-Plan lückenlos ab und führt die Position nach Core-Ticks nach (Abschnitt 6). Misst dabei Toleranz, Puffergröße und Versatz nach einer Stockung und trägt die Zahlen hier nach. Prüft die Prüfsummen wie heute (`audio.sha256`). Risikoklasse mittel.
3. **Audio: `boss-r43` in Abschnitte schneiden und den Spannungs-Abschnitt bauen.** Aus den Bau-Skripten ausspielen, mit Hallfahnen; Nähte der Schleifen prüfen; Ausgang in den Drop nach jedem Schlag (aus der Spannungs-Schleife und aus der Phase-1-Schleife). Hörprobe der Nähte und der vier Ausgänge beim Menschen. Eintrag in `assets/HERKUNFT.md`.
4. **Core: Spannungs-Schwelle und Gorms Phasenwechsel auf den Schlag einrasten:** Schwelle in `balance.json`, Phasenwechsel im nächsten Schlag-Tick, Randfälle aus Abschnitt 4 als eigene Tests. Risikoklasse hoch (Tick-Reihenfolge des Bosskampfs).
5. **Audio: Kampf-Schicht über der Grundschicht** auf demselben Raster bauen (gehört zu #907), danach einbauen: Kampf-Erkennung in Core, Schicht im Mischer. Hörprobe vor dem Einbau.
6. **Übergänge zwischen Räumen** nach Abschnitt 5, sobald 1 und 2 gemergt sind; der Boss-Vorraum nur, wenn der Mensch ihn will.
