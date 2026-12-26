using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Issue #1530: what lies round Gorm's body as it is drawn - the last pose of his death on the model's triangles, moved
/// out of the stone as the view moves it. No piece of loot lies under it, and from eye height in front of it every piece
/// is seen.
/// </summary>
public class GormDeathLootTests
{
    // A vial and a pile are round: the square that fits into their circle.
    private const float Round = BodySizes.Pickup.Radius * 0.7f;

    // A piece of equipment and a pile of silver are drawn lying flat on the floor: no higher than this.
    private const float Flat = 0.2f;

    // One piece of loot: where it lies, how much of it is drawn and the floor it takes.
    private sealed record Piece(string Name, Vector3 Position, float HalfWidth, float Height, float Footprint);

    /// <summary>
    /// A player 3 m before the end of the body, looking over it: every piece is in sight. One exception: the rare second
    /// piece of equipment lies behind the first one, and from a step to his left the outstretched arm hides it.
    /// </summary>
    [Theory]
    [InlineData(0f)]
    [InlineData(-1f)]
    [InlineData(1f)]
    public void From_eye_height_three_metres_before_the_body_every_piece_is_seen(float toTheSide)
    {
        var level = Open();
        var (at, facing) = (new Vector3(20f, 0f, 20f), Vector3.UnitZ);
        var body = GormDeadBody.Triangles(level, at, facing);
        var eye = at + new Vector3(toTheSide, BodySizes.Player.EyeHeight, GormCorpse.Length + 3f);

        foreach (var piece in Pieces(level, null, at, facing).Where(piece => toTheSide <= 0f || piece.Name != "second piece"))
        {
            var seen = Seen(body, eye, piece);
            Assert.True(seen >= 0.5f, $"Of the {piece.Name} at {piece.Position - at} only {seen:P0} are seen.");
        }
    }

    /// <summary>
    /// The same while he falls: from the tick by which he has slid out of the stone, no corner of the model is in a wall
    /// or in a column, wherever he has room to stand and whichever way he faces.
    /// </summary>
    [Fact]
    public void From_the_tick_he_has_slid_no_corner_of_the_falling_body_is_in_the_stone()
    {
        var level = Hall();
        var frames = new Matrix4x4[GormPose.BodyPartCount];
        var (cases, worst, where) = (0, 0f, "");
        for (var x = 3f; x <= 17f; x += 1.75f)
        {
            for (var z = 3f; z <= 17f; z += 1.75f)
            {
                var at = new Vector3(x, 0f, z);
                if (Vector2.Distance(new(x, z), new(7f, 7f)) < BodySizes.Gorm.Radius + Column.Radius)
                {
                    continue;
                }

                for (var step = 0; step < 8; step++)
                {
                    var turn = step * MathF.Tau / 8f;
                    var facing = new Vector3(MathF.Sin(turn), 0f, MathF.Cos(turn));
                    var place = Matrix4x4.CreateRotationY(turn)
                        * Matrix4x4.CreateTranslation(at + GormCorpse.Slide(level, null, at, facing));
                    for (var tick = GormDeath.SlideTicks; tick <= GormDeath.LastTick; tick += 3)
                    {
                        cases++;
                        GormDeath.Frames(tick, frames);
                        var deep = Enumerable.Range(0, GormPose.BodyPartCount)
                            .SelectMany(part => GormDeathBody.Points[part].Select(corner => Vector3.Transform(corner, frames[part] * place)))
                            .Max(corner => Depth(level, corner));
                        if (deep > worst)
                        {
                            (worst, where) = (deep, $"({x}|{z}) facing {step * 45}° in tick {tick}");
                        }
                    }
                }
            }
        }

        Assert.True(cases > 9000, $"Only {cases} cases - the test would prove nothing.");
        Assert.True(worst <= 0.02f, $"{worst:0.00} m in the stone at {where}.");
    }

    /// <summary>
    /// Wherever in a hall he dies and whichever way he faces - before walls, in corners, at columns: no part of the body
    /// as drawn lies over a piece, and nothing of it is in a wall.
    /// </summary>
    [Fact]
    public void Wherever_he_dies_the_body_as_drawn_lies_over_no_piece_and_in_no_wall()
    {
        var level = Hall();
        var wrong = new List<string>();
        var cases = 0;
        for (var x = 3f; x <= 17f; x += 1.75f)
        {
            for (var z = 3f; z <= 17f; z += 1.75f)
            {
                var at = new Vector3(x, 0f, z);
                if (Vector2.Distance(new(x, z), new(7f, 7f)) < BodySizes.Gorm.Radius + Column.Radius)
                {
                    continue;
                }

                for (var step = 0; step < 8; step++)
                {
                    cases++;
                    var turn = step * MathF.Tau / 8f;
                    var facing = new Vector3(MathF.Sin(turn), 0f, MathF.Cos(turn));
                    var body = GormDeadBody.Triangles(level, at, facing);
                    var stone = body.Count(corner => level.CellAt(corner).IsSolid);
                    if (stone > 0)
                    {
                        wrong.Add($"({x}|{z}) facing {step * 45}°: {stone} corners in the wall");
                    }

                    foreach (var piece in Pieces(level, null, at, facing))
                    {
                        if (GormDeadBody.LiesOver(body, piece.Position, piece.Footprint))
                        {
                            wrong.Add($"({x}|{z}) facing {step * 45}°: the body lies over the {piece.Name}");
                        }
                    }
                }
            }
        }

        Assert.True(cases > 400, $"Only {cases} cases - the test would prove nothing.");
        Assert.True(wrong.Count == 0, $"{wrong.Count} of {cases}:\n{string.Join('\n', wrong.Take(20))}");
    }

