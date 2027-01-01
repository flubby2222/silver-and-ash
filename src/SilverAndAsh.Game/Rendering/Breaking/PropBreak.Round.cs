using System.Numerics;

namespace SilverAndAsh.Game.Rendering.Breaking;

// Barrel, urn, jug, pumpkin and bucket: they turn their open side to whoever broke them.
internal sealed partial class PropBreak
{
    // Wood: the front staves break in two and are flung out, two broken lengths topple forward, the hoops spring off.
    private void BuildBarrel(Vector3 direction, bool melee)
    {
        var staves = _broken["staves"].Components();
        var lids = _broken["lid"].Components();
        var hoops = _broken["hoops"].Components();
        var rest = staves[0];
        _still.Add(new Still(rest));

        var intactStaves = _intact["staves"].Components();
        var bung = intactStaves.Single(s => s.Triangles == 20);
        var floor = staves.Single(s => s.Triangles == 36);
        _still.Add(new Still(floor));
        var brokenBung = staves.Single(s => s.Triangles == 20);
        AddRigid(brokenBung, bung, delay: 0, ticks: 22, arc: 0.12f, turns: 2, seed: 3);

        // The two broken lengths: from upright on the front of the barrel, over its foot, onto the floor.
        var lengths = staves.Where(s => s.Triangles == 76).ToList();
        for (var i = 0; i < lengths.Count; i++)
        {
            var angle = AngleOf(lengths[i].Centre) < 0f ? -42f : 20f;
            AddUpright(lengths[i], angle, radius: 0.29f, height: 0.42f, delay: i * 2, ticks: 22 + (i * 4), arc: 0.06f, turns: 0, seed: i);
        }

        // Lid halves from the top down.
        var lid = _intact["lid"];
        AddFlat(lids[0], lid.Centre + new Vector3(0.05f, 0f, 0.08f), delay: 1, ticks: 24, arc: 0.1f, seed: 5);
        AddFlat(lids[1], lid.Centre + new Vector3(-0.08f, 0f, -0.08f), delay: 0, ticks: 20, arc: 0.04f, seed: 6);

        // Hoops: the foot hoop stays where it was, the middle one drops and leans; the two others jump off.
        var whole = _intact["hoops"].Components().OrderBy(h => h.Centre.Y).ToList();
        var low = hoops.OrderBy(h => h.Centre.Y).ToList();
        AddFlat(low[0], whole[0].Centre, delay: 0, ticks: 10, arc: 0f, seed: 7);
        AddFlat(low[1], whole[2].Centre, delay: 2, ticks: 30, arc: 0.1f, seed: 8);
        AddFly(whole[3], (direction * 2.2f) + new Vector3(1.0f, 1.7f, 0f), spin: 8f, bounce: 0.3f, vanish: 40, seed: 9);
        AddFly(whole[1], (direction * 2.4f) + new Vector3(-1.6f, 0.8f, 0.4f), spin: 7f, bounce: 0.2f, vanish: 36, seed: 10);

        // Everything of the staves above the jagged rest, in two lengths each.
        var index = 20;
        foreach (var stave in intactStaves.Where(s => s.Triangles != 20))
        {
            var angle = AngleOf(stave.Centre);
            var height = RestHeight(rest, angle, 18f);
            var slant = Vector3.Normalize(new Vector3(MathF.Cos(angle * MathF.PI / 180f), 0f, -MathF.Sin(angle * MathF.PI / 180f)));
            var upper = stave.Clip(p => p.Y - MathF.Max(0.02f, height - 0.03f) - (Vector3.Dot(p, slant) * 0.6f));
            var split = MathF.Max(height + 0.16f, Between(index, 1, 0.34f, 0.62f));
            var parts = split < 0.82f
                ? new[] { upper.Clip(p => split + (Vector3.Dot(p, slant) * 1.2f) - p.Y), upper.Clip(p => p.Y - split - (Vector3.Dot(p, slant) * 1.2f)) }
                : [upper];
            foreach (var part in parts.Where(part => part.Triangles > 0))
            {
                Scatter(part, direction, melee, index++, speed: 3.0f, lift: 1.6f, spin: 11f, bounce: 0.2f, vanish: 34, spread: 16);
            }
        }

        Slivers(direction, melee, count: melee ? 22 : 26, origin: new Vector3(0f, 0.55f, 0.3f));
        Dust(direction, 14, new Vector3(0f, 0.5f, 0.25f), Wood, 0.03f);
    }

