using System.Numerics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// Which death a ghoul dies: chance, but never the same one three times in a row. It belongs into the game's state and draws once
/// for each ghoul that dies, in the order they die in the tick - so every machine of a co-op game shows the same deaths (ADR 0003).
/// Next to a wall it draws only among the deaths that fit there; what fits follows from the level and from where the ghoul stands.
/// The seed is one of its own (a new entry in <see cref="SeedStream"/>), so no other roll of the run moves.
/// </summary>
/// <param name="seed">The seed of the run.</param>
public sealed class GhoulDeathChoice(int seed)
{
    // For the probe the derivation stands here; built in, it becomes SeedStream.DeathLooks.
    private readonly Random _chance = new(unchecked((seed * 7351) ^ 0x0DEA_D126));
    private GhoulDeathStyle? _last;
    private GhoulDeathStyle? _beforeLast;

    // A death fits if the room moves it by no more than this, or by hardly more than the one that fits best (metres).
    private const float Fits = 0.1f;
    private const float HardlyMore = 0.05f;

    /// <summary>The death of the next ghoul that dies, in the open.</summary>
    public GhoulDeathStyle Next() => Next(_ => 0f);

    /// <summary>The death of the next ghoul that dies, standing in <paramref name="level"/> at <paramref name="place"/> (size, facing, place).</summary>
    public GhoulDeathStyle Next(GhoulDeathTable table, bool strong, Level level, Matrix4x4 place)
    {
        ArgumentNullException.ThrowIfNull(table);
        return Next(style => GhoulDeathRoom.WayOut(level, new(place.M41, place.M43),
            [.. table.Footprint(style, strong).Select(p => Vector3.Transform(new(p.X, 0f, p.Y), place)).Select(p => new Vector2(p.X, p.Z))]).Length());
    }

    // Always one draw, whatever fits: so a wall does not move the draws of the ghouls after it.
    private GhoulDeathStyle Next(Func<GhoulDeathStyle, float> push)
    {
        var allowed = Enum.GetValues<GhoulDeathStyle>().Where(s => s != _last || s != _beforeLast).Select(s => (Style: s, Push: push(s))).ToArray();
        var most = MathF.Max(Fits, allowed.Min(s => s.Push) + HardlyMore);
        var styles = allowed.Where(s => s.Push <= most).Select(s => s.Style).ToArray();
        (_beforeLast, _last) = (_last, styles[_chance.Next(styles.Length)]);
        return _last.Value;
    }
}
