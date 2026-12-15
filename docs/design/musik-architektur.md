# Musik-Architektur – wie Stücke ineinander übergehen

**Stand:** 2026-12-15, Entwurf zu Issue #1202. Nach diesem Konzept werden alle weiteren Stücke gebaut und eingebaut. Was mit „Vorschlag“ markiert ist, entscheidet der Mensch (Liste am Ende).

Auftrag des Menschen vom 2026-12-15: Stücke sollen nahtlos ineinander übergehen, und die Bossmusik soll in Phasen zerschnitten werden, die rechtzeitig ausgelöst werden, um die zweite Phase einzuläuten.

## Kurzfassung

1. **Raster:** Jedes Stück hat einen Eintrag in einer Tabelle in Core: Tempo, Schläge je Takt, Länge in Takten, Abschnitte. Jeder Wechsel geschieht an einer Taktgrenze.
2. **Schichten:** Katakomben und Kampf sind zwei gleich lange Dateien auf demselben Raster, die immer zusammen laufen. Der Kampf blendet nur die Lautstärke der Kampf-Schicht hoch, ab der nächsten Taktgrenze, über einen Takt.
3. **Abschnitte:** Die Bossmusik besteht aus Abschnitten (Einstieg, Phase-1-Schleife, Riser, Drop, Phase-2-Schleife, Ausklang). Core sagt, welcher als nächster kommt; Game hängt ihn ohne Lücke an.
4. **Auslösen:** Vorschlag Weg (b) mit kurzem Riser: Gorm brüllt bei halber Lebensenergie und bleibt im Brüllen, bis der Drop kommt (4 bis 6 s). Die Dauer rechnet Core in Ticks, nicht aus der Wiedergabe.
5. **Game spielt mit einem eigenen Mischer:** Die Messung zeigt, dass zwei Raylib-Musik-Streams nicht verlässlich gemeinsam starten (in 7 von 60 Durchläufen 10 ms Versatz) und dass ein Stream nicht lückenlos an den nächsten anschließt (130 bis 170 ms Stille). Ein eigener `AudioStream`, den Game selbst füllt, schafft beides auf den Abtastwert genau (0 Frames Versatz, 0 Frames Lücke).

## Begriffe

- **Takt:** die Einheit, in der Musik zählt. Bei 120 Schlägen je Minute (BPM) und vier Schlägen je Takt (4/4) dauert ein Takt 2,0 s.
- **Taktgrenze:** der Anfang eines Taktes. Wechsel dort klingen gewollt, Wechsel mitten im Takt klingen wie ein Fehler.
- **Raster:** die Taktgrenzen eines Stücks, gezählt ab seinem Anfang.
- **Schicht** (englisch *layer* oder *stem*): ein Teil der Musik als eigene Datei, der mit anderen Schichten gleichzeitig läuft, etwa Trommeln über einer Grundfläche.
- **Abschnitt:** ein zusammenhängendes Stück einer Datei von Taktgrenze zu Taktgrenze, etwa die Phase-1-Schleife des Bosses.
- **Riser:** ein Klang, der über einige Takte anschwillt und Spannung aufbaut, bei `boss-r43` ein Chor.
- **Drop:** der Moment nach dem Riser, an dem die volle Musik einsetzt.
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
3. **Neue Stücke mit Abschnitten oder Schichten** wählen ein Tempo, bei dem ein Takt eine ganze Zahl von Ticks dauert (ein Tick ist 1/60 s): Dann kann Core die Taktgrenzen selbst zählen, ohne Rundung. Das gilt für 60, 90, 96 und 120 BPM (240, 160, 150 und 120 Ticks je 4/4-Takt), nicht für 92 oder 108 BPM. Ruhige Stücke ohne Abschnitte dürfen jedes Tempo haben.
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
| Phase-1-Schleife | 1–8 | 0–16 s | volles Phase-1-Stück ohne Chor | sich selbst, bis Core „Riser“ sagt |
| Riser lang | 9–16 | 16–32 s | Phase 1 mit anschwellendem Chor, Takt 16 ohne Kick und Hi-Hat | Drop |
| Riser kurz (neu) | 15–16 | 28–32 s | letzte zwei Riser-Takte mit Trommelpause | Drop |
| Drop | 17–24 | 32–48 s | Einsatz Phase 2 mit Hallfahne des Chors bis 41 s | Phase-2-Schleife |
| Phase-2-Schleife | 25–32 | 48–64 s | Phase 2 ohne Chor | sich selbst, bis Gorm fällt |
| Ausklang | 33–34 | 64–68 s | Schlussakkord und Ausblenden | Ende (Stille) |

