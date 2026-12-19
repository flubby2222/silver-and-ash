# Hörprobe Einzelspuren Bossmusik (Issue #1255)

Frage an den Menschen: **Welche Nummer ist das „Tick“?** Nur das; die Pegel der Mischung ändern wir danach.

Das Stück ist das eingebaute `assets/audio/musik-boss-r43.ogg` (Runde 43 aus #907). Es ist aus Spuren gebaut, nicht als fertige Datei geliefert; die Spuren sind hier einzeln herausgeschnitten.
Alle Dateien: dieselbe Stelle, **28 bis 44 s** des Stücks (16 s): Chor-Anschwellen, ein Takt Lücke im Schlagwerk (30 bis 32 s), Drop bei 32 s, danach die Pumpe. Pegel **wie in der Mischung** (nicht angehoben), deshalb sind einzelne Spuren leise; im Ordner `laut/` liegen dieselben Spuren auf −23 LUFS angehoben, nur zum leichteren Erkennen.

## Einzelspuren (Ordner dieser Datei, Pegel wie in der Mischung)

| Nr. | Datei | Was man hört (aus dem Bau, ungehört) | LUFS | gegen Mischung | Spitze dBFS | Schwerpunkt |
|---|---|---|---|---|---|---|
| 00 | `00-mischung-voll.wav` | die volle Mischung, Vergleich | −22,8 | 0 | −7,0 | |
| 01 | `01-bett.wav` | Basis: Chor-Orgel und Bass, wird unter jedem Kick kurz abgesenkt | −27,4 | −4,6 | −15,1 | 227 Hz |
| 02 | `02-kick.wav` | Kick (ein Klang, 151 Schläge im Stück, hier etwa 2 je Sekunde) | −27,0 | −4,2 | −14,3 | 1 444 Hz |
| 03 | `03-hat.wav` | Hi-Hat, 16tel (8 Anschläge je Sekunde, Pegel wechselt je Schlag), Lücke 30 bis 32 s | −34,7 | −11,9 | −13,0 | 8 144 Hz |
| 04 | `04-arp.wav` | Arpeggio, gezupfte Einzeltöne mit eigenem Hall (E4 bis G5) | −44,2 | −21,4 | −29,3 | 1 418 Hz |
| 05 | `05-pumpe.wav` | Pumpe: Tiefton, dessen Pegel im Takt des Kicks einbricht, setzt am Drop (32 s) ein | −28,4 | −5,6 | −17,5 | 520 Hz |
| 06 | `06-chor.wav` | Chor-Riser: Anschwellen bis 32 s, danach Hallfahne bis etwa 41 s | −27,4 | −4,6 | −15,4 | 651 Hz |
| 07 | `07-hall.wav` | Hall-Sende von Kick und Hi-Hat (Rest der Mischung; praktisch unhörbar) | −66,5 | −43,7 | −50,3 | |

Die Messwerte stehen vollständig in `messwerte.json` (dazu Bänder, Anschläge je Sekunde, Crest-Faktor); Spektrogramme in `bilder/`.

## Meine Vermutung (Messung, ungehört)

Kommt als „Tick“ in Frage, was kurz, hell und regelmäßig anschlägt:

1. **03 Hi-Hat** – am wahrscheinlichsten. Schwerpunkt 8 144 Hz, nahezu die ganze Energie über 3 kHz (nur 0,5 dB unter Gesamt), 6,9 Anschläge je Sekunde (regelmäßig), Crest-Faktor 28 dB (sehr spitz). Im Mittel nur 12 LU unter der Mischung, aber die **Spitzen** liegen bei −13,0 dBFS, fast so hoch wie die des Kicks (−14,3): Wegen der Ohrempfindlichkeit bei 8 kHz und der Dichte kann sie dominanter wirken, als der Mittelwert zeigt.
2. **02 Kick** – der Klick des Anschlags (Schwerpunkt 1,4 kHz, Spitze −14,3 gegen −13,0 dBFS beim Hi-Hat); der Kick ist mit Bett und Pumpe die lauteste Spur. Eher „Puls“ als „Tick“, kommt aber in Frage, falls der Klick des Anschlags gemeint ist.
3. **04 Arp** – gezupfte kurze Töne (etwa 3 je Sekunde), aber 21 LU unter der Mischung; als „zu dominant“ am unwahrscheinlichsten.

Kein Tick-Kandidat: 01 Bett, 05 Pumpe, 06 Chor (tief, lang gehalten, kein Anschlag).

## Mischungen mit leiserer Spur (alles andere unverändert, nicht neu normiert)

| Datei | Änderung | LUFS | Spitze dBFS |
|---|---|---|---|
| `mix-hat-minus3db.wav` | Hi-Hat 3 dB leiser | −22,9 | −8,2 |
| `mix-hat-minus6db.wav` | Hi-Hat 6 dB leiser | −22,9 | −8,7 |
| `mix-kick-minus3db.wav` | Kick 3 dB leiser | −23,5 | −7,7 |
| `mix-kick-minus6db.wav` | Kick 6 dB leiser | −24,0 | −8,3 |
| `mix-arp-minus3db.wav` | Arpeggio 3 dB leiser | −22,8 | −7,0 |
| `mix-arp-minus6db.wav` | Arpeggio 6 dB leiser | −22,8 | −7,0 |

Der Hall-Sende von Kick und Hi-Hat bleibt auf altem Pegel (sehr leise). Die Mittelwerte der Hi-Hat-Mischungen bewegen sich kaum (−0,1 LU), die Spitzen um 1,2 und 1,7 dB; die Arp-Mischungen unterscheiden sich im Pegel kaum von der vollen.

## Wie das gebaut wurde

`tools/audio/musik_spuren_bauen.py` baut das Stück nach dem Rezept von `bauen_r43.py` (Branch `feat/soundtrack-beat-probe-907`, Commit `bae5f350`) und legt die Spuren vor der Mischung ab; `tools/audio/musik_spuren_proben.py` schneidet, misst und mischt. Gegenprobe: die Mischung aus den Spuren liegt im Fenster 25,7 dB über dem Unterschied zur eingebauten Ogg-Datei (Rauschen der Vorbis-Kodierung), das Stück ist also dasselbe, das im Spiel läuft. Gehört hat keine der beiden Sitzungen etwas.

## Ergebnis (2026-12-19)

- Der Mensch nannte die Hi-Hat („Hat“) und wählte 6 dB leiser; die Fassung mit 6 dB (`runde2/`) kam mit „nochmal -3db“ zurück; die Fassung mit insgesamt 9 dB leiser (`runde3/boss-r43-nachher-9db.ogg`) nahm er an: „Passt, einbauen“.
- Eingebaut ist `runde3/boss-r43-nachher-9db.ogg` byte-gleich als `assets/audio/musik-boss-r43.ogg`. Aufruf: `--senken hat=9` (positive Zahl = leiser).
- Gemessen (Ogg dekodiert, vorher = Fassung vom 2026-12-17): Lautheit −23,0 → −23,2 LUFS, Spitze −7,3 → −8,7 dBFS, beide 2 998 800 Frames, Sprung letztes→erstes Sample 5,6e-05 (unverändert), erste 50 ms −22,3 dBFS, letzte 50 ms −95,4 dBFS (unverändert). Werte: `runde2/messwerte-runde2.json` (−6 dB) und `runde3/messwerte-runde3.json` (−9 dB).
- Die Audio-Dateien der Zwischenrunden (Einzelspuren, Mischungen, Ausschnitte) stehen nicht im Repository; sie liegen im Arbeitsordner des Audiodesigners und lassen sich mit den beiden Skripten neu bauen.
