# Hörprobe #1458: Gegenstände zerbrechen

Alles synthetisch (`bauen.py`, Python-Standardbibliothek, Bausteine aus `tools/audio/synth.py`, feste Seeds).
**Ungehört:** Ob ein Klang nach seinem Material klingt, ist nicht gemessen.

## Anhören

- Filme mit Ton: `filme/fass-{a,b}.mp4`, `filme/urne-{a,b}.mp4`, `filme/kuerbis-{a,b}.mp4` (Nahkampf aus 2 m aus der
  Probe #1449, Commit 748d52db). Unterlegt ist nur das Zerbrechen, ohne Waffenklang.
- Kleines Holz (Eimer, Stuhl) hat keinen Film.
- Alles nacheinander: `alle-nacheinander.wav`

| Beginn s | Ende s | Klang |
|---|---|---|
| 0.0 | 1.0 | `holz-gross-a` |
| 1.8 | 2.8 | `holz-gross-b` |
| 3.6 | 4.3 | `holz-klein-a` |
| 5.1 | 5.8 | `holz-klein-b` |
| 6.6 | 7.4 | `ton-a` |
| 8.2 | 9.0 | `ton-b` |
| 9.8 | 10.7 | `weich-a` |
| 11.5 | 12.3 | `weich-b` |

## Fassungen

| Material | A | B |
|---|---|---|
| Holz groß (Fass) | hohler, tönender Fasskörper; Dauben klappern mit Tonhöhe; Reifen stumpf | trockenes Krachen ohne Ton: tiefer Stoß, Serie harter Knackse, reißende Fasern, stumpfe Bretter; Reifen leiser |
| Holz klein (Eimer, Stuhl) | heller hohler Schlag, wenige klappernde Teile | Schnappen und Splittern ohne Tonhöhe, kurze stumpfe Teile |
| Ton (Urne) | hohler Topfschlag, Zerspringen in viele kurz klirrende Scherben, Deckel | dicke Irdenware: dumpfes Knirschen und Bröckeln, kaum Klang, oben bei 2,8 kHz beschnitten |
| Weich (Kürbis) | nass: Nachgeben, Aufreißen, klatschendes Fruchtfleisch, Kerne | hohl und knackig: Schale wie ein Holzkürbis, harter Riss, dumpfe Plumpser |

## Zeitbezug

Sample 0 = sichtbarer Treffer H (Aufblitzen; im Film Tick 22 = 0,37 s). Bruch ab H+2 (Fass), H+1 (Urne),
H+4 (Kürbis). Geführte Teile (Deckel, Daubenlängen, Spalten, Scherben am Boden) schlagen im Klang an dem Tick
auf, der aus dem Effekt-Code folgt; die frei fliegenden Stücke sind geschätzt und gestreut.

## Messwerte

| Datei | Länge s | Spitze dBFS | Mittel (RMS) dBFS | LUFS | <300 Hz % | 300–3000 Hz % | >3000 Hz % | unter −40 dBFS ab s | letzte 50 ms dBFS |
|---|---|---|---|---|---|---|---|---|---|
| `holz-gross-a.wav` | 0.99 | -4.3 | -20.9 | -21.7 | 58 | 40 | 2 | 0.88 | -80 |
| `holz-gross-b.wav` | 0.98 | -4.1 | -21.5 | -21.4 | 33 | 59 | 8 | 0.85 | -81 |
| `holz-klein-a.wav` | 0.77 | -5.9 | -24.1 | -24.9 | 28 | 70 | 2 | 0.65 | -91 |
| `holz-klein-b.wav` | 0.67 | -5.2 | -25.2 | -26.3 | 52 | 41 | 6 | 0.56 | -92 |
| `ton-a.wav` | 0.76 | -6.5 | -23.3 | -23.8 | 15 | 81 | 4 | 0.56 | -95 |
| `ton-b.wav` | 0.82 | -5.8 | -24.4 | -27.1 | 46 | 54 | 1 | 0.53 | -103 |
| `weich-a.wav` | 0.86 | -7.0 | -23.3 | -24.4 | 49 | 50 | 1 | 0.68 | -97 |
| `weich-b.wav` | 0.83 | -5.8 | -21.6 | -22.5 | 70 | 30 | 0 | 0.70 | -83 |

Lautestes 100-ms-Fenster (dBFS), so gepegelt: Holz groß -14,5, Ton -16,0, weich -16,5, Holz klein -17,5; A und B
eines Materials gleich. Zum Vergleich im Spiel: Säulen-Bruch -10,6, Axt-Treffer -14,5, Klingen-Treffer -19 bis -20,
Pistole -12,2, Kiste öffnen -21,6. Kein Übersteuern (höchste Spitze -4,1 dBFS). Zwei Läufe ergeben dieselben
Prüfsummen (`wav.sha256`).

## Spektrogramme

### holz-gross-a

![holz-gross-a](bilder/holz-gross-a.png)

### holz-gross-b

![holz-gross-b](bilder/holz-gross-b.png)

### holz-klein-a

![holz-klein-a](bilder/holz-klein-a.png)

### holz-klein-b

![holz-klein-b](bilder/holz-klein-b.png)

### ton-a

![ton-a](bilder/ton-a.png)

### ton-b

![ton-b](bilder/ton-b.png)

### weich-a

![weich-a](bilder/weich-a.png)

### weich-b

![weich-b](bilder/weich-b.png)