Wichtig für den Schnitt:

- **Nicht aus der fertigen OGG schneiden, sondern aus dem Bau-Skript ausspielen.** Hall und Ausklingen eines Abschnitts reichen in den nächsten hinein; beim harten Schnitt wären sie abgeschnitten, und eine Schleife hätte an der Naht einen Sprung. Das Bau-Skript rendert jeden Abschnitt mit seiner Hallfahne und legt die Fahne einer Schleife auf ihren eigenen Anfang (wie `musik_pruefen.py` es für die heutigen Schleifen prüft).
- **Ob die Phase-1-Schleife (Takte 1–8) und die Phase-2-Schleife (Takte 25–32) nahtlos schleifen, ist nicht belegt.** Das Stück wurde als ein Durchlauf gebaut. Der Audiodesigner prüft es beim Schnitt; der Mensch hört die Nähte ab.
- Der **kurze Riser** ist kein bloßer Ausschnitt: Bei 28 s ist der Chor schon laut, ein Einsatz mitten im Anschwellen klingt abgeschnitten. Er wird als eigene Zwei-Takt-Fassung gebaut (Chor schwillt in 4 s statt 16 s an).
- `boss-r43` beginnt heute direkt mit der Phase-1-Schleife (10 ms Einblenden). Ein eigener Einstieg lohnt nur für den Wechsel aus dem Vorraum (Abschnitt 5).

### Wer entscheidet was

Core führt für die Bossmusik einen **Abschnitts-Wunsch**: welcher Abschnitt als nächster kommt. Game spielt den laufenden Abschnitt zu Ende (bei einer Schleife: bis zum Ende des laufenden Durchlaufs, bei langen Schleifen bis zur nächsten Taktgrenze, an der ein Abschnitt enden darf) und hängt den gewünschten Abschnitt ohne Lücke an. Die Folge-Spalte der Tabelle sagt, was ohne neuen Wunsch kommt.

Vorschlag: Abschnitte, die nicht schleifen (Riser, Drop, Ausklang), dürfen an jeder Taktgrenze der Schleife beginnen, nicht nur am Schleifenende. Sonst wartet der Riser bis zu 16 s. Ob der Riser musikalisch nach jedem Takt der Schleife passt (Harmonie, Phrase), ist nicht belegt; das prüft der Audiodesigner beim Schnitt.

## 4. Riser rechtzeitig auslösen

Heute fällt Gorm bei halber Lebensenergie (`phase2Health` 0,5 von `maxHealth` 3600) sofort in Phase 2: `Gorm.TakeDamage` setzt `IsInPhase2`, bricht seinen Angriff ab, brüllt 1,5 s (`roarTime`) und schickt `GormRoared`. Der lange Riser von `boss-r43` dauert 16 s, der Drop soll mit dem Phasenwechsel zusammenfallen.

### (a) Riser startet bei einer Schwelle knapp über der halben Lebensenergie

Core meldet bei etwa 60 % „Riser“; der Drop fällt auf die Taktgrenze nach `GormRoared`.

- Vorteil: Das Spiel bleibt, wie es ist; der lange Riser klingt so, wie er abgenommen wurde.
- Nachteil: Die Zeit von 60 % bis 50 % hängt vom Spieler ab. 360 Lebenspunkte sind mit einer starken Waffe in wenigen Sekunden weg, ein vorsichtiger Spieler braucht eine Minute; im Koop teilen sich mehrere Spieler den Schaden. Der Riser endet also fast nie zum Phasenwechsel. Kommt die 50 % zu früh, bricht der Riser ab; kommt sie zu spät, braucht es eine Halteschleife auf dem Höhepunkt (ein weiterer Abschnitt, der schwer gut klingt).
- Aufwand: Schwelle in `balance.json`, Halteschleife bauen.

