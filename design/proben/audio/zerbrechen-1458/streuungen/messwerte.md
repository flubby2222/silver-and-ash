# #1458: Streuungen der gewählten Zerbrech-Klänge

Gewählt: Fass C (Astra), Urne B, Kürbis B; Eimer/Stuhl vorläufig C (Astra). Fassung 1 ist jeweils der gewählte Klang
(bytegleich, per Prüfsumme geprüft), 2 bis 4 sind Streuungen. **Ungehört:** nur gemessen.

Erzeugt mit `python design/proben/audio/zerbrechen-1458/streuungen/streuen.py` (feste Seeds, zwei Läufe bytegleich,
`wav.sha256`). Die Astra-Synthese steht in `astra_bruch.py` (Herkunft im Kopf).

## Anhören

- Je Klang (AAC, nur Ton): `folge-holz-gross.mp4` (Fass), `folge-holz-klein.mp4` (Eimer/Stuhl), `folge-ton.mp4` (Urne),
  `folge-weich.mp4` (Kürbis): Fassung 1, 2, 3, 4 mit 0,8 s Pause.
- `gesamt-mit-waffen.mp4`: erst Klinge, Pistole, Axttreffer, dann je Klang allein und zusammen mit jeder Waffe
  (beide ab Sample 0). Alles mit Faktor 0,70 (`SoundBoard.MasterVolume`), Verhältnisse wie im Spiel ohne Entfernung.

| ab s | Inhalt |
|---|---|
| 0.0 | Klinge |
| 1.2 | Pistole |
| 2.6 | Axttreffer |
| 4.1 | Fass allein |
| 5.9 | Fass mit Klinge |
| 7.6 | Fass mit Pistole |
| 9.4 | Fass mit Axttreffer |
| 11.2 | Eimer/Stuhl allein |
| 12.7 | Eimer/Stuhl mit Klinge |
| 14.1 | Eimer/Stuhl mit Pistole |
| 15.6 | Eimer/Stuhl mit Axttreffer |
| 17.1 | Urne allein |
| 18.7 | Urne mit Klinge |
| 20.3 | Urne mit Pistole |
| 21.9 | Urne mit Axttreffer |
| 23.6 | Kürbis allein |
| 25.2 | Kürbis mit Klinge |
| 26.8 | Kürbis mit Pistole |
| 28.4 | Kürbis mit Axttreffer |

## Was streut

Gleich bleiben: Treffer bei Sample 0, Bruch-Zeitpunkt, Aufbau, Länge, lautestes 100-ms-Fenster.
Es ändern sich die Einsätze der Bruchstücke nach dem Bruch (bis 1,4 Ticks = 23 ms), ihre Stärke (0,75 bis 1,3),
die Verteilung der Splitter (eigener Seed je Fassung) und die Tonhöhe (0,94 / 1,06 / 0,97, höchstens gut ein Halbton).
Die Spalte *Abstand* ist der mittlere Unterschied der 10-ms-Hüllkurve zu Fassung 1. Beim Kürbis ist er kleiner
(3 bis 4 dB) als bei den anderen (5 bis 7 dB).

| Datei | Klang | Länge s | Spitze dBFS | lautestes 100-ms-Fenster dBFS | letzte 50 ms dBFS | Tonhöhe | Abstand zu Fassung 1 dB |
|---|---|---|---|---|---|---|---|
| `holz-gross-1.wav` | Fass | 0.98 | -4.2 | -14.7 | still | 1.00 | - |
| `holz-gross-2.wav` | Fass | 0.98 | -2.9 | -14.7 | still | 0.94 | 6.2 |
| `holz-gross-3.wav` | Fass | 0.98 | -2.9 | -14.7 | still | 1.06 | 5.4 |
| `holz-gross-4.wav` | Fass | 0.98 | -2.9 | -14.7 | still | 0.97 | 6.8 |
| `holz-klein-1.wav` | Eimer/Stuhl | 0.67 | -4.8 | -17.5 | -82 | 1.00 | - |
| `holz-klein-2.wav` | Eimer/Stuhl | 0.67 | -5.6 | -17.5 | -93 | 0.94 | 7.2 |
| `holz-klein-3.wav` | Eimer/Stuhl | 0.67 | -4.7 | -17.5 | -92 | 1.06 | 6.8 |
| `holz-klein-4.wav` | Eimer/Stuhl | 0.67 | -5.3 | -17.5 | -100 | 0.97 | 5.2 |
| `ton-1.wav` | Urne | 0.82 | -5.8 | -16.0 | -103 | 1.00 | - |
| `ton-2.wav` | Urne | 0.82 | -5.9 | -16.0 | -95 | 0.94 | 5.4 |
| `ton-3.wav` | Urne | 0.82 | -4.6 | -16.0 | -91 | 1.06 | 5.3 |
| `ton-4.wav` | Urne | 0.82 | -5.3 | -16.0 | -103 | 0.97 | 5.0 |
| `weich-1.wav` | Kürbis | 0.83 | -5.8 | -16.5 | -83 | 1.00 | - |
| `weich-2.wav` | Kürbis | 0.83 | -6.4 | -16.5 | -78 | 0.94 | 3.0 |
| `weich-3.wav` | Kürbis | 0.83 | -5.9 | -16.5 | -71 | 1.06 | 3.8 |
| `weich-4.wav` | Kürbis | 0.83 | -6.0 | -16.5 | -86 | 0.97 | 3.6 |

