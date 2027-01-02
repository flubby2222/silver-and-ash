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
/// <para>
/// A knife in an enemy sits in the figure as it is drawn (<see cref="Figures"/>, issue #1875), not on the round body of
/// the rules, and goes with the limb it hit; on its last metres it bends there.
/// </para>
/// </summary>
internal sealed class ThrownKnifeView
{
    private static readonly Color Blade = new(206, 210, 222, 255);
    private static readonly Vector3 BoxSize = new(0.004f, 0.02f, ThrowingKnivesPose.BladeLength * ThrowingKnivesPose.FileScale);

    private readonly Matrix4x4[] _turn = [Matrix4x4.Identity];
    private readonly Matrix4x4[] _frame = new Matrix4x4[1];
    private readonly FlightTrails _trails = new(FlightTrail.Knife, FlightTrail.OfKnife);
    private readonly StuckKnifePlaces _places = new();
    private readonly StuckKnifeSeats _seats;
    private readonly KnifeArrivals _arrivals = new();
    private readonly KnivesFromHand _fromHand = new();
    private readonly TexturedModel? _knife;

    public ThrownKnifeView(TexturedModel? knife)
    {
        _knife = knife;
        _seats = new StuckKnifeSeats(Figures);
    }

    /// <summary>The figures knives can stick in: their views show here where they have drawn them, in every picture before <see cref="Draw"/>.</summary>
    public DrawnFigures Figures { get; } = new();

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
        _trails.Step(world.FlyingKnives, world.Level, world.Targets, Figures);
        _places.Keep(world.StuckKnives);
        _seats.Keep(world.StuckKnives);
        _arrivals.Tick(world.FlyingKnives, world.StuckKnives);
        _fromHand.Keep(world.FlyingKnives);
    }

    /// <summary>Draws the trails of the knives. Call between BeginFigures and EndFigures, after everything solid.</summary>
    public void DrawTrails(LevelShader shader, float alpha) => FlightTrailView.Draw(shader, _trails, alpha);

    /// <summary>Draws every knife. <paramref name="alpha"/> blends between the last two ticks. Call between BeginFigures and EndFigures,
    /// after the figures: a knife in one of them sits in what was drawn (<see cref="Figures"/>); in an enemy without a model it stays
    /// on its round body and moves with its tremble (<paramref name="offsetOf"/>, issue #1529). A knife just
    /// thrown begins in the hand: <paramref name="inHand"/> gives the knife there for a player
    /// (<see cref="IWeaponView.KnifeInHand"/>), <paramref name="eye"/> is the camera's position.</summary>
    public void Draw(IReadOnlyList<ThrownKnife> flying, IReadOnlyList<StuckKnife> stuck, float alpha, Func<int, Vector3> offsetOf, Func<int, Matrix4x4?> inHand, Vector3 eye)
    {
        foreach (var thrown in flying)
        {
            // Between two ticks: the point on its way where it is drawn, and the range it had left there (it turns with
            // the way). A knife that has not moved yet is still in the hand.
            var head = _trails.Head(thrown.Id, alpha) ?? new TrailHead(thrown.Position, thrown.Direction, 0f, 1f);
            var pose = _fromHand.Place(thrown, head, inHand(thrown.ThrowerId), eye);
            _arrivals.Flying(thrown.Id, pose, alpha);
            DrawKnife(pose);
        }

        foreach (var held in stuck)
        {
            if (_seats.Of(held, _trails.HitOf(held.Id, held.Direction)) is { } seated)
            {
                _trails.EndAt(held.Id, seated.Point);
                DrawKnife(_arrivals.Stuck(held.Id, seated.Pose, alpha));
                continue;
            }

            // In stone where its mark is, not where Core has it; not at all once that has moved away (issue #1613).
            if (_places.PointOf(held) is { } point)
            {
                DrawKnife(ThrowingKnivesPose.Stuck(TrembleOverlays.Shift(held, point, offsetOf), held.Direction, held.Id));
            }
        }

        _trails.Shown();
        Figures.Finish();
    }

    private void DrawKnife(Matrix4x4 pose)
    {
        if (_knife is null)
        {
            ShadedBox.Draw(Matrix4x4.CreateTranslation(0f, 0f, BoxSize.Z / 2f) * pose, BoxSize, Blade);
            return;
        }

        _knife.Rig.Pose(_turn, pose, _frame);
        _knife.DrawPart(0, _frame[0]);
    }
}
