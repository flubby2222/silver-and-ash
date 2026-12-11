# Merkmale der Fraktur (Referenzstudie S3)

Nur angesehen, nichts heruntergeladen, nichts nachgezeichnet; keine fremden Bilder im Repository. Gesehen am 2026-12-08.

Gesehene Bilder (im Browser betrachtet, gemeinfrei bei Wikimedia Commons):
- Vergleichstafel Textur / Rotunda / Schwabacher / Fraktur (a d g n o A B H S): https://commons.wikimedia.org/wiki/File:Gebrochene_Schriften.png
- Kleines Alphabet in Fraktur, Lesebuch um 1850: https://commons.wikimedia.org/wiki/File:Erstes_Lesebuch_alphabet.png
- Polnisches Alphabet, 16. Jh., gebrochene Druckschrift mit Zierversal: https://commons.wikimedia.org/wiki/File:Abecadło_poskie_XVI.png
- Titelblatt der Gustav-Vasa-Bibel 1541, Fraktur-Titelzeilen: https://commons.wikimedia.org/wiki/File:Gustav_Vasas_bibel_1541_-_title_page.jpg

Nur als Text gelesen (Bilder der Seiten nicht gesehen): Wikipedia "Fraktur", "Blackletter", "Fraktur (Schrift)"; Hinweise zu Duerer (Underweysung der Messung, 1525), Neudoerffer (Schreibmeisterbuch 1538) und Fugger (Schreibbuechlein 1553) stammen aus Sekundartexten. Deren Seiten selbst habe ich nicht gesehen; ich nenne sie deshalb nicht als Quelle fuer einzelne Formen. Grenze der Studie: die Bilder lagen nur in kleiner Aufloesung vor (500 px breit); Feinheiten wie die genaue Form der Elefantenruessel kann ich daran nicht sicher ablesen.

| Merkmal | Beschreibung | Quelle | Konstruktion in `schrift.py` (Stil `fraktur3`) |
|---|---|---|---|
| Schmal und dicht | Kleinbuchstaben hoch und schmal, Staemme dicht an dicht; Innenraum etwa so breit wie ein Stamm, Abstand zwischen Buchstaben so gross wie der Innenraum. Wirkt als senkrechter Rhythmus ("Zaun"). | Lesebuch-Alphabet (n, m, u, i, l); Wikipedia "Fraktur": Hoehe vor Breite, wiederholte parallele Striche | Abstand Stammmitte zu Stammmitte `P3 = 0.19`, Stammbreite ca. 0.10, Buchstabenabstand `spur = 0.04`, `wk = 1.0` (S2 war 0.84 mal 0.32 breit plus 0.075 Abstand) |
| Boegen nur links gebrochen | Beim o ist die linke Seite eckig (Facetten, spitz an Kopf und Fuss), die rechte rund; die Striche treffen oben und unten im Winkel. Bei Textur sind beide Seiten gebrochen. | Wikipedia "Fraktur" und "Blackletter" (Abschnitt o); Vergleichstafel (o, a, d) | `_napf()`: links Linienzug mit Facetten, rechts geglaetteter Zug (`chaikin`), oben Haarstrich vom linken Knick zum Scheitel |
| Gegabelte Oberlaengen | b, h, k, l tragen am Kopf eine Gabel (zwei Zinken mit Kerbe); d hat dagegen eine nach links gebogene Fahne. | Lesebuch-Alphabet (b h k l); Vasa-Titel (l, h in "Helgha") | `_gabel()`: zwei konvexe Zinken mit V-Kerbe, Kopf `"g"` in `KLEIN3` |
| Rautenfuesse und -ansaetze | Staemme beginnen und enden mit kleinen Rauten (vom Federansatz); i-Punkt ist eine Raute. | Lesebuch-Alphabet (i, n, m, u); Vergleichstafel | Kopf `"d"` und Fuss `"d"` in `("S", ...)`, Punkt als `("D", ...)` |
| Sehr feine Haarstriche | Der Kontrast Stamm : Haarstrich ist gross (etwa 5 : 1 und mehr); Schultern, Querstriche und e-Balken sind haarfein. | Lesebuch-Alphabet; Vasa-Titel | Haarfeder `ah = 0.021`, `bh = 0.006` (S2: 0.028 / 0.012); Hauptfeder `b = 0.008` |
| e, r, s | e: links gebrochener Bogen mit haarfeinem Querbalken, rechts offen; r: Stamm mit kurzem haarfeinen Arm nach rechts und Raute; rundes s: kleines "s" mit Rautenhaken oben und unten (kein langes s). | Lesebuch-Alphabet (e, r, s, rundes s am Wortende); Wikipedia "Fraktur" (rundes und langes s) | Eintraege `e`, `r`, `s` in `KLEIN3` |
| Versalien: Elefantenruessel und Schwellzuege | Versalien sind aus runden Zuegen zusammengesetzt, die in der Mitte anschwellen und in Haarstrichen auslaufen; Merkmal der Fraktur ist der "Elefantenruessel", ein weit ausschwingender Zug am Versal. | Vergleichstafel (A, B, H, S); Wikipedia "Fraktur (Schrift)" nennt den Ruessel, beschreibt ihn aber nicht | Art `"c"`: geglaetteter Zug mit Federmassstab als drittem Wert (Schwellung 0.45 bis 1.3). Ruessel nur grob (Haarbogen am A-Kopf): die Form konnte ich am kleinen Bild nicht sicher ablesen |
| & im Fraktur-Duktus | Zeichen mit Schlaufe oben, geschwungenem Schaft, Schwellzug im Bauch und Rautenenden. | Vasa-Titel zeigt kein &; Form nach Versalduktus abgeleitet | `GROSS_F3["&"]` mit Schwellzug und drei Rauten |

Abgrenzung Textura (Gutenberg-Bibel): unterbrochene Konstruktion, alle Bogen gebrochen, Rotunda/Textur sehr schwarz und gleichfoermig; Fraktur dagegen laufende Konstruktion, eine Seite rund, Versalien mit Schwellzuegen. Als Merkmal fuer S3 uebernommen: keine eckigen Boegen auf beiden Seiten.