    // Clay: the front bursts into many shards at once; the lid jumps up and drops; a little dust.
    private void BuildUrn(Vector3 direction, bool melee)
    {
        var body = _broken["body"].Components();
        var shell = body[0];
        var foot = body.Single(b => b.Triangles == 60);
        var handle = body.Single(b => b.Triangles == 36);
        _still.Add(new Still(shell));
        _still.Add(new Still(foot));
        _still.Add(new Still(handle));
        AddRigid(_broken["lid"], _intact["lid"], delay: 1, ticks: 26, arc: 0.28f, turns: 1, seed: 2);

        // The three big shards on the floor come off the front.
        var onFloor = body.Where(b => b.Triangles is 44 or 32).ToList();
        for (var i = 0; i < onFloor.Count; i++)
        {
            var angle = AngleOf(onFloor[i].Centre) * 0.6f;
            AddUpright(onFloor[i], angle, radius: 0.17f, height: 0.3f, delay: 0, ticks: 17 + (i * 3), arc: 0.1f, turns: 1, seed: 11 + i);
        }

        var intact = _intact["body"].Components();
        var whole = intact[0];
        var other = intact.Single(c => c.Triangles == 36 && c.Centre.X > 0f);
        Scatter(other, direction, melee, 40, speed: 3.0f, lift: 1.8f, spin: 12f, bounce: 0.3f, vanish: 32, spread: 0);

        var index = 41;
        for (var sector = 0; sector < 10; sector++)
        {
            var from = (sector * 36f) - 180f;
            var height = RestHeight(shell, from + 18f, 24f);
            var piece = Sector(whole, from, 36f).Clip(p => p.Y - MathF.Max(0.06f, height));
            var split = MathF.Max(height + 0.08f, Between(index, 1, 0.24f, 0.4f));
            var slant = Radial(from + 108f);
            foreach (var part in new[]
            {
                piece.Clip(p => split + (Vector3.Dot(p, slant) * 0.8f) - p.Y),
                piece.Clip(p => p.Y - split - (Vector3.Dot(p, slant) * 0.8f)),
            }.Where(part => part.Triangles > 0))
            {
                Scatter(part, direction, melee, index++, speed: 3.4f, lift: 1.4f, spin: 15f, bounce: 0.3f, vanish: 30, spread: 14);
            }
        }

        Crumbs(direction, melee, 14, new Vector3(0f, 0.32f, 0.15f), Clay, 0.016f, 0.03f, ticks: 48);
        Dust(direction, 30, new Vector3(0f, 0.28f, 0.1f), ClayDust, 0.038f);
    }

    // Where the bowl of the broken jug lies beside the middle of the whole one (KRUG_GROSS in tools/models/prop_tonkrug.py).
    private static readonly Vector3 JugBowl = new(-0.15f, 0f, 0.104f);

    // Clay like the urn: the bowl slides apart where the jug stood, the shards and the neck with its handle are thrown
    // off the wall of the jug, the rest bursts away; a little dust (issue #1867).
    private void BuildJug(Vector3 direction, bool melee)
    {
        var seed = 300;
        foreach (var piece in _broken["body"].Components())
        {
            var centre = piece.Centre;
            var fromBowl = new Vector2(centre.X - JugBowl.X, centre.Z - JugBowl.Z).Length();
            if (fromBowl < JugBowlReach)
            {
                // The standing rest and its floor: from the wall of the whole jug to where they stay.
                Add(piece, centre - JugBowl, Quaternion.Identity, delay: 0, ticks: 9, arc: 0f, turns: 0, seed++, bulge: 0f);
            }
            else if (piece.Triangles == JugNeck)
            {
                AddFlat(piece, new Vector3(0f, 0.43f, 0f), delay: 1, ticks: 24, arc: 0.22f, seed++);
            }
            else if (piece.Triangles == JugHandle)
            {
                AddAligned(piece, new Vector3(-0.17f, 0.36f, 0f), Vector3.UnitY, Vector3.UnitZ, delay: 1, ticks: 26, arc: 0.18f, turns: 1, seed++);
            }
            else
            {
                AddUpright(piece, AngleOf(centre), radius: 0.17f, height: 0.22f, delay: 0, ticks: 15 + (seed % 3 * 3), arc: 0.1f, turns: 1, seed++);
            }
        }

        var intact = _intact["body"].Components();
        var whole = intact[0];
        var index = 320;
        foreach (var part in intact.Skip(1))
        {
            Scatter(part, direction, melee, index++, speed: 2.6f, lift: 1.6f, spin: 12f, bounce: 0.3f, vanish: 30, spread: 8);
        }

        for (var sector = 0; sector < 8; sector++)
        {
            var from = (sector * 45f) - 180f;
            var piece = Sector(whole, from, 45f).Clip(p => p.Y - 0.08f);
            var split = Between(index, 1, 0.18f, 0.32f);
            var slant = Radial(from + 112f);
            foreach (var part in new[]
            {
                piece.Clip(p => split + (Vector3.Dot(p, slant) * 0.8f) - p.Y),
                piece.Clip(p => p.Y - split - (Vector3.Dot(p, slant) * 0.8f)),
            }.Where(part => part.Triangles > 0))
            {
                Scatter(part, direction, melee, index++, speed: 3.0f, lift: 1.3f, spin: 15f, bounce: 0.3f, vanish: 28, spread: 12);
            }
        }

        Crumbs(direction, melee, 12, new Vector3(0f, 0.25f, 0.12f), Clay, 0.016f, 0.028f, ticks: 44);
        Dust(direction, 22, new Vector3(0f, 0.22f, 0.08f), ClayDust, 0.034f);
    }

