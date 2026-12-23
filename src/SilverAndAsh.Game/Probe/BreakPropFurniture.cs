using System.Numerics;
using Raylib_cs;
using SilverAndAsh.Game.Rendering;

namespace SilverAndAsh.Game.Probe;

/// <summary>
/// PROBE ONLY (issue #1457): bucket, table, chair and crate stack. Each gives way the way it is built. As with the first
/// three props the pieces that stay are the accepted broken model, and at rest they are drawn exactly as it is.
/// </summary>
internal sealed partial class BreakPropView
{
    private readonly List<Mover> _movers = [];
    private readonly List<Blend> _blends = [];

    // Bucket: the upper hoop jumps off and the front staves fan out; what stood higher than the rest is flung off.
    private void BuildBucket(Vector3 direction, bool melee)
    {
        var staves = _broken!["staves"].Components();
        var shell = staves[0];
        _still.Add(new Still(shell));
        _still.Add(new Still(staves.Single(s => s.Triangles == 36)));

        var narrow = staves.Where(s => s.Triangles == 76).ToList();
        var stub = narrow.Single(s => s.Centre.Y < 0.035f);
        _still.Add(new Still(stub));

        var loose = narrow.Where(s => s != stub).OrderBy(s => s.Centre.X).ToList();
        for (var i = 0; i < loose.Count; i++)
        {
            var angle = (i - 1) * 40f;
            AddAligned(loose[i], (Radial(angle) * 0.16f) + new Vector3(0f, 0.27f, 0f), Vector3.UnitY, Radial(angle),
                delay: i == 1 ? 0 : 2, ticks: 16 + (i * 3), arc: 0.1f, turns: 0, seed: 100 + i, bulge: 0.05f);
        }

        // Hoops are the main signal: they stay bright while they move.
        var hoops = _broken["hoops"].Components().OrderBy(h => h.Centre.Y).ToList();
        var whole = _intact!["hoops"].Components().OrderBy(h => h.Centre.Y).ToList();
        AddAligned(hoops[0], whole[1].Centre, null, Vector3.UnitY, delay: 0, ticks: 32, arc: 0.34f, turns: 1, seed: 104, bulge: 0f, glint: true);
        AddAligned(hoops[1], whole[0].Centre, null, Vector3.UnitY, delay: 0, ticks: 9, arc: 0.02f, turns: 0, seed: 105, bulge: 0f, glint: true);

        var handle = _broken["handle"].Components();
        var oldHandle = _intact["handle"].Components();
        var knots = oldHandle.Where(h => h.Triangles == 10).OrderBy(h => h.Centre.X).ToList();
        Add(handle.Single(h => h.Triangles == 66), oldHandle.Single(h => h.Triangles == 66).Centre, Quaternion.Identity,
            delay: 2, ticks: 18, arc: 0.1f, turns: 0, seed: 106, bulge: 0f);
        foreach (var knot in handle.Where(h => h.Triangles == 10))
        {
            var left = knot.Centre.X < 0f;
            AddRigid(knot, knots[left ? 0 : 1], delay: left ? 2 : 0, ticks: left ? 14 : 24, arc: left ? 0f : 0.2f, turns: left ? 0 : 1,
                seed: 107, bulge: 0f);
        }

        var index = 110;
        foreach (var stave in _intact["staves"].Components().Where(s => s.Triangles != 36))
        {
            var rest = RestHeight(shell, AngleOf(stave.Centre), 16f);
            var front = rest < 0.06f;

            // In front the upper ends lie on the floor as the loose staves; only the feet break away.
            var cut = stave.Clip(p => p.Y - MathF.Max(0.03f, rest - 0.02f));
            var parts = front
                ? new[] { cut.Clip(p => 0.19f - p.Y) }
                : [cut.Clip(p => 0.26f + (p.X * 0.3f) - p.Y), cut.Clip(p => p.Y - 0.26f - (p.X * 0.3f))];
            foreach (var part in parts.Where(part => part.Triangles > 0))
            {
                Scatter(part, direction, melee, index++, speed: 2.1f, lift: 1.9f, spin: 12f, bounce: 0.25f, vanish: 30, spread: 12);
            }
        }

        Splinters(direction, melee, count: melee ? 12 : 14, new Vector3(0f, 0.25f, 0.16f), first: 200);
        Dust(direction, 8, new Vector3(0f, 0.18f, 0.15f), Wood, 0.028f);
        Away(direction, melee, new Vector3(0f, 0.3f, 0f), first: 220);
    }

