using System.Numerics;
using Raylib_cs;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// Marks of the stake and the throwing knife on walls, floor and ceiling (a bullet's strike is BulletStrikeView's, issue #858):
/// a short bright spark, then a dark mark that disappears after a while. The
/// stake crossbow's shot (issue #793) leaves a mark of its own: a bigger crack and the stake's end sticking out of the stone,
/// which stays longer.
/// Pure presentation - Core only reports where the shot hit (<see cref="BulletImpact"/>); at a door the mark goes onto
/// what is drawn there (<see cref="DoorMarks"/>, issue #1569).
/// </summary>
internal sealed class ImpactMarks
{
    private const float SparkSeconds = 0.08f;
    private const float LifeSeconds = 6f;
    private const int MaxMarks = 40;
    private const float Size = 0.12f;
    private const float Thickness = 0.01f;
    private const float StakeLifeSeconds = 20f;
    private const float StakeCrackSize = 0.2f;
    private const float StakeStubWidth = 0.03f;
    private const float StakeStubLength = 0.09f;
    private const float KnifeNickSize = 0.03f;
    private const float SmallestMark = 0.04f;

    // Steps of the palette (EffectColours, issue #609).
    private static readonly Color Spark = PaletteColour.Opaque(EffectColours.ImpactSpark);
    private static readonly Color Mark = PaletteColour.Opaque(EffectColours.ImpactMark);
    private static readonly Color StakeStub = PaletteColour.Opaque(EffectColours.StakeStub);

    private readonly List<(WeaponKind Weapon, MarkPlace Place, float Size, float Age)> _marks = [];

    /// <summary>A shot of <paramref name="weapon"/> ended at <paramref name="place"/>.</summary>
    public void Put(WeaponKind weapon, MarkPlace place)
    {
        // A bullet's strike is drawn by BulletStrikeView (issue #858); only the stake and the knife keep their mark here.
        if (!BulletStrikes.Makes(weapon))
        {
            if (_marks.Count == MaxMarks)
            {
                _marks.RemoveAt(0);   // the oldest one goes
            }

            _marks.Add((weapon, place, SizeOn(place, SizeOf(weapon)), 0f));
        }
    }

    public void Update(float frameSeconds)
    {
        for (var i = _marks.Count - 1; i >= 0; i--)
        {
            var age = _marks[i].Age + frameSeconds;
            if (age > LifeOf(_marks[i].Weapon) || !_marks[i].Place.IsStillThere)
            {
                _marks.RemoveAt(i);
            }
            else
            {
                _marks[i] = _marks[i] with { Age = age };
            }
        }
    }

    private static float LifeOf(WeaponKind weapon) => weapon == WeaponKind.StakeCrossbow ? StakeLifeSeconds : LifeSeconds;

    // A throwing knife (issue #821) leaves only a nick: the knife itself sticks there and must not vanish in a bullet's mark.
    private static float SizeOf(WeaponKind weapon) => weapon switch
    {
        WeaponKind.StakeCrossbow => StakeCrackSize,
        WeaponKind.ThrowingKnives => KnifeNickSize,
        _ => Size,
    };

    // Near an edge of the drawn stone the mark gets smaller until its corners lie on it (issue #1569).
    private static float SizeOn(MarkPlace place, float size)
    {
        var (across, up) = AxesOn(place.Normal);
        while (size > SmallestMark)
        {
            var half = size / 2f;
            if (place.Supports(place.Point + ((across + up) * half)) && place.Supports(place.Point - ((across + up) * half))
                && place.Supports(place.Point + ((across - up) * half)) && place.Supports(place.Point - ((across - up) * half)))
            {
                break;
            }

            size /= 2f;
        }

        return size;
    }

    /// <summary>Draws all marks. Call between BeginMode3D and EndMode3D.</summary>
    public void Draw()
    {
        foreach (var (weapon, place, across, age) in _marks)
        {
            // A thin square lying flat on the surface, lifted a few millimetres so it is not swallowed by it.
            var normal = place.Normal;
            var isStake = weapon == WeaponKind.StakeCrossbow;
            var centre = place.Point + normal * (Thickness / 2f + 0.003f);
            ShadedBox.Draw(TurnedTo(normal, centre), new Vector3(across, across, Thickness), age < SparkSeconds ? Spark : Mark);
            if (isStake)
            {
                // The stake's end, a short square beam standing out of the surface.
                var stub = place.Point + normal * (StakeStubLength / 2f);
                ShadedBox.Draw(TurnedTo(normal, stub), new Vector3(StakeStubWidth, StakeStubWidth, StakeStubLength), StakeStub);
            }
        }
    }

    // The two axes on a surface facing `normal`, slanted drawn stone included (issue #1569).
    private static (Vector3 Across, Vector3 Up) AxesOn(Vector3 normal)
    {
        var up = MathF.Abs(normal.Y) > 0.9f ? Vector3.UnitZ : Vector3.UnitY;
        up = Vector3.Normalize(up - (normal * Vector3.Dot(up, normal)));
        return (Vector3.Cross(up, normal), up);
    }

    // A box at `centre` whose third side looks along `normal`: it lies on the surface however that is turned.
    private static Matrix4x4 TurnedTo(Vector3 normal, Vector3 centre)
    {
        var (across, up) = AxesOn(normal);
        return new Matrix4x4(
            across.X, across.Y, across.Z, 0f,
            up.X, up.Y, up.Z, 0f,
            normal.X, normal.Y, normal.Z, 0f,
            centre.X, centre.Y, centre.Z, 1f);
    }
}
