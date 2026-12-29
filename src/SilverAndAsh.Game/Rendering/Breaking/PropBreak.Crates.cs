using System.Numerics;

namespace SilverAndAsh.Game.Rendering.Breaking;

// The crates of the stack, each breaking on its own.
internal sealed partial class PropBreak
{
    private const string Big = "crate_1";
    private const string Side = "crate_2";
    private const string Top = "crate_3";

    // Ticks until the walls of the big crate are down, and until the side crate gives up.
    private const int Crush = 9;
    private const int Gives = 5;

    private void BuildBigCrate(Vector3 direction, bool melee)
    {
        var pool = _intact["crate_1"].Components();
        var index = 500;
        foreach (var part in _broken["crate_1"].Components())
        {
            var was = part.Triangles == 12
                ? pool.Where(c => c.Corners.Count == part.Corners.Count).MinBy(c => Mismatch(c, part))
                : null;
            if (was is not null && Mismatch(was, part) < 0.06f)
            {
                pool.Remove(was);
                _blends.Add(new Blend(was, part, Delay: 0, Ticks: Crush));
            }
            else if (part.Centre.Y > 0.4f && Extent(part).Z > 0.1f)
            {
                // A board of the lid, breaking in.
                AddAligned(part, new Vector3(-0.42f, 0.69f, part.Centre.Z), Vector3.UnitX, Vector3.UnitY, delay: Crush - 2, ticks: 9,
                    arc: 0f, turns: 0, seed: index++, bulge: 0f);
            }
            else
            {
                // The boards left of the front wall stand where the wall stood.
                _still.Add(new Still(part));
            }
        }

        // What the broken model has no place for: the front wall above the stumps of its boards, the rest of the lid.
        foreach (var gone in pool)
        {
            var thin = Extent(gone);
            if (thin.Z < 0.05f && thin.X > 0.5f)
            {
                for (var i = 0; i < 3; i++)
                {
                    var from = -0.67f + (0.207f * i);
                    var strip = gone.Clip(p => p.X - from).Clip(p => from + 0.207f - p.X).Clip(p => p.Y - (i == 1 ? 0.18f : 0.36f));
                    Scatter(strip, direction, melee, index++, speed: 2.1f, lift: 0.9f, spin: 9f, bounce: 0.2f, vanish: 36, spread: 10);
                }
            }
            else
            {
                for (var i = 0; i < 2; i++)
                {
                    var side = i == 0 ? 1f : -1f;
                    Scatter(gone.Clip(p => side * (p.Z - (p.X * 0.3f) - 0.1f)), direction, melee, index++, speed: 0.9f, lift: 1.4f, spin: 8f,
                        bounce: 0.2f, vanish: 32, spread: 8, delay: Crush - 3);
                }
            }
        }

        Splinters(direction, melee, count: 14, new Vector3(-0.36f, 0.35f, 0.34f), first: 520);
        Dust(direction, 10, new Vector3(-0.36f, 0.08f, 0.36f), Wood, 0.038f, first: 540);
    }

    private void BuildSideCrate(Vector3 direction, bool melee)
    {
        var whole = _intact["crate_2"];
        var centre = whole.Centre;
        var sway = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -0.09f);
        _movers.Add(new Mover([whole], Quaternion.Identity, centre, sway, centre + new Vector3(0.025f, -0.02f, 0f), centre,
            Delay: 0, Ticks: Gives, Until: Gives, Hidden: false));

        var parts = _broken["crate_2"].Components();
        var wall = parts.Where(p => p.Triangles is 20 or 12 && p.Centre.Z < 0f).ToList();
        var bounds = Bounds(wall);
        var middle = (bounds.Min + bounds.Max) / 2f;

        // The back wall survives as one piece; before the collapse it stood square at the back.
        var turned = Quaternion.CreateFromAxisAngle(Vector3.UnitY, -0.5f);
        _movers.Add(new Mover(wall, turned, new Vector3(0.34f, middle.Y + 0.05f, -0.21f), Quaternion.Identity, middle, middle,
            Delay: Gives, Ticks: 13, Until: int.MaxValue, Hidden: true));

        var i = 0;
        foreach (var part in parts.Where(p => !wall.Contains(p)))
        {
            var from = part.Triangles switch
            {
                48 => new Vector3(0.34f, 0.57f, 0.03f),                     // the rope off the lid
                28 when part.Centre.Z < 0.05f => new Vector3(0.59f, 0.3f, 0.06f),
                28 => new Vector3(0.34f, 0.3f, 0.29f),
                _ => new Vector3(0.55f, 0.28f, 0.29f),
            };
            Add(part, from, Quaternion.Identity, delay: Gives + (i % 3), ticks: 12 + (i * 2), arc: 0.08f, turns: 0, seed: 580 + i, bulge: 0f,
                hidden: true);
            i++;
        }

