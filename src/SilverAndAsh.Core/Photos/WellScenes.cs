using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Photos;

/// <summary>
/// Throws into Sirius' Relief as they play out (issue #438), by the normal rules: the player walks up from 4 m, presses F
/// and watches. The scenes only choose what the throws of their world give.
/// </summary>
internal static class WellScenes
{
    /// <summary>The tick of the throw the clip is about.</summary>
    internal const int ThrowTick = 70;

    // Metres from the well's middle at which the player stops.
    private const float StandAway = 2.25f;

    private const int Silver = 100;

    public static MotionScene[] Clips() =>
    [
        Clip("well-miss", "A throw into Sirius' Relief that gives nothing: the coins, the splash, two rings, the glint sinks (issue #438).",
            studio => Hall(studio, hit: false, ItemTier.Common), ThrowTick + WellThrowTiming.MissDone + 45),
        Clip("well-miss-third", "The third miss in a row: after it the spouts break off, the water runs out and the well stands dry (issue #438).",
            studio => AfterTwoMisses(studio), ThrowTick + WellThrowTiming.DryTick(hit: false, ItemTier.Common) + 70),
        Clip("well-common", "A throw that gives a Common piece: light in the water, one ring, the piece rises and can be taken at the rim (issue #438).",
            studio => Hall(studio, hit: true, ItemTier.Common), ThrowTick + WellThrowTiming.SettleTick(ItemTier.Common) + 80),
        Clip("well-vampiric", "A throw that gives a Vampiric piece: the light climbs through every tier with a ring for each (issue #438).",
            studio => Hall(studio, hit: true, ItemTier.Vampiric), ThrowTick + WellThrowTiming.SettleTick(ItemTier.Vampiric) + 90),
        Clip("well-poor-press", "F at Sirius' Relief with too little silver: nothing is thrown, the hint says so (issue #438).",
            studio => Hall(studio, hit: false, ItemTier.Common, silver: 10), ThrowTick + 80),
        new("well-first-find", "An Epic piece from Sirius' Relief that was never found: black out of the water, then the black breaks off (issues #438, #1312).",
            studio => Setup(Hall(studio, hit: true, ItemTier.Epic), ThrowTick + WellThrowTiming.SettleTick(ItemTier.Epic) + 90) with { FirstFind = true },
            FrameEvery: 2),
    ];

    private static MotionScene Clip(string name, string description, Func<PhotoStudio, GameWorld> world, int ticks) =>
        new(name, description, studio => Setup(world(studio), ticks));

    // The player 4 m before the well, with silver; every throw of this world hits or misses as said, with that tier.
    private static GameWorld Hall(PhotoStudio studio, bool hit, ItemTier tier, int silver = Silver)
    {
        var shares = new ItemTierValues
        {
            Common = tier == ItemTier.Common ? 1 : 0,
            Rare = tier == ItemTier.Rare ? 1 : 0,
            Epic = tier == ItemTier.Epic ? 1 : 0,
            Legendary = tier == ItemTier.Legendary ? 1 : 0,
            Vampiric = tier == ItemTier.Vampiric ? 1 : 0,
        };
        var balance = studio.Balance with { Well = studio.Balance.Well with { HitChance = hit ? 1f : 0f, Shares = shares } };
        return studio.WellHall(balance, spent: false, cells: 2, silver);
    }

    // Two throws already missed; the player stands where the clip starts.
    private static GameWorld AfterTwoMisses(PhotoStudio studio)
    {
        var world = Hall(studio, hit: false, ItemTier.Common);
        var player = world.Player;
        var start = player.Position;
        var middle = world.Well!.Position;
        player.PlaceAt(middle + (Vector3.Normalize((start - middle) with { Y = 0f }) * StandAway));
        PhotoStudio.Face(player, middle + new Vector3(0f, 1f, 0f));
        for (var miss = 0; miss < 2; miss++)
        {
            world.Tick(PlayerInput.None with { Interact = true });
            for (var tick = 0; tick < WellThrowTiming.MissDone; tick++)
            {
                world.Tick(PlayerInput.None);
            }
        }

        player.PlaceAt(start);
        PhotoStudio.Face(player, middle + new Vector3(0f, WellOfSirius.Height / 2f, 0f));
        return world;
    }

    // Walk up, look at the well, throw at ThrowTick, then watch the water and follow the piece out.
    private static PhotoSetup Setup(GameWorld world, int ticks)
    {
        var player = world.Player;
        var middle = world.Well!.Position;
        var look = middle + new Vector3(0f, 1.15f, 0f);
        var out0 = player.Position - middle;
        var emerge = WellThrowTiming.EmergeAngle(MathF.Atan2(out0.Z, out0.X));
        return new PhotoSetup(world)
        {
            Ticks = ticks,
            Input = tick =>
            {
                var flat = player.Position - middle;
                var walking = tick >= 8 && new Vector2(flat.X, flat.Z).Length() > StandAway;

                var wanted = middle + new Vector3(0f, 1.15f, 0f);
                if (tick >= 30)
                {
                    var water = WellRise.Around(middle, emerge, 0.36f, WellRise.Surface);
                    wanted = Vector3.Lerp(water, middle + new Vector3(0f, 0.95f, 0f), 0.35f);
                }

                if (world.Well.LastThrow is { Hit: true } shot && world.Well.SinceThrow > WellThrowTiming.SurfaceTick(shot.Tier))
                {
                    var reach = WellRise.EmergeRadius + (0.45f * WellRise.Glide(shot.Tier, world.Well.SinceThrow));
                    wanted = WellRise.Around(middle, shot.Angle, reach, 1.04f);
                }

                look = Vector3.Lerp(look, wanted, 0.07f);
                PhotoStudio.Face(player, look);
                return PlayerInput.None with { Move = walking ? Vector2.UnitY : Vector2.Zero, Interact = tick == ThrowTick };
            },
        };
    }
}
