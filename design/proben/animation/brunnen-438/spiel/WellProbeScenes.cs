using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Photos;

/// <summary>
/// PROBE (issue #438): the three throws of the film - a miss, a Common hit, a Vampiric hit. The player walks up to the
/// well from 4 m, throws and watches. A picture every tick (60 a second).
/// </summary>
public static class WellProbeScenes
{
    public const int ThrowTick = 70;

    private const float StandAway = 2.25f;

    public static IReadOnlyList<MotionScene> All { get; } =
    [
        Scene("well-miss", hit: false, Equipment.Of(ItemKind.IronFlask), ThrowTick + WellRise.MissDone + 45, 75),
        Scene("well-common", hit: true, Equipment.Of(WeaponKind.SilverBlade), ThrowTick + WellRise.SettleTick(ItemTier.Common) + 80, 75),
        Scene("well-vampiric", hit: true, Equipment.Of(WeaponKind.StakeCrossbow), ThrowTick + WellRise.SettleTick(ItemTier.Vampiric) + 90, 75),
    ];

    private static MotionScene Scene(string name, bool hit, Equipment piece, int ticks, int silver) => new(
        name,
        $"PROBE #438: throw into Sirius' Relief, {(hit ? piece.Name : "nothing")}.",
        studio =>
        {
            var world = studio.Well(spent: false);
            var player = world.Player;
            var middle = world.Well!.Position;
            player.AddSilver(silver);
            WellProbe.Current = null;
            WellProbe.Prompt = "Throw 25 silver into Sirius' Relief";
            var look = middle + new Vector3(0f, 1.15f, 0f);
            var turnedLook = false;
            float thrower = 0f, emerge = 0f;
            return new PhotoSetup(world)
            {
                Ticks = ticks,
                Input = tick =>
                {
                    var flat = player.Position - middle;
                    var walking = tick >= 8 && new Vector2(flat.X, flat.Z).Length() > StandAway;
                    if (!turnedLook)
                    {
                        thrower = MathF.Atan2(flat.Z, flat.X);
                        emerge = WellRise.EmergeAngle(thrower);
                        turnedLook = true;
                    }

                    var water = WellRise.Around(middle, emerge, 0.36f, WellRise.Surface);
                    var wanted = middle + new Vector3(0f, 1.15f, 0f);
                    if (tick >= 30)
                    {
                        wanted = Vector3.Lerp(water, middle + new Vector3(0f, 0.95f, 0f), 0.35f);
                    }

                    var since = tick - ThrowTick;
                    if (hit && since > WellRise.SurfaceTick(piece.Tier))
                    {
                        var reach = WellRise.EmergeRadius + (0.45f * WellRise.Glide(piece.Tier, since));
                        wanted = WellRise.Around(middle, emerge, reach, 1.04f);
                    }

                    look = Vector3.Lerp(look, wanted, 0.07f);
                    PhotoStudio.Face(player, look);

                    if (tick == ThrowTick)
                    {
                        var to = look - player.EyePosition;
                        var forward = Vector3.Normalize(to);
                        var yaw = MathF.Atan2(to.X, to.Z);
                        var right = new Vector3(-MathF.Cos(yaw), 0f, MathF.Sin(yaw));
                        var from = player.EyePosition + (forward * 0.80f) + (right * 0.22f) - new Vector3(0f, 0.30f, 0f);
                        WellProbe.Current = new WellProbeThrow(hit, piece, world.Ticks, from, emerge);
                        player.AddSilver(-25);
                        WellProbe.Prompt = "";
                    }

                    if (WellProbe.Current is not null)
                    {
                        if (hit && since >= WellRise.SettleTick(piece.Tier))
                        {
                            WellProbe.Prompt = $"Take {piece.Name}";
                        }
                        else if (!hit && since >= WellRise.MissDone)
                        {
                            WellProbe.Prompt = "Throw 25 silver into Sirius' Relief";
                        }
                    }

                    return PlayerInput.None with { Move = walking ? Vector2.UnitY : Vector2.Zero };
                },
            };
        },
        FrameEvery: 1);
}