| Datei | Mittel (RMS) dBFS | LUFS | <300 Hz % | 300–3000 Hz % | >3000 Hz % |
|---|---|---|---|---|---|
| `holz-gross-1.wav` | -23.2 | -25.0 | 54 | 45 | 1 |
| `holz-gross-2.wav` | -23.0 | -24.7 | 58 | 40 | 2 |
| `holz-gross-3.wav` | -23.1 | -24.6 | 55 | 43 | 2 |
| `holz-gross-4.wav` | -23.1 | -24.9 | 65 | 34 | 1 |
| `holz-klein-1.wav` | -25.0 | -26.8 | 47 | 48 | 5 |
| `holz-klein-2.wav` | -24.7 | -26.2 | 42 | 53 | 6 |
| `holz-klein-3.wav` | -25.1 | -27.0 | 42 | 52 | 6 |
| `holz-klein-4.wav` | -25.3 | -27.7 | 45 | 51 | 4 |
| `ton-1.wav` | -24.4 | -27.1 | 46 | 54 | 1 |
| `ton-2.wav` | -24.5 | -27.5 | 46 | 53 | 1 |
| `ton-3.wav` | -24.4 | -27.2 | 43 | 56 | 1 |
| `ton-4.wav` | -24.5 | -27.4 | 43 | 56 | 1 |
| `weich-1.wav` | -21.6 | -22.5 | 70 | 30 | 0 |
| `weich-2.wav` | -20.9 | -21.5 | 69 | 30 | 0 |
| `weich-3.wav` | -21.5 | -22.4 | 69 | 31 | 0 |
| `weich-4.wav` | -21.0 | -21.9 | 71 | 29 | 0 |

Spektrogramme (je Bild von oben nach unten Fassung 1 bis 4): `bilder/holz-gross.png`, `bilder/holz-klein.png`,
`bilder/ton.png`, `bilder/weich.png`.

## Neben den Waffenklängen

Aktiv ist Klangpaket 1: Klinge `p1-treffer-*`, Pistole `p1-schuss-*`, Axt `axt-treffer-*`. `klinge-1.wav` und
`pistole.wav` gehören zum alten Paket; `saeule-bruch.wav` steht als Vergleich dabei.

| Datei in `assets/audio/` | Spitze dBFS | lautestes 100-ms-Fenster dBFS |
|---|---|---|
| `p1-treffer-1.wav` | -4.5 | -21.1 |
| `p1-schuss-1.wav` | -1.5 | -12.5 |
| `axt-treffer-hart.wav` | -4.5 | -14.7 |
| `p1-treffer-2.wav` | -4.5 | -20.0 |
| `p1-treffer-3.wav` | -4.5 | -21.1 |
| `p1-schuss-2.wav` | -1.5 | -12.4 |
| `p1-schuss-3.wav` | -1.5 | -12.7 |
| `axt-treffer-fleisch.wav` | -4.5 | -14.5 |
| `klinge-1.wav` | -4.9 | -19.9 |
| `pistole.wav` | -1.5 | -12.2 |
| `saeule-bruch.wav` | -5.3 | -10.5 |

## Vorschlag für den Pegel im Spiel

Dateien so übernehmen und wie alle kurzen Klänge mit Lautstärke 1,0 spielen (`SoundBoard.SoundVolume`); der Pegel
steckt in der Datei. Damit braucht #1443 keinen eigenen Regler.

| Klang | lautestes 100-ms-Fenster dBFS | zu Klinge (−21) | zu Pistole (−12,5) | zu Axttreffer (−14,7) |
|---|---|---|---|---|
| Fass | −14,7 | +6,3 | −2,2 | 0,0 |
| Eimer/Stuhl | −17,5 | +3,5 | −5,0 | −2,8 |
| Urne | −16,0 | +5,0 | −3,5 | −1,3 |
| Kürbis | −16,5 | +4,5 | −4,0 | −1,8 |

Alle liegen über dem Klingentreffer und unter Pistole und Säulenbruch (−10,5). Ob das Zerbrechen den Klingentreffer
zu sehr zudeckt, kann nur das Hören zeigen; falls ja, alle vier Dateisätze gemeinsam um 3 dB senken (dann liegt
Eimer/Stuhl etwa gleichauf mit der Klinge). Die größte Summe aus Bruch und Waffe liegt bei 0,7 Gesamtlautstärke
bei höchstens rund −3 dBFS Spitze.