        var index = 700;
        foreach (var piece in whole.Components())
        {
            var size = Extent(piece);
            if (MathF.Max(size.X, MathF.Max(size.Y, size.Z)) < 0.3f || index % 3 == 2)
            {
                index++;
                continue;
            }

            var radial = Vector3.Normalize((piece.Centre - centre) with { Y = 0f } + new Vector3(0.001f, 0f, 0f));
            var velocity = (radial * Between(index, 1, 0.3f, 1.2f)) + (direction * Between(index, 2, 0.3f, 1.2f))
                + new Vector3(0f, Between(index, 3, 0f, 1.1f), 0f);
            AddFly(piece, velocity, spin: 6f, bounce: 0.2f, vanish: 20, seed: index++, delay: Gives, hidden: true);
        }

        Splinters(direction, melee, count: 14, new Vector3(0.34f, 0.32f, 0.2f), first: 730, delay: Gives);
        Dust(direction, 14, new Vector3(0.34f, 0.1f, 0.2f), Wood, 0.045f, delay: Gives + 3, first: 760);
    }

    private void BuildCrate(Vector3 direction, bool melee)
    {
        switch (_crate)
        {
            case Big:
                BuildBigCrate(direction, melee);
                break;
            case Side:
                BuildSideCrate(direction, melee);
                break;
            default:
                BuildTopCrate(direction, melee);
                break;
        }
    }

    // The top crate bursts into its boards, wherever it stands. On the floor some of them stay lying as its rubble
    // (the accepted broken model keeps only two boards of this crate, placed for a stack that fell as one).
    private void BuildTopCrate(Vector3 direction, bool melee)
    {
        var whole = _intact[Top];
        var centre = whole.Centre;
        var onFloor = _foot.Y < 0.1f;
        var index = 620;
        var stays = 0;
        foreach (var piece in whole.Components())
        {
            var size = Extent(piece);
            var longest = MathF.Max(size.X, MathF.Max(size.Y, size.Z));
            if (longest < 0.2f || index % 3 == 2)
            {
                index++;
                continue;
            }

            var radial = Vector3.Normalize((piece.Centre - centre) with { Y = 0f } + new Vector3(0.001f, 0f, 0f));
            var keep = onFloor && stays < 6 && index % 3 == 0;
            var velocity = (radial * Between(index, 1, 0.5f, keep ? 1.1f : 2.0f)) + (direction * Between(index, 2, 0.4f, keep ? 0.9f : 1.6f))
                + new Vector3(0f, Between(index, 3, 0.4f, 1.9f), 0f);
            AddFly(piece, velocity, spin: 8f, bounce: 0.2f, vanish: keep ? 100000 : 22, seed: index++, pop: radial * 0.05f);
            stays += keep ? 1 : 0;
        }

        Planks(centre);
        Splinters(direction, melee, count: 16, centre + new Vector3(0f, 0f, 0.2f), first: 660);
        Dust(direction, 10, centre + new Vector3(0f, -0.12f, 0.2f), Wood, 0.04f, first: 690);
        Away(direction, melee, centre, first: 710);
    }

    // The two boards the accepted rubble keeps of the top crate: flung out of it, they lie on what carried it, else on
    // the floor beside it.
    private void Planks(Vector3 from)
    {
        var i = 0;
        foreach (var plank in _broken[Top].Components())
        {
            var centre = plank.Centre;
            var thin = plank.Axes().Thin;
            thin = thin.Y < 0f ? -thin : thin;
            var cross = Vector3.Cross(thin, Vector3.UnitY);
            var flat = cross.LengthSquared() < 1e-8f
                ? Quaternion.Identity
                : Quaternion.CreateFromAxisAngle(Vector3.Normalize(cross), MathF.Acos(Math.Clamp(thin.Y, -1f, 1f)));
            var relative = plank.Relative(centre).Transformed(Matrix4x4.CreateFromQuaternion(flat));
            var half = -Lowest(relative, Quaternion.Identity, Vector3.One);
            var rest = _foot.Y > 0.1f
                ? centre with { Y = _foot.Y + half }
                : new Vector3(_foot.X + (i == 0 ? 0.3f : -0.28f), half, _foot.Z + (i == 0 ? 0.24f : 0.12f));
            var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, i == 0 ? 2.4f : -1.9f);
            _morphs.Add(new Morph(relative, rest, from, turn, Delay: i, Ticks: 16, Arc: 0.3f, Vector3.UnitY, Turns: 0, Squash: false, Vector3.Zero));
            i++;
        }
    }
}
