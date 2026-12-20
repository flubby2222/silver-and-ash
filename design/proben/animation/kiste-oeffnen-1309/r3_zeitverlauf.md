# Zeitverlauf Runde 3: Kiste öffnen (Probestück #1309)

Quelle der Zahlen: `r3_kiste_zeit.py` (baut auf `r2_kiste_zeit.py` auf). Ticks, 60 je Sekunde. Ablauf, Schlagzeiten und Blitzfolge bleiben wie in Runde 2; neu sind Deckel, Stufenlicht, Atmen, Strahlen.

## Ankerpunkte für Klang

| Tick | Ereignis | Hinweis |
|---|---|---|
| 0-10 | Knacken (Deckel 1,4 Grad, fällt zurück) | leises Holzknacken |
| 10-24 | Deckel schlägt auf (beschleunigt, Winkel ~ x^2,2) | Anlauf, Holz-Schwung |
| **24** | **Anschlag des Deckels bei 113 Grad** (eigenes Ereignis) | hartes Holz/Scharnier; Kiste zuckt 7 mm, hüpft 12 mm, blasser Lichtstoß |
| 30 / 39,5 / 45 | Nachfedern: Tiefpunkte (13, 5, 1,6 Grad unter 113) | drei abklingende Prellschläge, Rückprall 12, 7, 4 Ticks; Ruhe ab 47 |
| 44 / 98 / 152 / 206 / 260 | Ruck von Schlag 1-5 (Enthüllung der Stufe bei ihrem Schlag) | Innehalten 12 Ticks vorher |
| Ruck+0 | Lichtstoß in der Stufenfarbe, Kistenbeben | wie Runde 2 |
| ab Schlag 2 | Strahlen im Raum (3/5/7/9), wachsen in 16 Ticks | Schlag 2 bis 5 |
| nach Enthüllung | Dauerfunken (Epic 8, Legendary 16, Vampiric 22), bei Vampiric 6 Tropfen | leises Knistern, Vampiric: Herzschlag 72 Ticks Periode |
| Vampiric nach 260 | Raum dunkelt in 90 Ticks auf 42 % | Tiefton, Herzschlag |

## Deckel

| Phase | Beginn | Dauer | Verlauf | Winkel |
|---|---|---|---|---|
| Knacken | 0 | 10 | ease-in, dann zurück | 0 bis 1,4 bis 0 |
| Aufschlagen | 10 | 14 | beschleunigt (x^2,2) | 0 bis 113 Grad |
| Anschlag | 24 | 0 | harter Stopp | 113 |
| Nachfedern | 24 | 12 / 7 / 4 | Sinushalbwellen, Tiefe 13 / 5 / 1,6 Grad | 113 minus Tiefe |
| Stehen | 47 | bis Ende | fest | 113 (nie darüber) |
| Mitzucken je Schlag | Ruck minus 12 | ~30 | duckt sich 1,0 + 1,2 x Stärke Grad (max 3,2), federt aus | nur nach unten |

## Stufenlicht, Atmen (Effektrunde 3)

| Stufe | Atem-Stärke (Film, doppelt der Effektrunde) | Periode | Strahlen | Dauerfunken | Sonst |
|---|---|---|---|---|---|
| 1 Common | 20 % | 3,4 s | 0 | 0 | |
| 2 Rare | 24 % | 3,0 s | 3 | 0 | |
| 3 Epic | 28 % | 2,6 s | 5 | 8 | |
| 4 Legendary | 34 % | 2,2 s | 7, wiegen ±6 Grad / 2,4 s | 16 | |
| 5 Vampiric | Herzschlag 0,8 bis 1,25 | 72 Ticks | 9, wiegen | 22 | 6 Tropfen, Raum auf 42 % |

Atmen setzt 10 Ticks nach dem Ruck ein (weicher Einstieg über 12 Ticks) und wirkt gleichmäßig auf die ganze Fläche.

## Inhaltsfläche

Knoten `glow` des Modells `kiste_h2_platte_futter.glb`, gleichmäßig leuchtend in der Stufenfarbe, ohne Muster. Skaliert 1,37 (x ±0,411, y ±0,26 m, Innenraum ±0,42 / ±0,27), Oberkante 0,286 m über Kistenboden. Der Fund schwebt darüber.

## Prüfung (`ergebnis/r3_pruefung.txt`)

Alle Ticks aller fünf Stufen (Stufe 5 mit neuem Fund): 0 Ticks mit Befund (Durchstich Deckel/Kiste/Leuchtfläche per BVH, Wand). Abstand Fund zur Leuchtfläche min 0,160 m, Blitz-Gegenstände min 0,68 m.

## Abweichungen und Unsicherheiten

- Der Effektdesigner rechnet in Pixeln (NumPy), im Film sind es Blender-Dreiecke und -Lampen: Zahlen übernommen (Anzahl, Stärke, Periode, Winkel), Aussehen ist eine Übersetzung.
- Atem-Stärke im Film doppelt, weil die Fläche tief im Kasten liegt und flach gesehen wird; bei Bedarf in `BREATH_MUL` zurücknehmen.
- Strahlen sind große flache Dreiecke zur Kamera gedreht; bei Vampiric füllen sie das Bild stark. Ob das zu viel ist, urteilt der Mensch.
- Klang-Zeiten sind Vorschläge, Spielwerte stehen nicht fest.
