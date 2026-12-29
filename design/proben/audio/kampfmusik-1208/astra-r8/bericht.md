# Puls im Stein · Astra 8 · #1208

Zum Nachbauen im Repository mit Python 3.12 und ffmpeg

`python -B -X utf8 design/proben/audio/kampfmusik-1208/astra-r8/bauen.py`

Der Aufruf erzeugt die drei OGG-Dateien und prüft die Schleife mit klangfarbe.py. Die Hörnotizen sind manuell geschrieben. Rohstimmen, Vokalspuren, Glocken und Zwischenmischungen liegen unter `tmp/astra-gruft/`. Bei Änderungen an den Klangquellen auch die Cache-Namen im Skript ändern.

## Klang und Ablauf

Ich habe die Katakomben vor Beginn ganz gehört. Die neue Partitur benutzt aus musik_klang die Funktionen choir_raw, bell und drum, aus musik_erzeugen die vier Katakombenakkorde, choir_post mit den originalen Formantgewichten und den 13-ms-Versatz der rechten Chorstimme. Zwei neue Rollen kommen dazu. Ein tiefer Synthesebass folgt den Akzenten der Stimmen. Kurze Steinanschläge aus gedämpften Resonanzen geben dem Herzschlag Unterteilungen. In die Komposition ging keine fertige Aufnahme ein.

Alle Rollen teilen K.REVERB mit K.SEND und K.WET. Die schnellen Schläge schicken weniger Signal in den Hall. Vier Sekunden Hallausklang werden zurückgefaltet. Nach Gleichanteilfilter und Spitzenanpassung folgt ambiente_hp3.ps1_loop kreisförmig, danach nur Pegel und Kodierung.

120 BPM, 4/4, je vier Takte ein Akkord. Die Folge ist Em, C/E, Am/E, Em, C/E, Hm/Fis, Am/E, Em. Bei 0 s beginnt der doppelte Herzpuls mit Betonung auf zwei und vier im Stein. Ab 16 s reagiert der Chor stärker auf synkopierte Schläge. Bei 32 s streckt er die Vokale, der Bass lässt Zwischenschläge frei. Bei 48 s kehrt mit der Glocke der dichte Puls wieder. Die Akzentfolge wechselt in jedem Viertakter.

Die Hörprobe simuliert die Entdeckung bei 8 s, dann 0,23 s Verzögerung und 1 s lineare Kreuzblende. Kampf ab 8,23 s für 30 s. Bei 38,23 s fallen Herzschlag und Stein weg, bei 40,23 s der Bass. Jetzt starten die Katakomben von vorn mit vier Sekunden Einblendung. Bei 42,23 s endet die rhythmische Öffnung des Chors. Ab 44,23 s bleiben zehn Sekunden Katakomben. Der Spielabschlag beträgt 7,1 dB.

## Hörprotokoll

Ja, ich konnte die Dateien intern als PCM in Mono bei 10 kHz hören, ohne Lautsprecher. In jeder Runde habe ich die ersten zehn Sekunden der Katakomben und direkt danach die ersten zehn Sekunden Kampf auf je −23 LUFS abgeglichen. Die komplette finale Schleife habe ich in zwei Hälften gehört, die Naht separat über den Wechsel hinweg. Stereoabbildung und Frequenzen oberhalb 5 kHz konnte ich so nicht beurteilen.

**Runde 5**

Der doppelte Herzschlag drängt gut nach vorn, aber im gleich lauten Vergleich höre ich vor allem ein hohles Klopfen, der Chor verschwindet. Der Raum wirkt dadurch kleiner als im Vorbild. Für Runde 6 rücke ich den Chor nach vorn, dämpfe den Bass und verteile die Steinresonanzen anders.

64 s, −23,1 LUFS, −8,2 dBFS, Naht −71,4 dBFS. 302 Hz, −29,9 dB über 2 kHz, NEBEN DEM ZIEL.

**Runde 6**

Beim Wechsel bleibt die Tiefe des Raums erhalten, aber die schnellen Schläge klingen stumpf. Im Auslauf tritt der lange Vokal recht plötzlich nach vorne. Deshalb stärke ich die Stimme im Kampf und ergänze den Stein um kurze, fein verteilte Resonanzen.

64 s, −23,1 LUFS, −8,9 dBFS, Naht −62,9 dBFS. 233 Hz, −38,8 dB über 2 kHz, NEBEN DEM ZIEL.

**Runde 7**

Die kurzen Steinresonanzen machen die Zwischenschläge klarer, der tiefe Vokal hält den Raum zusammen. Beim Hören des Mittelteils fällt auf, dass der Rhythmus trotz anderer Akkorde lange gleich wirkt. Ich differenziere die Schwerpunkte im Schlagwerk, öffne den Chor im zweiten Teil stärker und lasse im dritten Bassnoten aus.

64 s, −23,1 LUFS, −9,2 dBFS, Naht −71,5 dBFS. 284 Hz, −36 dB über 2 kHz, NEBEN DEM ZIEL.

**Runde 8**

Im Direktvergleich bleibt für mich der dunkle Raum erhalten, der schnelle Steinpuls steht im Kampf deutlich vor dem Chor. Im dritten Abschnitt höre ich mehr Platz zwischen den tiefen Schlägen, die Rückkehr zum langen Vokal gelingt für mich besser als die erste abrupte Entlastung beim Wegfall des Schlagwerks. Der Puls bleibt über die 64 Sekunden sehr präsent.

## Messungen

```text
Stueck                             Schwerpunkt   >2 kHz    LUFS  Spitze
musik-katakomben (Spiel)                193 Hz   -43 dB   -22.5   -10.6
musik-boss (Spiel)                      196 Hz   -42 dB   -22.9   -10.3
musik-haendler (Spiel)                  226 Hz   -37 dB   -22.6   -10.7
musik-boss-r43 (Spiel)                 1307 Hz   -25 dB   -20.4    -8.3
astra-r8/kampf.ogg                      337 Hz   -32 dB   -23.1    -9.3  im Ziel
Ziel: 300-800 Hz, -38 bis -30 dB
```

Ogg Vorbis, 44 100 Hz, stereo. Dekodiert hat die Schleife 2 822 400 Frames (64 s, 32 Takte). Der Auslauf hat 264 600 Frames (6 s), −26,1 LUFS und −13,6 dBFS Spitze. Er behält den Verstärkungsfaktor der Schleife, die letzten 50 ms liegen unter −85 dBFS. Die Hörprobe dauert 54,23 s bei −30,4 LUFS und −16,4 dBFS.

Größte Differenz der angrenzenden Samples beider Kanäle an der Schleifennaht −70,6 dBFS. Alle 32 Ausstiege geprüft, maximal −49,2 dBFS nach Takt 13. Nach Takt 4, 11, 15, 23, 31 und 32 habe ich den Wechsel zusätzlich gehört. Mir fiel weder ein Knacken noch ein unpassender Tonsprung auf. Die Harmoniewechsel nach e-Moll sind hörbar.

Ghul- und Fledermauswarnung, Pistole und Axttreffer waren in einer separaten Testmischung mit je −12 dB gegenüber den Effektdateien deutlich zu hören. Das ist keine Prüfung im Spiel mit Distanzdämpfung und mehreren Gegnern. Eine Freigabe durch den Auftraggeber steht aus.

