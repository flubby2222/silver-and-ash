using System.Globalization;
using System.Numerics;
using System.Text.RegularExpressions;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>How moss, earth, soot and water lie on the stone (issues #1545, #1414), and that the shader has the same numbers.</summary>
public class SurfaceLayerLookTests
{
    private const float Texel = 1f / SurfaceLayerLook.TexelsPerMetre;

    // 5 x 4 cells of floor: x 2..12 m, z 2..10 m.
    private static readonly Level Room = LevelParser.Parse("""
        #######
        #P....#
        #.....#
        #.....#
        #.....#
        #######
        """);

    private static readonly SurfaceLayerGrid Grid = SurfaceLayerGrid.Of(Room);

    // The texels of one square metre of the west wall from the floor up, and of the floor in the middle of the room.
    private static List<SurfaceTexel> Wall(float fromHeight = 0f) =>
        [.. Square().Select(at => SurfaceTexel.At(Grid, new Vector3(2f, fromHeight + at.Y, 5f + at.X), Vector3.UnitX))];

    private static List<SurfaceTexel> Floor(float x = 6f, float z = 5f) =>
        [.. Square().Select(at => SurfaceTexel.At(Grid, new Vector3(x + at.X, 0f, z + at.Y), Vector3.UnitY))];

    private static IEnumerable<Vector2> Square() =>
        from row in Enumerable.Range(0, 64) from column in Enumerable.Range(0, 64) select new Vector2(column + 0.5f, row + 0.5f) * Texel;

    private static float MossShare(List<SurfaceTexel> texels, float strength, int joint) =>
        (float)texels.Count(texel => SurfaceLayerLook.MossCovers(texel, 0, SurfaceLayerLook.MossGrowth(texel, strength), joint)) / texels.Count;

    private static float EarthShare(List<SurfaceTexel> texels, float strength, int joint) =>
        (float)texels.Count(texel => SurfaceLayerLook.EarthCovers(texel, 0, SurfaceLayerLook.EarthGrowth(texel, strength), joint)) / texels.Count;

    [Fact]
    public void The_noise_is_the_same_at_the_same_place_and_even()
    {
        var values = Enumerable.Range(0, 4000).Select(i => SurfaceNoise.Hash(i % 20, i / 20, 7, 3)).ToList();

        Assert.Equal(SurfaceNoise.Hash(12, 5, 7, 3), SurfaceNoise.Hash(12, 5, 7, 3));
        Assert.NotEqual(SurfaceNoise.Hash(12, 5, 7, 3), SurfaceNoise.Hash(12, 5, 7, 4));
        Assert.All(values, value => Assert.InRange(value, 0f, 0.99999997f));
        Assert.InRange(values.Average(), 0.47f, 0.53f);
        Assert.Equal(SurfaceNoise.Hash(-3, 2, 9, 1), SurfaceNoise.Value(new Vector3(-3f, 2f, 9f), 1));
        for (var x = -1f; x < 3f; x += 0.01f)
        {
            // Soft: no jump from one place to the next, across whole numbers and below zero.
            Assert.InRange(SurfaceNoise.Value(new Vector3(x + 0.01f, 0.4f, 0.7f), 1) - SurfaceNoise.Value(new Vector3(x, 0.4f, 0.7f), 1), -0.02f, 0.02f);
        }
    }

    [Fact]
    public void Moss_fills_the_joints_first_and_the_stones_only_where_it_is_strong()
    {
        var wall = Wall(fromHeight: 1.5f);

        var joints = MossShare(wall, 0.62f, StoneJoints.Level);
        var stones = MossShare(wall, 0.62f, 0);
        Assert.True(joints > stones + 0.2f, $"Joints {joints}, stones {stones}.");
        Assert.True(MossShare(wall, 1f, 0) > stones);
        Assert.Equal(0f, MossShare(wall, 0.05f, StoneJoints.Level), 0.05f);
    }

    [Fact]
    public void Moss_is_thicker_at_the_foot_of_a_wall_than_high_up_and_hangs_no_farther_than_five_texels()
    {
        Assert.True(MossShare(Wall(), 0.6f, StoneJoints.Level) > MossShare(Wall(2.2f), 0.6f, StoneJoints.Level));

        var hanging = Enumerable.Range(1, StoneJoints.MostHang).Select(hang => MossShare(Wall(1.5f), 0.7f, hang * StoneJoints.HangUnit)).ToList();
        Assert.Equal(hanging.OrderDescending(), hanging);
        Assert.True(hanging[0] > hanging[^1]);
    }

    [Fact]
    public void Earth_drifts_against_the_wall_and_is_thin_in_the_middle_of_a_room()
    {
        Assert.True(EarthShare(Floor(x: 2f), 0.7f, 0) > EarthShare(Floor(), 0.7f, 0) + 0.1f);

        // On a wall it is a bank at its foot: nothing of it higher than a metre.
        Assert.True(EarthShare(Wall(), 0.7f, 0) > 0.02f);
        Assert.Equal(0f, EarthShare(Wall(fromHeight: 1f), 1f, 0));
    }

    [Fact]
    public void The_foot_of_a_wall_and_what_stands_near_draw_moss_and_earth_at_the_very_same_place()
    {
        // One and the same place with and without its surroundings, so the noise plays no part.
        var (wall, floor) = (Wall()[0], Floor()[0]);

        Assert.Equal(
            0.55f, SurfaceLayerLook.MossGrowth(wall with { AboveFloor = 0f }, 0.6f) - SurfaceLayerLook.MossGrowth(wall with { AboveFloor = 2f }, 0.6f), 3);
        Assert.Equal(
            0.4f, SurfaceLayerLook.MossGrowth(floor with { First = 0f }, 0.6f) - SurfaceLayerLook.MossGrowth(floor with { First = 2f }, 0.6f), 3);

        // With a growth that covers nothing in the open, earth lies against the wall and only there.
        Assert.All(Floor(), texel => Assert.False(SurfaceLayerLook.EarthCovers(texel with { First = 2f, Second = 2f }, 0, -0.5f, 0)));
        Assert.Contains(Floor(), texel => SurfaceLayerLook.EarthCovers(texel with { First = 0f, Second = 2f }, 0, -0.5f, 0));
    }

    [Fact]
    public void Seen_from_afar_the_joints_still_fill_before_the_stones()
    {
        var (wall, floor) = (Wall(1.5f)[0], Floor()[0]);
        for (var growth = -0.3f; growth < 1.3f; growth += 0.05f)
        {
            foreach (var texel in new[] { wall, floor })
            {
                Assert.True(SurfaceLayerLook.MossCovered(texel, growth, StoneJoints.Level) >= SurfaceLayerLook.MossCovered(texel, growth, 0));
                Assert.InRange(SurfaceLayerLook.EarthCovered(texel, growth, StoneJoints.Level), SurfaceLayerLook.EarthCovered(texel, growth, 0), 0.85f);
            }
        }

        Assert.True(SurfaceLayerLook.MossCovered(wall, 0.4f, StoneJoints.Level) > 0.3f);
        Assert.Equal(0f, SurfaceLayerLook.MossCovered(wall, 0.4f, 0));
        Assert.Equal(0f, SurfaceLayerLook.EarthCovered(wall, 1f, StoneJoints.Level));      // no earth 1.5 m up a wall
        Assert.Equal((1f, 1f, 0.5f, 1f, 0f), (
            SurfaceLayerLook.Readiness(false, StoneJoints.Level), SurfaceLayerLook.Readiness(false, 2 * StoneJoints.HangUnit),
            SurfaceLayerLook.Readiness(false, StoneJoints.Steep), SurfaceLayerLook.Readiness(true, StoneJoints.Steep),
            SurfaceLayerLook.Readiness(false, StoneJoints.Clump | (3 * StoneJoints.HangUnit))));
    }

    [Fact]
    public void The_pattern_gives_way_in_two_steps_by_sixty_percent_up_to_one_and_a_half_texels_a_pixel_and_the_rest_up_to_3_6()
    {
        // The rule of issue #1545, "Geänderte Regeln" (2026-12-26): up to 1.5 texels a pixel the pattern goes over into the
        // even patch by 60 % only, the rest between 1.8 and 3.6. In one step moss on the floor blurred from 5 m on.
        Assert.Equal(0f, SurfaceLayerLook.Calm(0.8f));           // every texel has a pixel of its own
        Assert.InRange(SurfaceLayerLook.Calm(1.1f), 0.2f, 0.5f);
        Assert.Equal(0.6f, SurfaceLayerLook.Calm(1.5f), 4);
        Assert.Equal(0.6f, SurfaceLayerLook.Calm(1.8f), 4);
        Assert.InRange(SurfaceLayerLook.Calm(2.7f), 0.75f, 0.85f);
        Assert.Equal(1f, SurfaceLayerLook.Calm(3.6f), 4);
        Assert.Equal(1f, SurfaceLayerLook.Calm(20f), 4);
    }

    [Fact]
    public void A_patch_is_strongest_in_its_middle_and_ends_at_its_reach()
    {
        var patch = SurfaceLayer.Round(SurfaceLayerKind.Moss, new Vector3(5f, 0f, 5f), 2f, 1f, 0.5f);

        Assert.Equal(1f, SurfaceLayerLook.Share(patch, patch.Position));
        Assert.InRange(SurfaceLayerLook.Share(patch, new Vector3(6.4f, 0f, 5f)), 0.1f, 0.9f);
        Assert.Equal(0f, SurfaceLayerLook.Share(patch, new Vector3(7f, 0f, 5f)));
        Assert.True(SurfaceLayerLook.Share(patch, new Vector3(5f, 2.5f, 5f)) > 0f);       // half as much counts upward
        Assert.Equal(0f, SurfaceLayerLook.Share(patch, new Vector3(5f, 4f, 5f)));
    }

    [Theory]
    [InlineData(RoomSide.North)]
    [InlineData(RoomSide.East)]
    [InlineData(RoomSide.South)]
    [InlineData(RoomSide.West)]
    public void Soot_rises_and_water_runs_down_on_every_side_of_a_room(RoomSide side)
    {
        // The middle of that wall of the room: a streak lies on it, not in the room before it.
        var place = side switch
        {
            RoomSide.North => new Vector3(6f, 1.5f, 2f),
            RoomSide.East => new Vector3(12f, 1.5f, 6f),
            RoomSide.South => new Vector3(6f, 1.5f, 10f),
            _ => new Vector3(2f, 1.5f, 6f),
        };
        var (front, along) = SurfaceLayerLook.Facing(side);
        var into = place + new Vector3(front.X, 0f, front.Y);
        Assert.False(IsWall(into));
        Assert.True(IsWall(place - new Vector3(front.X, 0f, front.Y)));

        var soot = SurfaceLayer.OnWall(SurfaceLayerKind.Soot, place, side, 1.6f, 1f);
        var water = SurfaceLayer.OnWall(SurfaceLayerKind.Water, place, side, 1.4f, 0.8f);
        Assert.True(Darker(soot, place + (Vector3.UnitY * 0.3f)) >= 2f);
        Assert.Equal(0f, Darker(soot, place - (Vector3.UnitY * 0.3f)));
        Assert.True(Darker(water, place - (Vector3.UnitY * 0.5f)) >= 1f);
        Assert.Equal(0f, Darker(water, place + (Vector3.UnitY * 0.4f)));

        foreach (var streak in new[] { soot, water })
        {
            var middle = place + (Vector3.UnitY * (streak.Kind == SurfaceLayerKind.Soot ? 0.4f : -0.4f));
            Assert.Equal(0f, Darker(streak, middle + (new Vector3(along.X, 0f, along.Y) * 2f)));
            Assert.Equal(0f, Darker(streak, middle + (new Vector3(front.X, 0f, front.Y) * 1.7f)));     // not on what stands in the room
            Assert.Equal(0f, Darker(streak, middle - (new Vector3(front.X, 0f, front.Y) * 0.8f)));
        }
    }

    [Fact]
    public void A_weaker_streak_darkens_less_and_more_strength_gives_whole_steps()
    {
        var place = new Vector3(2f, 1f, 6f);
        float At(float strength) => Darker(SurfaceLayer.OnWall(SurfaceLayerKind.Soot, place, RoomSide.West, 2f, 1f, strength), place + (Vector3.UnitY * 0.15f));

        Assert.True(At(0.4f) < At(1f));
        Assert.Equal(4f, SurfaceLayerLook.Darker(2f, 0f, SurfaceLayerLook.SootSteps, 0f));
        Assert.Equal(3f, SurfaceLayerLook.Darker(2f, 1f, SurfaceLayerLook.WaterSteps, 0f));
        Assert.Equal(0f, SurfaceLayerLook.Darker(-1f, 1f, SurfaceLayerLook.SootSteps, 0f));

        // Close by the dots break a border up, from afar it is even and soft.
        Assert.NotEqual(SurfaceLayerLook.Darker(0.18f, 0f, SurfaceLayerLook.SootSteps, 0f), SurfaceLayerLook.Darker(0.18f, 1f, SurfaceLayerLook.SootSteps, 0f));
        Assert.Equal(SurfaceLayerLook.Darker(0.18f, 0f, SurfaceLayerLook.SootSteps, 1f), SurfaceLayerLook.Darker(0.18f, 1f, SurfaceLayerLook.SootSteps, 1f));
    }

    // Steps darker on every texel of the floor (or ceiling) within 1.2 m of the middle of a damp patch, with its distance.
    private static List<(float Away, float Darker)> Damp(float strength = 1f, bool inJoint = false, float y = 0f)
    {
        var patch = SurfaceLayer.Round(SurfaceLayerKind.Damp, new Vector3(7f, y, 6f), 1f, strength);
        return
        [
            .. from row in Enumerable.Range(-76, 152)
               from column in Enumerable.Range(-76, 152)
               let texel = SurfaceTexel.At(Grid, new Vector3(7f + ((column + 0.5f) * Texel), y, 6f + ((row + 0.5f) * Texel)), y > 0f ? -Vector3.UnitY : Vector3.UnitY)
               let value = SurfaceLayerLook.DampAt(patch, texel.Centre, inJoint)
               select (Vector3.Distance(texel.Centre, patch.Position), value is { } damp ? SurfaceLayerLook.Darker(damp, texel.Dots(), SurfaceLayerLook.DampSteps, 0f) : 0f),
        ];
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(3.5f)]
    public void A_damp_patch_is_darker_stone_with_an_uneven_border_on_floor_and_ceiling(float y)
    {
        var texels = Damp(y: y);

        // Whole steps of the stone's row; a texel or two may hit the hair-thin blend between two of them.
        Assert.All(texels, each => Assert.InRange(each.Darker, 0f, 4f));
        Assert.InRange(texels.Count(each => each.Darker != MathF.Round(each.Darker)), 0, 5);
        Assert.True(texels.Where(each => each.Away < 0.4f).Average(each => each.Darker) > 3f);
        Assert.All(texels.Where(each => each.Away >= 0.99f), each => Assert.Equal(0f, each.Darker));  // it ends within its reach
        var border = texels.Where(each => each.Away is > 0.7f and < 0.8f).ToList();
        Assert.Contains(border, each => each.Darker == 0f);
        Assert.Contains(border, each => each.Darker >= 3f);
    }

    [Fact]
    public void A_weaker_damp_patch_is_smaller_and_lighter_and_a_joint_draws_water()
    {
        Assert.True(Damp(strength: 0.6f).Sum(each => each.Darker) < 0.8f * Damp().Sum(each => each.Darker));
        Assert.True(Damp(inJoint: true).Sum(each => each.Darker) > Damp().Sum(each => each.Darker));
    }

    [Fact]
    public void A_round_patch_is_no_streak() =>
        Assert.Throws<ArgumentException>(() => SurfaceLayerLook.StreakAt(SurfaceLayer.Round(SurfaceLayerKind.Moss, Vector3.One, 1f, 1f), Vector3.One));

    [Fact]
    public void A_texel_is_the_same_from_wherever_it_is_hit_and_knows_what_it_lies_on()
    {
        var wall = SurfaceTexel.At(Grid, new Vector3(2f, 1.001f, 5.001f), Vector3.UnitX);

        Assert.Equal(wall, SurfaceTexel.At(Grid, new Vector3(2f, 1.0155f, 5.0155f), Vector3.UnitX));
        Assert.NotEqual(wall, SurfaceTexel.At(Grid, new Vector3(2f, 1.0165f, 5.001f), Vector3.UnitX));
        Assert.Equal((true, false, false), (wall.IsWall, wall.IsFloor, wall.IsLedge));
        Assert.Equal(1f + (0.5f * Texel), wall.AboveFloor, 0.0001f);

        // Exactly on a border between texels, a hair to either side changes nothing.
        Assert.Equal(
            SurfaceTexel.At(Grid, new Vector3(2.00001f, 1.001f, 5.001f), Vector3.UnitX).X, SurfaceTexel.At(Grid, new Vector3(1.99999f, 1.001f, 5.001f), Vector3.UnitX).X);
        Assert.Equal(
            SurfaceTexel.At(Grid, new Vector3(2.00001f, 1.001f, 5.001f), Vector3.UnitX).Plane, SurfaceTexel.At(Grid, new Vector3(1.99999f, 1.001f, 5.001f), Vector3.UnitX).Plane);

        Assert.True(SurfaceTexel.At(Grid, new Vector3(5f, 0.5f, 5f), Vector3.UnitY).IsLedge);
        Assert.False(SurfaceTexel.At(Grid, new Vector3(5f, 0.028f, 5f), Vector3.UnitY).IsLedge);     // the flat pieces of a floor are floor
        var ceiling = SurfaceTexel.At(Grid, new Vector3(5f, 3.5f, 5f), -Vector3.UnitY);
        Assert.Equal((false, false), (ceiling.IsFloor, ceiling.IsWall));
    }

    [Fact]
    public void The_dot_pattern_repeats_every_four_texels_and_has_all_sixteen_steps()
    {
        var dots = Wall().Select(texel => (texel.X & 3, texel.Y & 3, Dots: texel.Dots())).Distinct().ToList();

        Assert.Equal(16, dots.Count);
        Assert.Equal(16, dots.Select(each => each.Dots).Distinct().Count());
        Assert.InRange(dots.Average(each => each.Dots), 0.499f, 0.501f);
        Assert.All(Wall(), texel => Assert.InRange(texel.Ragged(), -0.07f, 0.07f));
    }

    [Fact]
    public void Every_colour_is_a_step_of_the_main_palette_and_the_shader_has_the_same()
    {
        var shader = Shader();
        foreach (var (row, name, colours) in new[]
        {
            ("Moos", "mossRow", SurfaceLayerLook.Moss), ("Erde", "earthRow", SurfaceLayerLook.Earth), ("Stein", "stoneRow", SurfaceLayerLook.Stone),
        })
        {
            Assert.Equal(PaletteRow(row), colours);
            Assert.Contains(
                $"{name}[{colours.Count}]=vec3[{colours.Count}]({string.Join(',', colours.Select(c => $"vec3({c.R},{c.G},{c.B})"))});", shader, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void The_shader_has_the_same_numbers()
    {
        var shader = Shader();
        void Has(string text) => Assert.Contains(text, shader, StringComparison.Ordinal);

        Has($"layerTexels={N(SurfaceLayerLook.TexelsPerMetre)};");
        Has($"uint(v.x)*{SurfaceNoise.FactorX}u)^(uint(v.y)*{SurfaceNoise.FactorY}u)^(uint(v.z)*{SurfaceNoise.FactorZ}u)^(uint(seed)*{SurfaceNoise.FactorSeed}u)");
        Has($"h*={SurfaceNoise.FactorMix}u;");
        var first = N(SurfaceLayerLook.CalmFirst);
        Has($"calm={first}*smoothstep({N(SurfaceLayerLook.CalmFrom)},{N(SurfaceLayerLook.CalmTo)},texels)+(1.0-{first})*smoothstep({N(SurfaceLayerLook.CalmFarFrom)},{N(SurfaceLayerLook.CalmFarTo)},texels);");
        Has($"before<{N(SurfaceLayerLook.StreakBehind)}||before>{N(SurfaceLayerLook.StreakBefore)}");
        Has($"vec4({string.Join(',', SurfaceLayerLook.SootSteps.Select(N))})");
        Has($"vec4({string.Join(',', SurfaceLayerLook.WaterSteps.Select(N))})");
        Has($"vec4({string.Join(',', SurfaceLayerLook.DampSteps.Select(N))})");
        Assert.Equal(2, Regex.Count(shader, Regex.Escape($"(strength-{N(SurfaceLayerLook.EvenStrength)})*1.7")));
        Has($"texelFloor=n.y>{N(SurfaceTexel.FloorFrom)};texelWall=abs(n.y)<={N(SurfaceTexel.FloorFrom)};");
        Has($"texelLedge=texelFloor&&texelAbove>{N(SurfaceTexel.LedgeFrom)};");
        Has($"local,place*cellSize)-{N(Column.Radius)},0.0)");
        Has($"clamp(d,0.0,1.0)*{N(StoneJoints.MostHang)}*layerHash(");
        Has($"inthang=joint/{StoneJoints.HangUnit};");
    }

    [Fact]
    public void The_shader_has_the_same_formulas()
    {
        var shader = Shader();
        void Has(string text) => Assert.Contains(text, shader, StringComparison.Ordinal);

        Has("floatwater=min(1.0-abs(u+wind)/max(wide,0.001),clamp((place.w-down)/0.35,-1.0,1.0))+fine*0.8-weaker;");
        Has("floatsoot=1.0-abs(u+sway)/wide-to.y/place.w-max(before-0.3,0.0)*0.8+fine*0.9-weaker;");
        Has("floatwide=(0.16+0.34*to.y)*what.z;");
        Has("wide=what.z*0.725*clamp(1.0-0.5*down/place.w,0.0,1.0);");
        Has("(layerNoise(texelAt/0.4,61)*2.0-1.0)*0.95+(layerNoise(texelAt/0.14,62)*2.0-1.0)*0.55;");
        Has("floatdamp=min((0.8*place.w-away)/0.13,1.35)+uneven*min(place.w/0.5,1.0);");
        Has("damp=min(damp-(1.0-what.y)*1.5+(inJoint?0.12:0.0),(place.w-away)/0.05-0.35);");
        Has("layerNoise(texelAt/0.9,1)*0.65+layerNoise(texelAt/0.3,2)*0.35-0.5)*2.6");
        Has("layerNoise(texelAt/1.1,31)*0.65+layerNoise(texelAt/0.29,32)*0.35-0.5)*2.4");
        Has("0.55*(1.0-smoothstep(0.0,1.0,texelAbove))+0.3*clamp(1.0-texelNear.y/0.5,0.0,1.0):0.4*clamp(1.0-texelNear.x/0.6,0.0,1.0)+(texelLedge?0.35:0.0)");
        Has("floatlate=0.5*(1.0-layerReadiness(joint));returnsmoothstep(late-0.1,late+0.7,growth)*0.8;");
        Has("floatlate=0.35*(1.0-layerReadiness(joint));returnsmoothstep(late-0.15,late+0.45,growth)*0.85");
        Has("1.0-smoothstep(0.35,1.0,length((texelAt-place.xyz)*vec3(1.0,what.z,1.0))/place.w)");

        // SurfaceLayerGrid.Surroundings: the bits of a cell, and the niche of another room.
        Has("texelNear=layerNear(local,int(head.y)&15,(int(head.y)>>4)&31);");
        Has("intothers=int(head.y)>>13;vec2local=before.xz-vec2(cell)*cellSize;");
        Has("if(others!=0&&layerSide(local,others)<layerSide(local,(int(head.y)>>9)&15)){returnstone;}");
        Has("vec4away=vec4(local.x,cellSize-local.x,local.y,cellSize-local.y);floatnear=9.0;for(intk=0;k<4;k++){near=(sides&(1<<k))!=0?min(near,away[k]):near;}returnnear;");
    }

    [Fact]
    public void The_shader_touches_only_stone_and_only_in_a_level_with_layers()
    {
        // Without layers not a line of them runs, so the picture stays bit for bit what it was; and what is no stone keeps
        // its alpha of 255 (StoneJoints.None) and is left alone.
        var shader = Shader();

        Assert.Contains("if(surfaceLayers==1){vec3dpx=dFdx(fragPosition);", shader, StringComparison.Ordinal);
        Assert.Contains("if(texel.a<0.5){texel.rgb=layered(texel.rgb,int(texel.a*255.0+0.5),dpx,dpy,tx,ty);}", shader, StringComparison.Ordinal);
        Assert.Equal(2, Regex.Count(shader, @"layered\("));
    }

    private static bool IsWall(Vector3 point)
    {
        var (x, z) = Level.ToGrid(point.X, point.Z);
        return Room[x, z].IsSolid;
    }

    private static float Darker(SurfaceLayer streak, Vector3 point) => SurfaceLayerLook.StreakAt(streak, point) is { } value
        ? SurfaceLayerLook.Darker(value, 0.5f, streak.Kind == SurfaceLayerKind.Soot ? SurfaceLayerLook.SootSteps : SurfaceLayerLook.WaterSteps, 0f)
        : 0f;

    // The shader without comments and blanks.
    private static string Shader() => Regex.Replace(
        Regex.Replace(File.ReadAllText(RepositoryFiles.Find("assets/shaders/level.fs")), "//[^\n]*", string.Empty), @"\s+", string.Empty);

    private static string N(float value) => value.ToString("0.0##", CultureInfo.InvariantCulture);

    private static List<(byte R, byte G, byte B)> PaletteRow(string name)
    {
        using var palette = System.Text.Json.JsonDocument.Parse(File.ReadAllText(RepositoryFiles.Find("assets/palette/hauptpalette.json")));
        var rows = palette.RootElement.GetProperty("grund").EnumerateArray().Concat(palette.RootElement.GetProperty("akzent").EnumerateArray());
        var row = rows.Single(each => each.GetProperty("name").GetString() == name);
        return [.. row.GetProperty("farben").EnumerateArray().Select(c => (c[0].GetByte(), c[1].GetByte(), c[2].GetByte()))];
    }
}
