# Messwerte (gemessen, nicht gehoert)

Spitze = max_volume, Mittel = mean_volume (volumedetect), LUFS = integriert, Ende = Spitze der letzten 50 ms,
Baender = Energie unter 300 Hz / 300-3000 Hz / ueber 3000 Hz in dB relativ zum Gesamtmittel.

| Datei | Laenge s | Spitze dBFS | Mittel dB | LUFS | Ende dBFS | <300 | 300-3k | >3k | 99 % Energie bis s |
|---|---|---|---|---|---|---|---|---|---|
| ablauf-1-fund-common.wav | 4.033 | -10.0 | -33.2 | -32.1 | -99.0 | -1.0 | -10.2 | -13.9 | 2.51 |
| ablauf-2-fund-rare.wav | 4.933 | -8.5 | -29.3 | -28.2 | -99.0 | -0.6 | -11.3 | -17.7 | 2.60 |
| ablauf-3-fund-epic.wav | 5.833 | -7.0 | -25.9 | -24.4 | -99.0 | -0.6 | -11.5 | -19.9 | 3.47 |
| ablauf-4-fund-legendary.wav | 6.733 | -5.5 | -22.4 | -22.3 | -99.0 | -0.4 | -13.0 | -20.9 | 4.51 |
| ablauf-5-fund-vampiric.wav | 8.633 | -3.5 | -18.3 | -20.8 | -99.0 | -0.3 | -14.7 | -21.7 | 6.16 |
| begleit-blitzfolge-common.wav | 1.150 | -18.0 | -39.0 | -35.0 | -99.0 | -42.9 | -3.4 | -7.1 | 0.81 |
| begleit-funkeln.wav | 3.460 | -24.0 | -43.7 | -40.3 | -99.0 | -47.3 | -22.6 | -0.6 | 2.96 |
| begleit-knacken-deckel.wav | 1.150 | -14.0 | -32.6 | -31.4 | -78.3 | -1.0 | -10.2 | -23.6 | 0.73 |
| begleit-scherben.wav | 1.500 | -12.0 | -32.6 | -29.2 | -99.0 | -41.9 | -1.5 | -9.5 | 0.81 |
| schlag-1-common.wav | 0.500 | -10.0 | -26.3 | -29.5 | -72.2 | -0.6 | -10.6 | -29.8 | 0.21 |
| schlag-2-rare.wav | 0.650 | -8.5 | -22.3 | -24.5 | -71.2 | -0.4 | -12.4 | -27.5 | 0.30 |
| schlag-3-epic.wav | 0.800 | -7.0 | -19.4 | -23.4 | -64.3 | -0.5 | -11.9 | -22.9 | 0.43 |
| schlag-4-legendary.wav | 1.000 | -5.5 | -16.3 | -21.0 | -58.5 | -0.3 | -14.3 | -22.0 | 0.59 |
| schlag-5-vampiric.wav | 1.800 | -3.5 | -13.1 | -18.7 | -62.4 | -0.2 | -16.9 | -23.6 | 1.29 |

## Raster-Pruefung der Schlaege (54 Ticks = 0,9 s)

Rest = Spitze des Vorgaengers im Fenster 0,85-0,90 s nach seinem Einsatz, relativ zu seiner Spitze. Rueckgang auf -30 dB oder tiefer gilt als nicht verschmierend (Messgrenze der Leitung, kein Hoerurteil).

| Schlag | Spitze dBFS | RMS erste 300 ms | Rest bei 0,9 s rel. Spitze dB | 99 % Energie bis s |
|---|---|---|---|---|
| 1 common | -10.0 | -24.1 | -99.0 | 0.21 |
| 2 rare | -8.5 | -18.9 | -99.0 | 0.30 |
| 3 epic | -7.0 | -15.4 | -99.0 | 0.43 |
| 4 legendary | -5.5 | -11.6 | -34.7 | 0.59 |
| 5 vampiric | -3.5 | -9.5 | -6.5 | 1.29 |

## Steigerung im Zusammenhang (Ablauf Fund Vampiric)

Spitze in 0,3 s ab dem Schlag-Tick und RMS 0-0,6 s ab Schlag, gemessen in `ablauf-5-fund-vampiric.wav`.

| Schlag | Tick | Spitze dBFS | RMS 0-0,6 s dBFS |
|---|---|---|---|
| 1 common | 74 | -10.0 | -26.9 |
| 2 rare | 128 | -8.5 | -21.9 |
| 3 epic | 182 | -7.0 | -18.2 |
| 4 legendary | 236 | -5.5 | -14.1 |
| 5 vampiric | 290 | -3.5 | -9.8 |
