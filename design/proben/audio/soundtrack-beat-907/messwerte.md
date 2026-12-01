# Messwerte und Aufbau – Hörprobe Soundtrack mit Beat (Issue #907)

Stand 2026-12-01. Alles per Synthese-Skript (Python-Standardbibliothek, `ffmpeg`), nichts heruntergeladen. Ich kann nicht hören: Dieses Blatt beschreibt, was gebaut und gemessen wurde. Wie es klingt, entscheidet der Mensch.

## Abweichung von der Audio Bible

Die Bible sagt noch "Keine komponierte Musik in 1.0". Diese Probe weicht davon ab, weil der Mensch den Beat ausdrücklich gewünscht hat. Sie bleibt ein Probestück außerhalb des Spiels; die Bible ändert erst die Leitung nach dem Urteil. Alle übrigen Regeln gelten weiter: nichts Helles, Schrilles oder Süßes, Bedrohung durch Tiefe statt Menge, Jingles mono, Ende leise (Regel 7, hier für die Jingles geprüft), PS1-Kette (22,05 kHz, ADPCM) bei den Schleifen.

## Aufbau Kampfmusik (Schleifen, Stereo, 4/4)

Gemeinsame Basis (Stimmung von `musik-katakomben`): Chor auf "u", Glocke, Akkordfolge mit Grundtönen 40/40/40/42 (Halbtonschritt am Ende der Folge). Darüber je Fassung eine eigene Schlagwerk-Schicht. Ruhig und Kampf nutzen dieselbe Basis mit gleichem Verstärkungsfaktor, nur die Beat-Schicht kommt im Kampf dazu; so lässt sich der Beat später über das Ruhig-Bett einblenden.