    // Table: the top breaks in the middle and sags, one trestle topples, the other's legs snap, the clutter slides off.
    private void BuildTable(Vector3 direction, bool melee)
    {
        // The top, board by board: the left halves swing down into the V, the right ones drop.
        var halves = _broken!["top"].Components();
        foreach (var left in new[] { true, false })
        {
            var row = halves.Where(h => (h.Centre.X < 0f) == left).OrderBy(h => h.Centre.Z).ToList();
            for (var i = 0; i < row.Count; i++)
            {
                var from = new Vector3(left ? -0.37f : 0.37f, 0.756f, -0.2925f + (0.195f * i));
                AddAligned(row[i], from, Vector3.UnitX, Vector3.UnitY, delay: left ? 3 - i : 5 + (3 - i), ticks: left ? 18 : 16,
                    arc: left ? 0f : 0.07f, turns: 0, seed: 300 + i + (left ? 0 : 4), bulge: 0f);
            }
        }

        var frame = _broken["frame"].Components();
        var old = _intact!["frame"].Components();

        var beam = frame.Single(f => f.Centre.X > -0.2f && f.Centre.X < 0.2f && Extent(f).Y > 0.4f);
        var wedge = frame.Single(f => Extent(f).Y < 0.05f);
        var leftSide = frame.Where(f => f.Centre.X < -0.45f).ToList();
        var fallen = frame.Where(f => f != beam && f != wedge && !leftSide.Contains(f)).ToList();

        // The right trestle topples as one piece: the turn is read off its cross bar, which is the same box on both.
        var barNow = fallen.Single(f => MathF.Abs(f.Centre.X - 0.46f) < 0.08f);
        var barWas = old.Single(f => f.Centre.X is > 0.5f and < 0.6f && MathF.Abs(f.Centre.Y - 0.24f) < 0.02f);
        _movers.Add(Mover.ToRest(fallen, TurnFrom(barNow, barWas), barNow.Centre, barWas.Centre, delay: 3, ticks: 22));

        // The left one stays: foot and bar never move, the legs are snapped, its head beam drops onto the stumps.
        foreach (var part in leftSide)
        {
            if (part.Centre.Y > 0.38f && Extent(part).Z > 0.6f)
            {
                AddRigid(part, old.Single(f => f.Centre.X < -0.5f && f.Centre.Y > 0.65f), delay: 6, ticks: 14, arc: 0f, turns: 0, seed: 310, bulge: 0f);
            }
            else
            {
                _still.Add(new Still(part));
            }
        }

        var index = 320;
        foreach (var leg in old.Where(f => f.Centre.X < -0.5f && Extent(f).Y > 0.5f))
        {
            var top = 0.064f + (leg.Centre.Z < 0f ? 0.43f : 0.27f) - 0.04f;
            var split = top + ((0.67f - top) * 0.5f);
            foreach (var part in new[] { leg.Clip(p => p.Y - top).Clip(p => split - p.Y), leg.Clip(p => p.Y - split) })
            {
                Scatter(part, direction, melee, index++, speed: 1.9f, lift: 1.1f, spin: 9f, bounce: 0.25f, vanish: 34, spread: 10);
            }
        }

        var looseKey = old.Single(f => f.Centre.X < -0.6f && Extent(f).X < 0.06f);
        Scatter(looseKey, direction, melee, index++, speed: 2.2f, lift: 1.4f, spin: 12f, bounce: 0.3f, vanish: 30, spread: 8);

        AddRigid(beam, old.Single(f => Extent(f).X > 1.2f), delay: 1, ticks: 20, arc: 0f, turns: 0, seed: 311, bulge: 0f);
        AddRigid(wedge, old.Single(f => f.Centre.X > 0.6f && Extent(f).X < 0.06f), delay: 2, ticks: 24, arc: 0.3f, turns: 1, seed: 312, bulge: 0f);

        BuildClutter(direction, melee);

        Splinters(direction, melee, count: 20, new Vector3(0.05f, 0.74f, 0.2f), first: 330);
        Dust(direction, 16, new Vector3(0.1f, 0.1f, 0.2f), Wood, 0.04f, delay: 17, first: 360);
        Away(direction, melee, new Vector3(0f, 0.75f, 0f), first: 390);
    }

