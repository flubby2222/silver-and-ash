using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Physics;

namespace SilverAndAsh.Core.World;

/// <summary>The fixed fittings of a level's rooms (issue #1585) that only the picture shows, in level cells and metres.</summary>
/// <param name="Tiles">The wall pieces.</param>
/// <param name="Niches">The niches; the level carries the holes of the deep ones.</param>
/// <param name="Pillars">The wall pillars.</param>
/// <param name="Models">Models and flames.</param>
public sealed record PlacedFittings(
    IReadOnlyList<WallTile> Tiles, IReadOnlyList<ExhibitWallNiche> Niches, IReadOnlyList<ExhibitWallPillar> Pillars,
    IReadOnlyList<FittedModel> Models)
{
    /// <summary>A level without fixed fittings.</summary>
    public static PlacedFittings None { get; } = new([], [], [], []);

    /// <summary>The holes the fittings put into the level.</summary>
    internal IReadOnlyCollection<WallCutout> Holes { get; init; } = [];

    /// <summary>The lights the fittings put into the level.</summary>
    internal IReadOnlyCollection<RoomLight> Lights { get; init; } = [];

    /// <summary>
    /// <paramref name="level"/> without the holes and lights of the fittings: the wall pieces of all rooms are rolled on it
    /// (<see cref="WallTilePlacement"/>), so a room with fittings moves no piece of another one.
    /// </summary>
    internal Level LeftOutOf(Level level) => Holes.Count + Lights.Count == 0
        ? level
        : level.WithWallCutouts(level.WallCutouts.Except(Holes)).WithLights(level.Lights().Except(Lights));
}

/// <summary>
/// Puts the fixed fittings of the room templates (issue #1585) into a generated level, as its last step. Nothing is
/// rolled, so no other room changes. The pieces at the gate move with the door the level really has; pieces that would
/// stand in or at a door are left out, each with its whole group.
/// </summary>
public static class RoomFittingsPlacement
{
    /// <summary>From this height above the floor on nothing is in the way of a door, in metres.</summary>
    public const float DoorHeight = Cell.DefaultCeilingHeight;

    // In front of the middle of a lit niche: how far from the wall and how high its light is, in metres.
    private const float NicheLightOut = 0.5f;
    private const float NicheLightHeight = 1.35f;

    // Shifts the flicker of each light against the one before, in ticks: no two flames breathe together.
    private const int PhaseStep = 7;

    // A model without a body whose origin lies closer than this to a door cell belongs to the wall that is gone there.
    private const float AtWall = 0.05f;

    /// <summary>A copy of <paramref name="generated"/> with the fittings of its rooms; the same one if no room has any.</summary>
    public static GeneratedLevel Place(GeneratedLevel generated)
    {
        ArgumentNullException.ThrowIfNull(generated);
        var level = generated.Level;
        var placed = new Collected();
        foreach (var room in generated.Rooms)
        {
            if (room.Fittings is { } fittings)
            {
                PlaceRoom(generated, room, fittings, placed);
            }
        }

        if (!placed.HasAny)
        {
            return generated;
        }

        var models = placed.Models.Select(model => placed.Niches.Any(niche => IsIn(niche, model)) ? model with { IsMirrored = false } : model).ToList();
        // The lights of props (issue #1446) do not count: they would shift the flicker of the fittings by where props stand.
        var before = level.Lights().Count - level.Props.Count(prop => prop.Light is not null);
        var lights = placed.Lights
            .Select((light, index) => new RoomLight(light.Position, light.Kind, (before + index) * PhaseStep)).ToList();
        return generated with
        {
            Level = level
                .WithWallCutouts([.. level.WallCutouts, .. placed.Holes])
                .WithSolids([.. level.Solids, .. models.Select(FittingSolid.Of).OfType<FittingSolid>()])
                // Behind all others (issue #1855): the silver of the props is rolled in the order of the level.
                .WithProps([.. level.Props, .. placed.Breakables.Select(prop => prop.ToProp())])
                .WithLights([.. level.Lights(), .. lights])
                .WithLayers([.. level.Layers(), .. placed.Layers])
                .WithStairsPlace(placed.Stairs),
            Fittings = new PlacedFittings(placed.Tiles, placed.Niches, placed.Pillars, models) { Holes = placed.Holes, Lights = lights },
        };
    }

    // Whether a model stands in the pocket of a niche. A niche and its filling look the same in a mirrored room, so what
    // stands in it must too - else the flames would burn beside their candles.
    private static bool IsIn(ExhibitWallNiche niche, FittedModel model)
    {
        var from = (model.Position - niche.Position) with { Y = 0f };
        return Vector3.Dot(from, niche.Facing) < 0f && from.Length() < Level.CellSize / 2f;
    }