| Fassung | BPM | Takte | Schichten | Idee |
|---|---|---|---|---|
| a "schwerer-takt" | 84 | 16 | Chor, Glocke, Sub-Ton, Bassdrum, Fellschlag auf 2 und 4, wenig Hats | langsam, Halbzeit-Gefühl, der Beat trägt nur, die Stimmung bleibt vorn |
| b "eisen-marsch" | 110 | 24 | Chor, Glocke, Basspuls (Klang aus #548), Bassdrum, Fellschlag, Eisenschlag, Hats | gerader Marsch, Basspuls als rhythmischer Boden |
| c "gebrochener-schlag" | 140 | 28 | Chor, Glocke, Basspuls, gebrochene Bassdrum, Fellschlag, Eisenschlag, Hats | schneller, verschobene Akzente |

Pegel der Bestandteile nach Mischfaktor (RMS in dBFS, aus den Rohspuren): 

| Fassung | Chor | Glocke | Bass | Schlagwerk | Hats |
|---|---|---|---|---|---|
| a | -7,6 | -26,2 | -12,4 | -17,4 | -53,3 |
| b | -8,5 | -27,8 | -16,7 | -18,0 | -59,3 |
| c | -8,6 | -27,5 | -13,9 | -15,7 | -52,8 |

Das Schlagwerk liegt im Mittel deutlich unter dem Chor (Schläge sind kurz, die Spitzen liegen höher als das Mittel). Der Kampf liegt in a nur 1,3 dB über dem Ruhig-Mittel. Offener Punkt: Falls der Beat in der Hörprobe zu leise ist, sind die Schlagwerk-Faktoren in `VERSIONS[...]["mix"]["drums"]` der erste Hebel.

## Aufbau Ruhig und Übergang

- `ruhig-a-...`: Chor, Glocke, Sub-Ton von Fassung a, ohne Beat. Gleiche Länge und gleiche Akkorde wie `kampf-a`.
- `uebergang-a-...`: Überblendung in einer Datei, Ruhig, dann Beat ein, dann wieder aus, damit Ein- und Ausstieg hörbar sind. Das ist eine Demo-Datei, keine Schleife für den Einbau.

## Aufbau Jingles (mono, 22,05 kHz, durch PS1-Kette)

Länge steigt mit der Stufe (1,0 / 1,3 / 1,7 / 2,0 s), Mittel steigt (-27,0 / -25,5 / -24,0 / -22,5 dBFS). Spitze höchstens -2 dBFS vor der Kette.

- Reihe a "glocke-und-chor": Worn eine dumpfe Glocke (E3) mit leisem Holz-Klopfen; Forged zwei Glocken (E3, B3); Royal drei Glocken aufwärts (E3, G3, B3) mit Chor "u" darunter; Vampiric ein anschwellender Chor (tiefe Töne ab E2) bis 0,75 s, dann tiefer Glockenschlag und ein Sub-Ton.
- Reihe b "eisen-und-kehle": Worn ein tiefer Bassdrum-Schlag; Forged zwei Eisenschläge (330 und 440 Hz) im Abstand von 0,19 s; Royal vier gezupfte FM-Töne aufwärts (E3, G3, B3, E4); Vampiric ein Herzschlag-Paar (zweiter Schlag leiser) mit weiteren Schichten, Details im Skript (`b_vampiric`).
- `jingle-?-reihe-...wav`: alle vier Stufen hintereinander (9,6 s) zum Vergleichen.

## Messwerte

Spitze/Mittel über die ganze Datei, Lautheit in LUFS, Bänder in dB gegen das Gesamtmittel, "Ende" ist die Spitze der letzten 50 ms. Bei Schleifen: Naht = Sprung vom letzten zum ersten Sample gegen das 99,9-Prozent-Nachbarsample (je Kanal); "Pegel an der Naht" = 200 ms um die Naht gegen das Dateimittel.

Hinweis zur Spalte "stärkste Wiederholung": Die Autokorrelation der tiefen Hüllkurve liefert bei synkopierten Mustern ein Vielfaches oder eine Hälfte des gebauten Tempos (a: 176 statt 84, c: 78 statt 140); nur b stimmt (109 gegen 110). Sie ist deshalb keine Tempo-Gegenprobe, die gebauten BPM stehen oben.

Hinweis zur Naht von `uebergang-a`: Im dekodierten OGG liegt der Sprung links bei 0,00497 gegen 0,00449. Die Datei endet und beginnt mit denselben Sampleinhalten wie `ruhig-a`, deren Naht ok ist; die Überschreitung um 0,0005 (rund -46 dBFS) ist vermutlich Vorbis-Randkodierung. Nicht an der WAV nachgemessen.

Die vollständige Tabelle (mit Pegelverhältnissen der Bänder und Pegel an der Naht) steht in `tabelle.md`, Spektrogramme je Datei unter `spektrogramme/`.

| Datei | Länge | Spitze | Mittel | Lautheit | Ende | Naht |
|---|---|---|---|---|---|---|
| kampf-a (84 BPM) | 45,71 s | -10,4 | -24,0 | -24,9 LUFS | -19 | ok |
| kampf-b (110 BPM) | 52,36 s | -8,3 | -24,0 | -23,1 LUFS | -18 | ok |
| kampf-c (140 BPM) | 48,00 s | -10,9 | -24,0 | -24,0 LUFS | -20 | ok |
| ruhig-a | 45,71 s | -12,4 | -25,3 | -26,0 LUFS | -19 | ok |
| uebergang-a | 45,71 s | -10,4 | -24,5 | -25,3 LUFS | -20 | knapp nicht ok (OGG, siehe oben) |
| jingle-a 1 worn | 1,00 s | -18,3 | -27,0 | -28,3 LUFS | -63 | – |
| jingle-a 2 forged | 1,30 s | -14,6 | -25,5 | -26,4 LUFS | -52 | – |
| jingle-a 3 royal | 1,70 s | -11,1 | -24,0 | -24,8 LUFS | -53 | – |
| jingle-a 4 vampiric | 2,00 s | -11,0 | -22,5 | -23,2 LUFS | -54 | – |
| jingle-b 1 worn | 1,00 s | -13,7 | -27,0 | -29,7 LUFS | -84 | – |
| jingle-b 2 forged | 1,30 s | -12,2 | -25,5 | -25,0 LUFS | -84 | – |
| jingle-b 3 royal | 1,70 s | -11,1 | -24,0 | -24,9 LUFS | -72 | – |
| jingle-b 4 vampiric | 2,00 s | -9,2 | -22,5 | -26,1 LUFS | -53 | – |

Alle Spitzen liegen unter -1,5 dBFS, die Mittel der Kampfstücke bei -24,0 dBFS (Maß aus #427). Bei den Jingles liegen die Enden bei -52 bis -84 dBFS; Regel 7 (höchstens -50 dBFS) ist erfüllt. Anmerkung: LUFS steigt nicht durchgehend mit der Stufe (b 4 vampiric -26,1 LUFS bei Mittel -22,5 dBFS), weil dort viel Energie unter 100 Hz liegt, die die K-Gewichtung abwertet.

## Empfehlungen (Vorhersage, kein Hörurteil)

- Kampfmusik: **Fassung a (84 BPM)**. Begründung aus den bisherigen Urteilen: Der Mensch mag die dunkle, langsame Musik; a lässt den Chor führen und nimmt dem Beat die Schärfe. Basspuls vor Trommel und Amboss (#548) und "Schlag mit Chor" (Skillpunkt) sprechen für Tiefe statt Dichte. b und c sind als Richtungen für "moderner" gedacht und weiter von der Bible-Stimmung weg.
- Jingles: **Reihe a (Glocke und Chor)**. Sie bleibt in der Chor-Familie, die schon abgenommen wurde; Reihe b nutzt einen neuen Eisen-/Kehle-Klang ohne bisheriges Urteil.