    // What stood on the table: each thing goes from its place up there to where the broken model has it.
    private void BuildClutter(Vector3 direction, bool melee)
    {
        var pool = _intact!["clutter"].Components();
        var jug = pool.Single(c => c.Triangles == 112);
        pool.Remove(jug);

        var i = 0;
        foreach (var thing in _broken!["clutter"].Components().OrderByDescending(c => c.Triangles))
        {
            var was = pool.Where(c => c.Corners.Count == thing.Corners.Count)
                .OrderBy(c => Vector3.DistanceSquared(c.Centre, thing.Centre)).FirstOrDefault();
            var seed = 340 + i;
            var delay = 2 + (i % 5 * 2);
            if (was is not null && thing.Triangles != 44)
            {
                pool.Remove(was);
                AddRigid(thing, was, delay, ticks: 22, arc: 0.12f, turns: i % 3 == 0 ? 1 : 0, seed, bulge: 0f);
            }
            else
            {
                // Bottom, disc and shards of the jug start where the whole jug stood.
                Add(thing, jug.Centre + new Vector3(0f, (i % 3 - 1) * 0.05f, 0f), Quaternion.Identity, delay: 3, ticks: 20, arc: 0.16f,
                    turns: thing.Triangles == 44 ? 1 : 0, seed, bulge: 0f);
            }

            i++;
        }

        var index = 370;
        foreach (var gone in pool)
        {
            Scatter(gone, direction, melee, index++, speed: 1.6f, lift: 1.5f, spin: 10f, bounce: 0.2f, vanish: 26, spread: 8);
        }
    }

