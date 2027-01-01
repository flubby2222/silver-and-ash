using System.Numerics;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// The props of this world (issue #1443): the hits they take from the players' weapons and dashes (GameWorld.Dash.cs) -
/// never from an enemy -, how they break, what silver they held and how what stood on them falls. All of it happens within
/// a tick. A prop that never breaks only reports the hit, to be heard (issue #1535).
/// </summary>
public sealed partial class GameWorld
{
    // A bullet or a knife ends just in front of the surface it met; this far further on lies inside the prop.
    private const float IntoSurface = 0.002f;

    private readonly List<PropPiece> _props = [];

    /// <summary>Every prop of the level with its state: standing, damaged, broken or falling. Their ids are their places here.</summary>
    public IReadOnlyList<PropPiece> Props => _props;

    // Issue #1443: one piece for every prop, and what silver it holds - planned now, in the order of the level, so that the
    // same seed gives the same silver in whatever order they are broken. Each with the chance of its kind (issue #1814),
    // and each with the same two draws whatever that chance is: a changed one does not move its neighbours' silver.
    private void PlanProps(int seed)
    {
        var random = SeedStreams.Start(SeedStream.PropSilver, seed);
        var values = Balance.Props;
        foreach (var prop in _standingLevel.Props)
        {
            var found = random.NextDouble() < values.SilverChances.Of(prop.Kind);
            var silver = random.Next(values.SilverMin, values.SilverMax + 1);
            var hits = prop.Kind.Breaks ? values.HitsToBreak.Of(prop.Kind) : int.MaxValue;
            _props.Add(new PropPiece(_props.Count, prop, hits, found && prop.Kind.Breaks ? silver : 0));
        }
    }

    // The piece that stands as this prop, if it can be broken.
    private PropPiece? BreakableAt(Prop prop) =>
        _props.FirstOrDefault(piece => piece.IsStanding && piece.Prop.Kind.Breaks && piece.Prop == prop);

    // The breakable prop in whose body a shot or a knife ended, coming along `direction`.
    private PropPiece? PropStruckAt(Vector3 point, Vector3 direction)
    {
        var inside = point + (direction * IntoSurface);
        var prop = Level.Props.FirstOrDefault(candidate => candidate.Kind.Breaks && candidate.Contains(inside));
        return prop is null ? null : BreakableAt(prop);
    }

    // The prop that never breaks in whose body a shot or a knife ended, coming along `direction` (issue #1535).
    private PropPiece? LastingPropAt(Vector3 point, Vector3 direction)
    {
        var inside = point + (direction * IntoSurface);
        return _props.FirstOrDefault(piece => piece.IsStanding && !piece.Prop.Kind.Breaks && piece.Prop.Contains(inside));
    }

    /// <summary>
    /// A swing of <paramref name="attacker"/> hits every prop it reaches once - of the breakable ones that stand on one
    /// another only one, the one aimed at: otherwise a wide blow would take a whole stack at once and nothing would ever
    /// fall.
    /// </summary>
    private void StrikePropsWithMelee(MeleeSwung swing, Player attacker)
    {
        var values = Balance.Melee(swing.Weapon);
        var forward = Vector3.Normalize(swing.Direction);
        var reached = new List<(PropPiece Piece, Vector3 Spot)>();
        foreach (var piece in _props.Where(piece => piece.IsStanding))
        {
            if (!PropStrike.Reaches(Level, swing.Origin, forward, piece.Prop, values, out var spot))
            {
                continue;
            }

            if (piece.Prop.Kind.Breaks)
            {
                reached.Add((piece, spot));
            }
            else
            {
                // At once, while everything still stands: what is broken by this blow guards it to the end.
                StrikeProp(piece, spot, forward, swing.Weapon, attacker);
            }
        }

        foreach (var (piece, spot) in OnePerStack(reached, swing.Origin, forward))
        {
            StrikeProp(piece, spot, forward, swing.Weapon, attacker);
        }
    }

