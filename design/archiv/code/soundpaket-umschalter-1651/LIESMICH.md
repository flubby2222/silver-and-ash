# Soundpaket-Umschalter (Taste K): die vier Tests nur für den Umschalter

**Woher:** `Audio/SoundPackTests` (zwei), `Presentation/TopNoticeLayoutTests` (einer), `Presentation/HudLayoutTests` (einer,
sechs Fälle), dazu der Tastenname `K` aus `InputScript.KeyNames`. Wortlaut unverändert, Stand `e1ae2c9f3`.

**Warum weg:** Die Taste K schaltet seit #1572 nichts mehr um. Der Mensch hat am 25.12. zugestimmt („Ja, entfernen“) und
„Bitte nichts löschen. nur archivieren“ verlangt.

**Noch im Spielcode:** `SoundPackSwitch`, `SoundPack.After` und `ClipNoticeLayout.SoundPack*`/`OverMenuLeft` bleiben.
Gemischte Tests benutzen sie (`The_game_starts_with_pack_1`, Hilfsmethoden und zwei Tests in `TopNoticeLayoutTests`);
die dürfen nur mit einem eigenen Ja des Menschen angepasst werden.

**Beim Wiederverwenden zu beachten:** Die Auszüge brauchen die Hilfsmethoden ihrer Testklasse.
