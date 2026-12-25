using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Photos;

/// <summary>
/// The marks of hits at wall pieces and the knives stuck at doors (issues #1613, #1629): pistol shots, two knives and a
/// stake at a wall piece, or three knives at a shut door, then the player looks from the side, where a mark or a knife in
/// front of what is drawn would show.
/// </summary>
internal static class WallMarkScenes
{
    private const int TicksBetween = 80;    // more than the pistol's cooldown and a knife's
    private const int Ready = 90;           // a weapon just taken up can be used
    private const int TicksAfter = 80;      // the sparks, the flash and the movement of the throw are gone

    public static PhotoScene[] All() =>
    [
        Piece("wall-marks-tomb", "the tomb niche", WallTileKind.TombHigh),
        Piece("wall-marks-collapse", "the collapsed wall and its rubble", WallTileKind.CollapseHigh),
        Piece("wall-marks-gargoyle", "the gargoyle", WallTileKind.Gargoyle),
        Door("door-knives", "a shut wooden door, from the side", opens: false),
        Door("door-knives-opened", "a wooden door that has opened since, from the side", opens: true),
    ];

    private static PhotoScene Piece(string name, string what, WallTileKind kind) => new(
        name,
        $"Pistol shots, two knives and a stake at {what}, seen from the side: each lies on the stone that is drawn (issue #1629).",
        studio =>
        {
            var world = WallTileScenes.Room(studio, [kind, kind], 6f);
            var shape = WallTileShape.Of(kind);
            var x = 3.5f * Level.CellSize;
            var face = Level.CellSize;
            var middle = (shape.Bottom + shape.Top) / 2f;
            world.Player.PlaceAt(new Vector3(x, 0f, face + 3f));

            // A piece high up (the gargoyle) takes the shots and the look up with it.
            var lift = MathF.Max(0f, shape.Bottom - 0.6f);
            Vector3 At(float across, float up) => new(x + across, up + lift, face);
            (int Tick, WeaponKind Weapon, Vector3 Target)[] shots =
            [
                .. new[] { At(0f, middle - lift), At(-0.75f, middle - lift + 0.3f), At(0.72f, 0.9f), At(0.35f, 0.15f), At(-0.25f, 2.3f) }
                    .Select((target, i) => (Ready + (i * TicksBetween), WeaponKind.Pistol, target)),
                (5 * TicksBetween + (2 * Ready), WeaponKind.ThrowingKnives, At(-0.35f, 1.5f)),
                (6 * TicksBetween + (2 * Ready), WeaponKind.ThrowingKnives, At(0.45f, 1.25f)),
                (7 * TicksBetween + (3 * Ready), WeaponKind.StakeCrossbow, At(0.1f, 1.9f)),
            ];
            return Play(world, shots, new Vector3(x - 1.8f, 0f, face + (lift > 0f ? 2.8f : 1.5f)), new Vector3(x + 0.1f, 1.3f + lift, face));
        });

    private static PhotoScene Door(string name, string what, bool opens) => new(
        name,
        $"Three knives thrown at {what}: none hangs in the air (issue #1613).",
        studio =>
        {
            var world = studio.DoorHall(DoorKind.Normal);
            var door = world.Doors[0];
            var face = door.BoxMin.Z;
            var x = (door.BoxMin.X + door.BoxMax.X) / 2f;
            (int Tick, WeaponKind Weapon, Vector3 Target)[] shots =
            [
                (Ready, WeaponKind.ThrowingKnives, new Vector3(x + 0.88f, 1.3f, face)),
                (Ready + TicksBetween, WeaponKind.ThrowingKnives, new Vector3(x - 0.4f, 1.4f, face)),
                (Ready + (2 * TicksBetween), WeaponKind.ThrowingKnives, new Vector3(x + 0.3f, 1.8f, face)),
            ];
            var setup = Play(world, shots, new Vector3(x - 1.3f, 0f, face - 2.2f), new Vector3(x + 0.1f, 1.5f, face + 0.4f));
            if (!opens)
            {
                return setup;
            }

            var play = setup.Input!;
            var openAt = setup.Ticks;
            return setup with
            {
                Ticks = openAt + 120,
                Input = tick =>
                {
                    if (tick == openAt)
                    {
                        door.Open(world.Player.Position);
                    }

                    return play(tick);
                },
            };
        });

    // The shots one after the other (each weapon taken up `Ready` ticks before its first), then the look from `stand`.
    private static PhotoSetup Play(
        GameWorld world, (int Tick, WeaponKind Weapon, Vector3 Target)[] shots, Vector3 stand, Vector3 look)
    {
        var last = shots[^1].Tick;
        return new PhotoSetup(world)
        {
            Ticks = last + TicksAfter,
            Input = tick =>
            {
                // Knives that have used up their ricochets: the next stone keeps them, the knife of issue #1613.
                foreach (var knife in world.FlyingKnives)
                {
                    knife.Ricochets = knife.Flight.Ricochets;
                }

                for (var i = 0; i < shots.Length; i++)
                {
                    var (at, weapon, target) = shots[i];
                    var first = i == 0 || shots[i - 1].Weapon != weapon;
                    if (first && tick == at - Ready + 1)
                    {
                        world.Player.Equip(0, weapon);
                    }

                    if (tick == at)
                    {
                        PhotoStudio.Face(world.Player, target);
                        return PlayerInput.None with { Shoot = true };
                    }
                }

                if (tick == last + 2)
                {
                    world.Player.PlaceAt(stand);
                    PhotoStudio.Face(world.Player, look);
                }

                return PlayerInput.None;
            },
        };
    }
}