    // Of each group of props standing on one another the one aimed at: the first the line of sight enters, else the one
    // closest to it by angle.
    private static List<(PropPiece Piece, Vector3 Spot)> OnePerStack(List<(PropPiece Piece, Vector3 Spot)> reached, Vector3 eye, Vector3 forward)
    {
        var groups = new List<List<(PropPiece Piece, Vector3 Spot)>>();
        foreach (var hit in reached)
        {
            var joined = groups.Where(group => group.Any(other =>
                PropStrike.RestsOn(hit.Piece.Prop, other.Piece.Prop) || PropStrike.RestsOn(other.Piece.Prop, hit.Piece.Prop))).ToList();
            var merged = joined.SelectMany(group => group).Append(hit).ToList();
            groups.RemoveAll(joined.Contains);
            groups.Add(merged);
        }

        return groups.Select(group => group
                .OrderBy(hit => PropStrike.AimedAt(eye, forward, hit.Piece.Prop) ?? float.MaxValue)
                .ThenByDescending(hit => Vector3.Dot(forward, Vector3.Normalize(Middle(hit.Piece.Prop) - eye)))
                .First())
            .OrderBy(hit => hit.Piece.Id)
            .ToList();
    }

    private static Vector3 Middle(Prop prop) => new(prop.Centre.X, (prop.Foot + prop.Top) / 2f, prop.Centre.Y);

    /// <summary>
    /// For the test pictures: <paramref name="piece"/> takes up to <paramref name="hits"/> hits of the blade at once, on its
    /// near side along <paramref name="direction"/>. Everything follows as from a swing in play.
    /// </summary>
    internal void HitAtOnce(PropPiece piece, int hits, Vector3 direction)
    {
        var ground = piece.Prop.Ground;
        for (var hit = 0; hit < hits && piece.IsStanding && piece.Prop.Kind.Breaks; hit++)
        {
            var spot = Middle(piece.Prop) - (direction * ((ground.Max.Y - ground.Min.Y) / 2f))
                + new Vector3(hit * (ground.Max.X - ground.Min.X) * 0.25f, 0f, 0f);
            StrikeProp(piece, spot, direction, WeaponKind.SilverBlade, Player);
        }
    }

    /// <summary>
    /// One hit of <paramref name="weapon"/> (null: of a dash) on a standing prop, at <paramref name="spot"/>, along
    /// <paramref name="direction"/>.
    /// </summary>
    private void StrikeProp(PropPiece piece, Vector3 spot, Vector3 direction, WeaponKind? weapon, Player attacker)
    {
        // Already gone in this tick (two knives at once, say).
        if (!piece.IsStanding)
        {
            return;
        }

        if (!piece.Prop.Kind.Breaks)
        {
            // A dash that runs into it is no blow: nothing to see or to hear.
            if (weapon is { } blow)
            {
                _events.Add(new PropStruck(piece.Id, attacker.Id, piece.Prop, spot, direction, blow) { Place = spot });
            }

            return;
        }

        piece.Mark(spot, direction, weapon, Ticks);
        if (piece.Condition == PropCondition.Broken)
        {
            BreakProp(piece, spot, weapon, attacker);
            return;
        }

        _events.Add(new PropDamaged(piece.Id, attacker.Id, piece.Prop, spot, piece.HitDirection, weapon, piece.Hits) { Place = spot });
    }

    // It leaves the level for good, gives its silver, and what stood on it starts to fall.
    private void BreakProp(PropPiece piece, Vector3 spot, WeaponKind? weapon, Player attacker)
    {
        RemoveProp(piece.Prop);
        GoToPieces(piece, spot, weapon, attacker);
        StartFalls(piece.HitDirection);
    }

    private void GoToPieces(PropPiece piece, Vector3 spot, WeaponKind? weapon, Player? attacker)
    {
        var prop = piece.Prop;
        _events.Add(new PropBroken(piece.Id, attacker?.Id, prop, spot, piece.HitDirection, weapon) { Place = spot });
        Drop(LootKind.Silver, piece.Silver, new Vector3(prop.Centre.X, prop.Foot, prop.Centre.Y));
    }

    // Everything that stands on nothing now - and then what stood on that - leaves the level and falls.
    private void StartFalls(Vector3 blow)
    {
        while (_props.FirstOrDefault(piece => piece.IsStanding && !IsSupported(piece.Prop)) is { } piece)
        {
            var from = piece.Prop;
            RemoveProp(from);
            var values = Balance.Props;
            var to = PropLanding.Of(Level, from, blow, values.FallDistance, BodiesInTheWayOfAFall(), FallingTargets(), DoorCells());
            var fall = new PropFall(
                from, to, Ticks, SimulationClock.SecondsToTicks(values.FallDelay), SimulationClock.SecondsToTicks(values.FallTime));
            piece.Fall = fall;
            _events.Add(new PropFalling(piece.Id, fall) { Place = new Vector3(from.Centre.X, from.Foot, from.Centre.Y) });
        }
    }

