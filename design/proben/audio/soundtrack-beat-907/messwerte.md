# Messwerte und Aufbau – Hörprobe Soundtrack mit Beat (Issue #907), Runde 2

Stand 2026-12-01. Alles per Synthese-Skript (Python-Standardbibliothek, `ffmpeg`), nichts heruntergeladen. Ich kann nicht hören: Dieses Blatt beschreibt, was gebaut und gemessen wurde. Wie es klingt, entscheidet der Mensch. Gemessene Werte stehen in `tabelle.md` (alle Dateien) und in den `aufbau-*.md` (Form, Schichtpegel, Naht der WAV). Runde 1 liegt unverändert in `runde1/` (Fassung b ist abgelehnt und entfernt, der Übergangs-Demo-Entwurf entfällt).

## Abweichung von der Audio Bible

Die Bible sagt "Keine komponierte Musik in 1.0". Diese Probe weicht davon ab, weil der Mensch den Beat und nun auch Melodien ausdrücklich wünscht. Sie bleibt ein Probestück außerhalb des Spiels; die Bible ändert erst die Leitung nach dem Urteil. Zusätzlich weicht Runde 2 bewusst von "nichts Helles" ab: Hohe Töne (Harfe, Glas, hohe Stimme) sind verlangt; die Anteile über 3 kHz liegen laut Messung bei rund -18 bis -20 dB gegen das Gesamtsignal in den Stücken. Die PS1-Kette (22,05 kHz, ADPCM) und Moll (e-Moll, Katakomben-Akkorde) bleiben.

## Was sich gegenüber Runde 1 ändert

- Fassung b ist verworfen und gelöscht (HERKUNFT.md: abgelehnt).
- Kampf a neu gesetzt in zwei Tempi (100 und 116 BPM statt 84), nicht nur beschleunigt: eigene Taktzahl, eigene Melodie.
- Kampf c2 hat einen neuen Anfang und ein Zusammenspiel von Schlagwerk und Melodie; Beat 2 dB leiser gegen c (Schlagwerk-Faktor -7 dB statt -5 dB).
- Neue Töne: mehrstimmig, echte Melodie mit Frage- und Antwort-Takt, Akkordwechsel (Em, C, Am, Hm), Gegenstimme, hohe Lagen, vier Instrumente (Stimme, Harfe, Orgel, Glas).
- Ruhig und Kampf sind getrennte Stücke; es gibt kein durchlaufendes Bett und keinen Übergang.
- Solo-Stellen in jedem Stück (Tabelle unten).
- Jingles: zwei neue Reihen mit gesetzten Tönen, ohne Gleiten.

Was am alten Anfang von c vermutlich befremdete (Annahme aus dem Aufbau, kein Höreindruck): Er begann nur mit einer einzelnen Bassdrum, dann spärliche Teile, der Chor stieg an der Schleifennaht aus der Stille an, und die Trommel lag über einem schon liegenden Bett, ohne sich auf die Töne zu beziehen. Neu: Takt 1 beginnt sofort mit Melodie-Ruf, Bassdrum, Bass und einem schon tragenden Chor; im letzten Takt steht ein Tom-Wirbel, der in Takt 1 führt.

Zusammenspiel in c2 (so gebaut): Bassdrum-Schläge und Melodie-Einsätze liegen auf denselben Schritten (Schritte 0, 3, 6 im Ruf-Takt); die Gegenstimme (Harfe) füllt die Lücken der Melodie; in den Solo-Stellen sinkt das Schlagwerk auf Puls oder dünn und lässt Raum; vor jedem Wechsel steht ein Wirbel mit Toms in Stimmung h2, a2, g2, e2; der Bass folgt der Bassdrum auf dem Akkord-Grundton.

## Aufbau der Stücke (Schleifen, Stereo, 4/4, 22,05 kHz, PS1-Kette)

| Stück | Datei | BPM | Takte | Länge | Schlagwerk-Faktor |
|---|---|---|---|---|---|
| Kampf a100 "schwerer-marsch" | `kampf-a100-schwerer-marsch-100bpm.ogg` | 100 | 24 | 57,6 s | -5 dB |
| Kampf a116 "schwerer-marsch" | `kampf-a116-schwerer-marsch-116bpm.ogg` | 116 | 24 | 49,7 s | -5 dB |
| Kampf c2 "gebrochener-schlag-2" | `kampf-c2-gebrochener-schlag-2-140bpm.ogg` | 140 | 32 | 54,9 s | -7 dB |
| Ruhig c "ruhiges-stueck" | `ruhig-c-ruhiges-stueck-70bpm.ogg` | 70 | 16 | 54,9 s | nur Herzpuls |

## Solo-Stellen je Stück (Zeitpositionen aus dem Bauplan, ab Schleifenanfang)

Außerhalb der Solo-Stellen führt die Stimme (Chor-Melodie); in den Solo-Stellen führt ein Instrument, der Rest begleitet leise (Bett auf den angegebenen Faktor, Schlagwerk dünn oder nur Puls).

