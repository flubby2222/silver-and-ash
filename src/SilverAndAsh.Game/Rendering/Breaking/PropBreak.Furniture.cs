using System.Numerics;

namespace SilverAndAsh.Game.Rendering.Breaking;

// Table (with what stands on it) and chair.
internal sealed partial class PropBreak
{
    // Table: the top breaks in the middle and sags, one trestle topples, the other's legs snap, the clutter slides off.
    private void BuildTable(Vector3 direction, bool melee)
    {
        // The top, board by board: the left halves swing down into the V, the right ones drop.
        var halves = _broken["top"].Components();
        foreach (var left in new[] { true, false })
        {
            var row = halves.Where(h => (h.Centre.X < 0f) == left).OrderBy(h => h.Centre.Z).ToList();
            for (var i = 0; i < row.Count; i++)
            {
                var from = new Vector3(left ? -0.37f : 0.37f, 0.756f, -0.2925f + (0.195f * i));
                AddAligned(row[i], from, Vector3.UnitX, Vector3.UnitY, delay: left ? 3 - i : 5 + (3 - i), ticks: left ? 18 : 16,
                    arc: left ? 0f : 0.07f, turns: 0, seed: 300 + i + (left ? 0 : 4), bulge: 0f);

                // It starts where the two blows before left it: listing, the front boards already sagging at the crack.
                PoseLastStart((from.Z > 0f ? Sag(left, WornOut) : Matrix4x4.Identity) * List(WornOut));
            }
        }

        var frame = _broken["frame"].Components();
        var old = _intact["frame"].Components();

        var beam = frame.Single(f => f.Centre.X > -0.2f && f.Centre.X < 0.2f && Extent(f).Y > 0.4f);
        var wedge = frame.Single(f => Extent(f).Y < 0.05f);
        var leftSide = frame.Where(f => f.Centre.X < -0.45f).ToList();
        var fallen = frame.Where(f => f != beam && f != wedge && !leftSide.Contains(f)).ToList();

        // The right trestle topples as one piece: the turn is read off its cross bar, which is the same box on both.
        var barNow = fallen.Single(f => MathF.Abs(f.Centre.X - 0.46f) < 0.08f);
        var barWas = old.Single(f => f.Centre.X is > 0.5f and < 0.6f && MathF.Abs(f.Centre.Y - 0.24f) < 0.02f);
        var splay = Splay(WornOut);
        var trestle = Mover.ToRest(fallen, TurnFrom(barNow, barWas), barNow.Centre, barWas.Centre, delay: 3, ticks: 22);
        _movers.Add(trestle with { From = Vector3.Transform(trestle.From, splay), FromTurn = Turned(trestle.FromTurn, splay) });

        // The left one stays: foot and bar never move, the legs are snapped, its head beam drops onto the stumps.
        foreach (var part in leftSide)
        {
            if (part.Centre.Y > 0.38f && Extent(part).Z > 0.6f)
            {
                var headWas = old.Single(f => f.Centre.X < -0.5f && f.Centre.Y > 0.65f).Transformed(List(WornOut));
                AddRigid(part, headWas, delay: 6, ticks: 14, arc: 0f, turns: 0, seed: 310, bulge: 0f);
            }
            else if (WornOut.Leg > 0f && part.Centre.Z > 0f && Extent(part).Y > 0.15f)
            {
                // The stump of the buckled leg straightens back as the knee lets go.
                var kink = Kink(false, WornOut);
                var (low, high) = Bounds([part]);
                var pivot = (low + high) / 2f;
                _movers.Add(new Mover([part], Turned(Quaternion.Identity, kink), Vector3.Transform(pivot, kink), Quaternion.Identity, pivot,
                    pivot, Delay: 2, Ticks: 10, Until: int.MaxValue, Hidden: false));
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
                var thrown = leg.Centre.Z > 0f && WornOut.Leg > 0f ? part.Transformed(Kink(part.Centre.Y > 0.36f, WornOut)) : part;
                Scatter(thrown, direction, melee, index++, speed: 1.9f, lift: 1.1f, spin: 9f, bounce: 0.25f, vanish: 34, spread: 10);
            }
        }

        var looseKey = old.Single(f => f.Centre.X < -0.6f && Extent(f).X < 0.06f);
        Scatter(looseKey, direction, melee, index++, speed: 2.2f, lift: 1.4f, spin: 12f, bounce: 0.3f, vanish: 30, spread: 8);

        AddRigid(beam, old.Single(f => Extent(f).X > 1.2f).Transformed(Slipped(WornOut)), delay: 1, ticks: 20, arc: 0f, turns: 0, seed: 311, bulge: 0f);
        AddRigid(wedge, old.Single(f => f.Centre.X > 0.6f && Extent(f).X < 0.06f), delay: 2, ticks: 24, arc: 0.3f, turns: 1, seed: 312, bulge: 0f);

        BuildClutter(direction, melee);

        Splinters(direction, melee, count: 20, new Vector3(0.05f, 0.74f, 0.2f), first: 330);
        Dust(direction, 16, new Vector3(0.1f, 0.1f, 0.2f), Wood, 0.04f, delay: 17, first: 360);
        Away(direction, melee, new Vector3(0f, 0.75f, 0f), first: 390);
    }

