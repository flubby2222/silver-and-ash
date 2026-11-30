# Audio Bible – wie Silver & Ash klingt

Dieses Dokument liest der Audiodesigner vor jeder Aufgabe. Es hat zwei Teile: den **gewünschten Klang** und die **gelernten Regeln** aus den Hörproben des Menschen (siehe [ADR 0009](../entscheidungen/0009-leitung-designer-auto-merge.md)). Begriffe wie Hörprobe, Probestück und Fassung erklärt das [Glossar](../glossar.md).

**Stand:** 2026-11-16, nach Hörprobe 1 und der Recherche des Audiodesigners ([Grundlagen Sounddesign](grundlagen-audio.md)). Weder die Leitung noch der Audiodesigner können hören. Was hier über Klang steht, gilt erst, wenn der Mensch es in einer Hörprobe bestätigt hat; bestätigt ist bisher nur, was unter „Gelernte Regeln“ steht. Hörprobe 2 liegt vor, sein Urteil dazu steht noch aus.

## Leitbild

*Dieses Leitbild ist eine Setzung der Leitung und gilt als Vermutung, bis eine Hörprobe es bestätigt.*

Unter der Erde ist es still. Man hört den eigenen Schritt auf Stein, das Tropfen von Wasser, weit weg etwas, das sich bewegt. Geräusche sind **trocken, nah und körperlich**; der Raum antwortet mit kurzem, kaltem Hall. Wenn etwas laut wird, ist es gefährlich.

Passend zum PS1-nahen Bild darf der Klang **etwas rau und einfach** sein. Er soll nicht nach Filmorchester klingen.

**Keine komponierte Musik in 1.0.** Stattdessen ein Ambiente je Ebene und eine dichtere, bedrohlichere Schicht für den Kampf gegen Gorm.

## Wozu Geräusche im Spiel dienen

Klang ist hier zuerst **Information**, dann Stimmung. In dieser Reihenfolge:

1. **Ankündigung:** Jeder gegnerische Angriff, der im Bild eine Ankündigung hat, bekommt auch eine hörbare – und sie sagt nicht nur *dass*, sondern *wann* der Treffer kommt (Lehre aus Retro Woche 10). Das Kreischen der Fledermaus vor dem Sturzflug, das Ausholen des Ghuls, Gorms Kette.
2. **Rückmeldung:** Der Spieler hört, ob sein Schlag oder Schuss getroffen hat, und ob es ein Kopftreffer war.
3. **Orientierung:** Ein Gegner, den man noch nicht sieht, ist zu hören und zu orten.
4. **Stimmung:** Ambiente, Schritte, Türen, Kisten.

Daraus folgt: **Ankündigungen dürfen von nichts überdeckt werden.** Ambiente ist leise und lässt in der Mitte des Hörbereichs Platz.

## Klangfamilien

Jede Familie soll man an ihrem Charakter erkennen, auch mit geschlossenen Augen:

| Familie | Charakter (Hypothese) | Erste Stücke |
|---|---|---|
| Jäger: Fernwaffen | hart, kurz, metallisch, mit kurzem Nachhall im Stein | Pistolenschuss; Rifle und Blunderbuss folgen als Varianten derselben Familie, dazu Nachladen |
| Jäger: Nahkampf | scharf und hell beim Schwung, dumpf beim Treffer | Klingentreffer; Club und Aufladen später |
| Jäger: Körper | trocken, unaufdringlich | Schritte auf Stein; Sprung, Landung, Dodge und Dash später |
| Untote | tief, kehlig, rau – **einfach** (siehe Regel 2 unten) | Ghul-Laut |
| Fliegendes | hoch, dünn, schneidend | *(später)* |
| Boss | schwer, tief, Metall auf Stein | *(später)* |
| Beute und Bedienung | klein, hell, kurz | *(später: Kisten, Türen, Aufheben, Menü)* |
| Ambiente | leise Fläche, weit, mit einzelnen fernen Ereignissen | Katakomben |

