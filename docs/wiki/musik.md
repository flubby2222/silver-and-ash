# Musik

Welches Stück läuft, entscheidet die Spiellogik im Takt der Musik ([WorldMusic.cs](../../src/SilverAndAsh.Core/Audio/WorldMusic.cs), [MusicPlan.cs](../../src/SilverAndAsh.Core/Audio/MusicPlan.cs)); gemischt wird im Spiel ([MusicPlanAdapter.cs](../../src/SilverAndAsh.Game/Audio/Mixer/MusicPlanAdapter.cs)). Der Entwurf steht in [musik-architektur.md](../design/musik-architektur.md).

## Stücke

| Wo | Datei in `assets/audio` |
| --- | --- |
| Titelbild | `musik-hauptmenue.ogg` |
| Ebene | `musik-katakomben.ogg` |
| Kampf in der Ebene | `musik-jagd.ogg` („Jagd im Ascheregen“) |
| Vorraum des Bosses, Bossraum vor und nach dem Kampf | `musik-boss.ogg` |
| Bosskampf | `musik-boss-r43.ogg` |

Die Dateinamen und Lautstärken stehen in [SoundCues.cs](../../src/SilverAndAsh.Core/Audio/SoundCues.cs).

## Kampfmusik „Jagd im Ascheregen“

Ein eigenes Stück (120 BPM, 80 s, Issue #1208), das im Kampf an die Stelle der Katakomben-Musik tritt.

- **Kampf ist**, solange ein Gegner hinter einem Spieler her ist: Er hat ihn bemerkt, ist wach und nicht durch ein geschlossenes Fallgitter von ihm getrennt ([GameWorld.Tick.cs](../../src/SilverAndAsh.Core/Gameplay/GameWorld.Tick.cs)). Auch ein Ausholen und das Versiegeln einer Arena zählen ([CombatWatch.cs](../../src/SilverAndAsh.Core/Audio/CombatWatch.cs)).
- **Ein Schlag allein zählt nicht:** Stirbt ein Gegner, bevor er jemanden bemerkt hat, bleibt es ruhig.
- **Vorbei ist der Kampf** nach `balance:music.combatAfterTicks` (Stand 2026-12-26: 360 Ticks, 6 s) ohne eines dieser Zeichen. Ein Gegner, der einen Spieler bemerkt hat, verfolgt ihn weiter; solange er lebt, dauert der Kampf.
- **In den Kampf** wird ohne Warten auf einen Takt übergeblendet: `balance:music.leadTicks` (0,23 s) nach Kampfbeginn, `balance:music.combatFadeInTicks` (Stand 2026-12-26: 60 Ticks, 1 s) lang.
- **Zurück** geht es auf der nächsten Taktgrenze des Kampfstücks (2 s), `balance:music.combatFadeOutTicks` (Stand 2026-12-26: 240 Ticks, 4 s) lang. Die Katakomben laufen dort weiter, wo sie ohne Kampf stünden.
- Das Kampfstück **beginnt bei jedem Kampf von vorn**. Beginnt ein Kampf, während es noch ausblendet, kommt es an derselben Stelle wieder hoch.
- **Vorrang:** Bossmusik und Vorraum vor Kampf vor Katakomben. Wer mitten im Kampf in den Vorraum läuft, hört dessen Stück; kommt er wieder heraus, beginnen die Katakomben nach dem Kampf von vorn.
- Im **Pausenmenü** steht die Zeit, auch die Nachlaufzeit. Beim **Neustart** im Kampf blendet das Kampfstück aus, die neue Ebene beginnt mit ihrer Musik.