| Stück | Solo | Zeit | Takte | Instrument | Begleitung |
|---|---|---|---|---|---|
| a100 | 1 | 9,6-19,2 s | 5-8 | Orgel | Puls, Bett 0,45 |
| a100 | 2 | 28,8-38,4 s | 13-16 | Harfe | dünn, Bett 0,50 |
| a100 | 3 | 38,4-48,0 s | 17-20 | Stimme (allein vorn) | dünn, Bett 0,60 |
| a116 | 1 | 8,3-16,6 s | 5-8 | Orgel | Puls, Bett 0,45 |
| a116 | 2 | 24,8-33,1 s | 13-16 | Harfe | dünn, Bett 0,50 |
| a116 | 3 | 33,1-41,4 s | 17-20 | Stimme (allein vorn) | dünn, Bett 0,60 |
| c2 | 1 | 10,3-17,1 s | 7-10 | Harfe | dünn, Bett 0,50 |
| c2 | 2 | 27,4-34,3 s | 17-20 | Glas | Puls, Bett 0,50 |
| c2 | 3 | 41,1-48,0 s | 25-28 | Orgel | Puls, Bett 0,45 |
| ruhig | 1 | 13,7-27,4 s | 5-8 | Orgel | Herzpuls, Bett 0,70 |
| ruhig | 2 | 27,4-41,1 s | 9-12 | Harfe | Herzpuls, Bett 0,70 |
| ruhig | 3 | 41,1-48,0 s | 13-14 | Glas | Herzpuls, Bett 0,70 |

Die übrigen Strecken sind Tutti (volles Schlagwerk) oder "tutti_hoch" (Tutti mit zusätzlichen Glas-Akzenten in der Höhe). In den Soli liegt die Orgel eine Oktave unter der Chor-Melodie, Harfe und Glas eine Oktave darüber.

## Pegelprüfung vor dem Bau (gemessen)

Die erste Fassung hatte die Melodie rund 12 dB (RMS) unter dem Chor-Bett (Bett -7,8 dBFS, Stimme -19,7 dBFS). Die Melodie-Schichten wurden deshalb um 9 dB angehoben (Stimme +6, Harfe +3, Glas +2, Orgel +3 dB). RMS der Schichten vor der PS1-Kette in der gebauten Fassung (dBFS):

| Stück | Bett | Stimme | Harfe | Glas | Orgel | Bass | Schlagwerk |
|---|---|---|---|---|---|---|---|
| a100 | -8,5 | -10,0 | -14,8 | -16,7 | -18,7 | -17,9 | -18,6 |
| a116 | -8,3 | -9,3 | -12,5 | -16,1 | -18,2 | -17,2 | -18,7 |
| c2 | -7,8 | -10,7 | -14,2 | -18,7 | -20,2 | -17,4 | -21,4 |
| ruhig | -7,9 | -10,4 | -14,3 | -19,2 | -13,7 | -15,1 | – |

Beat-Pegel: In a ist das Schlagwerk gegen das Bett um 10 dB (RMS) leiser, in c2 um 13,6 dB (a100 -18,6 gegen -8,5; c2 -21,4 gegen -7,8). Das liegt auch an den dünnen und Puls-Stellen. Gegen Runde-1-c ist der Faktor 2 dB niedriger.

## Naht und Gesamtpegel (gemessen, siehe `tabelle.md` und `aufbau-*.md`)

- Mittel aller Stücke -24,0 dBFS (ruhig -26,0), Spitze höchstens -6,4 dBFS (a100), -8,2 (a116), -7,1 (c2), -10,4 (ruhig).
- Naht auf der WAV (Sprung zwischen letztem und erstem Abtastwert gegen den 99,9-Prozent-Nachbarsprung): alle vier unter der Grenze, siehe `aufbau-*.md`. Die Naht der OGG (Vorbis-Frames) ist in `tabelle.md` ebenfalls unter der Grenze.
- Ende der Stücke ist Schleife und fällt nicht leise ab (Spalte "Ende" in der Tabelle).

## Jingles (mono, 22,05 kHz, gesetzte Töne, ohne Gleiten)

Länge 1,0 / 1,3 / 1,7 / 2,0 s, Mittel -27,0 / -25,5 / -24,0 / -22,5 dBFS, Spitze höchstens -2 dBFS, Ausklang 0,35 s. Töne aus e-Moll. Stimmenzahl und höchster Ton steigen mit der Stufe.

| Reihe | Worn | Forged | Royal | Vampiric |
|---|---|---|---|---|
| c "glas-und-harfe" | ein Glas-Ton E4 | Glas E4 und H4, Harfe H5 | Glas E4 H4 E5 aufwärts, Orgel E3+H3, Harfe G5 und H5 | Orgel E2 E3 H3, Glas E4 G4 H4 E5, Stimme H5, Glas E6, Harfe G6 und E6 (11 Töne, höchster G6) |
| d "stimmen-und-orgel" | eine Stimme H4 | Stimmen E4+H4, Harfe E5 | Stimmen E4 H4 G5, Harfe H5 und E6 | Orgel E2+E3, Stimmen E4 G4 H4 D5, Stimme H5, Glas E6, Harfe D6 und E6 |

## Empfehlung (Vorhersage nach den bisherigen Urteilen, kein Hörurteil)

Kampf: c2, weil der Mensch c als nächstliegend nannte und in c2 genau seine Punkte (Anfang, Zusammenspiel) neu gebaut sind; a116 als Alternative, wenn a nur zu langsam war. Jingles: Reihe c, weil sie den Stufenunterschied über Länge, Stimmenzahl und Höhe am deutlichsten staffelt (Worn 1 Ton, Vampiric 11 Töne bis G6).
