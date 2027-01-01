using System.Numerics;
using SilverAndAsh.Core.Physics;

namespace SilverAndAsh.Core.World;

/// <summary>
/// A level: a grid of <see cref="Cell"/>s on the ground plane plus the player's start.
/// Grid coordinates: <c>x</c> = column (world X axis), <c>z</c> = row (world Z axis).
/// World positions are in metres; the grid starts at the world origin.
/// </summary>
public sealed class Level
{
    /// <summary>Edge length of one cell in metres.</summary>
    public const float CellSize = 2f;

    private readonly Cell[,] _cells;

    private readonly List<(int X, int Z)> _dummyCells;
    private readonly List<(int X, int Z)> _ghoulCells;
    private readonly List<(int X, int Z)> _batCells;
    private readonly List<(int X, int Z)> _bossCells;
    private readonly List<(int X, int Z)> _wardenCells;
    private readonly List<(int X, int Z)> _skeletonCells;

    /// <summary>
    /// Creates a level. <paramref name="cells"/> is indexed as [x, z]. <paramref name="dummyCells"/> are the grid
    /// positions of training dummies (optional).
    /// </summary>
    public Level(
        Cell[,] cells, int playerStartX, int playerStartZ,
        IEnumerable<(int X, int Z)>? dummyCells = null, IEnumerable<(int X, int Z)>? ghoulCells = null,
        IEnumerable<(int X, int Z)>? batCells = null, IEnumerable<(int X, int Z)>? bossCells = null,
        IEnumerable<(int X, int Z)>? wardenCells = null, IEnumerable<(int X, int Z)>? skeletonCells = null)
    {
        ArgumentNullException.ThrowIfNull(cells);
        _cells = (Cell[,])cells.Clone();
        Width = cells.GetLength(0);
        Depth = cells.GetLength(1);

        RequireAtLeastOneCell();
        RequireCeilingsAboveFloors();
        RequireWalkableStart(playerStartX, playerStartZ);

        PlayerStartX = playerStartX;
        PlayerStartZ = playerStartZ;

        _dummyCells = RequireWalkable(dummyCells, "Training dummies must stand on walkable cells inside the level.", nameof(dummyCells));
        _ghoulCells = RequireWalkable(ghoulCells, "Ghouls must start on walkable cells inside the level.", nameof(ghoulCells));
        _batCells = RequireWalkable(batCells, "Bats must start above walkable cells inside the level.", nameof(batCells));
        _wardenCells = RequireWalkable(wardenCells, "Crypt wardens must start on walkable cells inside the level.", nameof(wardenCells));
        _skeletonCells = RequireWalkable(skeletonCells, "Crossbow skeletons must start on walkable cells inside the level.", nameof(skeletonCells));
        _bossCells = RequireWalkable(bossCells, "A boss must start on a walkable cell inside the level.", nameof(bossCells));
    }

    private void RequireAtLeastOneCell()
    {
        if (Width == 0 || Depth == 0)
        {
            throw new ArgumentException("A level needs at least one cell.", "cells");
        }
    }

    private void RequireCeilingsAboveFloors()
    {
        foreach (var cell in _cells)
        {
            // Also catches cells that were never filled in (default value: floor = ceiling = 0).
            if (!cell.IsSolid && cell.CeilingHeight <= cell.FloorHeight)
            {
                throw new ArgumentException("Every walkable cell needs a ceiling above its floor.", "cells");
            }
        }
    }

    private void RequireWalkableStart(int x, int z)
    {
        if (!IsWalkable(x, z))
        {
            throw new ArgumentException("The player must start on a walkable cell inside the level.");
        }
    }

    /// <summary>Copies a figure list (none means empty) and checks that each place is a walkable cell inside the level.</summary>
    private List<(int X, int Z)> RequireWalkable(IEnumerable<(int X, int Z)>? places, string message, string parameter)
    {
        var list = places?.ToList() ?? [];
        foreach (var (x, z) in list)
        {
            if (!IsWalkable(x, z))
            {
                throw new ArgumentException(message, parameter);
            }
        }

        return list;
    }

    private bool IsWalkable(int x, int z) => IsInside(x, z) && !this[x, z].IsSolid;

