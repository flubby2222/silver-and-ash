# Itemzeile unten links im HUD

**Woher:** `HudLayout.ItemRow`, `ArrangeItems`, `FourToThree` und zwei Tests aus `HudLayoutTests`
(`Items_that_fit_show_one_frame_each_and_none_without_items` ganz, aus
`Frames_in_a_row_keep_the_spacing_between_their_bodies` die Zeilen zur Itemzeile; hier steht der Test wie vorher).
Wortlaut unverändert, Stand `e1ae2c9f3`.

**Warum weg:** Seit #1463 steht dort die Minikarte, das Spiel ruft die Zeile nicht mehr auf. Der Mensch hat am 27.12.
zugestimmt („2. Ja“) und „Bitte nichts löschen. nur archivieren“ verlangt (#993).

**Beim Wiederverwenden zu beachten:** Die Bildteile `frame_item_0`/`frame_item_1` liegen weiter im HUD-Atlas.
