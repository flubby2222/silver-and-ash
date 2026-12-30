# HUD und Fenster

Was die Anzeige im Bild zeigt: die Ecken des HUD, die Balken über den Gegnern, die Ausrüstungskarte, das Levelaufstieg-Fenster, Inventar und Karte. Werte stehen mit Schlüssel in [assets/balance.json](../../assets/balance.json); Maße und Zeiten ohne Schlüssel stehen fest im Code.

Gelesen wurden die Anordnung ([HudLayout.cs](../../src/SilverAndAsh.Core/Presentation/HudLayout.cs), [MenuLayout.cs](../../src/SilverAndAsh.Core/Presentation/MenuLayout.cs), [GearLayout.cs](../../src/SilverAndAsh.Core/Presentation/GearLayout.cs)), die Zeichnung im Game-Projekt ([ScreenPainter.cs](../../src/SilverAndAsh.Game/ScreenPainter.cs) und die Dateien unter `Rendering/`) und die Daten in `Core`. Stand der Prüfung 2026-12-24, Waffeneffekte und Werte 2026-12-25. Farben und Pixelmaße beschreibt die Seite nur, wo sie etwas bedeuten; im Bild nachgesehen wurde nicht.

## Die Ecken des HUD (ist so)

Die Daten sammelt [HudReadout](../../src/SilverAndAsh.Core/Presentation/HudReadout.cs), die Plätze legt [HudLayout](../../src/SilverAndAsh.Core/Presentation/HudLayout.cs) fest, gezeichnet wird in [HudView.cs](../../src/SilverAndAsh.Game/Rendering/HudView.cs). Fehlen die HUD-Bilddateien, wird kein HUD gezeichnet.