    // Chair: the legs snap, seat and back stay one piece and drop forward onto the stumps.
    private void BuildChair(Vector3 direction, bool melee)
    {
        var legs = _broken!["legs"].Components();
        var seat = _broken["seat"].Components();
        var back = _broken["back"].Components();
        var oldLegs = _intact!["legs"].Components();
        var oldSeat = _intact["seat"].Components();
        var oldBack = _intact["back"].Components();

        var lying = legs.Where(l => l.Triangles == 20 && Extent(l).Y < 0.1f).ToList();
        var front = seat.Single(s => s.Triangles == 36);
        var knobOff = back.Where(b => b.Triangles == 16).MinBy(b => b.Centre.Y)!;

        var together = legs.Where(l => !lying.Contains(l))
            .Concat(seat.Where(s => s != front))
            .Concat(back.Where(b => b != knobOff))
            .ToList();

        var post = back.Where(b => b.Triangles == 12 && Extent(b).Y > 0.5f).MinBy(b => b.Centre.X)!;
        var oldPost = oldBack.Where(b => b.Triangles == 12 && Extent(b).Y > 0.5f).MinBy(b => b.Centre.X)!;
        // Before it comes down it rears with the blow: that is what shows where the blow came from.
        var lurch = Vector3.Normalize(melee ? direction with { Y = 0f } : (direction with { Y = 0f }) + new Vector3(0.7f, 0f, 0f));
        _movers.Add(Mover.ToRest(together, TurnFrom(post, oldPost), post.Centre, oldPost.Centre, delay: 4, ticks: 18)
            with { Toward = lurch, Tilt = 0.13f, Reel = 0.3f, Hop = 0.09f, Bounce = 0.07f });

        // Broken-off leg ends: from upright in their old places.
        var longOne = lying.MaxBy(l => Extent(l).Length())!;
        var shortOne = lying.Single(l => l != longOne);
        AddAligned(longOne, new Vector3(0.2f, 0.2f, 0.19f), Vector3.UnitY, Vector3.UnitZ, delay: 0, ticks: 15, arc: 0.07f, turns: 0, seed: 400, bulge: 0.08f);
        AddAligned(shortOne, new Vector3(-0.2f, 0.19f, 0.19f), Vector3.UnitY, Vector3.UnitZ, delay: 1, ticks: 13, arc: 0.04f, turns: 0, seed: 401, bulge: 0.08f);
        AddAligned(front, new Vector3(0f, 0.45f, 0.16f), Vector3.UnitX, Vector3.UnitY, delay: 2, ticks: 20, arc: 0.14f, turns: 0, seed: 402, bulge: 0f);
        AddRigid(knobOff, oldBack.Where(b => b.Triangles == 16 && b.Centre.Y > 1f).MaxBy(b => b.Centre.X)!, delay: 3, ticks: 26, arc: 0.26f, turns: 1,
            seed: 403, bulge: 0f);

        var index = 410;
        foreach (var leg in oldLegs)
        {
            var size = Extent(leg);
            if (size.Y > 0.4f && leg.Centre.Z < 0f)
            {
                // Back legs: the foot below the break flies.
                Scatter(leg.Clip(p => 0.15f - p.Y), direction, melee, index++, speed: 2.0f, lift: 1.6f, spin: 13f, bounce: 0.3f, vanish: 30, spread: 8);
            }
            else if (size.Z > 0.25f && leg.Centre.Y < 0.2f || size.X > 0.36f)
            {
                // The three stretchers between the legs.
                Scatter(leg, direction, melee, index++, speed: 2.2f, lift: 1.7f, spin: 11f, bounce: 0.25f, vanish: 32, spread: 12);
            }
        }

        var slat = oldBack.Single(b => b.Triangles == 12 && Extent(b).X is > 0.08f and < 0.12f);
        var high = slat.Clip(p => p.Y - 0.76f);
        Scatter(high.Clip(p => 0.88f - p.Y), direction, melee, index++, speed: 2.4f, lift: 1.0f, spin: 14f, bounce: 0.2f, vanish: 30, spread: 8);
        Scatter(high.Clip(p => p.Y - 0.88f), direction, melee, index++, speed: 2.0f, lift: 1.4f, spin: 10f, bounce: 0.2f, vanish: 30, spread: 8);

        var board = oldSeat.Single(s => s.Centre.Z > 0.1f);
        Scatter(board.Clip(p => p.X - 0.17f), direction, melee, index++, speed: 2.0f, lift: 1.6f, spin: 13f, bounce: 0.3f, vanish: 28, spread: 8);

        Splinters(direction, melee, count: 16, new Vector3(0f, 0.3f, 0.17f), first: 420);
        Dust(direction, 10, new Vector3(0f, 0.12f, 0.15f), Wood, 0.032f, delay: 14, first: 450);
        Away(direction, melee, new Vector3(0f, 0.55f, 0f), first: 470);
    }

    // When the top crate hits, and when the second crate gives up.
    private const int TopLands = 15;
    private const int SideGives = 22;

    // Crate stack, one after the other: the big crate buckles, the top one drops into it and bursts, then the side one goes.
    private void BuildCrates(Vector3 direction, bool melee)
    {
        BuildBigCrate(direction, melee);
        BuildTopCrate(direction, melee);
        BuildSideCrate(direction, melee);
        Away(direction, melee, new Vector3(0f, 0.6f, 0f), first: 590);
    }

    private void BuildBigCrate(Vector3 direction, bool melee)
    {
        var pool = _intact!["crate_1"].Components();
        var index = 500;
        foreach (var part in _broken!["crate_1"].Components())
        {
            var was = part.Triangles == 12
                ? pool.Where(c => c.Corners.Count == part.Corners.Count).MinBy(c => Mismatch(c, part))
                : null;
            if (was is not null && Mismatch(was, part) < 0.06f)
            {
                pool.Remove(was);
                _blends.Add(new Blend(was, part, Delay: 0, Ticks: TopLands));
            }
            else if (part.Centre.Y > 0.4f && Extent(part).Z > 0.1f)
            {
                // A board of the lid, breaking in.
                AddAligned(part, new Vector3(-0.42f, 0.69f, part.Centre.Z), Vector3.UnitX, Vector3.UnitY, delay: TopLands - 2, ticks: 9,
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
                        bounce: 0.2f, vanish: 32, spread: 8, delay: TopLands - 3);
                }
            }
        }

