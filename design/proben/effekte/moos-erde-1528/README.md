# Probe: Moos- und Erdschicht im Shader (#1528)

Eine Schicht im Level-Shader, die alle Bausteine (Wände, Boden, Säulen, Treppe, Geheimwand, Türrahmen) bedeckt, ohne
eigene Textur je Baustein. Ort und Form folgen aus Weltposition, Neigung, Raster (Wandnähe, Bodenhöhe) und den Fugen
der vorhandenen Kacheln. Figuren, Waffen, Beute und Effekte bleiben frei.

## Bilder

| Datei | Inhalt |
| --- | --- |
| `abnahme-raum.png` | Wandecke: ohne Schicht, Moos A, Erde, beides (Stärke 0.55) |
| `blatt_moosA_2m.png`, `blatt_moosA_9m.png` | Moos A: Wand, Boden, Säule, Treppe; ohne, schwach 0.30, mittel 0.55, stark 0.90 |
| `blatt_moosB_2m.png`, `blatt_moosB_9m.png` | Moos B, sonst gleich |
| `blatt_erde_2m.png`, `blatt_erde_9m.png` | Erde, sonst gleich |
| `nah-wandfuss.png` | Wandfuß aus 2 m, stark, fünffach vergrößert |
| `beute-und-ghul.png` | Ghul aus 4 m und Beute aus 3 m: ohne, mittel, stark (Moos A und Erde zusammen) |
| `gang.gif` | 2,3 s Gang von 5 m auf 2 m an die Wand, mittel: Moos A, Moos B, Moos A mit Erde |

## Die zwei Fassungen des Mooses

- **Moos A (empfohlen):** wächst aus den Fugen (waagerechte zuerst), als Saum am Wandfuß, auf Oberkanten, mit
  Strähnen, die aus Fugen herabhängen, und als dickere Büschel bei hoher Stärke. Liest sich als Bewuchs, ist auch bei
  9 m zu sehen und hat eine klare Stufung.
- **Moos B:** runde Polster mit heller Oberseite und dunkler Unterseite, dazwischen dünner Saum. Plastischer aus der
  Nähe, aber bei schwacher und mittlerer Stärke fast leerer Boden und aus der Ferne sommersprossig.

## Neu erzeugen

Nur auf dem Branch `chore/moos-erde-shader-1528` (der Probecode steckt in `assets/shaders/level.fs` und unter
`src/SilverAndAsh.Game/Probe/`):

    "<Blender>/5.3/python/bin/python.exe" -I design/proben/effekte/moos-erde-1528/erzeugen.py --vorher <Checkout von main>

Weitere Hinweise, Messwerte, Schwächen und Einbau: [notizen.md](notizen.md).