    private bool IsSupported(Prop prop)
    {
        if (prop.Kind.Hangs)
        {
            return true;
        }

        var (x, z) = Level.ToGrid(prop.Centre.X, prop.Centre.Y);
        return prop.Foot <= Level.CellCenter(x, z).Y + IntoSurface || Level.Props.Any(other => PropStrike.RestsOn(prop, other));
    }

    private List<CylinderBody> BodiesInTheWayOfAFall() => Players.Select(player => player.Body)
        .Concat(Targets.Where(target => target.IsHittable).Select(target => target.Body))
        .Concat(StandingChests.Select(chest => chest.RoundBody))
        .Concat(WellBodies)
        .ToList();

    private List<Prop> FallingTargets() => _props.Where(piece => piece.Fall is not null).Select(piece => piece.Fall!.Value.To).ToList();

    private HashSet<(int X, int Z)> DoorCells() => _doors.SelectMany(door => door.Cells).Select(cell => (cell.X, cell.Z)).ToHashSet();

    // The falls that are over, the lower ones first: the prop stands again, where it came down - or breaks on the body it
    // comes down on (issue #1737), which feels nothing of it.
    private void LandFallingProps()
    {
        var landing = _props
            .Where(piece => piece.Fall is { } fall && Ticks >= fall.LandTick)
            .OrderBy(piece => piece.Fall!.Value.To.Foot).ThenBy(piece => piece.Id)
            .ToList();
        var shattered = new List<PropPiece>();
        foreach (var piece in landing)
        {
            var to = piece.Fall!.Value.To;

            // What it was to come down on has just broken on a body: it falls on from there and takes its time, or it
            // would be in that body within the same tick.
            if (shattered.Find(other => PropStrike.RestsOn(to, other.Prop)) is { } gone)
            {
                Stand(piece, to);
                StartFalls(gone.HitDirection);
                continue;
            }

            var (x, z) = Level.ToGrid(to.Centre.X, to.Centre.Y);
            var floor = Level.CellCenter(x, z).Y;

            // What it was to come down on may be gone by now.
            if (to.Foot > floor && !Level.Props.Any(other => PropStrike.RestsOn(to, other)))
            {
                to = PropLanding.StraightDown(Level, to, []);
            }

            if (to.Kind.Breaks && PropLanding.BodyUnder(to, Players, Enemies) is { } body)
            {
                piece.Prop = to;
                var middle = new Vector3(to.Centre.X, 0f, to.Centre.Y);
                piece.Shatter(WhereTheBodyMeets(to, body.Position, body.Height), middle - body.Position, Ticks);
                GoToPieces(piece, piece.Marks[^1], weapon: null, attacker: null);
                shattered.Add(piece);
                continue;
            }

            Stand(piece, to);
            _events.Add(new PropLanded(piece.Id, to) { Place = new Vector3(to.Centre.X, to.Foot, to.Centre.Y) });
        }
    }

    private void Stand(PropPiece piece, Prop at)
    {
        piece.Prop = at;
        piece.Fall = null;
        PlaceProp(at);
        LiftLootOnto(at);
    }

    // What lies where a prop has come down would be hidden in it (issue #1856) - silver, keys, consumables, weapons and
    // items alike: it comes to lie on top, where a player sees it and gets it. It falls again once the prop is gone.
    // What flies to a player or hovers over its chest does not lie, and stays where it is.
    private void LiftLootOnto(Prop prop)
    {
        foreach (var loot in _loot.Where(loot => !loot.IsFlying && Buries(prop, loot.Position)))
        {
            loot.LiftTo(prop.Top);
        }

        foreach (var pickup in _pickups.Where(pickup => Buries(prop, pickup.Position)))
        {
            pickup.LiftTo(prop.Top);
        }

        foreach (var drop in _equipmentDrops.Where(drop => !drop.Hovers && Buries(prop, drop.Position)))
        {
            drop.LiftTo(prop.Top);
        }
    }

    private static bool Buries(Prop prop, Vector3 place) =>
        place.Y >= prop.Foot - IntoSurface && place.Y < prop.Top
        && place.X > prop.Ground.Min.X && place.X < prop.Ground.Max.X && place.Z > prop.Ground.Min.Y && place.Z < prop.Ground.Max.Y;
}
