# Merkmale der Lombarde (Schriftrunde S4, #937)

Referenzen nur angesehen, nichts heruntergeladen, nichts nachgezeichnet, keine moderne oder System-Schrift als Vorlage (ADR 0012).
`references\` blieb zu. Gesehen wurden (im Browser-Fenster, Wikimedia-Vorschaubilder, 960 px breit):

- Ambraser Heldenbuch, fol. 75v, um 1516 (gemeinfrei), https://commons.wikimedia.org/wiki/File:Lombardic_capitals_Ambraser_Heldenbuch_folio_75v.jpg
  blaue und rote Lombarden zu Absatzanfaengen: M, D, A, U, dazu ein W in Gold.
- Jenson, Cicero, De viris illustribus, um 1470 (gemeinfrei), https://commons.wikimedia.org/wiki/File:Jenson_De_viris_illustribus.jpg
  handgemalte Lombarden in Rot und Blau in einem fruehen Druck: T, P.
- Text: https://en.wikipedia.org/wiki/Lombardic_capitals (runde Formen mit dicken, gebogenen Staemmen; Verwandte der Unziale).

Grenzen: Die Bilder sind klein (Initialen etwa 40 px hoch); Einzelheiten wie Dornen und Haarlinien sind nur zu erahnen. Ein
Alphabet aus Handschriften des 13. und 14. Jahrhunderts habe ich nicht gesehen; die Formen von G, J, K, Q, X, Y, Z und & sind
aus dem Grundprinzip abgeleitet, nicht nach einer Vorlage gebaut. Die Zeilen unten sagen jeweils, was gesehen und was
abgeleitet ist.

| Merkmal | Beobachtung (Quelle) | Eigene Konstruktion (`tools/steam/schrift.py`, Stil `lombarde4`) |
|---|---|---|
| Runde, bauchige Formen | M, D, U, A der Ambraser Handschrift und P, D des Jenson-Drucks: Boegen sind rund, keine Ecken (beide) | Boegen aus Ellipsen (`_bg`, 14 bis 32 Stuetzpunkte je Bogen) plus Chaikin-Glaettung, nie Polygonzuege |
| Starker Schwellzug, dicke Baeuche, duenne Enden | die Baeuche von D und U sind deutlich dicker als ihre Enden (Ambraser, Jenson) | Federmassstab als dritter Wert je Punkt: Enden 0.3, Bauch bis 1.45 (`sm`-Profil, beim O nach Winkel); Feder 32 Grad |
| Haarlinien schliessen C und E | C und E sind fast zu einem Kreis geschlossen; bei D und U sind duenne Haarlinien zu erahnen (Ambraser, Jenson); bei C und E ist der Schluss aus dem Gesamteindruck und der Beschreibung abgeleitet | C: Haarstrich vom oberen Bogenende nach innen und unten; E: Mittelsteg als Haarlinie und Schliesslinie vom oberen Ende zum Steg |
| Dornen und Zacken an den Baeuchen | kleine Spitzen am Bauch von O, D, C, E und an Bogenenden (Ambraser, nur erahnt, daher vorsichtig) | Dreiecke (Art `t`) am Bauch von C, E, G, O, Q, D und an den Enden von S und &; nur 0.05 bis 0.07 Versalhoehen, damit klein nichts zerfranst |
| Unzialformen bei A, E, H, M | A mit rundem Scheitel statt Spitze, E rund wie ein Epsilon, M mit zwei Bogen und drei Staemmen (Ambraser, M und A; Einzelheiten bei dieser Aufloesung nur erahnt) | A: ein Zug mit rundem Scheitel, Haarsteg gewoelbt; E: Bogen mit Mittelsteg; M: drei Staemme mit zwei Bogen; H: zwei Staemme mit gewoelbtem Schwellsteg (Bogenform, aber als H klar lesbar, bewusst vom reinen Unzial-h abgewichen) |
| Plattenserifen an Staemmen | die Staemme enden in feinen Querstrichen (Jenson, nur erahnt) | Rechteckserife buendig mit Ober- und Unterkante (Art `r`), nicht als Federzug, sonst franst sie |
| Aufeinandergesetztes W aus zwei V | W der Ambraser Handschrift (Goldgrund) ist ein Doppel-V mit kraeftigen Schwellstrichen (gesehen) | zwei V-Zuege, die Mittelspitze reicht bis 0.12 |
| & | nicht gesehen, daher eigene Form | ein durchgehender Federzug mit Schleife oben, Schwellung im unteren Bogen, Plattenserife am Fuss und ein Dorn |
| Kerning | nicht aus Quellen: aus dem Titel abgeleitet | Tabelle `KERN4` (L-V, V-E, A-S, S-H und die ueblichen Diagonalpaare) |
