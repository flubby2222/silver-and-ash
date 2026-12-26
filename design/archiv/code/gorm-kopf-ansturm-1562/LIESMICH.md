# Gorms Ansturm: alte Posen-Datei und alter Kopf-Test

**Woher:** `src/SilverAndAsh.Core/Presentation/GormCharge.cs` und
`tests/SilverAndAsh.Core.Tests/Presentation/GormHeadTests.cs`, unveränderte Abschriften aus Commit `f996b4b3` (`main`).
Nichts davon wird kompiliert.

**Warum ersetzt (#1562):** Beim Ansturm lag der gezeichnete Kopf fast immer außerhalb der Kopfzone. Regel und Bild lesen
jetzt dieselben Posen.

- `GormCharge.cs`: Die Posen und ihre Berechnung stehen seitdem in `Gameplay/GormChargePose.cs`, die Drehpunkte in
  `Gameplay/GormSkeleton.cs`; `Presentation/GormCharge.cs` reicht sie nur noch an das Bild weiter. Das Bild ist gleich
  geblieben.
- `GormHeadTests.cs`: Der Test `In_and_after_the_charge_he_has_only_his_round_body` hielt die alte Regel fest (im Ansturm
  kein eigener Kopf). Er heißt jetzt `In_and_after_the_charge_his_head_is_a_body_of_its_own` und prüft das Gegenteil; alle
  anderen Tests der Datei stehen unverändert in `tests/`.