    /// <summary>World positions where the crypt wardens start (issue #335): centres of their cells, on the floor.</summary>
    public IReadOnlyList<System.Numerics.Vector3> WardenPositions => _wardenCells.Select(cell => CellCenter(cell.X, cell.Z)).ToList();

    /// <summary>World positions where the crossbow skeletons start (issue #334): centres of their cells, on the floor.</summary>
    internal IReadOnlyList<System.Numerics.Vector3> SkeletonPositions => _skeletonCells.Select(cell => CellCenter(cell.X, cell.Z)).ToList();

    /// <summary>World positions where bosses start (Gorm, 'T'): centres of their cells, on the floor.</summary>
    public IReadOnlyList<System.Numerics.Vector3> BossPositions => _bossCells.Select(cell => CellCenter(cell.X, cell.Z)).ToList();

    /// <summary>World positions where the ghouls start: centres of their cells, on the floor.</summary>
    /// <summary>Floor positions of the cells where bats start (they hover above them).</summary>
    public IReadOnlyList<System.Numerics.Vector3> BatPositions => _batCells.Select(cell => CellCenter(cell.X, cell.Z)).ToList();

    public IReadOnlyList<System.Numerics.Vector3> GhoulPositions => _ghoulCells.Select(cell => CellCenter(cell.X, cell.Z)).ToList();

    /// <summary>World positions of the training dummies' feet: centres of their cells, on the floor.</summary>
    public IReadOnlyList<System.Numerics.Vector3> DummyPositions => _dummyCells.Select(cell => CellCenter(cell.X, cell.Z)).ToList();

    /// <summary>Number of cells along the X axis.</summary>
    public int Width { get; }

    /// <summary>Number of cells along the Z axis.</summary>
    public int Depth { get; }

    /// <summary>Grid column of the player's start cell.</summary>
    public int PlayerStartX { get; }

    /// <summary>Grid row of the player's start cell.</summary>
    public int PlayerStartZ { get; }

    /// <summary>World position of the player's feet at the start: centre of the start cell, on its floor.</summary>
    public Vector3 PlayerStartPosition => CellCenter(PlayerStartX, PlayerStartZ);

    /// <summary>
    /// The cell at grid position (x, z). Everything outside the level counts as wall,
    /// so nobody can ever leave the map.
    /// </summary>
    public Cell this[int x, int z] => IsInside(x, z) ? _cells[x, z] : Cell.Wall;

    /// <summary>
    /// The cells that are not the same in <paramref name="other"/>, row by row (outside a level is wall). None if only
    /// something else has changed, a prop or a column that is gone: then whatever is made of the cells alone still holds.
    /// </summary>
    public IEnumerable<(int X, int Z)> CellsThatDiffer(Level other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return Differing();

        // Plain loops: a fight asks this for every prop that breaks, and a level has thousands of cells.
        IEnumerable<(int X, int Z)> Differing()
        {
            var (width, depth) = (Math.Max(Width, other.Width), Math.Max(Depth, other.Depth));
            for (var z = 0; z < depth; z++)
            {
                for (var x = 0; x < width; x++)
                {
                    if (this[x, z] != other[x, z])
                    {
                        yield return (x, z);
                    }
                }
            }
        }
    }

    /// <summary>
    /// A copy of this level with some cells replaced - start and figures stay. Levels never change themselves,
    /// so a world that opens a door gets a new level instead.
    /// </summary>
    public Level WithCells(IEnumerable<(int X, int Z, Cell Cell)> changes)
    {
        ArgumentNullException.ThrowIfNull(changes);
        var cells = (Cell[,])_cells.Clone();
        foreach (var (x, z, cell) in changes)
        {
            if (!IsInside(x, z))
            {
                throw new ArgumentException($"Cell {x}/{z} lies outside the level.", nameof(changes));
            }

            cells[x, z] = cell;
        }

        return new Level(cells, PlayerStartX, PlayerStartZ, _dummyCells, _ghoulCells, _batCells, _bossCells, _wardenCells, _skeletonCells)
        {
            WallCutouts = WallCutouts,
            Solids = Solids,
            PlacedLights = PlacedLights,
            PlacedLayers = PlacedLayers,
            StairsPlace = StairsPlace,
        };
    }

