using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.BotRun;

/// <summary>What has been achieved in the level so far: it changes with what the bot gets done, not with where it stands.</summary>
internal readonly record struct Achieved(
    int EnemyHealth, int Entered, int Cleared, int Doors, int Chests, int Props, int Loot, int Pickups, int Drops, int Silver, int Keys)
{
    public static Achieved In(GameWorld world) => new(
        world.Ghouls.Sum(each => each.Health) + world.Bats.Sum(each => each.Health) + world.CryptWardens.Sum(each => each.Health)
            + world.CrossbowSkeletons.Sum(each => each.Health) + (world.Gorm?.Health ?? 0),
        world.Rooms.Count(room => room.IsEntered),
        world.Rooms.Count(room => room.IsCleared),
        world.Doors.Count(door => door.IsOpen),
        world.Chests.Count(chest => chest.IsOpen),
        world.Props.Count(piece => piece.IsStanding),
        world.Loot.Count,
        world.Pickups.Count,
        world.EquipmentDrops.Count,
        world.Player.Silver,
        world.Player.Keys);
}

/// <summary>
/// How long the bot has worked on each chore without getting on with it (issue #1859). The count of a chore starts over
/// when something is achieved in the level, or when the chore is fewer doors away than it ever was since. Walking to and
/// fro between two rooms is neither, and nor is changing between two chores: a bot that does that runs out of time.
/// </summary>
internal sealed class ChoreEffort
{
    private readonly Dictionary<(ChoreKind Kind, int Id), (int Ticks, int Doors)> _spent = [];
    private Achieved _achieved;

    /// <summary>One more tick of <paramref name="chore"/>; returns its ticks without getting on.</summary>
    public int Spend((ChoreKind Kind, int Id) chore, int doors, Achieved achieved)
    {
        if (achieved != _achieved)
        {
            _achieved = achieved;
            _spent.Clear();
        }

        var (ticks, nearest) = _spent.GetValueOrDefault(chore, (0, int.MaxValue));
        if (doors < nearest)
        {
            (ticks, nearest) = (0, doors);
        }

        _spent[chore] = (++ticks, nearest);
        return ticks;
    }
}
