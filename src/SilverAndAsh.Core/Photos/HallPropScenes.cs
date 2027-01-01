using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Photos;

/// <summary>
/// The barrels, buckets, the urn and the jug of Gorm's hall (issues #1855, #1867): whole, from close by, and clips in which
/// they break by the normal rules, the silver drops and the player walks over it.
/// The hall is its preview (<see cref="RoomPreview"/>): as the file draws it, without Gorm.
/// </summary>
internal static class HallPropScenes
{
    private const string Hall = "boss/great-hall.txt";

    // The preview puts a ring of wall round the room: the places below are those of the fittings file plus this.
    private static readonly Vector3 Ring = new(RoomPreview.Ring * Level.CellSize, 0f, RoomPreview.Ring * Level.CellSize);

    // Seeds tried for a corner whose barrel before the player and whose bucket hold silver.
    private const int SeedsToTry = 1000;

    // The corner beside the gate: the barrel nearer the player, the one in the corner and the bucket, as the fittings put them.
    private static readonly Vector3 NearBarrel = new Vector3(2.42f, 0.5f, 3.25f) + Ring;
    private static readonly Vector3 CornerBarrel = new Vector3(2.45f, 0.5f, 2.45f) + Ring;
    private static readonly Vector3 CornerBucket = new Vector3(3.15f, 0.25f, 2.4f) + Ring;

    // The jug by the west wall, between the graves (issue #1867), and the spots a player breaks it from: out in the hall.
    private static readonly Vector3 Jug = new Vector3(2.32f, 0.25f, 20.35f) + Ring;
    private static readonly Vector3 BesideTheJug = new Vector3(3.6f, 0f, 21.2f) + Ring;
    private static readonly Vector3 ShootsTheJug = new Vector3(5.1f, 0f, 21.6f) + Ring;

    public static PhotoScene[] All() =>
    [
        new("hall-props-corner", "The two barrels and the bucket in the corner beside the gate of Gorm's hall (issue #1855).",
            studio => Looking(studio, new Vector3(4.7f, 0f, 4.4f) + Ring, new Vector3(2.7f, 0.35f, 2.8f) + Ring)),
        new("hall-props-urn", "The urn beside the gate of Gorm's hall (issue #1855).",
            studio => Looking(studio, new Vector3(21f, 0f, 4.2f) + Ring, new Vector3(22f, 0.35f, 2.3f) + Ring)),
        new("hall-props-bucket", "The bucket at the end wall of Gorm's hall (issue #1855).",
            studio => Looking(studio, new Vector3(13.3f, 0f, 27.7f) + Ring, new Vector3(13.72f, 0.25f, 29.66f) + Ring)),
        new("hall-props-jug", "The jug by the west wall of Gorm's hall (issue #1867).",
            studio => Looking(studio, BesideTheJug, Jug)),
    ];

    public static MotionScene[] Clips() =>
    [
        new("hall-props-break", "A shot of the pistol breaks the bucket in a corner of Gorm's hall, then one blow of the blade both " +
            "barrels beside it; the silver lies, and the player walks over it (issue #1855).", Break),
        new("hall-jug-blow", "A blow of the blade breaks the jug by the west wall of Gorm's hall; the silver lies, and the " +
            "player walks over it (issue #1867).", studio => BreakTheJug(studio, BesideTheJug, shot: false)),
        new("hall-jug-shot", "A shot of the pistol breaks the jug by the west wall of Gorm's hall; the silver lies, and the " +
            "player walks over it (issue #1867).", studio => BreakTheJug(studio, ShootsTheJug, shot: true)),
    ];

    private static PhotoSetup Looking(PhotoStudio studio, Vector3 stands, Vector3 at)
    {
        var world = studio.Preview(Hall);
        world.Player.PlaceAt(stands);
        PhotoStudio.Face(world.Player, at);
        return new PhotoSetup(world);
    }

    // Look, strike or shoot, look at what lies there, walk to the silver with the eyes on it.
    private static PhotoSetup BreakTheJug(PhotoStudio studio, Vector3 stands, bool shot)
    {
        const int Attacks = 40;
        const int Walks = 150;
        const float StopsShort = 0.5f;
        var world = studio.PreviewWithSilver(Hall, SeedsToTry, Jug);
        var player = world.Player;
        player.PlaceAt(stands);
        PhotoStudio.Face(player, Jug);
        var ahead = (Jug with { Y = 0f }) - (Vector3.Normalize((stands - Jug) with { Y = 0f }) * 0.25f);
        return new PhotoSetup(world)
        {
            Ticks = 240,
            Input = tick =>
            {
                if (tick > Walks)
                {
                    PhotoStudio.Face(player, ahead);
                }

                var walks = tick > Walks && Vector2.Distance(
                    new Vector2(player.Position.X, player.Position.Z), new Vector2(Jug.X, Jug.Z)) > StopsShort;
                return PlayerInput.None with
                {
                    Melee = !shot && tick == Attacks,
                    Shoot = shot && tick == Attacks,
                    Move = walks ? Vector2.UnitY : Vector2.Zero,
                    PlainPace = true,
                };
            },
        };
    }

    // Look, shoot the bucket, strike the barrels, look at the silver on the floor, walk to it. The shot comes first: the
    // blade reaches all three at once, they stand close.
    private static PhotoSetup Break(PhotoStudio studio)
    {
        const int TurnsToBucket = 20;
        const int Shot = 45;
        const int TurnsToBarrels = 75;
        const int Blow = 95;
        const int TurnsToSilver = 130;
        const int Walks = 175;
        const int TurnTicks = 12;
        const float StopsShort = 0.6f;
        var world = studio.PreviewWithSilver(Hall, SeedsToTry, NearBarrel, CornerBarrel, CornerBucket);
        var player = world.Player;
        player.PlaceAt(new Vector3(3.9f, 0f, 4.3f) + Ring);
        // Straight from where the player stands past all three piles, into the corner.
        var ahead = new Vector3(2.16f, 0f, 1.98f) + Ring;
        var piles = new Vector3(3.0f, 0f, 2.6f) + Ring;
        PhotoStudio.Face(player, piles);
        return new PhotoSetup(world)
        {
            Ticks = 250,
            Input = tick =>
            {
                Turn(tick, TurnsToBucket, piles, CornerBucket);
                Turn(tick, TurnsToBarrels, CornerBucket, NearBarrel);
                Turn(tick, TurnsToSilver, NearBarrel, piles);
                Turn(tick, Walks, piles, ahead);
                if (tick > Walks + TurnTicks)
                {
                    // Eyes on the floor a little past the silver, all the way there.
                    PhotoStudio.Face(player, ahead);
                }

                var walks = tick > Walks + TurnTicks && Vector2.Distance(
                    new Vector2(player.Position.X, player.Position.Z), new Vector2(ahead.X, ahead.Z)) > StopsShort;
                return PlayerInput.None with
                {
                    Melee = tick == Blow,
                    Shoot = tick == Shot,
                    Move = walks ? Vector2.UnitY : Vector2.Zero,
                    PlainPace = true,
                };
            },
        };

        void Turn(int tick, int from, Vector3 before, Vector3 after)
        {
            if (tick >= from && tick <= from + TurnTicks)
            {
                PhotoStudio.Face(player, Vector3.Lerp(before, after, (tick - from) / (float)TurnTicks));
            }
        }
    }
}
