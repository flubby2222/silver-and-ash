using System.Numerics;
using Raylib_cs;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// The throwing knives out of the hand (issue #821): those in flight, drawn between two ticks so they move smoothly and
/// tumbling as they fly, and those that stick in a wall or a target. Pure presentation: which knives there are, where
/// and how many is the world's state (<see cref="GameWorld.FlyingKnives"/>, <see cref="GameWorld.StuckKnives"/>); how a
/// knife lies is <see cref="ThrowingKnivesPose"/>. Without the model a small pale box stands in for the blade.
/// <para>
/// A knife in flight is drawn on its way (<see cref="FlightTrails"/>, issue #831): out of the hand, over every point it
/// glanced off in a tick - never across the corner - and with a pale trail behind it.
/// </para>
/// </summary>
internal sealed class ThrownKnifeView(TexturedModel? knife)
{
    private static readonly Color Blade = new(206, 210, 222, 255);
    private static readonly Vector3 BoxSize = new(0.004f, 0.02f, ThrowingKnivesPose.BladeLength * ThrowingKnivesPose.FileScale);

    private readonly Matrix4x4[] _turn = [Matrix4x4.Identity];
    private readonly Matrix4x4[] _frame = new Matrix4x4[1];
    private readonly FlightTrails _trails = new(FlightTrail.Knife, FlightTrail.OfKnife);
    private readonly StuckKnifePlaces _places = new();
    private readonly KnivesFromHand _fromHand = new();

    /// <summary>Call for every event of a tick.</summary>
    public void OnEvent(GameEvent gameEvent)
    {
        _trails.OnEvent(gameEvent);
        _places.OnEvent(gameEvent);
    }

    /// <summary>After <see cref="OnEvent"/> of an impact in stone: where its mark went (issue #1613).</summary>
    public void Put(BulletImpact impact, MarkPlace? place, DrawnWorld world) => _places.Put(impact, place, world);

    /// <summary>Once per tick in which <paramref name="world"/> went on, after its events: its knives in flight now.</summary>
    public void Tick(GameWorld world)
    {
        _trails.Step(world.FlyingKnives, world.Level, world.Targets);
        _places.Keep(world.StuckKnives);
        _fromHand.Keep(world.FlyingKnives);
    }

    /// <summary>Draws the trails of the knives. Call between BeginFigures and EndFigures, after everything solid.</summary>
    public void DrawTrails(LevelShader shader, float alpha) => FlightTrailView.Draw(shader, _trails, alpha);

    /// <summary>Draws every knife. <paramref name="alpha"/> blends between the last two ticks. Call between BeginFigures and EndFigures,
    /// after the figures: a knife in a trembling enemy moves with it (<paramref name="offsetOf"/>, issue #1529). A knife just
    /// thrown begins in the hand: <paramref name="inHand"/> gives the knife there for a player
    /// (<see cref="IWeaponView.KnifeInHand"/>), <paramref name="eye"/> is the camera's position.</summary>
    public void Draw(IReadOnlyList<ThrownKnife> flying, IReadOnlyList<StuckKnife> stuck, float alpha, Func<int, Vector3> offsetOf, Func<int, Matrix4x4?> inHand, Vector3 eye)
    {
        foreach (var thrown in flying)
        {
            // Between two ticks: the point on its way where it is drawn, and the range it had left there (it turns with
            // the way). A knife that has not moved yet is still in the hand.
            var head = _trails.Head(thrown.Id, alpha) ?? new TrailHead(thrown.Position, thrown.Direction, 0f, 1f);
            DrawKnife(_fromHand.Place(thrown, head, inHand(thrown.ThrowerId), eye));
        }

        foreach (var held in stuck)
        {
            // In stone where its mark is, not where Core has it; not at all once that has moved away (issue #1613).
            if (_places.PointOf(held) is { } point)
            {
                DrawKnife(ThrowingKnivesPose.Stuck(TrembleOverlays.Shift(held, point, offsetOf), held.Direction, held.Id));
            }
        }
    }

    private void DrawKnife(Matrix4x4 pose)
    {
        if (knife is null)
        {
            ShadedBox.Draw(Matrix4x4.CreateTranslation(0f, 0f, BoxSize.Z / 2f) * pose, BoxSize, Blade);
            return;
        }

        knife.Rig.Pose(_turn, pose, _frame);
        knife.DrawPart(0, _frame[0]);
    }
}