    private static void PlaceRoom(GeneratedLevel generated, PlacedRoom room, RoomFittings fittings, Collected placed)
    {
        var level = generated.Level;
        var inLevel = fittings.Moved(FittingMove.By(room.X, room.Z));
        placed.Stairs ??= inLevel.Stairs;
        var atGate = FittingMove.By(0, 0);
        if (inLevel.Gate is { } gate)
        {
            var (x, z) = GateShift(generated, room, gate);
            atGate = FittingMove.By(x, z);
        }

        var doors = generated.Doors.Where(door => door.Joins(room.Index)).SelectMany(door => door.Cells).ToHashSet();
        var cells = new CellSet([.. room.FloorCells, .. doors]);
        var wall = inLevel.Looks.Count > 0 ? inLevel.Looks[0].Look.Wall : TextureVariant.A;
        foreach (var group in inLevel.Groups)
        {
            var here = group.AtGate ? group.Moved(atGate) : group;
            if (here.Pieces.All(piece => HasPlace(level, doors, piece)))
            {
                foreach (var piece in here.Pieces)
                {
                    placed.Add(level, wall, cells, piece);
                }
            }
        }
    }

    // How far the door of the level lies from the one the plan reckons with. Only a door of the same size in the same wall
    // is the gate.
    private static (int X, int Z) GateShift(GeneratedLevel generated, PlacedRoom room, FittedGate gate)
    {
        var alongX = gate.First.X != gate.Last.X;
        foreach (var door in generated.Doors.Where(door => door.Joins(room.Index)))
        {
            var cells = door.Cells;
            var (x, z) = (cells.Min(cell => cell.X) - Math.Min(gate.First.X, gate.Last.X), cells.Min(cell => cell.Z) - Math.Min(gate.First.Z, gate.Last.Z));
            if (cells.Count == gate.Cells && (alongX ? z == 0 : x == 0))
            {
                return (x, z);
            }
        }

        return (0, 0);
    }

    // Whether a piece may stand: its wall is there, and it is in the way of no door.
    private static bool HasPlace(Level level, HashSet<(int X, int Z)> doors, Fitting piece) => piece switch
    {
        FittedTile tile => IsWall(level, tile.X, tile.Z, tile.Side),
        FittedHole hole => IsWall(level, hole.X, hole.Z, hole.Side),
        FittedNiche niche => IsWall(level, niche.X, niche.Z, niche.Side) && NicheFits(level, niche),
        FittedPillar pillar => doors.All(door => Distance(Ground(door), pillar.Position) >= WallPillarShape.Width / 2f),
        FittedModel model => model.Position.Y >= DoorHeight || doors.All(door => IsClear(level, door, model)),
        FittedProp prop => doors.All(door => IsClear(level, door, prop.ToProp())),
        FittedLight light => light.Position.Y >= DoorHeight || doors.All(door => !Holds(ground: InFront(level, door), light.Position)),
        FittedLayer { Layer: { Side: not null } layer } => doors.All(door => Distance(Ground(door), layer.Position) > AtWall),
        _ => true,
    };

    // The frame of a niche reaches into the fields beside it: they must be plain wall too.
    private static bool NicheFits(Level level, FittedNiche niche)
    {
        var (dx, dz) = niche.Side is RoomSide.North or RoomSide.South ? (1, 0) : (0, 1);
        return IsWall(level, niche.X - dx, niche.Z - dz, niche.Side) && IsWall(level, niche.X + dx, niche.Z + dz, niche.Side);
    }

    private static bool IsWall(Level level, int x, int z, RoomSide side)
    {
        var behind = WallTilePlacement.Behind(x, z, side);
        return !level[x, z].IsSolid && level[behind.X, behind.Z].IsSolid;
    }

    // Nothing solid and nothing a person brought in front of a door; no piece of a wall that is gone. Slabs and dirt on the
    // floor in front of it are in nobody's way.
    private static bool IsClear(Level level, (int X, int Z) door, FittedModel model)
    {
        if (Distance(Ground(door), model.Position) <= AtWall)
        {
            return false;
        }

        var inFront = InFront(level, door);
        return FittingSolid.Of(model) is { } solid
            ? solid.Shape.Foot >= DoorHeight || !Overlap(inFront, solid.Shape.Ground)
            : model.Kind == FittedModelKind.Stone || !Holds(inFront, model.Position);
    }

