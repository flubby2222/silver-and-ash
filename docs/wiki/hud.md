# HUD

Was die Anzeige am Rand dem Spieler sagt. Gelesen wurde nur der Datenträger [HudReadout.cs](../../src/SilverAndAsh.Core/Presentation/HudReadout.cs) in `Core`; die Zeichnung (Lage, Farben, Texte) in `SilverAndAsh.Game` wurde **nicht** gelesen. Stand der Prüfung 2026-12-14.

## Was das HUD wissen kann (ist so)

`HudReadout.Of` sammelt je Spieler:

- Leben (Anteil und Höchstwert), Ausdauer (Anteil), Stufe, Erfahrung bis zur nächsten Stufe (Anteil), wartende Boni und Fertigkeitspunkte ([Beute und Boni](beute.md));
- Silber und Schlüssel;
- die Waffen: den Nahkampfplatz und die drei Fernkampfplätze, je mit Art, Patronen, Magazingröße, Nachladen (Fortschritt) und ob der Platz gewählt ist ([Waffen](waffen.md)); ob der Nahkampf gerade aufgeladen wird oder wartet;
- die getragenen Gegenstände;
- den Boss (Name und Lebensanteil), nur solange der Bosskampf läuft ([Gorm](gorm.md));
- die Restzeit der geweihten Munition.

Wie das im Bild aussieht (Layout, Texte, Leisten): ungeprüft; siehe [HudLayout.cs](../../src/SilverAndAsh.Core/Presentation/HudLayout.cs) und die Zeichnung im Game-Projekt.
