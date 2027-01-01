using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// What the tests of issue #1780 share: a hall as high as the rooms of the game, and a player who gets onto a prop the way
/// one does in the game - walking up to it and jumping, tick by tick.
/// </summary>
internal static class RaisedStandPlay
{
    public const int Second = SimulationClock.TicksPerSecond;

    public static readonly PlayerInput Jump = PlayerInput.None with { Jump = true };

    /// <summary>The height of a prop's top edge that is too low to matter, in metres: rounding.</summary>
    private const float Rounding = 0.01f;

    /// <summary>A hall of 9 x 12 open cells, 6 m high like the rooms of the game: under a low ceiling nobody jumps full height off a prop.</summary>
    public static Level Hall() => AsHighAsARoom(LevelParser.Parse(string.Join('\n', Enumerable.Range(0, 12).Select(row => row == 3 ? "....P...." : "........."))));

    public static Level AsHighAsARoom(Level level) => level.WithCells(
        from x in Enumerable.Range(0, level.Width)
        from z in Enumerable.Range(0, level.Depth)
        where !level[x, z].IsSolid
        select (x, z, level[x, z] with { CeilingHeight = RoomTemplate.RoomCeilingHeight }));

    /// <summary>A prop of this kind two metres in front of where the player of <see cref="Hall"/> starts.</summary>
    public static Prop InFrontOfTheStart(PropKind kind)
    {
        var start = Hall().PlayerStartPosition;
        return new Prop(kind, start.X, start.Z + 2f);
    }

    /// <summary>
    /// Walks to <paramref name="prop"/>, jumps onto it and stops in the middle; <paramref name="eachTick"/> looks on. Fails if
    /// that does not work within four seconds.
    /// </summary>
    public static void Climb(GameWorld world, Prop prop, Action? eachTick = null)
    {
        var half = MathF.Max(prop.Ground.Max.X - prop.Ground.Min.X, prop.Ground.Max.Y - prop.Ground.Min.Y) / 2f;
        for (var tick = 0; tick < 4 * Second; tick++)
        {
            var way = prop.Centre - new Vector2(world.Player.Position.X, world.Player.Position.Z);
            var distance = way.Length();
            if (StandsOn(world.Player, prop) && distance < 0.12f)
            {
                return;
            }

            // The player looks along +Z: Move.X = -1 steps towards +X.
            var direction = distance > 0.02f ? way / distance : Vector2.Zero;
            var jump = world.Player.IsGrounded && world.Player.Position.Y < prop.Top - Rounding && distance < half + 1.65f;
            world.Tick(PlayerInput.None with { Move = new Vector2(-direction.X, direction.Y) * MathF.Min(1f, distance * 2.2f), Jump = jump });
            eachTick?.Invoke();
        }

        Assert.Fail($"The player never got onto the {prop.Kind.Name}: they are at {world.Player.Position}.");
    }

    public static bool StandsOn(Player player, Prop prop) => player.IsGrounded && MathF.Abs(player.Position.Y - prop.Top) < Rounding;

    /// <summary>
    /// The take-offs - so many ticks before the attack lands - with which a jump gets the player out of its way.
    /// <paramref name="begin"/> makes the same world every time, ready for the jump; <paramref name="lands"/> tells from the
    /// events of a tick whether the attack lands in it on somebody who stands still, <paramref name="hit"/> whether the player was hit.
    /// </summary>
    public static List<int> TakeOffsThatDodge(
        Func<GameWorld> begin, Func<GameWorld, bool> lands, Func<GameWorld, bool> hit, int longest = 60, int after = 3)
    {
        var landsAt = TickOf(begin(), lands);
        Assert.True(landsAt > longest, $"The attack lands after {landsAt} ticks already: too early for the longest lead.");
        return Enumerable.Range(0, longest + 1).Where(lead =>
        {
            var world = begin();
            var struck = false;
            for (var tick = 0; tick <= landsAt + after; tick++)
            {
                world.Tick(tick == landsAt - lead ? Jump : PlayerInput.None);
                struck |= hit(world);
            }

            return !struck;
        }).ToList();
    }

    /// <summary>The tick, counted from 0, in which <paramref name="happens"/> holds for the first time. Fails if it never does within a minute.</summary>
    public static int TickOf(GameWorld world, Func<GameWorld, bool> happens)
    {
        for (var tick = 0; tick < 60 * Second; tick++)
        {
            world.Tick(PlayerInput.None);
            if (happens(world))
            {
                return tick;
            }
        }

        Assert.Fail("It never happened.");
        return -1;
    }
}