    /// <summary>
    /// The holes left in wall faces for models set into the wall (issue #553, <see cref="LevelGeometry"/>). Only the
    /// picture: cells, walking, collision, sight and shots do not know them. A hole whose wall a later copy no longer has
    /// (the cell closed, the cell behind opened) or that no longer fits under its cell's ceiling is simply not drawn.
    /// </summary>
    public IReadOnlyList<WallCutout> WallCutouts { get; private init; } = [];

    /// <summary>A copy of this level with <paramref name="cutouts"/> as its holes in wall faces (cells, start and figures stay).</summary>
    /// <exception cref="ArgumentException">
    /// If a hole is not in front of a wall of an open cell, does not lie within the cell's side and clear height, or a
    /// side has two holes.
    /// </exception>
    public Level WithWallCutouts(IEnumerable<WallCutout> cutouts)
    {
        ArgumentNullException.ThrowIfNull(cutouts);
        var list = cutouts.ToList();
        foreach (var cutout in list)
        {
            CheckCutout(cutout);
        }

        if (list.Select(cutout => (cutout.X, cutout.Z, cutout.Side)).Distinct().Count() != list.Count)
        {
            throw new ArgumentException("A wall side can have at most one hole.", nameof(cutouts));
        }

        return new Level(_cells, PlayerStartX, PlayerStartZ, _dummyCells, _ghoulCells, _batCells, _bossCells, _wardenCells, _skeletonCells)
        {
            WallCutouts = list,
            Solids = Solids,
            PlacedLights = PlacedLights,
            PlacedLayers = PlacedLayers,
            StairsPlace = StairsPlace,
        };
    }

    /// <summary>
    /// Everything solid that stands in the level besides its walls (issue #694): the <see cref="Columns"/>, the
    /// <see cref="Stairs"/>, the <see cref="Props"/>, the <see cref="Portals"/> and any other <see cref="ILevelSolid"/>. Walking, shots, sight, the
    /// search for a free place and way-finding ask this list and no certain kind, so a new solid in it is known to them
    /// all. A body is pushed out in this order; the portals are the last, right before the walls.
    /// </summary>
    internal IReadOnlyList<ILevelSolid> Solids
    {
        get => _solids;
        private init
        {
            _solids = [.. value.OrderBy(PushOrder)];
            Columns = [.. _solids.OfType<Column>()];
            Portals = [.. _solids.OfType<BossPortal>()];
            Stairs = [.. _solids.OfType<StairsBody>()];
            Props = [.. _solids.OfType<Prop>()];
            _solidsByCell = new SolidIndex(_solids);
            StraightWayCircles = [.. _solids.Select(solid => solid.StraightWayCircle).OfType<GroundCircle>()];
        }
    }

    /// <summary>
    /// Every <see cref="ILevelSolid.StraightWayCircle"/> of the <see cref="Solids"/> (issue #1495): the few round solids way-finding
    /// keeps clear of, so that it need not ask hundreds of props for theirs.
    /// </summary>
    internal IReadOnlyList<GroundCircle> StraightWayCircles { get; private init; } = [];

    private readonly List<ILevelSolid> _solids = [];
    private readonly SolidIndex _solidsByCell = new([]);

    /// <summary>
    /// Those of <see cref="Solids"/> that may hold a point of the cell at (<paramref name="worldX"/>,
    /// <paramref name="worldZ"/>), in the same order (issue #1007): what the steps of rays and straight ways ask, so a tick
    /// costs no more the more props the rest of the level has.
    /// </summary>
    internal IReadOnlyList<ILevelSolid> SolidsAt(float worldX, float worldZ)
    {
        var (x, z) = ToGrid(worldX, worldZ);
        return _solidsByCell.At(x, z);
    }

    /// <summary><see cref="SolidsAt"/> for the cell itself.</summary>
    internal IReadOnlyList<ILevelSolid> SolidsInCell(int x, int z) => _solidsByCell.At(x, z);

    /// <summary>
    /// A copy of this level with <paramref name="solids"/> as all of its <see cref="Solids"/> (cells, start, figures and
    /// holes stay). To add one, pass the old ones with it; to take one away while the game runs, pass the others - a level
    /// never changes itself.
    /// </summary>
    /// <exception cref="ArgumentException">If one is null, or a column, portal, staircase or prop does not stand where one can.</exception>
    internal Level WithSolids(IEnumerable<ILevelSolid> solids)
    {
        ArgumentNullException.ThrowIfNull(solids);
        var list = solids.ToList();
        foreach (var solid in list)
        {
            CheckPlace(solid, nameof(solids));
        }

        return new Level(_cells, PlayerStartX, PlayerStartZ, _dummyCells, _ghoulCells, _batCells, _bossCells, _wardenCells, _skeletonCells)
        {
            WallCutouts = WallCutouts,
            Solids = list,
            PlacedLights = PlacedLights,
            PlacedLayers = PlacedLayers,
            StairsPlace = StairsPlace,
        };
    }

