# Messwerte der Uebergangs-Filme (Issue #1208)

Zeiten im Film: Kampfmusik ab 3.23 s, letzter Gegner tot 22.27 s, Nachlauf zu Ende 28.27 s. Weg C: Schicht -1.0 dB, Katakomben im Kampf -4.0 dB.

| Film | Laenge s | Uebergang ab s | Ruhe ab s | Spitze dBFS | mittel LUFS (mit Geraeuschen) | Musik: Kampf LUFS | Musik: Uebergang LUFS | Musik: Ruhe LUFS | groesster Sprung 100 ms dB |
|---|---|---|---|---|---|---|---|---|---|
| 0-heute.mp4 | 40.0 | 29.23 | 33.23 | -5.3 | -24.4 | -30.6 | -32.1 | -29.4 | 3.8 |
| a-schlussschlag.mp4 | 40.0 | 29.23 | 34.23 | -5.3 | -24.4 | -30.6 | -29.7 | -29.6 | 6.8 |
| b-auslaufen.mp4 | 40.0 | 29.23 | 35.23 | -5.3 | -24.4 | -30.6 | -29.1 | -29.5 | 3.7 |
| c-boden.mp4 | 40.0 | 30.00 | 32.00 | -5.8 | -24.4 | -30.5 | -31.8 | -29.3 | 2.4 |

Spektrogramm je Film: `spektrogramm-<name>.jpg`, nur die Musik, ab 8 s vor dem Uebergang.

## Aufbau der vier Filme (alles aus den Stimmen von „Jagd im Ascheregen" und der Katakomben-Datei)

Erzeugen, in dieser Reihenfolge (Debug-Build vorher; nichts wird abgespielt):

    python -X utf8 design/proben/audio/musikuebergang-1208/spuren.py --ziel tmp/spuren
    python -X utf8 design/proben/audio/musikuebergang-1208/ursache.py --spuren tmp/spuren
    python -X utf8 design/proben/audio/musikuebergang-1208/aufnehmen.py --ziel tmp/clip
    python -X utf8 design/proben/audio/musikuebergang-1208/film.py --spuren tmp/spuren --clip tmp/clip --ziel tmp/film

Die Filme und die Texte der Vorlage liegen in `vorlage/` (Filme nicht im Git).

- Heute: 1 s linear hinein, 4 s linear zurück ab der Taktgrenze des Kampfstücks, Katakomben auf eigener Uhr.
- A: Schleife mit 0,25 s Blende ab der Taktgrenze aus; `schluss` (1 Takt Trommeln, Schlag auf e-Moll bei +2,0 s); Katakomben von vorn ab +2,5 s, 2,5 s Cosinus.
- B: ebenso, `abstieg` (3 Takte e-Moll, +5 dB gegen das Rendern); Katakomben von vorn ab +2,0 s, 4 s Cosinus.
- C: Katakomben laufen durch, im Kampf -4 dB; Schicht (Schlagzeug, Bass, Zupfer auf den Katakomben-Akkorden) -1,0 dB, hängt an ihrer Uhr; ab ihrer Taktgrenze 2 s aus, Katakomben in 1 s zurück.

## Ursache: Messungen

Gegenprobe: neu gerechnete Mischung minus eingebaute OGG = -36.5 dB (Vorbis-Rauschen; die Spuren geben das Stueck wieder).
Gegenprobe: Summe der vier Spuren minus Mischung = -84.1 dB.

### Tempo, Lautheit, Klang (beide in Spiellautstaerke)

| | Katakomben | Jagd im Ascheregen |
|---|---|---|
| Tempo (aus dem Bau-Skript) | 60 BPM, kein Schlagzeug | 120 BPM |
| Lautheit ganzes Stueck (LUFS) | -29.6 | -30.1 |
| lauteste 400 ms (LUFS) | -25.9 | -26.2 |
| Spitze (dBFS) | -17.7 | -15.8 |
| Spitze ueber Effektivwert (dB) | 13.4 | 15.0 |
| harte Einsaetze je Sekunde (+6 dB in 30 ms) | 3.52 | 5.56 |
| Pegelhub 10-ms-Werte, 90. gegen 10. Perzentil (dB) | 8.2 | 13.2 |
| Spektrum-Schwerpunkt, Median (Hz) | 190 | 681 |
| Band <150 Hz (dB unter gesamt) | -3.5 | -1.6 |
| Band 150-600 Hz (dB unter gesamt) | -7.3 | -9.9 |
| Band 600-3k Hz (dB unter gesamt) | -34.3 | -26.1 |
| Band >3k Hz (dB unter gesamt) | -64.2 | -31.9 |

### Harmonie beim Zurueck (aus den Noten berechnet)

- Sekunden der Ueberblendung mit mindestens einem Halbton-Gegeneinander: 66 %
- Sekunden, in denen beide genau denselben Akkord spielen: 19 %
- haeufigste Paare: H gegen C (25 %), C gegen H (19 %), G gegen Fis (16 %), Fis gegen G (12 %)

### Was an der Schnittstelle gleichzeitig klingt (4 s Ueberblendung, Mittel ueber alle 40 Taktgrenzen)

- Einsaetze des Kampfstuecks, die noch beginnen: Kick 9, Hi-Hat 29, Zupfer 13, Bass 5, Tom 1, tiefe Stimme 4
- in den Katakomben im selben Zeitraum: kein Schlagzeug; Chor gehalten, hoechstens ein Glockenschlag oder ein Herzschlag-Paar.
- Lautheit: 4 s davor -30.2, Mitte der Ueberblendung -32.8, 4 s danach -29.9 LUFS (20 Faelle)
- Kampfstueck liegt erst 2.4 s nach Beginn der Blende 6 dB unter den Katakomben, 3.0 s nach Beginn 12 dB darunter
- Spitzen des Kampfstuecks in Sekunde 2 bis 3 der Blende: +2.3 dB gegen die Spitzen der Katakomben

### Zeit (Werte des Einbaus)
- 6,0 s Nachlauf, nachdem kein Gegner mehr hinter dem Spieler her ist, 0 bis 2,0 s bis zur Taktgrenze, 4,0 s Blende: 10,0 bis 12,0 s bis zur Ruhe.
