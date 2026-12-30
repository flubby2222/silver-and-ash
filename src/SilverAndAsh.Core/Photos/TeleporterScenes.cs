using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Photos;

/// <summary>
/// The clips of the teleporter's transitions (issue #1808): the mirrors opening and closing under a player who steps on
/// and off the plate, the first find, and the mirror pane of a travel. One picture every tick.
/// </summary>
internal static class TeleporterScenes
{
    // Walking with no enemy alive: 9 m/s. So many ticks take the player from 3 m onto the plate, and off it again.
    private const int Onto = 25;

    // The travel waits until the level's name has gone from the picture.
    private const int TravelTick = 240;

    // So many ticks after the first travel the second one starts, while its pane still passes.
    private const int Again = 38;

    public static MotionScene[] Clips() =>
    [
        new("teleporter-way", "Stepping onto a found teleporter, standing, stepping off, then on and off again before the way is open (issue #1808).",
            studio => new PhotoSetup(studio.TeleporterHall(3f, unlocked: true))
            {
                Ticks = 260,
                Input = tick => PlayerInput.None with
                {
                    Move = Walking(tick, 12, Onto) ? Vector2.UnitY
                        : Walking(tick, 90, Onto) ? -Vector2.UnitY
                        : Walking(tick, 170, Onto) ? Vector2.UnitY
                        : Walking(tick, 170 + Onto, Onto) ? -Vector2.UnitY
                        : Vector2.Zero,
                },
            }, FrameEvery: 1),
        new("teleporter-first-find", "Stepping onto a teleporter for the first time: the silver clears, the flames rise, the way opens (issue #1808).",
            studio => new PhotoSetup(studio.TeleporterHall(3f, unlocked: false))
            {
                Ticks = 100,
                Input = tick => PlayerInput.None with { Move = Walking(tick, 12, Onto) ? Vector2.UnitY : Vector2.Zero },
            }, FrameEvery: 1),
        Travel("teleporter-travel", TeleporterSite.Midway, "Travelling from the start hall to the midway hall while walking: the mirror pane (issue #1808)."),
        Travel("teleporter-travel-mirrors", TeleporterSite.BossGate, "Travelling to the boss gate, standing, already looking the way its tall mirror stands: arriving before the mirrors (issue #1808).", walking: false),
        Travel("teleporter-travel-again", TeleporterSite.BossGate, "Travelling to the boss gate and on to the midway hall while the mirror pane still passes (issue #1808).", walking: false, then: TeleporterSite.Midway),
    ];

    private static bool Walking(int tick, int from, int ticks) => tick >= from && tick < from + ticks;

    private static MotionScene Travel(string name, TeleporterSite to, string what, bool walking = true, TeleporterSite? then = null) =>
        new(name, what, studio =>
        {
            var world = studio.BeforeTheStartMirror();
            var destination = world.Teleporters.Single(teleporter => teleporter.Plan.Site == to);
            var next = then is null ? null : world.Teleporters.Single(teleporter => teleporter.Plan.Site == then);
            if (!walking)
            {
                // The view does not turn on the way: looked here, it is on the tall mirror of the destination.
                PhotoStudio.Face(world.Player, world.Player.Position - (destination.Facing * 1.4f) + new Vector3(0f, TeleporterLook.LookHeight, 0f));
            }

            return new PhotoSetup(world)
            {
                Ticks = TravelTick + 90,
                Input = tick => PlayerInput.None with
                {
                    // Walking as the travel happens, so the weapon sways through the passage.
                    Move = walking && Walking(tick, TravelTick - 3, 30) ? Vector2.UnitY : Vector2.Zero,
                    TeleportTo = tick == TravelTick ? destination.Id : tick == TravelTick + Again ? next?.Id : null,
                },
            };
        }, FrameEvery: 1);
}