    private static int PushOrder(ILevelSolid solid) => solid switch
    {
        Column => 0,
        StairsBody => 1,
        BossPortal => 3,
        _ => 2,
    };

    // This level with solids as its only ones of their kind; those of other kinds stay.
    private Level WithKind<TSolid>(IEnumerable<TSolid> solids, string parameter)
        where TSolid : ILevelSolid
    {
        ArgumentNullException.ThrowIfNull(solids, parameter);
        var list = solids.Cast<ILevelSolid>().ToList();
        foreach (var solid in list)
        {
            CheckPlace(solid, parameter);
        }

        return new Level(_cells, PlayerStartX, PlayerStartZ, _dummyCells, _ghoulCells, _batCells, _bossCells, _wardenCells, _skeletonCells)
        {
            WallCutouts = WallCutouts,
            Solids = [.. Solids.Where(solid => solid is not TSolid), .. list],
            PlacedLights = PlacedLights,
            PlacedLayers = PlacedLayers,
            StairsPlace = StairsPlace,
        };
    }

    private void CheckPlace(ILevelSolid? solid, string parameter)
    {
        switch (solid)
        {
            case null:
                throw new ArgumentException("A solid of the level must not be null.", parameter);
            case Column column when !IsOnOpenCell(column.X, column.Z):
                throw new ArgumentException($"The column at {column.X}/{column.Z} m does not stand on an open cell.", parameter);
            case StairsBody stairs when !IsOnOpenCell(stairs.X, stairs.Z):
                throw new ArgumentException($"The staircase at {stairs.X}/{stairs.Z} m does not stand on an open cell.", parameter);
            case TeleporterBody body when !IsOnOpenCell(body.X, body.Z) || !float.IsFinite(body.Floor):
                throw new ArgumentException($"The teleporter at {body.X}/{body.Z} m does not stand on an open cell.", parameter);
            case BossPortal portal when !IsInside(portal.X, portal.Z) || !float.IsFinite(portal.Floor):
                throw new ArgumentException($"The portal at {portal.X}/{portal.Z} m does not lie inside the level.", parameter);
            case Prop prop when !StandsInTheOpen(prop):
                throw new ArgumentException(
                    $"The {prop.Kind.Name} at {prop.Centre.X}/{prop.Centre.Y} m, foot at {prop.Foot} m, reaches into a wall or the floor.", parameter);
        }
    }

    // Every cell under the prop is open, and its foot is not below the floor of one (a hair is rounding). Of one that lies
    // flat only the cell of its middle is asked.
    private bool StandsInTheOpen(Prop prop) =>
        IsInside(prop.Centre.X, prop.Centre.Y) && float.IsFinite(prop.Foot)
        && (prop.Kind.LiesFlat ? [ToGrid(prop.Centre.X, prop.Centre.Y)] : PropWays.CellsUnder(prop))
            .All(cell => !this[cell.X, cell.Z].IsSolid && this[cell.X, cell.Z].FloorHeight <= prop.Foot + 0.001f);

    private bool IsOnOpenCell(float worldX, float worldZ) =>
        IsInside(worldX, worldZ) && !CellAt(new Vector3(worldX, 0f, worldZ)).IsSolid;

    // True if the point (worldX, worldZ) is finite and lies inside the level.
    private bool IsInside(float worldX, float worldZ)
    {
        var (x, z) = ToGrid(worldX, worldZ);
        return float.IsFinite(worldX) && float.IsFinite(worldZ) && IsInside(x, z);
    }

    /// <summary>
    /// The free-standing columns (issue #539), those of <see cref="Solids"/>. Unlike <see cref="WallCutouts"/> they are solid: walking
    /// (<see cref="Physics.CharacterCollision"/>), sight and shots (<see cref="Physics.LineOfSight.IsInsideGeometry"/>)
    /// stop at them. The cells they stand on stay open - way-finding plans round them (<see cref="Pathfinder"/>), and
    /// <see cref="Physics.ColumnDetour"/> leads past their edge.
    /// </summary>
    public IReadOnlyList<Column> Columns { get; private init; } = [];