### (b) Gorm wechselt die Phase erst, wenn der Riser endet

Bei halber Lebensenergie brüllt Gorm wie heute, bleibt aber im Brüllen, bis der Drop kommt; erst dann beginnt Phase 2. Core rechnet die Dauer in Ticks: bis zur nächsten Taktgrenze und dann die Länge des Risers. Diese Länge in Takten (Vorschlag: 2 Takte, also der kurze Riser, 4 s) steht in `assets/balance.json`; daraus ergibt sich das Brüllen mit 4 bis 6 s statt 1,5 s.

- Vorteil: Der Drop sitzt immer genau auf dem Phasenwechsel, bei jedem Spieler und im Koop. Das Brüllen wird zum Ereignis, das man sieht und hört.
- Nachteil: Das Spiel ändert sich: 4 bis 6 s, in denen Gorm nicht angreift. Ob er in dieser Zeit Schaden nimmt, muss festgelegt werden (Vorschlag: ja, aber er fällt nicht unter die halbe Lebensenergie, bis Phase 2 beginnt; heute gibt es keine Unverwundbarkeit). Der lange Riser (16 s) passt nicht, das wäre zu lang zum Warten.
- Aufwand: Gorm bekommt ein längeres Brüllen, Core eine Musik-Uhr in Ticks (Abschnitt 6), der kurze Riser muss gebaut werden.

### (c) Kurze Riser-Fassungen für späte Auslösung

Gorm wechselt sofort wie heute. Die Musik spielt ab `GormRoared` einen kurzen Riser (2 Takte) und setzt den Drop auf die Taktgrenze danach.

- Vorteil: Das Spiel bleibt, wie es ist. Kein Warten.
- Nachteil: Der Drop kommt 4 bis 6 s **nach** dem Brüllen. Phase 2 ist dann schon im Gange; die Musik erzählt den Wechsel zu spät nach, statt ihn einzuläuten.
- Aufwand: nur der kurze Riser.

### Empfehlung: (b) mit dem kurzen Riser

Nur bei (b) fällt der Drop sicher auf den Phasenwechsel, und das ist genau, was der Auftrag will („rechtzeitig getriggert, um die zweite Phase einzuläuten“). Die Dauer ist ein Balancing-Wert in Ticks, Core hängt dabei nicht an der Wiedergabe. Der Preis ist ein längeres Brüllen, das der Mensch im Spieltest beurteilt. Der lange Riser bleibt als Option für ein späteres Stück, falls Phase 2 einmal an etwas Vorhersehbarem hängt (etwa einer Zeit statt Schaden).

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
- Der **Musik-Wunsch** wächst: Stück, Lautstärke je Schicht, gewünschter nächster Abschnitt. `MusicMixer` und `RunMusic` bleiben die Stellen, die aus Ereignissen den Wunsch bilden; neue Ereignisse (Kampf beginnt/endet, Riser, Drop, Gorm fällt) kommen als Einträge in die bestehende Ereignis-Tabelle.
- Nur für Weg (b): eine **Musik-Uhr in Ticks**, die ab dem Start des Bossstücks Taktgrenzen zählt (120 Ticks je Takt bei 120 BPM). Aus ihr rechnet Core, wann der Drop kommt, und beendet Gorms Brüllen genau dann. Die Uhr läuft im Spielzustand, ohne Zufall und ohne `static`; im Koop rechnet jeder Rechner dasselbe.
- Werte in `assets/balance.json`: Nachlaufzeit des Kampfes, Riser-Länge in Takten, Einblend- und Ausblend-Längen in Takten.

**Game:**

