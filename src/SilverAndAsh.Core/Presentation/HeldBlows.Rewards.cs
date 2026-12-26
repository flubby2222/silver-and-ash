using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// What a kill by a held blow brings waits with it (issue #1558): the loot that drops, the experience and level ups with their
/// sounds, the message of a multi-kill or combo kill, and Gorm's fall with his bar. Only in the picture: the rules drop the loot and
/// give the experience in the tick of the swing, and loot can be taken from that tick on - what is taken before the impact is never
/// seen lying, its pickup is shown at once like any other.
/// </summary>
public sealed partial class HeldBlows
{
    // Where this player's progress stands, as the HUD shows it.
    private readonly record struct Progress(int Level, float Share, int PendingBoons, int SkillPoints);

    private Progress? _progress;    // after the latest tick read
    private int? _boss;             // the boss whose bar the HUD shows

    /// <summary>
    /// True once <paramref name="gorm"/> is to be shown dead: he is dead in the rules and no blow that has killed him is on its way.
    /// </summary>
    public bool ShowsDead(Gorm gorm)
    {
        ArgumentNullException.ThrowIfNull(gorm);
        return gorm.IsDead && !KillIsOnItsWay(gorm.Id);
    }

    /// <summary>The <paramref name="pickups"/> the picture shows: without those a blow on its way has dropped.</summary>
    public IReadOnlyList<Pickup> InPicture(IReadOnlyList<Pickup> pickups) => Without(pickups, Hides);

    /// <summary>The same for silver and keys.</summary>
    public IReadOnlyList<Loot> InPicture(IReadOnlyList<Loot> loot) => Without(loot, Hides);

    /// <summary>The same for equipment.</summary>
    public IReadOnlyList<EquipmentDrop> InPicture(IReadOnlyList<EquipmentDrop> drops) => Without(drops, Hides);

    /// <summary>
    /// True while <paramref name="target"/> is a piece of equipment that is not seen yet: no prompt and no card for it. The rules
    /// still let a player take it.
    /// </summary>
    public bool Hides(IInteractable? target) => target is EquipmentDrop drop && Hides(drop);

    private bool Hides(Pickup pickup) => Brought.Any(brought => brought is PickupDropped dropped && dropped.PickupId == pickup.Id);

    private bool Hides(Loot loot) => Brought.Any(brought =>
        (brought is SilverDropped silver && silver.PileId == loot.Id) || (brought is KeyDropped key && key.LootId == loot.Id));

    // A chest reveals its piece by itself; that does not wait, should it begin in the tick of a kill.
    private bool Hides(EquipmentDrop drop) =>
        !drop.IsRevealing && Brought.Any(brought => brought is EquipmentDropped dropped && dropped.DropId == drop.Id);

    private IEnumerable<GameEvent> Brought => _blows.SelectMany(blow => blow.Rewards);

    private IReadOnlyList<T> Without<T>(IReadOnlyList<T> all, Func<T, bool> hidden)
    {
        ArgumentNullException.ThrowIfNull(all);
        return _blows.Exists(blow => blow.Rewards.Count > 0) ? [.. all.Where(thing => !hidden(thing))] : all;
    }

    internal bool KillIsOnItsWay(int targetId) => _blows.Exists(blow => blow.Kills && blow.TargetId == targetId);

    // The events of a tick do not say which kill brought what: all of it waits with the first enemy a blow of this tick has
    // killed, and the others of the tick arrive in the same tick.
    private void HoldRewards(IReadOnlyList<GameEvent> events)
    {
        if (_doomed.Count == 0)
        {
            return;
        }

        var killer = _blows.First(blow => blow.Kills && blow.TargetId == _doomed[0]);
        foreach (var reward in events.Where(IsReward))
        {
            killer.Rewards.Add(reward);
            _shown.RemoveAll(shown => ReferenceEquals(shown, reward));
            _heard.RemoveAll(heard => ReferenceEquals(heard, reward));
        }

        killer.Before = killer.Rewards.OfType<ExperienceGained>().Any() ? _progress : null;
    }

    private bool IsReward(GameEvent gameEvent) => gameEvent switch
    {
        SilverDropped or KeyDropped or PickupDropped or EquipmentDropped => true,
        ExperienceGained gained => gained.PlayerId == playerId,
        LevelUp up => up.PlayerId == playerId,
        SkillPointGained point => point.PlayerId == playerId,
        MultiKill kill => kill.PlayerId == playerId,
        ComboKill kill => kill.PlayerId == playerId,
        _ => false,
    };

    private void RememberForTheHud(GameWorld world)
    {
        if (world.Players.FirstOrDefault(player => player.Id == playerId) is { } player)
        {
            _progress = new Progress(
                player.Level, HudReadout.Fraction(player.Experience, player.ExperienceToNextLevel), player.PendingBoons, player.SkillPoints);
        }

        // The fight is over in the rules in the tick of the swing that kills him; his bar is needed until the blow arrives.
        if (world.IsBossFightOn)
        {
            _boss = world.Gorm?.Id;
        }
        else if (_boss is { } boss && !KillIsOnItsWay(boss))
        {
            _boss = null;
        }
    }

    private HudReadout BossBar(HudReadout readout, int? bossId)
    {
        if (readout.Boss is { } bar)
        {
            return bossId is { } id ? readout with { Boss = bar with { Health = Before(id, bar.Health) } } : readout;
        }

        return _boss is { } boss && KillIsOnItsWay(boss) ? readout with { Boss = new HudBoss(Gorm.Name, Before(boss, 0f)) } : readout;
    }

    // The earliest blow on its way says how far the player was. Boons and points spent meanwhile are not shown again.
    private HudReadout ProgressBefore(HudReadout readout) =>
        _blows.Find(blow => blow.Before is not null)?.Before is { } before
            ? readout with
            {
                Level = before.Level,
                Experience = before.Share,
                PendingBoons = Math.Min(before.PendingBoons, readout.PendingBoons),
                SkillPoints = Math.Min(before.SkillPoints, readout.SkillPoints),
            }
            : readout;
}