    // The pieces of the broken jug, as prop_tonkrug.py builds them: within this of the bowl's middle they belong to the
    // standing rest, and the neck and the handle are known by their triangles.
    private const float JugBowlReach = 0.2f;
    private const int JugNeck = 160;
    private const int JugHandle = 46;

    // Soft: it gives in, the rind falls open in petals, pulp and seeds splat flat.
    private void BuildPumpkin(Vector3 direction, bool melee)
    {
        var body = _broken["body"].Components();
        var bowl = body[0];
        _still.Add(new Still(bowl));
        foreach (var inner in body.Where(b => b.Triangles == 40 || (b.Triangles == 32 && b.Centre.X < 0f)))
        {
            _still.Add(new Still(inner));
        }

        // The wedges fold up round the middle and fall open.
        var wedges = body.Where(b => b.Triangles == 44 || (b.Triangles == 32 && b.Centre.X > 0f)).ToList();
        for (var i = 0; i < wedges.Count; i++)
        {
            AddPetal(wedges[i], lift: 1.15f, delay: i, ticks: 18 + (i * 3));
        }

        var cap = body.Single(b => b.Triangles == 120);
        AddFlat(cap, new Vector3(0f, 0.3f, 0f), delay: 0, ticks: 26, arc: 0.22f, seed: 4);

        var stems = _broken["stem"].Components();
        var wholeStems = _intact["stem"].Components();
        for (var i = 0; i < stems.Count; i++)
        {
            AddRigid(stems[i], wholeStems[i], delay: 0, ticks: 28, arc: 0.3f, turns: 1, seed: 6);
        }

        var whole = _intact["body"];
        var index = 70;
        for (var sector = 0; sector < 7; sector++)
        {
            var from = (sector * 360f / 7f) - 180f;
            var height = RestHeight(bowl, from + 25f, 30f);
            var part = Sector(whole, from, 360f / 7f).Clip(p => p.Y - MathF.Max(0.14f, height));
            if (part.Triangles > 0)
            {
                Scatter(part, direction, melee, index++, speed: 1.7f, lift: 0.9f, spin: 7f, bounce: 0f, vanish: 36, spread: 8);
            }
        }

        Lumps(direction, melee, 30, new Vector3(0f, 0.22f, 0.12f));
        Dust(direction, 18, new Vector3(0f, 0.24f, 0.18f), Pulp, 0.045f);
    }

    private static Shape Sector(Shape shape, float from, float width)
    {
        var a = Radial(from + 90f);
        var b = Radial(from + width + 90f);
        return shape.Clip(p => Vector3.Dot(p, a)).Clip(p => -Vector3.Dot(p, b));
    }

    // How high the piece that stays reaches at this angle (0: nothing stays there).
    private static float RestHeight(Shape rest, float degrees, float within)
    {
        var height = 0f;
        foreach (var corner in rest.Corners)
        {
            var p = corner.P;
            if (((p.X * p.X) + (p.Z * p.Z)) > 0.02f && AngleGap(AngleOf(p), degrees) < within)
            {
                height = MathF.Max(height, p.Y);
            }
        }

        return height;
    }


    // Bucket: the upper hoop jumps off and the front staves fan out; what stood higher than the rest is flung off.
    private void BuildBucket(Vector3 direction, bool melee)
    {
        var staves = _broken["staves"].Components();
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
        var whole = _intact["hoops"].Components().OrderBy(h => h.Centre.Y).ToList();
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
}