- **Oben links:** ein Wappenschild mit dem Leben, das Höchstleben kleiner darunter; unter 25 % wird der Schild rot, und die Zahl zeigt nie 0, solange der Spieler lebt. Daneben der Lebensbalken als Lanze, darunter die Erfahrungsleiste, an deren rechtem Ende die Stufe in einer Raute steht (#1630). Alle 25 Lebenspunkte steht ein Strich, jeder vierte ist länger. Der Balken wird mit mehr Höchstleben länger, aber immer langsamer (logarithmisch) und nur bis zu einer Höchstlänge ([LifeBar.cs](../../src/SilverAndAsh.Core/Presentation/LifeBar.cs)). Rechts der Raute steht, solange ein Bonus wartet, das Zeichen mit „[X] to level up“, darunter offene Fertigkeitspunkte („1 skill point“).
- **Oben Mitte:** nur während des Bosskampfs der Lebensbalken von [Gorm](gorm.md): eine an beiden Enden spitze Lanze in Silberfassung mit rotem Glas, sein Name darunter. Sie bleibt in der Bildmitte und wird je nach freiem Platz 252 bis 360 Pixel breit (auf dem Bild von 854 × 480 sind es 338). An jedem Viertel sitzt eine Kerbe mit Nieten. Solange er lebt, bleibt ein kleiner roter Rest sichtbar (mindestens 12 Spalten). Was Gorm gerade verloren hat, leuchtet 0,35 s hell und läuft dann in 0,25 s nach; der helle Teil erscheint erst, wenn der Treffer im Bild ankommt. Stirbt er, verschwindet der Balken sofort ([HudLayout.cs](../../src/SilverAndAsh.Core/Presentation/HudLayout.cs), [BossTrail.cs](../../src/SilverAndAsh.Core/Presentation/BossTrail.cs)).
- **Oben rechts:** Silber und Schlüssel.
- **Unten links:** die [Minimap](#minimap-ist-so). Darüber die Meldung beim Aufheben („Picked up …“) für Ausrüstung, Verbrauchsgegenstände und Schlüssel, nicht für Silber ([PickupToast.cs](../../src/SilverAndAsh.Core/Presentation/PickupToast.cs), 3 s). Ist eine Menüseite offen, rückt die Meldung nach rechts über die Waffen. Die getragenen Gegenstände stehen nicht mehr im HUD, nur noch im Inventar (#993).
- **Unten Mitte:** die Ausdauer in Segmenten, ohne Zahl ([Spieler](spieler.md)).
- **Unten rechts:** vier Waffenrahmen (Nahkampf und drei Fernkampf), der gewählte hell, mit dem Bild der Waffe; beim Nachladen liegt ein dunkler Schleier in der spitzen Form des Rahmens über dem Bild der Waffe. Er weicht mit dem Fortschritt von links nach rechts, an seiner Vorderkante läuft eine Silberschiene; der Rahmen selbst bleibt frei. Ist die Waffe bereit, ist er weg ([HudLayout.ReloadVeil](../../src/SilverAndAsh.Core/Presentation/HudLayout.cs)). Trägt eine Waffe einen [Effekt](statuseffekte.md#wie-man-sie-sieht-ist-so), läuft er in seiner Farbe hinter ihrem Bild (#1580). Darüber groß „Patronen / Magazin“ der gewählten Fernkampfwaffe auf dunklem Grund in einer kurzen Silberlanze, so breit wie zwei Waffenrahmen (#1550): Zahl und Lanze sind ausgeblendet, solange der Nahkampf auflädt oder wartet; beim Nachladen ist die Zahl grau. Darüber die Restzeit der geweihten Munition („Consecrated …s“), die in den letzten 3 s blinkt ([HudView.cs](../../src/SilverAndAsh.Game/Rendering/HudView.cs)). Eine Anzeige für die Aufladung des Nahkampfs hat das HUD nicht; nur die Debug-Version schreibt Tempo, Aufladung und Wartezeiten als Testtext ins Bild ([HostSupport.cs](../../src/SilverAndAsh.Game/HostSupport.cs), `DrawDebugInfo`).
- **Mitte:** das Fadenkreuz. Bei leerem Magazin steht darunter „Reload [R]“ (in Fenstern über 720 Zeilen etwas tiefer, damit der Bogen der Combo darüber Platz hat, #1017) ([AmmoHint.cs](../../src/SilverAndAsh.Core/Gameplay/AmmoHint.cs)).
- **Bogen am Fadenkreuz** (#1017): Solange die [Combo beider Hände](waffen.md#kombo-beider-hände-ist-so) läuft, steht neben dem Punkt ein Bogen auf der Seite der Hand, deren Treffer als Nächstes zählt: links Nahkampf, rechts Schusswaffe. Er zieht sich mit der Restzeit zusammen und steht still, solange ein aufgeladener Schlag oder Gorms Brüllen die Zeit anhält. Er lässt die Mitte frei, in der der anvisierte Gegner steht. Ohne Bonus ist er schmal und knochenfarben, ab der ersten Stufe golden und mit jeder Stufe dicker; bei einer neuen Stufe blitzt er kurz hell auf. Ohne Klang ([ComboCrosshair.cs](../../src/SilverAndAsh.Core/Presentation/ComboCrosshair.cs), [ComboArcShape.cs](../../src/SilverAndAsh.Core/Presentation/ComboArcShape.cs)).
- **Über dem Fadenkreuz** (#1015, #1017): bei einem Kill mit Bonus steht da, was er wirklich gebracht hat – aus der Combo „Combo XP +25%“ (+50%, +75%), aus einem Mehrfach-Kill „Double kill +25% XP“ und so weiter; nur der höhere von beiden, bei Gleichstand der Mehrfach-Kill (erscheint kurz groß), beim Stufenaufstieg darüber größer und länger „Level up!“ ([EventNotices.cs](../../src/SilverAndAsh.Core/Presentation/EventNotices.cs)). Ohne Klang.
- Ist der Spieler tot, fehlen Waffen und Fadenkreuz.

Außerhalb der Ecken:

- Unter dem Fadenkreuz der Hinweis zum Ziel („[F] …“, auf einem Teleporter der Reisehinweis): [InteractionPrompt.cs](../../src/SilverAndAsh.Game/Rendering/InteractionPrompt.cs). Ein Ziel, das gerade nicht geht, steht gedämpft mit dem Grund. Ist für eine Waffe kein Platz frei, heißt es „Swap X for Y“: F tauscht sie gegen die in der Hand. Die Farbe folgt nie der Stufe der Beute ([InteractionPromptLook.cs](../../src/SilverAndAsh.Core/Presentation/InteractionPromptLook.cs)).
- Beim Heilen steigt „+N“ auf und verblasst, **unten links** ([DamageFeedback.cs](../../src/SilverAndAsh.Game/Rendering/DamageFeedback.cs)); in großen Fenstern rückt die Zahl nach rechts neben die Minimap.
- Bei einem Treffer verdunkelt sich das Bild kurz, bei wenig Leben pulsiert ein dunkelroter Rand, ein neuer Fertigkeitspunkt gibt einen kurzen goldenen Schein ([ScreenEffects.cs](../../src/SilverAndAsh.Core/Presentation/ScreenEffects.cs)).
- Beim Start eines Laufs steht der Name des Levels 3,5 s groß im Bild ([LevelNameBanner.cs](../../src/SilverAndAsh.Core/Presentation/LevelNameBanner.cs)), aber nie hinter einem Fenster; ebenso die Hinweise zum Ziel ([WorldHintRules.cs](../../src/SilverAndAsh.Core/Presentation/WorldHintRules.cs)).
- Am Ende: „YOU DIED“ oder „VICTORY“ mit den Zahlen des Laufs (Zeit, erlegte Ghule und Fledermäuse, Schaden, Stufe, Silber, Seed, bei einem Lauf mit Kampfräumen auch geräumte Räume und Gorm) und den Knöpfen „New run“ und „Title“ ([EndScreen.cs](../../src/SilverAndAsh.Game/Rendering/EndScreen.cs)).

## Minimap (ist so)

Unten links steht ein achteckiger Ausschnitt der Karte im Silberrahmen (#1463, [MinimapData.cs](../../src/SilverAndAsh.Core/Presentation/MinimapData.cs), [MinimapLayout.cs](../../src/SilverAndAsh.Core/Presentation/MinimapLayout.cs), [MinimapRaster.cs](../../src/SilverAndAsh.Core/Presentation/MinimapRaster.cs), [MinimapView.cs](../../src/SilverAndAsh.Game/Rendering/MinimapView.cs)).

- **Was sie zeigt:** die entdeckten Räume in den Farben der großen Karte, den eigenen Standort und Blick als Pfeil, bekannte Türen mit denselben Zeichen wie die Karte (Schloss, Totenkopf, Eisenplatte), freigeschaltete Teleporter, ungeöffnete Truhen und liegen gelassene Blutfläschchen ([MinimapSigns.cs](../../src/SilverAndAsh.Core/Presentation/MinimapSigns.cs)).
- **Am Rand:** Liegt eine verschlossene Tür, die Bosstür oder ein Teleporter außerhalb des Ausschnitts, steht das Zeichen am Rand in seiner Richtung. Ein „N“ läuft dort mit und zeigt nach Norden. Zeigen zwei in dieselbe Richtung, rückt das zweite am Rand daneben, auf die Seite, auf der es liegt; auch einem Zeichen im Ausschnitt weicht es so aus (#1806).
- **Maßstab:** Eine Zelle (2 m) ist 6 Bildpunkte des HUD groß (`MinimapLayout.CellSize`, die eine Stelle dafür; vorläufig, Urteil zu #1806 steht aus). Von der Mitte bis zum Rand reicht der Ausschnitt damit rund 18 m, in die Ecken etwas weiter. Rahmen, Nordmarke, Pfeil und Zeichen sind vom Maßstab unabhängig; aufgedeckt wird nur, was auch die große Karte kennt.
- **Mitdrehen:** Ab Werk zeigt die Blickrichtung nach oben. Der Schalter „Rotating minimap“ in den Einstellungen stellt auf „Norden oben“; dann dreht sich nur der Pfeil. Die Wahl wird gespeichert.
- **Abschalten:** Der Schalter „Minimap“ in den Einstellungen (ab Werk an, #1805) lässt die Ecke unten links frei, auch ohne Rahmen; „Rotating minimap“ ist dann wirkungslos und gedämpft. Die Meldung beim Aufheben und die Heilzahl stehen weiter an ihren Plätzen über und neben dieser Ecke.
- **Ausgeblendet** ist sie, solange das Inventar oder die Kartenseite offen ist, und in Leveln ohne Räume.

## Balken und Zeichen über den Gegnern (ist so)

**Lebensbalken** ([EnemyLifeBarLayout.cs](../../src/SilverAndAsh.Core/Presentation/EnemyLifeBarLayout.cs), [EnemyLifeBarView.cs](../../src/SilverAndAsh.Game/Rendering/EnemyLifeBarView.cs)): nur mit der Einstellung „Enemy health bars“ (ab Werk an, [Bedienung](bedienung.md)), dann über jedem lebenden, aufgetauchten Gegner, der höchstens 14 m entfernt ist, vor der Kamera und nicht hinter einer Wand. Er ist von nah breiter als von fern (zwischen 4 und 10 m gleitend). Die Klasse bestimmt das Aussehen ([EnemyClass.cs](../../src/SilverAndAsh.Core/Gameplay/EnemyClass.cs)):

| Klasse | Gegner | Balken |
| --- | --- | --- |
| Normal | Ghul, Fledermaus | schlank, ohne Rahmen, an beiden Enden spitz |
| Elite | Ghul-Variante | Goldrahmen mit spitzen Enden und blauem Edelstein |
| ElitePlus | Gruftwächter | breiter, mit Zierspitzen und orangem Edelstein |
| Boss | Gorm | keiner über dem Kopf, sein Balken steht im HUD |

**Statuseffekte:** Über dem Kopf höchstens drei Zeilen mit der Restzeit, am Körper die Form des Effekts; siehe [Statuseffekte](statuseffekte.md).

**Schadenszahlen** ([DamageNumbers.cs](../../src/SilverAndAsh.Core/Presentation/DamageNumbers.cs)): nur mit der Einstellung „Damage numbers“ (ab Werk an, [Bedienung](bedienung.md)). Eine Zahl je Treffer; die Kugeln eines Schrotschusses werden je Gegner summiert, Brennen je Sekunde gebündelt. Kopftreffer sind größer und golden, Brennen ist orange. Mehrere Zahlen eines Gegners stehen nebeneinander; breite Zahlen rücken beim Erscheinen so weit auseinander, dass sie sich nicht berühren, und behalten den Platz (läuft ein Spieler seitlich, können zwei kurz ineinanderlaufen). Die Zahl steigt und verblasst nach 0,8 s; höchstens 40 zugleich, keine hinter einer Wand, hinter der Kamera oder weiter als 16 m.

## Ausrüstung ansehen: Karte und Werte (ist so)

Schaut ein Spieler ein Ausrüstungsstück in Reichweite an, stehen links seine Karte und rechts die eigenen Werte ([GearFocus.cs](../../src/SilverAndAsh.Core/Presentation/GearFocus.cs), [GearView.cs](../../src/SilverAndAsh.Game/Rendering/GearView.cs)). Beides verschwindet beim Wegschauen.

- **Karte** ([GearCards.cs](../../src/SilverAndAsh.Core/Presentation/GearCards.cs)): Rahmen in der Farbe der Stufe, ein Fenster mit dem Kartenbild des Stücks (ohne Bild das HUD-Zeichen, [CardPictureChoice.cs](../../src/SilverAndAsh.Core/Presentation/CardPictureChoice.cs)), Name, Zeile „Epic melee“ / „Rare ranged“ / „Vampiric item“, Werte (Nahkampf: Damage, Swing, Reach, Arc; Fernkampf: Damage, Shot, Magazine, Range), bei einer Waffe mit Effekt der Effektblock (Name in seiner Farbe, Chance „per hit“ oder bei Schrot „per pellet“, Wirkung; der Effekt läuft auch im Bildfenster hinter der Waffe, #1580), ein kurzer Text und unten „[F] Take“ oder der Grund, warum nicht. Der Schaden rechnet die eigenen Schadens-Boni ein.
- **Werte** ([CharacterSheet.cs](../../src/SilverAndAsh.Core/Presentation/CharacterSheet.cs)): Level, Health, Stamina (in Segmenten), Stamina regen, Melee, Ranged, Crit damage (was ein Kopftreffer macht, #1551, [Waffen](waffen.md)), Speed, Experience; darunter die gewählten Boni. Trägt die Nahkampf- oder die Fernkampfwaffe in der Hand einen Effekt, steht sein Name in seiner Farbe in einer eigenen Zeile darunter (#1580).
- Nach dem Aufheben bleibt die Karte 4,5 s ohne Wertetafel stehen und blendet aus ([EquipmentCard.cs](../../src/SilverAndAsh.Game/Rendering/EquipmentCard.cs)). Ein Vampiric-Fund gibt dazu einen kurzen blutroten Schein am Rand.
- Liegt ein Fenster über dem Bild, sind Karte und Werte ausgeblendet.

## Levelaufstieg-Fenster (ist so)

X öffnet es, solange ein Bonus wartet, der Spieler lebt und kein anderes Fenster offen ist ([BoonWindowRules.cs](../../src/SilverAndAsh.Core/Presentation/BoonWindowRules.cs), [BoonWindow.cs](../../src/SilverAndAsh.Game/Rendering/BoonWindow.cs)). Die Welt läuft weiter.

- **Links** die angebotenen Karten (`balance:boons.offered`) mit Taste, Zeichen, Name, Wirkung und wie oft schon gewählt.
- **Rechts** die Werte; die Zeilen, die sich durch die Karte unter dem Zeiger ändern, stehen hervorgehoben als „vorher → nachher“. Darunter „New skill point“ oder „Next skill point: level N“ ([LevelUpSheet.cs](../../src/SilverAndAsh.Core/Presentation/LevelUpSheet.cs); Fertigkeitspunkte: `balance:skills.levelsPerPoint`).
- Gewählt wird mit 1 bis 4 (auch Ziffernblock) oder per Klick (erst 0,25 s nach dem Öffnen). Wartet kein Bonus mehr oder stirbt der Spieler, schließt das Fenster.
- Dahinter wird die Musik leiser und dumpfer (`balance:music.boonWindowVolume`, `.boonWindowCutoffHz`, `.boonWindowFadeSeconds`).

## Inventar und Karte (ist so)

Zwei Seiten mit Reitern: G öffnet die Ausrüstung, Tab die Karte; die Welt läuft weiter. Die Wertetafel („HUNTER“ und „BOONS“) steht auf der Ausrüstungsseite in der rechten Spalte unter den Gegenständen, auf der Kartenseite rechts neben der Karte. Die Ausrüstung steht in der gotischen Tafel (#1632), die Karte noch im Design C2; die Reiter sind auf beiden Seiten und in den Einstellungen dieselben kleinen Tafeln im gotischen Stil, alle gleich hoch, der offene golden (#1805). Wie neue Fenster gebaut werden, sagt [neue-menues.md](../design/neue-menues.md).

**Ausrüstungsseite** ([InventoryWindow.cs](../../src/SilverAndAsh.Game/Rendering/InventoryWindow.cs), [ShrineLayout.cs](../../src/SilverAndAsh.Core/Presentation/ShrineLayout.cs)): eine breite Tafel. Links „IN HAND“ (Nahkampfplatz und drei Fernkampfplätze als Spitzbogen-Nischen, sonst trägt ein Spieler keine Waffen); die Fläche darunter ist vorerst frei (#1666). In der Mitte ein Bogenfenster mit dem Stück unter dem Zeiger, ohne Zeiger die Waffe in der Hand: sein drehendes Modell, Name in der Farbe der Stufe, Art, bei Waffen die Werte ([ShrineDetail.cs](../../src/SilverAndAsh.Core/Presentation/ShrineDetail.cs), [WeaponValues.cs](../../src/SilverAndAsh.Core/Presentation/WeaponValues.cs)). Rechts „ITEMS“ als acht Nischen; doppelte werden gezählt („x2“), bei mehr Einträgen dreht das Mausrad über dem Bereich eine Reihe weiter ([ShrineItems.cs](../../src/SilverAndAsh.Core/Presentation/ShrineItems.cs)). Bei einer Waffe mit Effekt läuft er hinter dem Waffenbild (#1580). Solange die Seite offen ist, ist der untere Teil des HUD ausgeblendet. Im Inventar gibt es nichts anzuklicken und nichts abzulegen: Eine Waffe verlässt den Spieler nur im Tausch mit F, ein Gegenstand gar nicht (#1665). Die weggetauschte Nahkampfwaffe behält am Boden ihre Restwartezeit, die dort nicht weiterläuft; eine Fernkampfwaffe behält ihr Magazin, für ihre Wartezeit gilt dasselbe wie beim Waffenwechsel.

**Kartenseite** ([MapView.cs](../../src/SilverAndAsh.Game/Rendering/MapView.cs)): die entdeckten Räume von oben, Norden oben, durchscheinend, mit Pfeil für Standort und Blick. Die Räume sind nach Art eingefärbt. Türen zeigen ihre Art am Zeichen, nicht nur an der Farbe ([MapDoorSigns.cs](../../src/SilverAndAsh.Core/Presentation/MapDoorSigns.cs)): Holztür schlichtes Quadrat, Eisentür Platte mit vier Nieten, verschlossene Tür Schloss, Bosstür Totenkopf (er bleibt auch bei offener Tür). Versperrte Türen sind grau, offene hell. Dazu ungeöffnete Truhen (mit Schloss, wenn verschlossen) und liegen gelassene Blutfläschchen. Ist noch nichts entdeckt, steht da „This level has no map.“

## Ungeprüft

- Reisefenster der Teleporter im Einzelnen ([TravelWindow.cs](../../src/SilverAndAsh.Game/Rendering/TravelWindow.cs); Tasten bei [Bedienung](bedienung.md)).
- Titelbild, Pausenmenü und Einblendungen für GIF im Einzelnen.
- Wie das Bild bei sehr schmalen oder breiten Fenstern aussieht.