- Ein **eigener Musik-Mischer**: ein einziger Raylib-`AudioStream`, den Game Block für Block selbst füllt. Er dekodiert die Abschnitte beim Laden in den Speicher (`LoadWave`, `LoadWaveSamples`; etwa 0,35 MB je Sekunde Stereo, also rund 24 MB für `boss-r43` und 45 MB für das Katakomben-Paar), mischt die Schichten selbst und hängt Abschnitte auf den Frame genau aneinander. Er zählt seine Position in Frames und setzt jeden Wechsel auf die nächste Taktgrenze in Frames.
- Die heutigen Raylib-`Music`-Streams bleiben für Geräusch-Schleifen (`SoundLoops`), dort stört weder Versatz noch Lücke.
- Puffer: Vorschlag 4096 Frames je Teilpuffer (zwei Teilpuffer, zusammen 186 ms). Stockt das Spiel länger als der Puffer, setzt die Musik aus und läuft danach verzögert weiter (gemessen: 300 ms Stockung → 162 bis 255 ms Aussetzer). Die Schichten bleiben dabei untereinander synchron, weil sie in einem Stream gemischt sind. Gegenüber der Musik-Uhr in Core liegt die Musik dann um den Aussetzer zurück; Game holt das an der nächsten Abschnittsgrenze nach, indem es den neuen Abschnitt um so viele Frames später beginnt (Vorschlag, nicht gemessen).

## 7. Messung: Was kann Raylib?

**Aufbau** (Ordner `design/proben/audio/musik-architektur-1202/`, nicht Teil der Solution): ein kleines C#-Programm mit Raylib-cs 8.1.0 (dieselbe Fassung wie das Spiel, kein neues Paket). Es öffnet kein Fenster, setzt die Gesamtlautstärke auf 0 und schneidet mit `AttachAudioMixedProcessor` den gemischten Ausgang mit, bevor die Gesamtlautstärke wirkt. Hörbar war nichts. Die Testsignale erzeugt es selbst (WAV, dazu OGG über ffmpeg):

- Klick-Spuren: alle 0,5 s ein kurzer Impuls, eine Datei nur links, eine nur rechts. Der Abstand der Impulse im Mitschnitt ist der Versatz der beiden Streams.
- Abschnitte: 2,0 s gleichbleibender Pegel 0,5 (A) und 0,3 (B). Die Frames mit Stille zwischen A und B sind die Lücke; Frames mit beiden zugleich wären Überlappung.

Je Versuch 10 Durchläufe mit zufälligem Startzeitpunkt, das ganze Programm zweimal gelaufen (Zahlen unten aus beiden Läufen), die Hauptschleife läuft wie im Spiel etwa 60-mal je Sekunde. Gerät: 44 100 Hz.

| Versuch | Ergebnis |
|---|---|
| Zwei `Music`-Streams im selben Bild gestartet (WAV / OGG / mit 300 ms Stockung) | meist 0 Frames Versatz, aber in 7 von 60 Durchläufen genau 441 Frames = **10 ms** (das Gerät mischt zwischen den beiden `PlayMusicStream`-Aufrufen einen Block) |
| Zweiter `Music`-Stream später zugeschaltet, per `SeekMusicStream` auf die Position des ersten | **1,6 bis 21,6 ms** Versatz, je Durchlauf anders |
| Abschnitt an Abschnitt mit zwei `Music`-Streams, B startet, wenn A fertig ist | **140 bis 170 ms** Stille (WAV und OGG gleich) |
| dasselbe, B startet, wenn `GetMusicTimePlayed(A)` das Ende meldet | in 12 von 20 Durchläufen meldet A sein Ende nie, B startet gar nicht; sonst 130 ms Stille |
| Abschnitt an Abschnitt im eigenen `AudioStream` (OGG dekodiert) | **0 Frames** Lücke, 0 Überlappung, in allen 20 Durchläufen |
| dasselbe mit 300 ms Stockung kurz vor der Grenze | 0 Frames Lücke an der Grenze; die Stockung selbst gibt 7 163 bis 11 259 Frames (162 bis 255 ms) Aussetzer, danach läuft die Musik verzögert weiter |
| Zwei Schichten im eigenen `AudioStream` gemischt, mit 300 ms Stockung | **0 Frames** Versatz |
| Länge nach dem Dekodieren (OGG, 2-s-Abschnitt) | 88 200 Frames, genau wie geschrieben |