    private static bool IsClear(Level level, (int X, int Z) door, Prop prop) =>
        Distance(Ground(door), new Vector3(prop.Centre.X, prop.Foot, prop.Centre.Y)) > AtWall && !Overlap(InFront(level, door), prop.Ground);

    private static GroundBox Ground((int X, int Z) cell)
    {
        var corner = new Vector2(cell.X, cell.Z) * Level.CellSize;
        return new GroundBox(corner, corner + new Vector2(Level.CellSize));
    }

    // The door cell and the open cells right before and behind it.
    private static GroundBox InFront(Level level, (int X, int Z) door)
    {
        var ground = Ground(door);
        foreach (var (x, z) in ((int X, int Z)[])[(0, -1), (0, 1), (-1, 0), (1, 0)])
        {
            if (!level[door.X + x, door.Z + z].IsSolid)
            {
                ground = ground.Around(Ground((door.X + x, door.Z + z)));
            }
        }

        return ground;
    }

    private static bool Holds(GroundBox ground, Vector3 point) =>
        point.X > ground.Min.X && point.X < ground.Max.X && point.Z > ground.Min.Y && point.Z < ground.Max.Y;

    private static bool Overlap(GroundBox a, GroundBox b) =>
        a.Max.X > b.Min.X && b.Max.X > a.Min.X && a.Max.Y > b.Min.Y && b.Max.Y > a.Min.Y;

    private static float Distance(GroundBox ground, Vector3 point)
    {
        var at = new Vector2(point.X, point.Z);
        return Vector2.Distance(at, Vector2.Clamp(at, ground.Min, ground.Max));
    }

    // The pieces that stand, sorted by who asks for them.
    private sealed class Collected
    {
        public List<WallTile> Tiles { get; } = [];

        public List<ExhibitWallNiche> Niches { get; } = [];

        public List<ExhibitWallPillar> Pillars { get; } = [];

        public List<FittedModel> Models { get; } = [];

        public List<FittedProp> Breakables { get; } = [];

        public List<WallCutout> Holes { get; } = [];

        public List<FittedLight> Lights { get; } = [];

        public List<SurfaceLayer> Layers { get; } = [];

        public Vector2? Stairs { get; set; }

        public bool HasAny => Stairs is not null ||
            Tiles.Count + Niches.Count + Pillars.Count + Models.Count + Breakables.Count + Holes.Count + Lights.Count + Layers.Count > 0;

        public void Add(Level level, TextureVariant wall, CellSet room, Fitting piece)
        {
            switch (piece)
            {
                case FittedTile tile:
                    Tiles.Add(new WallTile(tile.X, tile.Z, tile.Side, tile.Kind));
                    break;
                case FittedNiche niche:
                    AddNiche(level, wall, niche);
                    break;
                case FittedPillar pillar:
                    Pillars.Add(PillarOf(level, wall, pillar));
                    break;
                case FittedHole hole:
                    Holes.Add(new WallCutout(hole.X, hole.Z, hole.Side, hole.From, hole.To, hole.Bottom, hole.Top));
                    break;
                case FittedModel model:
                    Models.Add(model);
                    break;
                case FittedProp prop:
                    Breakables.Add(prop);
                    break;
                case FittedLight light:
                    Lights.Add(light);
                    break;
                case FittedLayer layer:
                    Layers.Add(layer.Layer.Within(room));
                    break;
            }
        }

        private void AddNiche(Level level, TextureVariant wall, FittedNiche niche)
        {
            var (position, facing, size) = WallNicheShape.Place(level, niche.X, niche.Z, niche.Side);
            Niches.Add(new ExhibitWallNiche(wall, size, position, facing) { Form = niche.Form, Filling = niche.Filling });
            if (WallNicheShape.Cutout(niche.Form, niche.X, niche.Z, niche.Side) is { } hole)
            {
                Holes.Add(hole);
            }

            if (niche.IsLit)
            {
                Lights.Add(new FittedLight(RoomLightKind.Candelabrum, position + (facing * NicheLightOut) + new Vector3(0f, NicheLightHeight, 0f)));
            }
        }

        // On the border of two cells, unlike the pillars of the showroom: the room says where its bays end.
        private static ExhibitWallPillar PillarOf(Level level, TextureVariant wall, FittedPillar pillar)
        {
            var facing = WallDecor.Axes(pillar.Side).Facing;
            var cell = level.CellAt(pillar.Position + (facing * (Level.CellSize / 2f)));
            return new ExhibitWallPillar(wall, cell.CeilingHeight - cell.FloorHeight, pillar.Position with { Y = cell.FloorHeight }, facing);
        }
    }
}