    /// <summary>
    /// A copy of this level with <paramref name="columns"/> as its columns (cells, start, figures and holes stay). Only
    /// checks that each stands on an open cell; whether it leaves enough room is <see cref="ColumnPlacement"/>'s rule.
    /// </summary>
    /// <exception cref="ArgumentException">If a column's middle is not a finite point on an open cell of the level.</exception>
    public Level WithColumns(IEnumerable<Column> columns) => WithKind(columns, nameof(columns));

    /// <summary>The column whose circle holds <paramref name="point"/> (any height), or null.</summary>
    public Column? ColumnAt(Vector3 point)
    {
        // By index: foreach over the interface would make a new enumerator each time (issue #661).
        for (var i = 0; i < Columns.Count; i++)
        {
            if (Columns[i].Contains(point))
            {
                return Columns[i];
            }
        }

        return null;
    }

    /// <summary>
    /// The stone portals of the boss doors (issue #598), those of <see cref="Solids"/>. Like <see cref="Columns"/> they are
    /// solid: walking, sight and shots stop at their stone; the door cells they frame stay open, and way-finding leads
    /// through the middle of their opening (<see cref="Pathfinder"/>).
    /// </summary>
    public IReadOnlyList<BossPortal> Portals { get; private init; } = [];

    /// <summary>A copy of this level with <paramref name="portals"/> as its boss portals (cells, start, figures, holes and columns stay).</summary>
    /// <exception cref="ArgumentException">If a portal's middle is not a finite point inside the level.</exception>
    public Level WithPortals(IEnumerable<BossPortal> portals) => WithKind(portals, nameof(portals));

    /// <summary>
    /// The bodies of spiral staircases standing in the level (issue #1001: the one of the boss room, once it rises), those
    /// of <see cref="Solids"/>. Like <see cref="Columns"/> they are solid - walking, sight and shots stop at them - but they
    /// are not part of the level's picture: the staircase draws itself. The cells they stand on stay open.
    /// </summary>
    public IReadOnlyList<StairsBody> Stairs { get; private init; } = [];

    /// <summary>A copy of this level with <paramref name="stairs"/> as its staircases (cells, start, figures, holes, columns and portals stay).</summary>
    /// <exception cref="ArgumentException">If a staircase's middle is not a finite point on an open cell of the level.</exception>
    public Level WithStairs(IEnumerable<StairsBody> stairs) => WithKind(stairs, nameof(stairs));

    /// <summary>The staircase whose circle holds <paramref name="point"/> (any height), or null.</summary>
    public StairsBody? StairsAt(Vector3 point)
    {
        for (var i = 0; i < Stairs.Count; i++)
        {
            if (Stairs[i].Contains(point))
            {
                return Stairs[i];
            }
        }

        return null;
    }

    /// <summary>
    /// The props standing in the level (issue #1007), those of <see cref="Solids"/>. Each stops walking, shots and sight as
    /// far as its <see cref="PropKind"/> says; the cells they stand on stay open.
    /// </summary>
    public IReadOnlyList<Prop> Props { get; private init; } = [];

    /// <summary>
    /// A copy of this level with <paramref name="props"/> as its props (cells, start, figures, holes and all other solids
    /// stay). Only checks that each stands in the open; the gaps it leaves are for whoever places it: closed or wide enough
    /// for every figure. The lights of props (<see cref="Prop.Light"/>) come and go with them: those of a prop no longer
    /// there are taken out of <see cref="Lights"/>, those of a new one put in; all other lights stay.
    /// </summary>
    /// <exception cref="ArgumentException">If a prop reaches into a wall, below the floor or out of the level.</exception>
    public Level WithProps(IEnumerable<Prop> props)
    {
        ArgumentNullException.ThrowIfNull(props);
        var list = props.ToList();
        var level = WithKind(list, nameof(props));
        var gone = Props.Except(list).Select(prop => prop.Light).OfType<RoomLight>().ToHashSet();
        var added = list.Except(Props).Select(prop => prop.Light).OfType<RoomLight>().ToList();
        return gone.Count == 0 && added.Count == 0
            ? level
            : level.WithLights([.. level.Lights().Where(light => !gone.Contains(light)), .. added]);
    }