    // What stood on the table: each thing goes from its place up there to where the broken model has it.
    private void BuildClutter(Vector3 direction, bool melee)
    {
        var pool = _intact["clutter"].Components();
        var jug = pool.Single(c => c.Triangles == 112);
        pool.Remove(jug);

        var i = 0;
        foreach (var thing in _broken["clutter"].Components().OrderByDescending(c => c.Triangles))
        {
            var was = pool.Where(c => c.Corners.Count == thing.Corners.Count)
                .OrderBy(c => Vector3.DistanceSquared(c.Centre, thing.Centre)).FirstOrDefault();
            var seed = 340 + i;
            var delay = 2 + (i % 5 * 2);
            if (was is not null && thing.Triangles != 44)
            {
                pool.Remove(was);
                AddRigid(thing, was.Transformed(ClutterPose(was, WornOut)), delay, ticks: 22, arc: 0.12f, turns: i % 3 == 0 ? 1 : 0, seed, bulge: 0f);
            }
            else
            {
                // Bottom, disc and shards of the jug start where the whole jug stood.
                var jugWas = Vector3.Transform(jug.Centre, ClutterPose(jug, WornOut));
                Add(thing, jugWas + new Vector3(0f, (i % 3 - 1) * 0.05f, 0f), Quaternion.Identity, delay: 3, ticks: 20, arc: 0.16f,
                    turns: thing.Triangles == 44 ? 1 : 0, seed, bulge: 0f);
            }

            i++;
        }

        var index = 370;
        foreach (var gone in pool)
        {
            Scatter(gone.Transformed(ClutterPose(gone, WornOut)), direction, melee, index++, speed: 1.6f, lift: 1.5f, spin: 10f, bounce: 0.2f,
                vanish: 26, spread: 8);
        }
    }

    // Chair: the legs snap, seat and back stay one piece and drop forward onto the stumps.
    private void BuildChair(Vector3 direction, bool melee)
    {
        var legs = _broken["legs"].Components();
        var seat = _broken["seat"].Components();
        var back = _broken["back"].Components();
        var oldLegs = _intact["legs"].Components();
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

    // The pew (issue #1531): its broken model at once, as accepted, with splinters and dust along its length.
    private void BuildPew(Vector3 direction)
    {
        _still.AddRange(_broken.Values.Select(shape => new Still(shape)));
        for (var i = -1; i <= 1; i++)
        {
            _bits.AddRange(BlowBits(direction, new Vector3(0.6f * i, 0.6f, 0f), 900 + (40 * i)));
        }
    }
}
