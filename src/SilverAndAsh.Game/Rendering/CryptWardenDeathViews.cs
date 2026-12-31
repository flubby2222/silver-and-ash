using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Game.Rendering;

/// <summary>A dead crypt warden (issue #1546): how he goes down and falls apart. Core decides; this only draws.</summary>
internal partial interface ICryptWardenView
{
    /// <summary>
    /// Draws the dead <paramref name="warden"/>, <paramref name="ticks"/> ticks of the picture after his death, out of the
    /// walls of <paramref name="level"/>. Sets how the shader dissolves and leaves it whole again.
    /// </summary>
    void DrawDead(CryptWarden warden, float ticks, CryptWardenReactions reactions, Level level);
}

/// <summary>The dead crypt wardens of the level as the figure draws them.</summary>
internal static class CryptWardenDeathViews
{
    /// <summary>
    /// Draws every dead crypt warden of <paramref name="wardens"/> that still lies and that <paramref name="view"/> may see.
    /// Call between BeginFigures and EndFigures.
    /// </summary>
    public static void DrawDead(this ICryptWardenView figure, IReadOnlyList<CryptWarden> wardens, CryptWardenReactions reactions, Level level, ViewCone view)
    {
        foreach (var warden in wardens.Where(warden => warden.IsDead))
        {
            if (reactions.SinceDeath(warden.Id) is { } ticks && ticks < warden.CorpseTicks
                && view.MaySee(warden.ShownPosition + new Vector3(0f, CryptWardenLook.Height / 2f, 0f), CryptWardenLook.BoundingRadius))
            {
                figure.DrawDead(warden, ticks, reactions, level);
            }
        }
    }
}

internal sealed partial class ModelCryptWardenView
{
    // The pictures in the order CryptWardenViews.Load gives them.
    private const int GlimmerPicture = 0;
    private const int DarkPicture = 1;

    private static readonly int LanternIndex = IndexOf("lantern");
    private static readonly int StaffIndex = IndexOf("pole");

    // Ready from the start, so that a death takes only a moment (issue #1633).
    private readonly CryptWardenDeathBody? _body = death is null ? null : BodyOf(model, death);

    public void DrawDead(CryptWarden warden, float ticks, CryptWardenReactions reactions, Level level)
    {
        // Without the table he is gone at once, as before.
        if (death is null || _body is null)
        {
            return;
        }

        // The pose he died in: what he did then stands still since, the pose of a blow he was still giving way to as well.
        var recoil = reactions.RecoilOf(warden);
        CryptWardenSwing.Pose(reactions.FilmOf(warden), _pivots, _posed);
        WardenRecoilPose.Apply(recoil, _pivots, _posed);
        CryptWardenDeathLook.Pose(death, ticks, _posed, _frames);
        WardenRecoilPose.KeepStaffUp(recoil, death, ticks, _frames);
        var stood = ModelPlacement.Place(warden.ShownPosition, warden.Facing);
        var way = reactions.WayOf(warden.Id, () => _body.WayOut(level, stood));
        var reaction = recoil.Under(reactions.Of(warden.Id));
        var place = reaction.Jerk * stood * Matrix4x4.CreateTranslation(way * GhoulDeathRoom.Share(ticks));

        var colour = reaction.Critical ? GhoulAnimations.CriticalFlashColor : GhoulAnimations.FlashColor;
        if (reaction.Flash > 0f)
        {
            shader.SetFlash(colour, reaction.Flash);
        }

        var body = CryptWardenDeathLook.Dissolve(ticks, warden.CorpseTicks, staff: false);
        var staff = CryptWardenDeathLook.Dissolve(ticks, warden.CorpseTicks, staff: true);
        for (var i = 0; i < _frames.Length; i++)
        {
            shader.SetDissolve(i == StaffIndex || i == LanternIndex ? staff : body);
            var glow = i == LanternIndex ? CryptWardenDeathLook.Lantern(ticks) : i == EyesIndex ? CryptWardenDeathLook.Eye(ticks) : CryptWardenGlow.Lit;
            model.DrawPart(i, _frames[i] * place, alternate: PictureOf(glow));
        }

        // The wound falls apart with the body it is in, its ember goes out (issue #1802).
        shader.SetDissolve(body);
        DrawWound(_frames[TorsoIndex] * place, reactions.WoundLightOf(warden));
        shader.SetDissolve(0f);
        if (reaction.Flash > 0f)
        {
            shader.SetFlash(colour, 0f);
        }
    }

    private static int? PictureOf(CryptWardenGlow glow) => glow switch
    {
        CryptWardenGlow.Glimmering => GlimmerPicture,
        CryptWardenGlow.Dark => DarkPicture,
        _ => null,
    };

    private static CryptWardenDeathBody BodyOf(TexturedModel model, CryptWardenDeathTable death)
    {
        var body = new CryptWardenDeathBody(death,
        [
            .. Enumerable.Range(0, CryptWardenLook.Parts.Count).Select(part =>
            {
                var (positions, indices) = model.Geometry(part);
                return (IReadOnlyList<Vector3>)[.. indices.Select(corner => positions[corner])];
            }),
        ]);
        body.Rehearse();
        return body;
    }
}

internal sealed partial class PlaceholderCryptWardenView
{
    // The boxes simply vanish.
    public void DrawDead(CryptWarden warden, float ticks, CryptWardenReactions reactions, Level level)
    {
    }
}
