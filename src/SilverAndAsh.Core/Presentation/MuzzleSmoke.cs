using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>One hard square of smoke in the world: its centre in world metres, its side in metres and its colour step.</summary>
public readonly record struct WorldSquare(Vector3 Centre, float Size, BlastShade Shade);

/// <summary>
/// The smoke of one shot, left standing where the shot was fired (issue #853): the squares of <see cref="MuzzleBlast.Puffs"/>
/// are set into the world once, at the muzzle, by the plane of the picture at the moment of the shot - <see cref="Along"/> the
/// barrel as it ran on the screen, <see cref="Across"/> it, <see cref="Up"/> straight up on the screen. After that nothing here
/// knows the shooter any more: whoever walks, jumps or turns afterwards, the smoke stays where it was left, and rises and
/// thins on its own as the probe shows. Time is the real time of the frames (<see cref="MuzzleBlastClock"/>), as for the flash.
/// </summary>
public sealed class MuzzleSmokeCloud
{
    private readonly MuzzleBlastClock _clock = new();

    internal MuzzleSmokeCloud(Vector3 origin, Vector3 along, Vector3 across, Vector3 up, bool consecrated, float scale)
    {
        Origin = origin;
        Scale = scale;
        Along = along;
        Across = across;
        Up = up;
        Consecrated = consecrated;
        _clock.Fire(consecrated);

        // A cloud is made while the frame of the shot is drawn, after that frame's time step: that frame is tick 0 here too,
        // so the smoke keeps step with the flash, which has counted it already.
        _clock.Step(0f);
    }

    /// <summary>The muzzle in the world at the shot, in metres.</summary>
    public Vector3 Origin { get; }

    /// <summary>How much of the picture's metres the cloud takes in the world (the weapon is drawn shrunk towards the eye, and the cloud with it, so that it stays in front of a wall the player stands at).</summary>
    public float Scale { get; }

    /// <summary>The barrel's direction as it ran on the screen at the shot, a unit vector in the world.</summary>
    public Vector3 Along { get; }

    /// <summary>A quarter turn to the left of <see cref="Along"/> in the plane of the picture of the shot.</summary>
    public Vector3 Across { get; }

    /// <summary>Straight up on the screen at the shot.</summary>
    public Vector3 Up { get; }

    /// <summary>Whether the shot was consecrated (the fresh smoke is pale and cold).</summary>
    public bool Consecrated { get; }

    /// <summary>Whether there is still smoke to show.</summary>
    public bool IsActive => _clock.IsActive;

    /// <summary>The tick of the smoke (0 is the shot's own tick); only meaningful while <see cref="IsActive"/>.</summary>
    public int Tick => _clock.Tick;

    /// <summary>Lets <paramref name="frameSeconds"/> pass.</summary>
    public void Step(float frameSeconds) => _clock.Step(frameSeconds);

    /// <summary>
    /// Fills <paramref name="squares"/> (at least <see cref="MuzzleBlast.PuffCount"/> long) with the smoke of this tick in the
    /// order they are painted, the later over the earlier, and returns how many there are (0 when it is gone).
    /// </summary>
    public int Squares(Span<WorldSquare> squares)
    {
        if (!_clock.IsActive)
        {
            return 0;
        }

        Span<BlastSquare> local = stackalloc BlastSquare[MuzzleBlast.PuffCount];
        var count = MuzzleBlast.Puffs(_clock.Tick, local);
        for (var index = 0; index < count; index++)
        {
            var square = local[index];
            var centre = Origin + (((Along * square.Along) + (Across * square.Side) + (Up * square.Rise)) * Scale);
            squares[index] = new WorldSquare(centre, square.Size * Scale, square.Shade);
        }

        return count;
    }
}

/// <summary>
/// All the clouds of smoke still standing in the world (issue #853). A pistol shot adds one, from the shot's own event: the
/// place of the eyes and the looking direction come from <see cref="ShotFired"/>, the muzzle's place in the view and the
/// barrel's direction on the screen from the view of the weapon. At most <see cref="MaxClouds"/> stand at once; a further
/// shot takes the place of the oldest. Pure calculation without drawing, no static state.
/// </summary>
public sealed class MuzzleSmoke
{
    /// <summary>The most clouds that stand at once (the pistol's cooldown lets about two overlap; each has at most ten squares).</summary>
    public const int MaxClouds = 6;

    private readonly List<MuzzleSmokeCloud> _clouds = [];

    /// <summary>The clouds still standing, the oldest first.</summary>
    public IReadOnlyList<MuzzleSmokeCloud> Clouds => _clouds;

    /// <summary>
    /// A shot: puts a cloud at its muzzle. <paramref name="muzzleInView"/> is the muzzle in the view's space (x right, y up,
    /// z forward, in metres, as the picture shows it), <paramref name="alongOnScreen"/> the barrel's direction on the screen
    /// (x right, y up, a unit vector). <paramref name="scale"/> shrinks the whole cloud towards the eyes (the weapon view's
    /// <c>ShrinkTowardsEye</c>), so that a cloud made with the player's nose at a wall still stands in front of it. Shots of
    /// weapons without a blast (<see cref="MuzzleBlast.Has"/>) leave none.
    /// </summary>
    public void Fire(ShotFired shot, Vector3 muzzleInView, Vector2 alongOnScreen, float scale = 1f)
    {
        ArgumentNullException.ThrowIfNull(shot);
        if (!MuzzleBlast.Has(shot.Weapon))
        {
            return;
        }

        var forward = Vector3.Normalize(shot.Direction);
        var right = Vector3.Cross(forward, Vector3.UnitY);
        right = right.LengthSquared() > 1e-8f ? Vector3.Normalize(right) : Vector3.UnitX;
        var up = Vector3.Cross(right, forward);

        var origin = shot.Origin + (((right * muzzleInView.X) + (up * muzzleInView.Y) + (forward * muzzleInView.Z)) * scale);
        var along = (right * alongOnScreen.X) + (up * alongOnScreen.Y);
        var across = (right * -alongOnScreen.Y) + (up * alongOnScreen.X);

        _clouds.Add(new MuzzleSmokeCloud(origin, along, across, up, shot.Consecrated, scale));
        if (_clouds.Count > MaxClouds)
        {
            _clouds.RemoveAt(0);
        }
    }

    /// <summary>Lets <paramref name="frameSeconds"/> pass; clouds that have thinned away are removed.</summary>
    public void Step(float frameSeconds)
    {
        foreach (var cloud in _clouds)
        {
            cloud.Step(frameSeconds);
        }

        _clouds.RemoveAll(cloud => !cloud.IsActive);
    }
}
