# Levelaufstieg Runde 4: Glocke A mit kürzerem Ausklang (Issue #1589)

Urteil zu Runde 3: „Glocke sollte nicht so lange ausklingen“. Anschlag, Tonhöhe und Lautstärke bleiben: Die ersten 100 ms
sind Abtastwert für Abtastwert gleich Runde 3 (das Skript prüft es). Danach klingen die Teiltöne schneller ab, die tiefen am
stärksten, der Hall ebenso. **K1 ist abgenommen (Mensch, 2026-12-25: „K1“).** Alle Werte sind gemessen.

Bauen: `python design/proben/audio/levelup-1589/runde-4/bauen.py` (Prüfsummen in `wav.sha256`).

„Hörbar“ = bis ein 20-ms-Fenster zuletzt höchstens 30 dB unter dem lautesten liegt.

| Klang | Datei s | **hörbar s** | bis −40 dB s | Spitze dBFS | lauteste 100 ms | zum Skillpunkt-Ton (0,97 s) unter der eigenen Spitze |
|---|---|---|---|---|---|---|
| Aufstiegs-Klang auf `main` | 0,96 | 0,87 | 0,88 | −12,9 | −18,5 | schon zu Ende |
| Glocke A kurz (Runde 3) | 2,00 | **1,73** | 1,84 | −9,6 | −19,5 | 13 dB |
| **K1** (abgenommen, eingebaut) | 1,80 | **1,19** | 1,58 | −9,6 | −19,7 | 24 dB |
| K2 | 1,25 | **0,80** | 1,04 | −9,6 | −19,8 | 35 dB |

Teiltöne (`tools/audio/klanganalyse.py`): 13, wie in Runde 3. Pegel nach 1 s gegen den Anschlag: Runde 3 −12, K1 −24, K2 −38 dB.
Kein abgeschnittener Schluss: Beim Beginn des Ausblendens liegt K1 schon 31 dB, K2 35 dB unter der Spitze; die letzten 50 ms
sind still (−90 dBFS).

**Skillpunkt-Ton (58 Ticks = 0,97 s, nicht geändert):** Bei K1 klingt die Glocke dann noch leise darunter (23 dB unter dem
Punkt-Ton). Bei K2 ist sie schon verklungen; dazwischen bleiben rund 0,17 s ohne Glocke, die zwei Klänge stehen einzeln.
K2 wäre mit 1,25 s Dateilänge außerdem kürzer, als `LevelUpSoundTests` heute verlangt (mindestens 1,47 s).
