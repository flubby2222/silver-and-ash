# Kampf-Schicht über den Katakomben (Issue #1208)

**Woher:** Der erste Einbau der Kampfmusik (PR #1715, Stand `a31ed1f0`): eine Schlagzeug-Schicht „Nachtwache“, die im Kampf über `musik-katakomben` eingeblendet wurde.

- `SoundCues.cs`: `CombatLayerFile`.
- `SoundPlayer.cs`: `LoadCombatLayer`, Mitnahme der Schicht über einen Neustart.
- `MusicPlanAdapter.cs`: `LayerCarry`, Einrasten der Schicht auf die Takte der Musik.
- `MusicEngine.cs`: `LayerLevel`.
- `CombatLayerTests.cs`: die Tests dazu. Was nicht an der Schicht hängt (Kampf-Erkennung), steht seither in `tests/SilverAndAsh.Core.Tests/Audio/CombatPieceTests.cs`.

Alles ganze Dateien im Stand vor dem Umbau. Nichts davon wird kompiliert.

**Warum weg:** Der Mensch hat „Nachtwache“ abgelehnt und „Jagd im Ascheregen“ als eigenes Stück zum Ausprobieren gewählt (2026-12-26). Die allgemeine Schicht-Technik (`HasCombatLayer`, `MixSegment.Layer`), die schon vorher auf `main` war, bleibt im Spielcode, spielt aber nichts.

Die Klangdatei liegt in `design/archiv/audio/`.
