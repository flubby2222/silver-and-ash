using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Photos;

/// <summary>
/// The staircase of Gorm's hall and the hole in the vault it rises into (issue #1813), played as in the game: the last shot
/// at Gorm, the staircase rises while he falls, a player walks up to it and climbs it with F.
/// </summary>
internal static class StairsScenes
{
    private const int ShotAt = 45;

    // The player sees Gorm fall before they turn to the staircase.
    private const int TurnsAt = ShotAt + 55;

    // Radians the view may turn in a tick: a calm hand on the mouse.
    private const float Turn = 0.035f;

    /// <summary>How far before the staircase the player stops and looks up, in metres from its middle.</summary>
    private const float Before = 2.5f;

    private const int LooksUp = 100;

    /// <summary>How high the hole is looked at: above the lower edge of its ring (5.3 m), below its lid.</summary>
    private const float HoleHeight = 6.6f;

    public static PhotoScene[] Photos() =>
    [
        new("stairs-hole", "The hole in the vault of Gorm's hall from below, seen at eye height from beside its middle while he still lives: the ring of masonry and the shaft above it (issue #1813).",
            studio => new PhotoSetup(Beside(studio, 1.2f, HoleHeight)) { ShowsOnlyTheWorld = true }),
        new("stairs-in-hole", "The same place with the staircase standing: its top goes up into the hole and past the ring (issue #1813).",
            studio =>
            {
                var world = Beside(studio, Before, HoleHeight);
                world.Gorm!.TakeDamage(world.Gorm.Health, new List<GameEvent>());
                return new PhotoSetup(world) { Ticks = 600, StopWhen = state => state.Stairs is { CanInteract: true }, ShowsOnlyTheWorld = true };
            }),
    ];

    public static MotionScene[] Clips() =>
    [
        new("stairs-climbed", "Gorm's last moment and the way out: the last shot fells him, the staircase rises through the hole in the vault, the player walks up to it, looks up along it and climbs it with F (issue #1813).",
            studio =>
            {
                var world = studio.InRoom(RoomKind.Boss);
                var gorm = world.Gorm!;
                var place = PlaceIn(world);
                var towards = Vector3.Normalize((gorm.Position - place) with { Y = 0f });
                var aside = new Vector3(towards.Z, 0f, -towards.X);

                // The place lies between the two, so one view holds them all: he falls beyond it while the staircase rises.
                ((IEnemy)gorm).PlaceAt(place + (towards * 5f) + (aside * 2.5f));
                world.Player.PlaceAt(place - (towards * 6.5f) - (aside * 0.5f));
                PhotoStudio.Face(world.Player, ChestOf(gorm));
                gorm.TakeDamage(gorm.Health - 1, new List<GameEvent>());
                var arrived = -1;
                return new PhotoSetup(world)
                {
                    Ticks = 380,
                    Input = tick =>
                    {
                        if (tick < TurnsAt)
                        {
                            LookTo(world.Player, ChestOf(gorm));
                            return PlayerInput.None with { Shoot = tick == ShotAt };
                        }

                        var stairs = world.Stairs!;
                        var gap = Vector2.Distance(new Vector2(world.Player.Position.X, world.Player.Position.Z), new Vector2(place.X, place.Z));
                        if (arrived < 0 && gap <= Before)
                        {
                            arrived = tick;
                        }

                        // On the way up the eyes follow its top, before it they go up into the hole.
                        var height = arrived >= 0 ? HoleHeight : 1f + (3.4f * stairs.RiseFraction);
                        LookTo(world.Player, place + new Vector3(0f, height, 0f));
                        return PlayerInput.None with
                        {
                            Move = arrived < 0 && stairs.CanInteract ? new Vector2(0f, 1f) : Vector2.Zero,
                            Interact = arrived >= 0 && tick == arrived + LooksUp,
                        };
                    },
                };
            }),
    ];

    private static Vector3 ChestOf(Gorm gorm) => gorm.Position + new Vector3(0f, 1.6f, 0f);

    private static Vector3 PlaceIn(GameWorld world) =>
        Stairs.PlaceIn(world.Level, world.Rooms.First(room => room.Kind == RoomKind.Boss).Cells);

    // The player metres from the middle of the place, on the side of the gate, looking at its axis at height.
    private static GameWorld Beside(PhotoStudio studio, float metres, float height)
    {
        var world = studio.InRoom(RoomKind.Boss);
        var place = PlaceIn(world);
        var away = Vector3.Normalize((place - world.Gorm!.Position) with { Y = 0f });
        world.Player.PlaceAt(place + (away * metres));
        PhotoStudio.Face(world.Player, place + new Vector3(0f, height, 0f));
        return world;
    }

    // The mouse of one tick turns the view towards point, no faster than Turn.
    private static void LookTo(Player player, Vector3 point)
    {
        var to = point - player.EyePosition;
        var turn = MathF.IEEERemainder(player.View.YawRadians - MathF.Atan2(to.X, to.Z), MathF.Tau);
        var nod = player.View.PitchRadians - MathF.Atan2(to.Y, new Vector2(to.X, to.Z).Length());
        var way = new Vector2(turn, nod) / 8f;
        way = way.Length() > Turn ? Vector2.Normalize(way) * Turn : way;
        player.Look(PlayerInput.None with { Look = way / ControlSettings.MouseSensitivity });
    }
}