    // A boss hall of eight by eight cells with a column off its middle.
    private static Level Hall() => LevelParser.Parse(
        "##########\n#P.......#\n" + string.Concat(Enumerable.Repeat("#........#\n", 7)) + "##########")
        .WithColumns([new Column(7f, 7f)]);

    private static Level Open() =>
        LevelParser.Parse("P" + new string('.', 19) + string.Concat(Enumerable.Repeat('\n' + new string('.', 20), 19)));

    private static Piece[] Pieces(Level level, IReadOnlySet<(int X, int Z)>? cells, Vector3 at, Vector3 facing)
    {
        var places = BossLootPlacement.Places(level, cells, at, facing, Balance.Default.Gorm.VialDistance);
        return
        [
            new("piece", places.Equipment, EquipmentDrop.BoxRadius, Flat, EquipmentDrop.BoxRadius),
            new("vial", places.Vial, BodySizes.Pickup.Radius, BodySizes.Pickup.Height, Round),
            new("silver", places.Silver, BodySizes.Pickup.Radius, Flat, Round),
            new("second piece", places.SecondEquipment, EquipmentDrop.BoxRadius, Flat, EquipmentDrop.BoxRadius),
        ];
    }

    // How deep a point is in a wall or a column, in metres; 0 when it is free.
    private static float Depth(Level level, Vector3 point)
    {
        var flat = new Vector2(point.X, point.Z);
        var column = level.Columns.Select(each => Column.Radius - Vector2.Distance(flat, each.Centre)).Append(0f).Max();
        var (x, z) = Level.ToGrid(point.X, point.Z);
        if (!level[x, z].IsSolid)
        {
            return MathF.Max(0f, column);
        }

        var deep = float.MaxValue;
        deep = !level[x - 1, z].IsSolid ? MathF.Min(deep, point.X - (x * Level.CellSize)) : deep;
        deep = !level[x + 1, z].IsSolid ? MathF.Min(deep, ((x + 1) * Level.CellSize) - point.X) : deep;
        deep = !level[x, z - 1].IsSolid ? MathF.Min(deep, point.Z - (z * Level.CellSize)) : deep;
        deep = !level[x, z + 1].IsSolid ? MathF.Min(deep, ((z + 1) * Level.CellSize) - point.Z) : deep;
        return MathF.Max(column, deep == float.MaxValue ? Level.CellSize / 2f : deep);
    }

    // The share of points of the piece's box a straight look from the eye reaches: its middle and half way to its sides,
    // at three heights.
    private static float Seen(Vector3[] body, Vector3 eye, Piece piece)
    {
        var (free, all) = (0, 0);
        foreach (var height in new[] { 0.3f, 0.6f, 0.9f })
        {
            foreach (var (dx, dz) in new[] { (0f, 0f), (-0.5f, 0f), (0.5f, 0f), (0f, -0.5f), (0f, 0.5f) })
            {
                var target = piece.Position + new Vector3(dx * piece.HalfWidth, height * piece.Height, dz * piece.HalfWidth);
                all++;
                free += Blocked(body, eye, target) ? 0 : 1;
            }
        }

        return (float)free / all;
    }

    // Moeller-Trumbore: true if a triangle of the body lies between the eye and the target.
    private static bool Blocked(Vector3[] body, Vector3 eye, Vector3 target)
    {
        var ray = target - eye;
        for (var i = 0; i + 2 < body.Length; i += 3)
        {
            var (a, b) = (body[i + 1] - body[i], body[i + 2] - body[i]);
            var p = Vector3.Cross(ray, b);
            var det = Vector3.Dot(a, p);
            if (MathF.Abs(det) < 1e-9f)
            {
                continue;
            }

            var from = eye - body[i];
            var u = Vector3.Dot(from, p) / det;
            var q = Vector3.Cross(from, a);
            var v = Vector3.Dot(ray, q) / det;
            var t = Vector3.Dot(b, q) / det;
            if (u >= 0f && v >= 0f && u + v <= 1f && t is > 0f and < 1f)
            {
                return true;
            }
        }

        return false;
    }
}
