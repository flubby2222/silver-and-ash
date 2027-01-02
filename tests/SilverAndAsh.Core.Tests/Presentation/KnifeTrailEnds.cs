using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Where the trail of a knife that hit somebody ends in the picture (issue #1875), in real worlds: of hits the enemy survives
/// and of deadly ones, with one or more ticks in each picture. For the tests and for <c>tools/SilverAndAsh.KnifeSeat</c>.
/// </summary>
internal static class KnifeTrailEnds
{
    // A knife seen for fewer ticks than this has no way yet that could bend.
    private const int FewestTicks = 3;
    private const int ThrowsPerWorld = 12;
    private const int Calm = 90;

    /// <summary>One hit.</summary>
    /// <param name="End">Where the trail ends in the picture.</param>
    /// <param name="Seat">Where the knife sits in the first picture after the hit; null if it was deadly.</param>
    /// <param name="Knee">How far the end is beside the way the knife was last drawn on in flight, if that goes straight on (metres).</param>
    /// <param name="PlainKnee">The same for a knife that stays on its line to the end, as before issue #1875.</param>
    /// <param name="Bent">How far beside its line the knife was last drawn in flight (metres).</param>
    public sealed record Ending(Vector3 End, Vector3? Seat, float Knee, float PlainKnee, float Bent);

    /// <summary>
    /// Up to <paramref name="wanted"/> hits at <paramref name="enemy"/>, each in a world of its own; the same ones for the same
    /// <paramref name="seed"/>. <paramref name="deadly"/>: the enemies have the health they have in the game, and the hit that
    /// kills counts; otherwise the first hit counts, and nobody dies.
    /// </summary>
    public static IEnumerable<Ending> Of(
        string enemy, bool awake, bool deadly, int ticksPerPicture, int wanted, int seed, float error, Func<string, string> modelFile)
    {
        var (random, found) = (new Random(seed), 0);
        for (var shot = 0; shot < wanted * 4 && found < wanted; shot++)
        {
            var world = KnifeThrows.World(enemy, awake, shot % 2 == 0 ? 6 : 10, seed + shot, mortal: deadly);
            if (new Filmed(world, ticksPerPicture, modelFile).Throw(random, error, deadly, Calm + random.Next(120)) is { } ending)
            {
                found++;
                yield return ending;
            }
        }
    }

    // A world with its picture.
    private sealed class Filmed
    {
        private readonly GameWorld _world;
        private readonly int _ticksPerPicture;
        private readonly EnemiesAsDrawn _enemies;
        private readonly KnivesAsDrawn _knives;
        private readonly KnivesAsDrawn _plain;
        private readonly int _slot;
        private int _ticks;

        // Where each knife sat in the last picture.
        private readonly Dictionary<int, Vector3> _seats = [];

        // The knife in flight after the last tick: its number, how it was drawn, and for how many ticks it has flown.
        private int? _id;
        private TrailHead? _head;
        private TrailHead? _plainHead;
        private int _flown;
        private bool _turned;

        // The hit of this tick, and whether its target is dead.
        private (KnifeStuck Hit, bool Killed)? _hit;

        public Filmed(GameWorld world, int ticksPerPicture, Func<string, string> modelFile)
        {
            (_world, _ticksPerPicture) = (world, ticksPerPicture);
            _enemies = new EnemiesAsDrawn(world, modelFile);
            _knives = new KnivesAsDrawn(_enemies.Figures);
            _plain = new KnivesAsDrawn(_enemies.Figures, bends: false);
            _slot = KnifeThrows.Take(world);
        }

        // Throws until a hit counts; null if none does.
        public Ending? Throw(Random random, float error, bool deadly, int calm)
        {
            var every = SimulationClock.SecondsToTicks(_world.Balance.ThrowingKnives.Cooldown) + 2;
            var last = calm + (ThrowsPerWorld * every);
            while (_ticks < last)
            {
                // Aimed just before the tick of the throw; the picture may begin a tick before that.
                for (var tick = 0; tick < _ticksPerPicture; tick++)
                {
                    var throws = _ticks >= calm && (_ticks - calm) % every == 0 && KnifeThrows.Aim(_world, random, error);
                    Tick(throws);
                }

                Show();
                if (_hit is not { } hit)
                {
                    continue;
                }

                // Another knife on its way, or this one just off a wall: no telling which trail is which, or no way to go straight on.
                var clear = !_turned && _id == hit.Hit.KnifeId && _knives.Trails.Count == 1;
                if (hit.Killed == deadly && _flown >= FewestTicks && clear)
                {
                    return Ended(hit.Hit);
                }

                if (hit.Killed || !deadly)
                {
                    return null;
                }

                _hit = null;
            }

            return null;
        }

        private Ending? Ended(KnifeStuck hit)
        {
            var seat = _seats.TryGetValue(hit.KnifeId, out var point) ? point : (Vector3?)null;
            var (head, plainHead) = (_head!.Value, _plainHead!.Value);

            // One tick more, and the trail has run into its end.
            Tick(throws: false);
            Show();
            var (end, plainEnd) = (EndOf(_knives.Trails), EndOf(_plain.Trails));
            return new Ending(end, seat, Beside(head, end), Beside(plainHead, plainEnd), Vector3.Distance(head.Point, plainHead.Point));
        }

        private void Tick(bool throws)
        {
            _world.Tick(PlayerInput.None with { SelectSlot = _ticks++ == 0 ? _slot : null, Shoot = throws });
            _enemies.Tick();
            _knives.Tick(_world);
            _plain.Tick(_world);
            if (_world.Events.OfType<KnifeStuck>().FirstOrDefault(stuck => stuck.TargetId is not null) is { } hit)
            {
                _hit = (hit, _world.StuckKnives.All(knife => knife.Id != hit.KnifeId));
                _turned = _world.Events.OfType<KnifeRicocheted>().Any();
            }

            if (_world.FlyingKnives.Count > 0 && _hit is null)
            {
                var id = _world.FlyingKnives[0].Id;
                _flown = _id == id ? _flown + 1 : 1;
                _id = id;
                _head = _knives.Trails.Head(id, 1f);
                _plainHead = _plain.Trails.Head(id, 1f);
            }
        }

        // One picture, in the order of the game: the enemies, the knives, their trails.
        private void Show()
        {
            _enemies.Draw();
            _seats.Clear();
            foreach (var held in _world.StuckKnives)
            {
                if (_knives.Stuck(held) is not null)
                {
                    _seats[held.Id] = _knives.Seat(held)!.Value.Point;
                }
            }

            _knives.Shown();
            _plain.Shown();
            _enemies.Figures.Finish();
        }

        // The pieces come from the thing backwards, each of them cut from back to front.
        private static Vector3 EndOf(FlightTrails trails)
        {
            var pieces = trails.Pieces(1f);
            return pieces.TakeWhile(piece => piece.Opacity == pieces[0].Opacity).Last().To;
        }

        private static float Beside(TrailHead head, Vector3 end) => Vector3.Cross(end - head.Point, head.Direction).Length();
    }
}
