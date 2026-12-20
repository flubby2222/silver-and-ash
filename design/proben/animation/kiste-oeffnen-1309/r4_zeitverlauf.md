# Zeitverlauf Runde 4: Kiste öffnen (Probestück #1309)

Quelle der Zahlen: `r4_kiste_zeit.py` (setzt `T0 = 74` in `r2_kiste_zeit.py`, baut auf `r3_kiste_zeit.py` auf). Ticks, 60 je Sekunde. Gegenüber Runde 3 sind alle Zeiten ab dem Deckelanschlag **unverändert**, alle Schläge liegen **30 Ticks (0,5 s) später**.

## Ankerpunkte für Klang (neu gegenüber Runde 3 fett)

| Tick | Ereignis | Hinweis |
|---|---|---|
| 0-10 | Knacken | wie Runde 3 |
| 10-24 | Deckel schlägt auf | wie Runde 3 |
| 24 | Anschlag des Deckels bei 113 Grad | wie Runde 3; Nachfedern 30 / 39,5 / 45 |
| **12-62** | **Blitzfolge der Gegenstände (Common 8 Blitze statt 2; Abstand 4 bis 10 Ticks, gleiche Geschwindigkeit wie vorher)** | Durchlauf-Geräusch länger, 50 Ticks |
| **74 / 128 / 182 / 236 / 290** | **Ruck von Schlag 1 bis 5 (vorher 44 / 98 / 152 / 206 / 260)** | Innehalten 12 Ticks vorher (ab 62) |
| Ende der Stufe | **120 / 174 / 228 / 282 / 336** (vorher 90 / 144 / 198 / 252 / 306) | |
| ab Schlag 1 | **Strahlen aus der Inhaltsfläche: 2 / 4 / 6 / 8 / 10** (links und rechts gleich viele, spiegelbildlich) | Wachsen wie Runde 3 |
| Auftauchen des Fundes (Ruck + 18) | Schimmer am Fund startet 8 Ticks später | Funkeln, leises Glitzern |

Abstände zwischen den Schlägen (54 Ticks) und alle Zeiten innerhalb eines Schlags sind unverändert. Wartezeit vor dem Schlag der Stufe 1: 74 Ticks = 1,23 s (vorher 0,73 s).

## Strahlen (neu)

| Stufe | Anzahl | links / rechts | Länge | Winkel zur Senkrechten |
|---|---|---|---|---|
| 1 Common | 2 | 1 / 1 | 62 % der Länge der anderen Stufen, schmaler | 14 Grad |
| 2 Rare | 4 | 2 / 2 | 100 % | 14 bis 24 Grad |
| 3 Epic | 6 | 3 / 3 | 100 % | 14 bis 24 Grad |
| 4 Legendary | 8 | 4 / 4 | 100 % | 14 bis 29 Grad |
| 5 Vampiric | 10 | 5 / 5 | 100 % | 14 bis 34 Grad |

Fußpunkte auf der Inhaltsfläche (Oberkante 0,286, Fuß 0,298), x = ±(0,04 + 0,03 * Rang), z = -0,09 bis -0,13 (hinter der Fundachse): `ergebnis/r4_pruefung.txt`. Stufe 4 und 5 wiegen ±3 Grad gleichzeitig nach außen (Spiegelbild bleibt).

Aussehen: Punktmuster (Bayer 4x4, `r4_bayer4.png`) wie in der Effekt-Probe r2/r3: Dichte nimmt zur Spitze ab, heller Kern, Randfarbe Stufenfarbe. Zellgröße 1,8 cm.

## Schimmer am Fund (neu, ersetzt den Schein)

Zahlen aus `LootShimmer.cs` des Spiels: Aufleuchten in 8 Stufen (Periode 1,73 s, Mischung zur Stufenfarbe 0,20 bis 0,70; im Film als Farbe und Stärke des Fundlichts), 9 Funken-Würfel auf fünf Ringen (Radius 0,20 bis 0,28 m, 137,5 Grad Versatz, steigen 0,75 m, nach 75 % der Strecke aus). Klang: leises Funkeln, Takt 1,73 s.

## Prüfung (`ergebnis/r4_pruefung.txt`)

Alle Ticks aller Stufen: 0 Ticks mit Befund (Durchstich Deckel/Kiste/Leuchtfläche, **neu: Strahl gegen Deckel und Kiste**). Verdeckung des Fundes nach den ersten 10 Ticks nach dem Auftauchen 0,0 % (in den ersten 10 Ticks 40 bis 44 %, Schlagfunken am Rand), Scherben max 8,4 %. Der Schimmer am Fund zählt nicht als Verdeckung (Funken-Würfel sitzen an der Außenseite der Ringe, geprüft an Standbildern).
