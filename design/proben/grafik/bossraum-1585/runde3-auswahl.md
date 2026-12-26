# Gorms Halle, Runde 3: Durchsicht aller Stücke (#1585)

Was ist hier passiert? Eine Bruderschaft hat hier ihre Toten bestattet. Später wurde die Halle zum Kerker für Gorm: An der
Stirnwand hängen seine Ketten, die Gräber daneben sind abgeräumt, die Särge stehen in der Ecke. Er hat getobt, im Osten ist
die Wand eingebrochen, seitdem läuft dort Wasser und es wächst zu. Im Westen brennen noch Kerzen vor den Gräbern.
Daraus folgt die Verteilung: **Westen** gepflegt und trocken, **Tor links** die Ecke der Wärter, **Osten** nass und eingebrochen,
**Südosten** überwachsen, **Südwesten** abgeräumt.

Bedingungen: nur Abgenommenes, höchstens 400 Dreiecke, höchstens 0,9 m vor der Wand (Gorms Körper kommt mit 0,9 m Radius nie
näher), nichts wie Beute, wie eine rissige Wand oder wie ein Durchgang.

## Im Spiel

| Stück | Dreiecke | ja/nein | Warum |
|---|---|---|---|
| Nische tief, tief mit Brett | 322 / 342 | ja, 3 + 9 | trägt Kerzen, Schädel, Flaschen; einige bleiben leer |
| Nische flach (Raum, Gang) | 312 | nein | wirkt neben der tiefen wie ein Rest |
| Füllung Kerzen, Schädel, Flaschen | 384 / 264 / 392 | ja, 4 / 3 / 1 | brennend, erloschen, Beinhaus, Wärter |
| Wandpfeiler | 238 | ja, 10 | trägt das Gewölbe, wie Runde 2 |
| Kachel Wandgrab niedrig | 324 | ja, 2 | ein Grab bei der Schale, eines am Tor |
| Kacheln Einsturz (Fuß, Kopf, niedrig) | 428 / 360 / 444 | ja, gekürzt auf 392 / 360 / 396 | hier ist die Wand gebrochen; verdeckte Brocken weg |
| Kacheln Grabfächer (Fuß, Mitte, Krone) | 680 / 566 / 398 | ja, neu gebaut mit 192 bis 306 | geschlossene Fächer als Platte; fünf Fassungen |
| Kachel Schädelfries, Wasserspeier | 990 / 864 | nein | zu viele Dreiecke |
| Kachel Blendfenster | 320 | nein | keine Fenster |
| Wandgrab hoch | 772 | nein | zwei hohe Stücke neben dem Einsturz wären zu viel |
| Rissige Wand | | nein | heißt „hier geht es durch“ |
| Deckenbogen, Kronleuchter, Kamin | | nein | Gewölbe ersetzt den Bogen; die anderen über 400 und ohne Sinn im Kerker |

## Abgenommen, noch nicht eingebaut

| Stück | Quelle | Dreiecke | ja/nein | Warum |
|---|---|---|---|---|
| Kohlebecken | c4351a44, #1524 | 366 (ohne Ständer) | ja, 3 statt 8 | Tor, gepflegte Gräber, gegenüber dem Einsturz |
| Sarg | 07bcdd59, #1533 | 100 | ja, 3 | aus den Gräbern geräumt, in der Südwestecke |
| Kerzengruppe | 73995565, Props 5, #1521 | 398 | ja, 1 | vor den Gräbern, gibt dem Licht seine Quelle |
| Tonkrug | 73995565, Props 5 | 250 | ja, 1 | Gabe am Wandgrab |
| Kerzenständer, Eimer, Fass, kaputter Stuhl, Urne | 47275b24, Props 1, #1443 | 366 / 378 / 396 / 308 / 372 | ja, 1 / 2 / 2 / 1 / 1 | Licht und Eimer bei den Ketten, Rest Ecke der Wärter; **gekürzte Fassung, ihre Abnahme steht noch aus** |
| Kerkerkette (Runde 1) | Props 3, #1473 | 560 | ja, gekürzt auf 258 (`kugelkette`) | rechts der Kettenwand |
| Wandketten in Gorms Größe | Props 3, #1475 | 398 | ja, 1 | fest seit Runde 2 |
| Schutthaufen | Props 5 | 358 | nein | 1,2 m tief, ragt in die Kampffläche; dafür `truemmer_*` (132 / 144) |
| Knochenhaufen, Schädelgruppe | Props 2, #1465 | 882 / 508 | nein | zu viele Dreiecke; dafür `gebein` (208) |
| Sargstapel | Props 2 | 400 | nein | 1,4 m tief; drei einzelne Särge brauchen weniger Platz und Dreiecke |
| Eisenkäfig, Hängekette | Props 3 | 668 / 542 | nein | passt zur Geschichte, aber über 400; gekürzt ein Vorschlag für später |
| Gittertür | Props 3, #1475 | 692 | nein | sieht aus wie ein Durchgang |
| Sarkophage, Altar, Statuen, Grabkreuz, Regal, Laterne, großer Kerzenständer, Karren, Fassstapel, Kistenstapel, Tisch | Props 1, 2, 4, 5 | 360 bis 996 | nein | über 400 oder tiefer als der Randstreifen |
| Strohbett, Teller, Betbank, Bücher, Teppich, Kürbis | Props 1, 3, 4 | 192 bis 568 | nein | Wohn- und Kirchenräume, nicht diese Halle |
| Spinnweben | Props 5 | 496 | nein | über 400, sollen erst grauer werden |
| Zerbrochene Fassungen | #1443, #1533 | 422 bis 970 | nein | entstehen im Kampf, stehen nicht von Anfang an da |
| Bodenkacheln (Abfluss, Rinne, Grabplatte) | #1517 | 208 bis 392 | nein | liegen in der Kampffläche |
| Gitter-Scharniere, Skelett-Animationen | #1547, #1538 | | nein | nichts für den Raum |

## Schichten im Shader

| Schicht | Quelle | Stand | Verwendung |
|---|---|---|---|
| Moos und Erde | #1528, f7b81e91 | abgenommen am 2026-12-24 | wächst vom Einsturz und von der Südostecke aus; Erde auch in trockenen Ecken |
| Wasserläufe und Ruß | #1400, Schicht B, Stärke 2 | abgenommen am 2026-12-22, Einbau ist #1414 | Wasser nur im Osten, Ruß nur über Flammen |
