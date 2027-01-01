using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;
using Xunit.Abstractions;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #1797: the damage of a tier comes at once. Hit by hit over the whole way of a game: the inputs of a player, the
/// ticks of the <see cref="GameWorld"/> with <see cref="Balance.Default"/>'s weapons and combo, and the damage numbers as
/// the game feeds them, which wait for the blade to arrive and for what flies. Blade and ranged weapon in turn, hits 1 to
/// 11: each one does - and shows - what the tier it brings the combo to gives.
/// </summary>
public class ComboHitSeriesTests(ITestOutputHelper output)
{
    private const int Hits = 11;

    private static readonly PlayerInput Melee = PlayerInput.None with { Melee = true };
    private static readonly PlayerInput Shoot = PlayerInput.None with { Shoot = true };

    public static TheoryData<WeaponKind, WeaponHand> Pairs()
    {
        var pairs = new TheoryData<WeaponKind, WeaponHand>();
        var ranged = new[]
        {
            WeaponKind.Pistol, WeaponKind.Rifle, WeaponKind.Blunderbuss, WeaponKind.StakeCrossbow, WeaponKind.ThrowingKnives,
        };
        foreach (var weapon in ranged)
        {
            pairs.Add(weapon, WeaponHand.Melee);
            pairs.Add(weapon, WeaponHand.Ranged);
        }

        return pairs;
    }

    [Theory]
    [MemberData(nameof(Pairs))]
    public void Every_hit_does_and_shows_the_damage_of_its_own_tier(WeaponKind ranged, WeaponHand first) =>
        Series(new Game(ranged), ranged, first);

    // Issue #1028: a shot that only just misses still hits, in the body. It counts for the combo and has its damage like
    // any other, also the one that reaches a tier. The blunderbuss has no width and so no such hit.
    [Theory]
    [InlineData(WeaponKind.Pistol, WeaponHand.Melee)]
    [InlineData(WeaponKind.Pistol, WeaponHand.Ranged)]
    [InlineData(WeaponKind.Rifle, WeaponHand.Melee)]
    [InlineData(WeaponKind.Rifle, WeaponHand.Ranged)]
    [InlineData(WeaponKind.StakeCrossbow, WeaponHand.Melee)]
    [InlineData(WeaponKind.StakeCrossbow, WeaponHand.Ranged)]
    [InlineData(WeaponKind.ThrowingKnives, WeaponHand.Melee)]
    [InlineData(WeaponKind.ThrowingKnives, WeaponHand.Ranged)]
    public void A_shot_that_only_grazes_counts_and_has_the_damage_of_its_tier(WeaponKind ranged, WeaponHand first)
    {
        // The proof that it is a graze: a shot without width, aimed the same way, misses.
        var exact = new Game(ranged, grazes: true, width: false);
        Assert.Empty(exact.Hit(WeaponHand.Ranged).Dealt);

        Series(new Game(ranged, grazes: true), ranged, first);
    }

    private void Series(Game game, WeaponKind ranged, WeaponHand first)
    {
        var series = new List<string>();
        for (var hit = 1; hit <= Hits; hit++)
        {
            var hand = (hit - 1) % 2 == 0 ? first : first == WeaponHand.Melee ? WeaponHand.Ranged : WeaponHand.Melee;
            var weapon = hand == WeaponHand.Melee ? Balance.Default.Blade.Damage : Pellet(ranged);

            var (dealt, healthLost, shown) = game.Hit(hand);

            Assert.Equal(hit, game.Player.Combo.Hits);

            // Every pellet of the shot on its own, each with the whole bonus of this hit.
            var expected = (int)MathF.Round(weapon * (1f + ShareOf(hit)), MidpointRounding.AwayFromZero);
            Assert.NotEmpty(dealt);
            Assert.All(dealt, damage => Assert.Equal(expected, damage));
            Assert.Equal(dealt.Sum(), healthLost);
            Assert.Equal(dealt.Sum(), shown);
            if (ShareOf(hit) > 0f)
            {
                Assert.True(expected > weapon, $"hit {hit}: the bonus rounds away ({weapon} -> {expected})");
            }

            series.Add($"{hit} {hand}: {dealt.Count} x {expected} = {shown}");
        }

        output.WriteLine($"{ranged}, first {first}: {string.Join(" | ", series)}");
    }

    private static int Pellet(WeaponKind ranged) => ranged switch
    {
        WeaponKind.Pistol => Balance.Default.Pistol.Damage,
        WeaponKind.Rifle => Balance.Default.Rifle.Damage,
        WeaponKind.Blunderbuss => Balance.Default.Blunderbuss.Damage,
        WeaponKind.StakeCrossbow => Balance.Default.StakeCrossbow.Damage,
        _ => Balance.Default.ThrowingKnives.Damage,
    };

    private static float ShareOf(int hit)
    {
        var combo = Balance.Default.Combo;
        return hit >= combo.ThirdTierHits ? combo.ThirdTierDamage
            : hit >= combo.SecondTierHits ? combo.SecondTierDamage
            : hit >= combo.FirstTierHits ? combo.FirstTierDamage
            : 0f;
    }

