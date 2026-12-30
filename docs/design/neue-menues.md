# Neue Menüs und Fenster – Regel und Prüfliste

Ein neues Fenster wird aus den Bausteinen des abgenommenen Stils gebaut, der gotischen Tafel (Urteil des Menschen am 2026-12-25 zum Inventar: „inventar passt erst mal so“). Fest ist der Stil, frei sind Inhalt und Anordnung: „Das design soll auch in zukunft simpel zu reproduzieren sein. inhalt und layout wird sich sicher in zukunft noch verändern.“ (Issue #1669). Die Liste gilt für die Leitung beim Schreiben der Issues und für jede Sitzung, die ein Fenster baut oder umbaut. Herkunft des Stils: [art-bible.md](art-bible.md), Abschnitt „Menüs“.

## Ablauf

1. **Vorlage ansehen:** `dotnet run --project src/SilverAndAsh.Game -- --photo menu-sample --hidden` (nur Debug). Die Musterseite zeigt Kopf und Linie, Liste, Nischen (um eine Zeile geblättert) und Schaufenster; sie ist kein Fenster des Spiels.
2. **Anordnung in `Core`** nach dem Muster [MenuLayout.Sample.cs](../../src/SilverAndAsh.Core/Presentation/MenuLayout.Sample.cs): `layout.NewWindow()`, Bausteine aufrufen, `Build()`.
3. **Zeichnen in `Game`** nach dem Muster [SampleWindow.cs](../../src/SilverAndAsh.Game/Rendering/SampleWindow.cs), nur mit [MenuArt](../../src/SilverAndAsh.Game/Rendering/MenuArt.cs).
4. **Fotos** bei 854×480 und 1920×1080 (eigene Fotoszene) und selbst ansehen.

## Fest: die Rahmenbedingungen

Maße stehen im Code; hier steht nur, wo.

| Was | Regel | Festgelegt in |
| --- | --- | --- |
| Leinwand | 854×480, mit dem Bild skaliert, das Fenster hält sich an die Mitte | `MenuCanvas.DesignWidth`/`DesignHeight`, `OffsetX`/`OffsetY` |
| Fenstergrößen | Spitzbogen-Tafel nur in den Breiten, für die es einen Kopf gibt, Höhe frei (mindestens Kopf und Fuß); breite Inhalte auf die Nietenplatte („Board“) wie beim Inventar | `FRAMES` in `tools/menu/menue_tafel.py`; `MenuLayout.ShrineBoard` |
| Rahmen | nur `TafelParts`: dunkler Grund, Silberfassung, Nieten an den Ecken und auf langen Seiten | `TafelParts.RivetSpacing` (= `TEILUNG` in `tools/design/metall.py`) |
| Kopf und Linie | Überschrift 3-fach in der Hauptfarbe, darunter die Silberlinie mit Spitzen | `Blocks.Heading`, `MenuLayout.RuleBelowHeading`, Linie `RuleWidth`×`RuleThickness` |
| Schrift | Pixelschrift „Kapitell“ mit Schatten: Überschrift 3-fach, Einträge und Zwischenüberschriften 2-fach, Werte und Hinweise 1-fach | `MenuArt.DrawText` |
| Farben | nur `MenuTextColor` (Haupt, zweite, Gold, gedämpft) und die Stufenfarben; **wofür Gold steht**, sagt der Satz unter der Tabelle; Schleier über dem Spiel `MenuArt.Veil` | `menu_parts.json`, `TierColours` |
| Lanze | goldene Lanze um den gewählten Eintrag; niedrige Zeilen nehmen von selbst die kleine | `MenuParts.Cursor`, `CursorHeight`, `ListWidth` |
| Abstände | Einträge im Abstand des Pausenmenüs (Titel weiter), Hinweis 1-fach über der Unterkante | `ListPitch`, `RowPitch`, `HintAboveBottom` |
| Nischen | 4 × 2 in Sicht; Gold für gewählt, benutzt oder unter dem Zeiger; Bild mittig auf ganzen Pixeln | `MenuLayout.NicheGrid`, `ItemColumns`, `ItemRowsShown`, `ItemPicture` (Gegenstände), `NichePicture` (Hände); Teile `niche_bag` (trotz des Namens die Nische der Gegenstände), `niche_hand` |
| Schaufenster | Spitzbogenfenster mit dem Stück groß, Schein in der Stufenfarbe, Name darunter in `TierColours.Lettering` | `MenuLayout.DetailWindow`, `MenuLayout.Window`; Teile `window`, `window_glow` |
| Klicken | Zeiger wählt erst, wenn er sich bewegt; Linksklick, Enter oder Leertaste löst aus; Auf/Ab läuft um; Links/Rechts stellt Werte; Esc schließt. Über dem laufenden Spiel zählt ein Klick erst nach der Wartezeit | `MenuView.Update`, `BoonWindow.ClickDelaySeconds` |
| Blättern | Mausrad nur über der Liste, eine Zeile je Raste, am Ende Schluss; Leiste nur, wenn nicht alles in Sicht ist | `MenuLayout.TurnItems`, `ScrollItems`, `ScrollBar` |
| Klang | Menüklick bei Wechsel und Auswahl | `MenuView.Clicked` |

**Gold** (`MenuTextColor.Selected`, Lanze, `*_gold`-Teile) zeigt das Gewählte und Aktive – gewählter Eintrag, offener Reiter, geltender Wert einer Auswahl, Nische unter dem Zeiger oder in Benutzung samt ihrer Taste; fest golden sind daneben nur die Beschreibung des Stücks im Schaufenster (`MenuLayout.Window`) und der Schieber der Blätterleiste.

## Fenster einhängen

Vorbild ist das Reisefenster: `TravelWindow` hält offen/zu (`Toggle`, `Open`, `Close`), `FrameInput.UpdateTravelWindow` öffnet und bedient es (und schließt es unter anderen Fenstern und dem Menü), `FrameInput.HandleEscape` schließt es mit Esc (`MenuView` kennt kein Esc), `FrameInput.Collect` gibt Maus und Tasten frei (`FocusPause.CapturesMouse`, `keysWithFreeMouse`), `ScreenPainter.DrawScreen` zeichnet es, während das Spiel weiterläuft. Vom HUD verschwinden dabei die Hinweise über der Welt und der Level-Name (`WorldHintRules.MayShow`, `LevelNameBanner.MayShow`, dort das neue Fenster mitgeben); den unteren Teil blendet bisher nur das Inventar aus (`HudReadout.IsInventoryOpen`, siehe unten).

## Seiten mit Reitern

Hat ein Fenster mehr Zeilen, als ohne Blättern hineinpassen, und zerfallen sie in Gruppen, kann jede Gruppe eine eigene Seite mit Reiter sein, ohne Zwischenüberschriften. So sind die Einstellungen gebaut (Issue #1805, Antwort des Menschen am 2026-12-30: „vllt. als eigene seiten mit auswahlmöglichkeit oben?“); Vorbild sind `SettingsRows.Pages`, `MenuLayout.Settings` und `SettingsMenu`.

- **Reiter:** `MenuLayout.AddTab` mit den Teilen aus `tools/menu/menue_tafel.py`: eine kleine Tafel mit flachem Giebel in den Farben und Kanten des Einstellungsfensters. `tab_map` (120 breit) und `tab_equipment` (190) stehen über Karte und Ausrüstung, `tab_settings` (100) in den Einstellungen, mittig unter der Überschrift; vier davon passen nebeneinander ins Fenster (#1824). Eine weitere Breite ist eine Zeile in `TABS` und in `MenuLayout.TabShapes`.
- **Offen und geschlossen:** alle gleich hoch und am selben Platz; den offenen erkennt man allein an goldener Kante und goldener Schrift.
- **Schrift:** steht waagerecht und senkrecht in der Mitte des Felds innerhalb des Rahmens, gemessen an der sichtbaren Schrift (`MenuTabTests`).
- **Wechsel:** Linksklick auf den Reiter (`SettingsTabAt`), Q zurück und E vor, am Ende herum (`SettingsRows.PageAfter`); der Hinweis unten nennt die Tasten.
- **Auswahl:** beim Wechsel die erste Zeile der Seite, beim Öffnen die erste Seite; der Schluss-Eintrag („Back“) steht auf jeder Seite an derselben Stelle.
- **Größe:** Jede Seite passt ohne Blättern, auch bei 854×480; die Tafel ist auf allen Seiten gleich groß und liegt am selben Platz.

## Frei

Inhalt, Aufteilung, Größe und Platz der Tafel (in den Breiten oben), Zahl der Einträge und Nischenreihen, welche Bausteine ein Fenster benutzt, Texte und ihre Reihenfolge.

## Die Bausteine

| Baustein | Aufruf | Bild aus |
| --- | --- | --- |
| Spitzbogen-Tafel, Nietenplatte | `Blocks.AddArched`, `Blocks.AddBoard` | `tools/menu/menue_tafel.py` |
| Kopf und Linie, Zwischenüberschrift | `Blocks.Heading`, `Blocks.Caption` | `menue_tafel.py` (Linie) |
| Liste mit Lanze, Hinweis, Lebensfenster | `Blocks.List`, `Blocks.Hint`, `Blocks.Life` | `menue_tafel.py` (Lanze, Lebensfenster) |
| Nischen mit Blättern | `MenuLayout.NicheGrid`, `ItemPicture`, `ItemTopRow`, `ItemIn`, `ScrollItems`; `MenuArt.DrawSprite` | `menue_tafel.py` (`NICHES`) |
| Schaufenster | `MenuLayout.DetailWindow`, `Window`; `MenuArt.DrawSprite` | `menue_tafel.py` (`SHRINE_WINDOW`) |
| Blätterleiste | `MenuLayout.ScrollBar` (Rechnung), `MenuArt.DrawScrollBar` | – |
| Drehende Modelle | `HudView.RenderWeaponTiles` (vor dem Zeichnen), `DrawPieceTile`, `DrawWeaponTile`, `DrawWindowPicture` | Modelle aus `tools/models/` |
| Zeichnen | `MenuArt.Draw`, `DrawText`, `DrawSprite`, `Shade` | – |
| Eingabe | `MenuView.Update(picture.Rows, canvas, out step)` | – |

Teile neu erzeugen (Blender, Reihenfolge wie im Kopf von `menue_tafel.py`): `tools/menu/menue_teile.py` (Teile der Karte, Cursor; einfach), dann `tools/hud/hud_atlas_doppelt.py` (`menu_parts_x2`, das das Spiel lädt), dann `tools/menu/menue_tafel.py`. `hud_atlas_doppelt.py` schreibt auch `hud_parts_x2` neu: entweder mit Ausgabeordner laufen lassen und nur `menu/menu_parts_x2.*` übernehmen, oder danach die HUD-Skripte in der Reihenfolge aus [HERKUNFT.md](../../assets/HERKUNFT.md) nachlaufen lassen. `tools/hud/hud_arkade.py` baut das HUD, nicht die Fenster.

## Prüfliste für ein neues Fenster

| # | Was | Wo / Werkzeug |
| --- | --- | --- |
| 1 | Anordnung in `Core`, ohne Raylib, aus `NewWindow()`; Texte im Spiel englisch | `Core/Presentation` |
| 2 | Zeichnen nur über `MenuArt` und `HudView`: kein eigener Rahmen, keine eigene Schrift, keine eigene Farbe | [MenuStyleGuardTests](../../tests/SilverAndAsh.Core.Tests/Presentation/MenuStyleGuardTests.cs) wird sonst rot |
| 3 | Dateiname endet auf `Window`, `Menu`, `Screen`, `Prompt`, `Page`, `Tabs`, `Dialog` oder `Panel`, damit der Wächter das Fenster auch ohne `MenuArt` sieht | `Game/Rendering/` |
| 4 | Ein fehlender Baustein kommt nach `MenuArt` bzw. `MenuLayout.Blocks`, nie ins Fenster | – |
| 5 | Tests: nichts liegt außerhalb der Tafel oder aufeinander, Klickflächen wie gezeichnet | wie `MenuBlocksTests` |
| 6 | Fotoszene (`PhotoMenu`, `PhotoScenes`, `photo-scenes.txt`, [foto-skript.md](../foto-skript.md)), Fotos in beiden Größen | |
| 7 | Doku: [wiki/hud.md](../wiki/hud.md), `CHANGELOG.md`, nach dem Merge die [Spieltest-Liste](../spieltest-liste.md) | |

## Ausnahmen

Was ältere Fenster selbst zeichnen, steht mit Anzahl und Grund in `MenuStyleGuardTests.Exceptions` (Levelaufstieg bis #1666, Karte und Reisekarte, Endbildschirm, Schleier, Hinweise über der Welt, ein Teil des Inventars). Der Test verlangt genau diese Zahl: Sinkt sie im Code, wird sie im Test mitgesenkt; steigen darf sie nicht, und eine neue Ausnahme braucht einen Grund im PR.

## Noch kein Baustein

Das gibt es heute nur im Inventar oder in einem einzelnen Fenster. Es wird herausgezogen, wenn das nächste Fenster es braucht, nicht kopiert (Stand 2026-12-25, nach #1665):

| Heute | Was | Wohin |
| --- | --- | --- |
| `MenuLayout.TurnItems`, `ItemArea`, `ScrollBar` | verlangen eine `EquipmentPage` | Nischen als Liste |
| `InventoryWindow.DrawItemNiche`, `DrawWeaponNiche`, `DrawTierLine` | Nische mit Bild, Zeichen, Anzahl und Stufenstrich | `MenuArt` |
| `InventoryWindow.ItemPicture` | doppelt zu `MenuLayout.ItemPicture` | auf den Baustein umstellen |
| `InventoryWindow.DrawWindow`, `DrawInWindow`, `InWindow` | Schaufenster mit Inhalt; die Musterseite stellt das Bild in die Mitte, das Inventar 40 unter die Oberkante | `MenuArt`, `MenuLayout` |
| `InventoryWindow.Shade` | eigener, schwächerer Schleier | `MenuArt` |
| `MenuLayout.Window` | verlangt eine `EquipmentPage`; die Musterseite baut dafür eine | Rechteck statt Seite |
| `MenuLayout.Settings` (`AddSliderRow`, `AddSwitchRow`), `AddTab` | Regler, Schalter, Reiter | `MenuLayout.Blocks` |
| `HudReadout.IsInventoryOpen` | nur das Inventar blendet den unteren Teil des HUD aus; bei der Musterseite bleibt er hinter der Tafel stehen | ein Merkmal „eine Tafel ist offen“ |