    /// <summary>
    /// Where a way through cell (<paramref name="x"/>, <paramref name="z"/>) goes: its middle, but in a doorway framed by
    /// a boss portal the middle of the portal's opening (<see cref="BossPortal.PassagePoint"/>).
    /// </summary>
    public Vector3 WayPoint(int x, int z)
    {
        foreach (var portal in Portals)
        {
            if (portal.Frames(x, z))
            {
                return portal.PassagePoint(x, z) with { Y = this[x, z].FloorHeight };
            }
        }

        return CellCenter(x, z);
    }

    // Not a property: the showroom's recording (issue #588) lists the public properties of a level.
    private IReadOnlyList<RoomLight> PlacedLights { get; init; } = [];

    /// <summary>The fixed lights of the level (issue #1409): torches, candles and the like. None in a level without them.</summary>
    public IReadOnlyList<RoomLight> Lights() => PlacedLights;

    /// <summary>
    /// A copy of this level with <paramref name="lights"/> as all of its lights (cells, start, figures, holes and solids
    /// stay). To add one, pass the old ones with it. Lights are only for the picture: they block and hurt nothing.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// If a light does not stand in an open cell between floor and ceiling, at least <see cref="RoomLight.Clearance"/> from
    /// every wall, or there are more than <see cref="RoomLight.MostPerLevel"/>.
    /// </exception>
    public Level WithLights(IEnumerable<RoomLight> lights)
    {
        ArgumentNullException.ThrowIfNull(lights);
        var list = lights.ToList();
        if (list.Count > RoomLight.MostPerLevel)
        {
            throw new ArgumentException($"A level holds at most {RoomLight.MostPerLevel} lights, not {list.Count}.", nameof(lights));
        }

        foreach (var light in list)
        {
            CheckLight(light);
        }

        return new Level(_cells, PlayerStartX, PlayerStartZ, _dummyCells, _ghoulCells, _batCells, _bossCells, _wardenCells, _skeletonCells)
        {
            WallCutouts = WallCutouts,
            Solids = Solids,
            PlacedLights = list,
            PlacedLayers = PlacedLayers,
            StairsPlace = StairsPlace,
        };
    }

    private void CheckLight(RoomLight light)
    {
        var at = light.Position;
        var clear = float.IsFinite(at.Y) && IsOnOpenCell(at.X, at.Z)
            && IsOnOpenCell(at.X - RoomLight.Clearance, at.Z) && IsOnOpenCell(at.X + RoomLight.Clearance, at.Z)
            && IsOnOpenCell(at.X, at.Z - RoomLight.Clearance) && IsOnOpenCell(at.X, at.Z + RoomLight.Clearance);
        var cell = clear ? CellAt(at) : default;
        if (!clear || at.Y < cell.FloorHeight || at.Y > cell.CeilingHeight)
        {
            throw new ArgumentException($"The light at {at.X}/{at.Y}/{at.Z} m does not stand in an open cell, clear of the walls.", nameof(light));
        }
    }

    // Not a property either, for the same reason as the lights.
    private IReadOnlyList<SurfaceLayer> PlacedLayers { get; init; } = [];

    /// <summary>The moss, earth, soot and water on the stone of the level (issue #1585), in the order they were put in. None in a level without them.</summary>
    public IReadOnlyList<SurfaceLayer> Layers() => PlacedLayers;

    /// <summary>
    /// A copy of this level with <paramref name="layers"/> as all of its layers (cells, start, figures, holes, solids and
    /// lights stay). To add one, pass the old ones with it. Layers are only for the picture: they block and hurt nothing.
    /// </summary>
    /// <exception cref="ArgumentException">If the place of a layer lies outside the level.</exception>
    public Level WithLayers(IEnumerable<SurfaceLayer> layers)
    {
        ArgumentNullException.ThrowIfNull(layers);
        var list = layers.ToList();
        foreach (var layer in list)
        {
            if (!IsInside(layer.Position.X, layer.Position.Z) || layer.Reach <= 0f)
            {
                throw new ArgumentException($"The {layer.Kind} at {layer.Position.X}/{layer.Position.Z} m does not lie inside the level.", nameof(layers));
            }
        }

        return new Level(_cells, PlayerStartX, PlayerStartZ, _dummyCells, _ghoulCells, _batCells, _bossCells, _wardenCells, _skeletonCells)
        {
            WallCutouts = WallCutouts,
            Solids = Solids,
            PlacedLights = PlacedLights,
            PlacedLayers = list,
            StairsPlace = StairsPlace,
        };
    }