        Splinters(direction, melee, count: 14, new Vector3(-0.36f, 0.35f, 0.34f), first: 520);
        Dust(direction, 10, new Vector3(-0.36f, 0.08f, 0.36f), Wood, 0.038f, first: 540);
    }

    private void BuildTopCrate(Vector3 direction, bool melee)
    {
        var whole = _intact!["crate_3"];
        var centre = whole.Centre;
        var lean = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -0.36f) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, 0.2f);
        var landed = new Vector3(centre.X + 0.08f, 0.66f, centre.Z + 0.03f) + (direction * 0.06f);
        _movers.Add(new Mover([whole], Quaternion.Identity, centre, lean, landed, centre, Delay: 0, Ticks: TopLands, Until: TopLands, Hidden: false));

        var fallen = Matrix4x4.CreateTranslation(-centre) * Matrix4x4.CreateFromQuaternion(lean) * Matrix4x4.CreateTranslation(landed);
        foreach (var part in _broken!["crate_3"].Components())
        {
            Add(part, landed + new Vector3(part.Centre.X < centre.X ? -0.1f : 0.1f, 0.05f, 0.1f), lean, delay: TopLands, ticks: 15,
                arc: 0.14f, turns: 0, seed: 550 + part.Triangles, bulge: 0f, hidden: true);
        }

        var index = 560;
        foreach (var piece in whole.Components())
        {
            var size = Extent(piece);

            // Thin walls break into two planks, slats and posts fly whole.
            var wide = size.X * size.Y * size.Z < 0.02f && MathF.Max(size.X, MathF.Max(size.Y, size.Z)) > 0.3f && piece.Centre.Y is > 0.8f and < 1.05f;
            var at = piece.Centre.Y;
            var parts = wide ? new[] { piece.Clip(p => p.Y - at - (p.X * 0.3f) - 0.12f), piece.Clip(p => at + (p.X * 0.3f) + 0.12f - p.Y) } : [piece];
            foreach (var part in parts.Where(part => part.Triangles > 0))
            {
                // Not every plank is thrown: a few read as a burst, all of them as a haystack.
                if (index % 3 == 2)
                {
                    index++;
                    continue;
                }

                var flying = part.Transformed(fallen);
                var radial = Vector3.Normalize((flying.Centre - landed) with { Y = 0f } + new Vector3(0.001f, 0f, 0f));
                var velocity = (radial * Between(index, 1, 0.5f, 1.5f)) + (direction * Between(index, 2, 0.4f, 1.6f))
                    + new Vector3(0f, Between(index, 3, 0.2f, 2.0f), 0f);
                AddFly(flying, velocity, spin: 10f, bounce: 0.25f, vanish: 20, seed: index++, delay: TopLands, hidden: true);
            }
        }

        Splinters(direction, melee, count: 18, landed, first: 620, delay: TopLands);
        Dust(direction, 14, new Vector3(-0.3f, 0.6f, 0.2f), Wood, 0.045f, delay: TopLands, first: 650);
    }

    private void BuildSideCrate(Vector3 direction, bool melee)
    {
        var whole = _intact!["crate_2"];
        var centre = whole.Centre;
        var sway = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -0.09f);
        _movers.Add(new Mover([whole], Quaternion.Identity, centre, sway, centre + new Vector3(0.025f, -0.02f, 0f), centre,
            Delay: TopLands, Ticks: SideGives - TopLands, Until: SideGives, Hidden: false));

        var parts = _broken!["crate_2"].Components();
        var wall = parts.Where(p => p.Triangles is 20 or 12 && p.Centre.Z < 0f).ToList();
        var bounds = Bounds(wall);
        var middle = (bounds.Min + bounds.Max) / 2f;

        // The back wall survives as one piece; before the collapse it stood square at the back.
        var turned = Quaternion.CreateFromAxisAngle(Vector3.UnitY, -0.5f);
        _movers.Add(new Mover(wall, turned, new Vector3(0.34f, middle.Y + 0.05f, -0.21f), Quaternion.Identity, middle, middle,
            Delay: SideGives, Ticks: 13, Until: int.MaxValue, Hidden: true));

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
            Add(part, from, Quaternion.Identity, delay: SideGives + (i % 3), ticks: 12 + (i * 2), arc: 0.08f, turns: 0, seed: 580 + i, bulge: 0f,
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
            AddFly(piece, velocity, spin: 6f, bounce: 0.2f, vanish: 20, seed: index++, delay: SideGives, hidden: true);
        }

        Splinters(direction, melee, count: 14, new Vector3(0.34f, 0.32f, 0.2f), first: 730, delay: SideGives);
        Dust(direction, 14, new Vector3(0.34f, 0.1f, 0.2f), Wood, 0.045f, delay: SideGives + 3, first: 760);
    }

    // Wood splinters at a place, for the props of this issue.
    private void Splinters(Vector3 direction, bool melee, int count, Vector3 origin, int first, int delay = 0)
    {
        for (var i = first; i < first + count; i++)
        {
            var back = !melee && i % 5 == 0;
            var fan = new Vector3(Between(i, 10, -1f, 1f), 0f, Between(i, 11, -0.6f, 0.6f));
            var velocity = (back ? -direction * 0.8f : direction * Between(i, 12, 0.9f, 2.6f)) + (fan * (melee ? 1.4f : 1.2f))
                + new Vector3(0f, Between(i, 13, 0f, 2.2f), 0f);
            var start = origin + new Vector3(Between(i, 14, -0.16f, 0.16f), Between(i, 15, -0.12f, 0.12f), 0f);
            _bits.Add(new Bit(BitKind.Sliver, Burst + delay, start, velocity, Wood[i % Wood.Length],
                Between(i, 16, 0.09f, 0.18f), Between(i, 17, 0.026f, 0.042f), Between(i, 18, 30f, 46f), i));
        }
    }

    // The shot's cue for its direction: a few pale splinters that leave the far side and climb over the prop.
    private void Away(Vector3 direction, bool melee, Vector3 origin, int first)
    {
        if (melee)
        {
            return;
        }

        for (var i = first; i < first + 14; i++)
        {
            var velocity = (direction * Between(i, 50, 2.0f, 4.2f)) + new Vector3(Between(i, 51, -1.5f, 1.5f), Between(i, 52, 1.2f, 3.2f), 0f);
            var start = origin + (direction * 0.2f) + new Vector3(Between(i, 53, -0.14f, 0.14f), Between(i, 54, -0.1f, 0.14f), 0f);
            _bits.Add(new Bit(BitKind.Sliver, Burst, start, velocity, Wood[2], Between(i, 55, 0.13f, 0.22f), 0.04f, Between(i, 56, 26f, 38f), i));
        }
    }

    // How far the corners of two pieces with the same build lie apart, on average.
    private static float Mismatch(Shape a, Shape b)
    {
        var sum = 0f;
        for (var i = 0; i < a.Corners.Count; i++)
        {
            sum += Vector3.Distance(a.Corners[i].P, b.Corners[i].P);
        }

        return sum / Math.Max(1, a.Corners.Count);
    }

    private static (Vector3 Min, Vector3 Max) Bounds(IEnumerable<Shape> shapes)
    {
        var min = new Vector3(float.MaxValue);
        var max = new Vector3(float.MinValue);
        foreach (var shape in shapes)
        {
            foreach (var corner in shape.Corners)
            {
                min = Vector3.Min(min, corner.P);
                max = Vector3.Max(max, corner.P);
            }
        }

        return (min, max);
    }

    private static Vector3 Extent(Shape shape)
    {
        var (min, max) = Bounds([shape]);
        return max - min;
    }

    // The turn that takes a piece of the broken model back to how its twin stood on the whole one.
    private static Quaternion TurnFrom(Shape broken, Shape whole) =>
        broken.Corners.Count == whole.Corners.Count && FrameOf(broken) is { } a && FrameOf(broken, whole) is { } b
            ? Quaternion.CreateFromRotationMatrix(Matrix4x4.Transpose(a) * b)
            : Quaternion.Identity;

    private void DrawMovers(int t)
    {
        foreach (var mover in _movers)
        {
            if (t >= mover.Until || (mover.Hidden && t < mover.Delay))
            {
                continue;
            }

            var pose = mover.Pose(t);
            foreach (var shape in mover.Shapes)
            {
                DrawShape(shape, pose * _world);
            }
        }

        foreach (var blend in _blends)
        {
            DrawShape(blend.At(t), _world);
        }
    }

    // A group that keeps its shape and moves as one: from (turn, place) to (turn, place) of its pivot.
    private sealed record Mover(
        List<Shape> Shapes, Quaternion FromTurn, Vector3 From, Quaternion ToTurn, Vector3 To, Vector3 Pivot, int Delay, int Ticks, int Until,
        bool Hidden)
    {
        private const int Settle = 6;

        public int End => Delay + Ticks + Settle;

        // Rocking with the blow before the fall: it starts at Tilt (where the struck pose ended), swings out by Reel
        // towards Toward and comes back, while the group hops.
        public Vector3 Toward { get; init; }

        public float Tilt { get; init; }

        public float Reel { get; init; }

        public float Hop { get; init; }

        public float Bounce { get; init; } = 0.03f;

        // Pieces of the broken model, started where their twin on the whole one stood.
        public static Mover ToRest(List<Shape> shapes, Quaternion turn, Vector3 now, Vector3 was, int delay, int ticks)
        {
            var (min, max) = Bounds(shapes);
            var pivot = (min + max) / 2f;
            var from = Vector3.Transform(pivot - now, turn) + was;
            return new Mover(shapes, turn, from, Quaternion.Identity, pivot, pivot, delay, ticks, int.MaxValue, Hidden: false);
        }

        public Matrix4x4 Pose(int t)
        {
            if (t >= End && ToTurn == Quaternion.Identity && To == Pivot)
            {
                return Matrix4x4.Identity;
            }

            var u = Math.Clamp((t - Delay + 1f) / Ticks, 0f, 1f);
            var fall = u * u;
            var turn = Quaternion.Slerp(FromTurn, ToTurn, fall);
            var at = Vector3.Lerp(From, To, fall);
            var after = t - Delay - Ticks + 1;
            var bounce = after > 0 ? Bounce * MathF.Sin(MathF.PI * MathF.Min(after, Settle) / Settle) : 0f;

            var lowest = float.MaxValue;
            foreach (var shape in Shapes)
            {
                foreach (var corner in shape.Corners)
                {
                    lowest = MathF.Min(lowest, Vector3.Transform(corner.P - Pivot, turn).Y);
                }
            }

            var reel = Math.Clamp((t + 1f) / (Delay + Ticks), 0f, 1f);
            var swing = MathF.Sin(MathF.PI * reel);
            at.Y = MathF.Max(at.Y, -lowest) + bounce + (Hop * swing);
            var pose = Matrix4x4.CreateTranslation(-Pivot) * Matrix4x4.CreateFromQuaternion(turn) * Matrix4x4.CreateTranslation(at);
            var angle = (Tilt * (1f - reel)) + (Reel * swing);
            if (angle < 1e-4f)
            {
                return pose;
            }

            var foot = new Vector3(at.X, 0f, at.Z);
            return pose * Matrix4x4.CreateTranslation(-foot)
                * Matrix4x4.CreateFromAxisAngle(Vector3.Cross(Vector3.UnitY, Toward), angle) * Matrix4x4.CreateTranslation(foot);
        }
    }

    // A piece that is crushed: every corner travels from where it was on the whole model to where the broken one has it.
    private sealed record Blend(Shape From, Shape To, int Delay, int Ticks)
    {
        private const int Settle = 6;

        public int End => Delay + Ticks + Settle;

        public Shape At(int t)
        {
            if (t >= End)
            {
                return To;
            }

            var u = Math.Clamp((t - Delay + 1f) / Ticks, 0f, 1f);
            var after = t - Delay - Ticks + 1;
            var k = (u * u) + (after > 0 ? 0.08f * MathF.Sin(MathF.PI * MathF.Min(after, Settle) / Settle) : 0f);
            var corners = new List<Corner>(To.Corners.Count);
            for (var i = 0; i < To.Corners.Count; i++)
            {
                var p = Vector3.Lerp(From.Corners[i].P, To.Corners[i].P, k);
                corners.Add(To.Corners[i] with { P = p with { Y = MathF.Max(0f, p.Y) }, N = Vector3.Lerp(From.Corners[i].N, To.Corners[i].N, u) });
            }

            return To with { Corners = corners };
        }
    }
}