**Ergebnis:** Raylibs `Music`-Streams taugen für ein einzelnes Stück, aber weder für zwei synchrone Schichten (bis 10 ms Versatz, beim Zuschalten bis 22 ms) noch für lückenlose Abschnitte (130–170 ms Stille). Der Ausweg ist der eigene Mischer über einen `AudioStream`, ohne neues Paket; er schafft beides auf den Frame genau. Eine Lehre aus dem Versuch: Blöcke, die vor `PlayAudioStream` in den Stream geschrieben wurden, gingen verloren (8192 Frames); erst starten, dann füllen.

Die Rohausgabe des zweiten Laufs steht in `design/proben/audio/musik-architektur-1202/messung-ausgabe.txt`.

**Nicht belegt:** wie der eigene Mischer mit echter Musik klingt (die Messung nutzt Testsignale; die Leitung kann nicht hören), ob die Schleifen von `boss-r43` nahtlos sind, wie viel Rechenzeit das Mischen im Spiel kostet (geschätzt gering: zwei Additionen je Frame), und ob ein Gerät mit 48 000 Hz anders reagiert (gemessen nur mit 44 100 Hz).

## 8. Offene Entscheidungen für den Menschen

1. **Riser: Weg (a), (b) oder (c)?** Empfehlung (b) mit kurzem Riser: Gorm brüllt 4 bis 6 s, der Drop kommt genau zum Phasenwechsel.
2. **Bei (b): Nimmt Gorm während des Brüllens Schaden?** Vorschlag: ja, aber Phase 2 beginnt erst mit dem Drop.
3. **Wann ist „Kampf“ für die Kampf-Schicht?** Vorschlag: sobald ein Gegner einen Spieler bemerkt hat, bis eine Nachlaufzeit ohne Gegner-Aufmerksamkeit vergangen ist. Alternative: erst ab dem ersten Treffer.
4. **Boss-Vorraum:** Soll `musik-boss` in einem eigenen Vorraum laufen (wie im Urteil gewünscht)? Dann braucht das Spiel einen Vorraum als Bereich, das ist ein eigenes Issue.
5. **Tempo der Kampf-Schicht:** Sie muss das Tempo ihrer Grundschicht haben. Bleibt `musik-katakomben` (60 BPM) die Grundschicht, oder wird beides neu gebaut?

## 9. Vorschlag für die Einbau-Issues

In dieser Reihenfolge; 2 und 3 können parallel laufen, weil sie verschiedene Dateien anfassen.

1. **Core: Stück-Tabelle und Musik-Wunsch mit Schichten und Abschnitten.** Tabelle der Stücke mit Raster und Abschnitten, Wunsch um Schicht-Lautstärken und nächsten Abschnitt erweitert, Ereignisse für Kampf beginnt/endet. Tests treiben den Wunsch tickweise. Risikoklasse mittel.
2. **Game: eigener Musik-Mischer über `AudioStream`.** Ersetzt den einen `Music`-Stream im `SoundPlayer` für die Musik; dekodiert beim Laden, mischt Schichten, hängt Abschnitte lückenlos an, setzt Wechsel auf Taktgrenzen. Prüft die Prüfsummen wie heute (`audio.sha256`). Risikoklasse mittel.
3. **Audio: `boss-r43` in Abschnitte schneiden und kurzen Riser bauen.** Aus den Bau-Skripten ausspielen, mit Hallfahnen; Nähte der beiden Schleifen prüfen; Hörprobe der Nähte und des kurzen Risers beim Menschen. Eintrag in `assets/HERKUNFT.md`.
4. **Core: Gorms Phasenwechsel auf den Drop legen** (nur bei Weg b): längeres Brüllen, Musik-Uhr in Ticks, Werte in `balance.json`. Risikoklasse hoch (Tick-Reihenfolge des Bosskampfs).
5. **Audio: Kampf-Schicht über der Grundschicht** auf demselben Raster bauen (gehört zu #907), danach einbauen: Kampf-Erkennung in Core, Schicht im Mischer. Hörprobe vor dem Einbau.
6. **Übergänge zwischen Räumen** nach Abschnitt 5, sobald 1 und 2 gemergt sind; der Boss-Vorraum nur, wenn der Mensch ihn will.