    /// <summary>
    /// Where the staircase of the boss room rises (issue #1813), in metres on the ground plane, if the fittings of the room
    /// name a place (<see cref="RoomFittings.Stairs"/>): a corner of four cells, whose ceiling is open for it
    /// (<see cref="LevelGeometry"/>). Null: in the middle cell. Asked by <see cref="Gameplay.Stairs.PlaceIn"/>.
    /// </summary>
    internal Vector2? StairsPlace { get; private init; }

    /// <summary>A copy of this level whose staircase rises at <paramref name="place"/> (everything else stays).</summary>
    internal Level WithStairsPlace(Vector2? place) =>
        new(_cells, PlayerStartX, PlayerStartZ, _dummyCells, _ghoulCells, _batCells, _bossCells, _wardenCells, _skeletonCells)
        {
            WallCutouts = WallCutouts,
            Solids = Solids,
            PlacedLights = PlacedLights,
            PlacedLayers = PlacedLayers,
            StairsPlace = place,
        };

    private void CheckCutout(WallCutout cutout)
    {
        var (x, z) = (cutout.X, cutout.Z);
        var (dx, dz) = cutout.Behind;
        if (!IsInside(x, z) || this[x, z].IsSolid || !this[x + dx, z + dz].IsSolid)
        {
            throw new ArgumentException($"Cell {x}/{z} is no open cell with a wall on its {cutout.Side} side.", nameof(cutout));
        }

        var clear = this[x, z].CeilingHeight - this[x, z].FloorHeight;
        if (!(cutout.From >= 0f && cutout.From < cutout.To && cutout.To <= CellSize
            && cutout.Bottom >= 0f && cutout.Bottom < cutout.Top && cutout.Top <= clear))
        {
            throw new ArgumentException($"The hole at cell {x}/{z} does not lie within its wall face.", nameof(cutout));
        }
    }

    /// <summary>
    /// A copy of this level with these ghouls, bats and bosses instead of its own (cells, start and dummies stay).
    /// Without <paramref name="bossCells"/> it has no boss.
    /// </summary>
    public Level WithEnemies(
        IEnumerable<(int X, int Z)> ghoulCells, IEnumerable<(int X, int Z)> batCells, IEnumerable<(int X, int Z)>? bossCells = null,
        IEnumerable<(int X, int Z)>? wardenCells = null, IEnumerable<(int X, int Z)>? skeletonCells = null) =>
        new(_cells, PlayerStartX, PlayerStartZ, _dummyCells, ghoulCells, batCells, bossCells, wardenCells, skeletonCells)
        {
            WallCutouts = WallCutouts,
            Solids = Solids,
            PlacedLights = PlacedLights,
            PlacedLayers = PlacedLayers,
            StairsPlace = StairsPlace,
        };

    /// <summary>True if (x, z) is a grid position inside the level.</summary>
    public bool IsInside(int x, int z) => x >= 0 && x < Width && z >= 0 && z < Depth;

    /// <summary>
    /// Grid position of the cell that contains the world position (worldX, worldZ).
    /// Uses Floor instead of a plain cast, so that e.g. -0.5 m lands in cell -1 (outside), not in cell 0.
    /// </summary>
    public static (int X, int Z) ToGrid(float worldX, float worldZ) =>
        ((int)MathF.Floor(worldX / CellSize), (int)MathF.Floor(worldZ / CellSize));

    /// <summary>The cell that contains a world position (height is ignored).</summary>
    public Cell CellAt(Vector3 worldPosition)
    {
        var (x, z) = ToGrid(worldPosition.X, worldPosition.Z);
        return this[x, z];
    }

    /// <summary>World position of the centre of a cell, at its floor height.</summary>
    public Vector3 CellCenter(int x, int z) =>
        new((x + 0.5f) * CellSize, this[x, z].FloorHeight, (z + 0.5f) * CellSize);
}