    // One crypt warden in front of a player, who looks level at its middle and stays. It holds out, stands still and has
    // its shield turned off, so the weapons' own damage arrives; everything else is the standard.
    private sealed class Game
    {
        private readonly GameWorld _world;
        private readonly HitStop _hitStop;
        private readonly HeldBlows _blows;
        private readonly HeldImpacts _impacts;
        private readonly DamageNumbers _numbers = new();
        private readonly Vector3? _beside;

        // With `grazes` the shots are aimed just past the warden, by half the width of the weapon; `width` off takes that
        // width away.
        public Game(WeaponKind ranged, bool grazes = false, bool width = true)
        {
            var balance = Balance.Default with
            {
                CryptWarden = Balance.Default.CryptWarden with
                {
                    MaxHealth = 1_000_000, SightRange = 0.1f, Speed = 0.001f, HitReach = 0.01f, RingTriggerRange = 0.01f,
                    KnockbackFactor = 0f, FrontDamageFactor = 1f,
                },
                ShotWidths = width ? Balance.Default.ShotWidths : new ShotWidthsBalance
                {
                    Pistol = new(), Rifle = new(), Blunderbuss = new(), StakeCrossbow = new(), ThrowingKnives = new(),
                },
            };
            _world = new GameWorld(LevelParser.Parse("P\n.").WithEnemies([], [], null, [(0, 1)]), 0, balance);
            Player.Equip(0, ranged);
            _hitStop = new HitStop(Player.Id, HitStopSettings.Default);
            _blows = new HeldBlows(Player.Id);
            _impacts = new HeldImpacts(_hitStop);
            if (grazes)
            {
                _beside = Beside(_world.CryptWardens[0], Balance.Default.ShotWidths.Of(ranged).Enemies / 2f);
            }
        }

        // Level with the eyes, so far to the side that a straight line passes the widest body of the warden there at `gap`.
        private Vector3 Beside(IEnemy warden, float gap)
        {
            var eye = Player.EyePosition;
            var body = warden.ShotBodies.Where(shot => shot.Position.Y <= eye.Y && shot.Position.Y + shot.Height >= eye.Y)
                .MaxBy(shot => shot.Radius);
            var to = new Vector3(body.Position.X - eye.X, 0f, body.Position.Z - eye.Z);
            var pass = body.Radius + gap;
            var aside = to.Length() * pass / MathF.Sqrt(to.LengthSquared() - (pass * pass));
            return new Vector3(body.Position.X, eye.Y, body.Position.Z) + (Vector3.Normalize(Vector3.Cross(Vector3.UnitY, to)) * aside);
        }

        public Player Player => _world.Player;

        // Waits until the hand is ready, strikes with it and waits until what it did has arrived in the picture: the damage
        // of each hit, the health the warden lost and the sum of the numbers that appeared.
        public (List<int> Dealt, int HealthLost, int Shown) Hit(WeaponHand hand)
        {
            // As in the game: a pull at an empty magazine starts the reload, and the combo gives its time (issue #1593).
            if (hand == WeaponHand.Ranged && Player.Ranged.Magazine.Rounds == 0)
            {
                Tick(Shoot, [], out _);
                Assert.True(Player.Ranged.Magazine.IsReloading);
            }

            var idle = 0;
            while (!(hand == WeaponHand.Melee
                ? Player.MeleeCooldown.IsReady
                : Player.Ranged.Cooldown.IsReady && !Player.Ranged.Magazine.IsReloading) || idle < 1)
            {
                Tick(PlayerInput.None, [], out _);
                Assert.True(++idle < 600, "the hand never got ready");
            }

            var warden = _world.CryptWardens[0];
            var before = warden.Health;
            var dealt = new List<int>();
            var shown = 0;

            if (_beside is { } beside)
            {
                // The blade is swung at the warden, the shot goes just past it.
                PhotoStudio.Face(Player, hand == WeaponHand.Ranged ? beside : warden.Body.Position with { Y = Player.EyePosition.Y });
            }

            // Press, then let go: the blade strikes on letting go.
            Tick(hand == WeaponHand.Melee ? Melee : Shoot, dealt, out var appeared);
            shown += appeared;

            // Well past any flight and any swing, and short of what ends the combo.
            for (var tick = 0; tick < SimulationClock.TicksPerSecond * 2 / 3; tick++)
            {
                Tick(PlayerInput.None, dealt, out appeared);
                shown += appeared;
            }

            return (dealt, before - warden.Health, shown);
        }

        private void Tick(PlayerInput input, List<int> dealt, out int appeared)
        {
            _world.Tick(input);
            dealt.AddRange(_world.Events.OfType<CryptWardenHit>().Select(hit => hit.Damage));

            // As RunEvents reads a tick.
            var toImpact = HitStop.SecondsToImpact(Player.Melee, Player.MeleeCooldown.DurationTicks * SimulationClock.SecondsPerTick);
            _blows.Read(_world, toImpact);
            foreach (var enemyId in _blows.Doomed)
            {
                _hitStop.Stand(enemyId, toImpact);
            }

            var shown = _impacts.Read(_blows.Shown);
            foreach (var gameEvent in _world.Events)
            {
                _hitStop.OnEvent(gameEvent, toImpact);
            }

            _numbers.Tick(_world, shown, _blows);
            appeared = _numbers.Current.Where(number => number.Age == 0).Sum(number => number.Amount);
        }
    }
}