## Regeln für jedes Geräusch

Aus dem Urteil des Menschen zu Hörprobe 1 und aus der Recherche. Die Regeln 1 und 2 folgen direkt aus seinem Urteil, die übrigen sind Vorschläge des Audiodesigners, die die Leitung übernommen hat und die eine Hörprobe noch bestätigen muss:

1. **Ein Geräusch ist eine Geste.** Jede Datei ist *ein* hörbares Ereignis aus höchstens drei Schichten (Anschlag, Körper, Ausklang), die zu einem Ereignis verschmelzen. Kein Vorlauf, keine Nachschläge.
2. **Eine Ankündigung ist eine Uhr.** Der Laut vor einem Angriff besteht aus einer gleichförmigen Bewegung (Anschwellen, Tonhöhenfahrt oder schneller werdender Puls), die beim Schlag ihr Ende oder ihren Gipfel erreicht. Höchstens zwei Schichten, keine Pausen oder Stöße mittendrin. Messbar: genau ein Einsatz (eine Stelle, an der der Pegel innerhalb von 50 ms um mehr als 8 dB steigt; der Beginn des Lauts zählt mit, es gibt also keinen zweiten).
3. **Varianten unterscheiden sich im Charakter** einer Geste (Tonlage, Härte, Länge, Raum), nicht durch zusätzliche Ereignisse.
4. **Bedrohung durch Tiefe und Rauheit, nicht durch Menge.** Nur eine Modulation gleichzeitig.
5. **Kurze Ausklänge.** Hall in der Datei nur so lang, wie das Geräusch es braucht.
6. **Ambiente: Mitte frei, messbar.** Die Fläche liegt im Band 300 bis 3 000 Hz mindestens 25 dB unter ihrem Gesamtpegel. Gemessen wird die Fläche **ohne** Einzelereignisse: Solange Tropfen fest in der Schleife liegen, erzeugt das Skript zum Messen zusätzlich eine Fassung ohne sie. Tiefere Tropfen liegen selbst in diesem Band; das ist gewollt, sie sind ein Ereignis und keine Fläche. (Die Recherche nennt an einer Stelle 5 kHz als Obergrenze; es gilt 3 000 Hz.)
7. **Kein Klang endet abgeschnitten.** Jede Datei läuft auf Stille aus: Die Hüllkurve geht weich (Kosinus oder exponentiell) auf null, nicht erst das letzte Ausblenden. Messbar: Spitze der letzten 50 ms höchstens −50 dBFS (`ffmpeg -i datei.wav -af areverse,atrim=0:0.05,volumedetect -f null -`, Wert `max_volume`). Ein kurzes Ausblenden von 30 ms am Ende reicht nicht, wenn der Klang davor noch laut ist.
8. **Bewegte Bauteile klingen nach ihrem Material, nicht nach bedienter Mechanik.** Gitter, Türen und Tore der Arena (und was ihnen ähnelt) klingen nach dem, woraus sie sind: Eisen auf Stein gleitet, reibt und schlägt dumpf auf. Keine Kette als Hauptklang, keine Winde, keine Sperrklinke, kein Klacken im Takt; niemand bedient sie, sie bewegen sich von selbst. Tempo, Dichte und Tonlage des Gleitens folgen der Geschwindigkeit der Bewegung; Stocken ist ein Anhalten des Gleitens mit einem dumpfen Stoß, Einrasten ein leises dumpfes Anschlagen. Eine Kette höchstens als kaum hörbarer Rest im Hintergrund. (Anlass: Urteil des Menschen zum Fallgitter, Zeile 14 unten: „ohne Kette“; Regel von der Leitung eingetragen, #558.)

Noch nicht entschieden, Vorschlag aus der Recherche: erkennbare Einzelereignisse (Tropfen, Poltern) nicht fest in die Ambiente-Schleife einbauen, sondern vom Spiel einzeln abspielen lassen. Das ist eine Code-Aufgabe und gehört zu v0.15.

## Technischer Rahmen

Vorläufig, bis die erste Hörprobe und die Einbindung zeigen, was trägt:

| Was | Wert |
|---|---|
| Format | WAV (16 Bit) für kurze Geräusche; Ambiente als OGG, aus der WAV-Datei mit `ffmpeg` umgewandelt |
| Abtastrate | 44 100 Hz |
| Kanäle | mono für alles, was im Raum einen Ort hat; Ambiente darf stereo sein. Lautstärke und Richtung berechnet das Spiel aus der Position ([#225](https://github.com/flubby2222/silver-and-ash/issues/225)) – keine Stereo-Effekte in die Datei einbauen |
| Länge | Schuss und Treffer unter 0,6 s, Gegnerlaut unter 1,5 s, Schritt unter 0,3 s, Ambiente 20–40 s als nahtlose Schleife |
| Spitzenpegel | höchstens −1 dBFS, nie übersteuert |
| Anfang und Ende | bei Stille, ohne Knacken |
| Varianten | Schritte und Treffer in mindestens drei Varianten, damit Wiederholung nicht auffällt |

Erzeugt wird **nur per Synthese-Skript**. Keine Aufnahmen, keine heruntergeladenen Dateien, keine KI-Generatoren.

### Erlaubte Werkzeuge

Genau diese zwei, beide sind auf dem Rechner vorhanden:

- **Python 3.12, nur die Standardbibliothek** (`wave`, `math`, `random`, `struct`, `array`) für die Synthese. Kein `pip install`, also auch kein NumPy.
- **`ffmpeg`** für alles Weitere: Umwandeln nach OGG (`-c:a libvorbis`), Spitzenpegel und mittlere Lautstärke (`-af volumedetect`), Spektrogramm als Bild (`-lavfi showspectrumpic`).

Reicht das für ein Geräusch nicht, ist das ein Fall für die Leitung, nicht für ein weiteres Werkzeug. Die CI braucht keines von beiden: Im Repo liegen die erzeugten Dateien und die Skripte.

## Was eine Hörprobe enthält

Pro Geräusch **zwei bis drei deutlich verschiedene Varianten**, dazu `messwerte.md` mit Länge, Spitzenpegel, mittlerer Lautstärke und einem Spektrogramm je Variante (alles mit `ffmpeg`, siehe „Erlaubte Werkzeuge“). Die Leitung prüft die Messwerte gegen den technischen Rahmen und stellt dem Menschen die Probe mit einer kurzen Frage je Geräusch vor („Welche Variante? Was stört?“).

## Gelernte Regeln

Hier trägt die Leitung nach jeder Hörprobe ein, was der Mensch gesagt hat – möglichst in seinen Worten – und was daraus als Regel folgt.

| Nr. | Datum | Geräusch | Urteil des Menschen | Regel |
|---|---|---|---|---|
| 1 | 2026-11-16 | Hörprobe 1 insgesamt | „Die Hörproben klingen ganz interessant.“ | Die Richtung (Synthese per Skript, trocken, kurz) wird weiterverfolgt |
| 2 | 2026-11-16 | Katakomben-Ambiente | „Ambience klingt ganz gut. Das Tropfen könnte etwas lower pitch sein.“ | Ambiente mit Tropfen bleibt die Grundlage; Tropfen tiefer. Wie viel tiefer, entscheidet Hörprobe 2 (Quinte, Oktave, anderthalb Oktaven) |
| 3 | 2026-11-16 | Ghul-Laut | „Der Ghoul gefällt mir nicht. Da ist zu viel los. Das kann ruhig etwas simpler sein.“ | Regeln 1 und 2 oben: eine Geste, ein Einsatz, höchstens zwei Schichten |
| 4 | 2026-11-18 | Skillpunkt-Klang, Runde 1 (Glocke 330 Hz, Aufstieg, Zupfton; alle drei abgelehnt) | „Passt nicht zur Stimmung“ und „Zu lang oder zu träge“ (angekreuzt). Gewünschte Richtungen für Runde 2 (sinngemäß): Turmglocke mit Hall, Metall/Klinge, dumpfer Schlag mit Chor | *Deutung des Audiodesigners:* Meldeklänge sollen düster und schwer statt freundlich und hell sein, kurz mit klarem Einsatz (Hauptteil unter etwa 0,5 s, Nachklang darf leise auslaufen); nichts Helles oder Süßliches. Die Deutung bestätigt erst Runde 2 |
| 5 | 2026-11-18 | Skillpunkt-Klang, Runde 2: Turmglocke, Klinge, Schlag mit Chor | „3. Soll aber noch etwas länger ausklingen“ – gewählt ist **Variante 3, Schlag mit Chor**; Variante 1 (Turmglocke) und 2 (Klinge) abgelehnt, ohne genannten Grund | *Deutung des Audiodesigners:* tiefer Schlag plus kurzer dunkler Stimmen-Akkord trifft die Stimmung; der Ausklang darf länger sein (Nachklang bis etwa 0,9 s statt 0,56 s), Einsatz und Schlag bleiben knapp. Endfassung: `design/proben/audio/skillpunkt/runde2/3-schlag-chor-final.wav`; Einbau ist ein eigenes Issue |
| 6 | 2026-11-18 | Skillpunkt-Klang, Endfassung Schlag mit Chor (länger ausklingend) | „Die neue version ist besser. allerdings höre ich da wie so ein wummern oder eine interferenz heraus. Es soll smooth klingen“; danach: „Ist besonders im neuen teil zu hören“ | *Deutung des Audiodesigners, gemessen:* Chorstimmen dürfen nicht gegeneinander schweben. Ursache war ein Rechenfehler im Vibrato (Frequenz mal Zeit statt aufsummierter Phase: 13,8 Hz statt 0,4 Hz Abweichung nach 1 s); außerdem schweben 110 und 131 Hz im a-Moll-Akkord. Vibrato nur mit aufsummierter Phase, Akkordtöne nicht dicht nebeneinander. Das Urteil zu Runde 3 (`design/proben/audio/skillpunkt/runde3/`) steht aus, nichts davon ist abgenommen |
| 7 | 2026-11-18 | Skillpunkt-Klang, Runde 3 (a ohne Vibrato, b offener Akkord, c sanftes Vibrato) | „a“ (ohne genannten Grund); gewählt ist `design/proben/audio/skillpunkt/runde3/a-ohne-vibrato.wav`, b und c nicht gewählt | *Deutung des Audiodesigners:* Das Wummern kam vom Vibrato-Rechenfehler (siehe Regel 6); ohne Vibrato ist der Ausklang für ihn glatt genug. Regel: kein Vibrato im Ausklang von Chor-Klängen; falls je wieder Vibrato, nur mit aufsummierter Phase |
| 8 | 2026-11-18 | Monsterklänge im Spieltest (Fledermaus-Angriff, Ghul, Fledermaus, Gorm) | „Fledermaus-Angriffssound passt nicht – sollte eher ein Spucken oder Zischen sein“ und „Die Monstersounds müssen definitiv überarbeitet werden – passen nicht zum Vibe – bisschen mehr Realismus“ | *Deutung des Audiodesigners, Hörprobe `design/proben/audio/monster/` noch ungehört:* Monsterlaute bestehen aus gefiltertem Rauschen, Atem, Kehle und Formanten statt aus reinen Tönen; Hüllkurven sind unregelmäßig, Stimmen zittern leicht (fester Seed). Der Fledermaus-Angriff ist ein kurzes Spucken oder Zischen, kein Ton. Keine hohen, schrillen Warntöne: Stimmen der Fledermaus bleiben unter etwa 400 Hz, Zischen liegt um 1 bis 3 kHz. Einfach halten: höchstens zwei Schichten. Bestätigt erst das Urteil zur Hörprobe |
| 9 | 2026-11-19 | Monsterklänge, Hörprobe Runde 1 (je Klang a und b) | gewählt: Fledermaus Spucken a, Flattern a, Biss b, Treffer a, Fehlsturz a; Ghul Ankündigung, Entdecken, Sterben je a; Gorm Brüllen b, Treffer a, Sterben b, Ankündigung Hammer b. Abgelehnt: Fledermaus-Kreischen („passt nicht“, a und b). Runde 2 (ebenfalls 2026-11-19): Kreischen c (Zirpen-Schnarren), Spuck-Ankündigung a (ansteigendes Zischen), Sterben b (ausatmendes Zischen); Kreischen d nicht gewählt | *Deutung des Audiodesigners, Gewähltes gemessen:* Fledermaus = Fauchen, Zischen und Spucken aus gefiltertem Rauschen statt Ton; Ghul = stimmhaft (Kehle mit Formanten, Atem, leichtes Zittern); Gorm = tief und knarrend (Grundton unter etwa 100 Hz, Sättigung, Knarren). Das Kreischen als Fauchen/Krächzen (a, b) ist abgelehnt; gewählt ist ein raues Zirpen-Schnarren (Grundton 180 bis 230 Hz, Pegel flattert immer schneller, Atem dabei, ohne hohe Töne). Regel: Der Ankündigungsruf der Fledermaus ist ein kleines, raues Tier (Stimme mit Flattern), kein Fauchen und kein Ton; Fauchen und Zischen gehören dem Angriff, dem Treffer und dem Sterben |
| 10 | 2026-11-20 | Teleporter-Klänge (Hörprobe `design/proben/audio/teleporter-436/`, Issue #476) | Freischalten: A „Horn + Glimmen“ gewählt, B und C verworfen; der Klang „hackt am Ende ab“, er soll „sanft auslaufen“. Reise: B „Kristall-Sog“ (Abreise und Ankunft) gewählt, A und C verworfen | Regel 7 oben: Kein Klang endet abgeschnitten. *Deutung des Audiodesigners:* Das Horn und das Glimmen von Freischalten A endeten bei 1,3 s noch auf etwa −30 dB, der Hall fiel danach in 50 ms um 20 dB; jetzt läuft die Mischung über 1,2 s auf null aus (Datei 2,15 s, letzte 50 ms bei −91 dBFS). Reise B Abreise endete im Anschwellen (−6 dBFS in den letzten 50 ms) und blendet jetzt 0,7 s lang aus (−52,5 dBFS). *Im Spiel seit #854*, auf Maßgabe der Abnahme „4–6 dB leiser als die Probe“ um 5,0 dB leiser (Spitze −8,0 dBFS, Mittel Freischalten −22,3 dB, Abreise −16,1 dB, Ankunft −25,4 dB); Länge und Hüllkurve unverändert |
| 11 | 2026-11-23 | Säulen-Klang Runde 1 (Treffer Stufe 1 und 2, Bruch, je a und b; `design/proben/audio/saeule-klang-605/`, Issue #605) | Alle drei Paare abgelehnt, jeweils „neu machen, bitte etwas realistischer“ | *Deutung der Leitung, vom Menschen nicht bestätigt:* Die Stücke klangen nach Synthese (eine tonale Bassnote mit Rauschen) statt nach Stein auf Stein. *Folgerung des Audiodesigners für Runde 2 (`.../saeule-klang-605/r2/`, ungehört):* Stein-Geräusche bestehen aus einem kurzen harten Anschlag (Rauschen 300 Hz bis 3 kHz), unharmonischen, schnell abklingenden Moden statt einer festen Bassnote, einem kurzen tiefen Anteil nur fürs Gewicht und Bröckeln als viele einzelne Körner unterschiedlicher Größe; dazu frühe Reflexionen einer Steinhalle statt trockenem Nichts. „Realistischer“ heißt mehr Mitten und Körnung, nicht mehr Höhen; die Regel „keine hohen, schrillen Töne“ gilt weiter. Bestätigt erst das Urteil zu Runde 2 |
| 12 | 2026-11-23 | Säulen-Klang Runde 2 (Treffer Stufe 1 und 2, Bruch, je a und b; `design/proben/audio/saeule-klang-605/r2/`, Issue #605) | Alle drei Klänge abgelehnt: „klingt sehr hölzern. wie bausteine die fallen. Das pattern könnte etwas chaotischer sein.“ | *Lesart der Leitung, vom Menschen nicht bestätigt:* „hölzern“ = Einzelschläge mit erkennbarer Tonhöhe und hohler Resonanz; „wie Bausteine“ = gleich große, abzählbare Brocken; „chaotischer“ = unregelmäßiges Zeitmuster. *Folgerung des Audiodesigners für Runde 3 (`.../saeule-klang-605/r3/`, ungehört):* Stein-Geräusche haben keine Moden und keine Tonhöhe, sondern breitbandige Geräuschstöße (groß = dunkel, klein = heller bis etwa 2,3 kHz) mit tiefem Rauschen für die Masse; Größen sehr ungleich (wenige schwere, viele kleine) und dichtes Griesrauschen, damit die Stücke zu einer Masse verschmelzen; Zeitabstände, Pegel, Länge und Klangfarbe streuen (Poisson mit schwankender Rate und Folgestößen, Pausen, Überlappungen, fester Seed). Regel 3 (Varianten unterscheiden sich im Charakter) gilt hier als Unterschied im Chaos, nicht nur im Hall. Urteil zu Runde 3 (2026-11-23, alle drei Klänge gleich, a und b nicht unterschieden): „besser. etwas dumpfer“. *Lesart der Leitung, vorläufig:* Die Art stimmt (kein Ton, breitbandiger Stein, chaotisches Muster); nur die Klangfarbe soll ein hörbares, kein großes Stück nach unten (kein bloßes Bass-Wummern). *Folgerung des Audiodesigners für Runde 4 (`.../saeule-klang-605/r4/`, ungehört):* Grenzfrequenz kleiner Brocken und des Griesrauschens auf etwa 0,8 bis 1,3 kHz statt 2,3 kHz, Abschlusstiefpass 1,5 bis 2,6 kHz statt 5 kHz, mehr tiefer Körper; Anteil über 4 kHz unter −35 dB; Fassung c als deutlich stärkerer Schritt zur Wahl der Stärke. Urteil zu Runde 4 (2026-11-23): angenommen – Treffer Stufe 1 c, Treffer Stufe 2 b, Bruch c; Stufe 2 bewusst die hellere Fassung, Stufe 1 und Bruch die deutlich dumpfere. Im Spiel seit Issue #605 (`tools/audio/saeulenklang.py`) |
| 13 | 2026-11-23 | Bossraum-Tür, Hörprobe Runde 2 (Schließen und Öffnen; `design/proben/audio/bossraum-tuer-549/`, Issue #549, Einbau #569) | „Klang Schließen: Probe 2 (starkes Grollen, langer Nachklang).“ und „Klang Öffnen: Probe 1 (Geröll fein).“ | Die Bossraum-Tür hat genau zwei Klänge, sonst nichts (Musik und Ruhe vor dem Boss bleiben, wie sie sind): Schließen ist ein tiefes Grollen, das im Tick des harten Anschlags (`bossShutTick`, 78 Ticks = 1,30 s nach Beginn) in den Schlag übergeht, mit langem Nachklang; Öffnen ist Stein, der über feines Geröll schleift, so lang wie das Aufschwingen (`bossOpenTime`, 2,2 s) mit Ein- und Auslauf. Der Schlag muss auf dem Anschlag sitzen: Ändert sich `bossShutTick`, wird die Datei mit dem neuen Tick neu gebaut und erneut abgehört. Das erzwingt ein Test (#668): `tools/audio/bosstuer_klang.py` schreibt die Ticks, auf die beide Dateien gebaut sind, nach `assets/audio/bosstuer-ticks.json`, und `BossDoorSoundTests` wird rot, sobald sie nicht mehr zu `bossShutTick` und `bossOpenTime` der Balance passen; er liest die Ticks auch aus dem Skript, eine von Hand angeglichene Begleitdatei reicht also nicht (#680). *Gemessen:* Schließen 4,63 s, Spitze −2,5 dBFS, RMS −20,7 dBFS, Schwerpunkt 99 Hz, 95 % der Energie unter 237 Hz, über 3 kHz −71 dB; Öffnen 3,00 s, Spitze −8,8 dBFS, RMS −24,0 dBFS, Schwerpunkt 345 Hz, 95 % unter 991 Hz, über 3 kHz −54 dB; beide enden still (letzte 50 ms unter −90 dBFS). Länger als die 1,5 s eines Gegnerlauts, weil sie eine Bewegung von 1,3 bzw. 2,2 s begleiten und einmal je Bosskampf kommen; nichts Hohes oder Schrilles. Spielt das Schleifen, entfällt das Knarren gewöhnlicher Türen für dieselbe Tür |
| 14 | 2026-11-21 | Fallgitter-Klang (Hörprobe `design/proben/audio/fallgitter-540/`, Issue #540, Einbau #558) | Runde 1 abgelehnt: Fallen „Nacharbeiten. soll eher ein rutschendes Geräusch sein“; Heben „Welcher Hebel? Benutzt doch keiner.“ Runde 2 angenommen: Fallen „Variante 1 – ohne Kette“, Heben „Variante 2 – glatter“ | Regel 8 oben. Das Gitter ist schweres Eisen, das im Steinschlitz gleitet; Kette, Winde und Klinke sind weg. Fallen: Eisen rutscht rau auf Stein, Tempo aus der Bewegung (63 Ticks), Stocken in Tick 12 und 26, dumpfer Aufschlag in Tick 47, Nachfedern in 58 und 63; Heben: dasselbe Gleiten aufwärts, gleichmäßig über 126 Ticks, glatter (weniger Körnung, Bett bis 480 Hz), leises dumpfes Anschlagen in Tick 126. Die Dateien `fallgitter-fallen.wav` und `fallgitter-heben.wav` sind Byte für Byte die abgenommenen Fassungen (`tools/audio/fallgitterklang.py` prüft sie gegen `runde-2/wav.sha256`). *Gemessen:* Fallen 1,75 s, Spitze −3,0 dBFS, Mittel −23,1 dBFS; Heben 2,90 s, Spitze −9,8 dBFS, Mittel −24,0 dBFS; beide enden still (letzte 50 ms −91 dBFS); Energie über 3 kHz etwa −41 dB (Fallen) und −43 dB (Heben). Der Klang sitzt an der Tür (Ort des Ereignisses, Richtung und Abstand wie bei der Bossraum-Tür); mehrere Gitter, die im selben Tick fallen, sind ein Klang |
| 15 | 2026-11-26 | Pflockarmbrust, Hörprobe Runde 2 (Schuss, Fleisch, hart, Nachladen; `design/proben/audio/stake-crossbow-203/runde-2/`, Issue #203, Einbau #793) | gewählt: Schuss A „Sehne zischen“, Fleisch A „Stich“, hart B „Stein bricht“, Nachladen B „Seilzug“ | Ein Pflock durch mehrere Gegner spielt den Fleisch-Treffer mehrfach im Abstand von 40 ms; die Datei verträgt drei Stimmen ohne Übersteuern (`StakeCrossbowSoundTests`). Das Nachladen ist ein einziger Klang bis zur bereiten Waffe (Einrasten 0,6 s, Einlegen 0,4 s vor dem Ende) und wird auf die Nachladezeit aus `balance.json` gebaut (`nachladen(variante, T)`); am Ende spielt deshalb kein zweiter Klang. Der harte Klang gilt für Übungspuppe und Wand |
| – | 2026-11-16 | Pistole, Klinge, Schritte | kein Urteil | Schweigen ist keine Zustimmung; Hörprobe 2 fragt ausdrücklich danach |
