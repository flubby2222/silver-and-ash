# Musik

Welches Stück läuft, entscheidet die Spiellogik im Takt der Musik ([WorldMusic.cs](../../src/SilverAndAsh.Core/Audio/WorldMusic.cs), [MusicPlan.cs](../../src/SilverAndAsh.Core/Audio/MusicPlan.cs)); gemischt wird im Spiel ([MusicPlanAdapter.cs](../../src/SilverAndAsh.Game/Audio/Mixer/MusicPlanAdapter.cs)). Der Entwurf steht in [musik-architektur.md](../design/musik-architektur.md).

## Stücke

| Wo | Datei in `assets/audio` |
| --- | --- |
| Titelbild | `musik-hauptmenue.ogg` |
| Ebene | `musik-katakomben.ogg`, im Kampf dazu `musik-kampf.ogg` |
| Vorraum des Bosses, Bossraum vor und nach dem Kampf | `musik-boss.ogg` |
| Bosskampf | `musik-boss-r43.ogg` |

Die Dateinamen und Lautstärken stehen in [SoundCues.cs](../../src/SilverAndAsh.Core/Audio/SoundCues.cs).

## Kampf-Schicht „Nachtwache“

Eine Schlagzeug-Schicht über der Katakomben-Musik (Issue #1208). Sie ist gleich lang wie das Stück darunter und läuft immer mit, ohne Kampf stumm.

- **Kampf ist**, solange ein Gegner hinter einem Spieler her ist: Er hat ihn bemerkt, ist wach und nicht durch ein geschlossenes Fallgitter von ihm getrennt ([GameWorld.Tick.cs](../../src/SilverAndAsh.Core/Gameplay/GameWorld.Tick.cs)). Auch ein Ausholen und das Versiegeln einer Arena zählen ([CombatWatch.cs](../../src/SilverAndAsh.Core/Audio/CombatWatch.cs)).
- **Ein Schlag allein zählt nicht:** Stirbt ein Gegner, bevor er jemanden bemerkt hat, bleibt es ruhig.
- **Vorbei ist der Kampf** nach `balance:music.combatAfterTicks` (Stand 2026-12-26: 360 Ticks, 6 s) ohne eines dieser Zeichen. Ein Gegner, der einen Spieler bemerkt hat, verfolgt ihn weiter; solange er lebt, dauert der Kampf.
- **Ein- und Ausblenden** beginnen auf einem Takt der Katakomben (4 s), frühestens `balance:music.leadTicks` nach dem Auslöser, und dauern einen Takt.
- Im **Pausenmenü** steht die Zeit, auch die Nachlaufzeit. Beim **Neustart** aus dem Menü blendet die Schicht aus.
- Im **Bosskampf** gibt es keine Kampf-Schicht; das Boss-Stück läuft allein.
