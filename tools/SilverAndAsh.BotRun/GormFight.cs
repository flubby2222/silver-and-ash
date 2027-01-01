using System.Globalization;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.BotRun;

/// <summary>How a bot of mode "gorm" fights him (issue #1877).</summary>
internal enum GormWay
{
    /// <summary>In front of him, both hands in turn, never out of the way of anything (<see cref="FrontBot"/>).</summary>
    Stand,

    /// <summary>In front of him, jumping and dodging where it stands (<see cref="FrontBot"/>).</summary>
    InPlace,

    /// <summary>As <see cref="InPlace"/>, but it also steps out from under a falling stone.</summary>
    Step,

    /// <summary>As <see cref="InPlace"/>, but it reads the hammer only once the wave rolls, as <see cref="Bot"/> does.</summary>
    Late,

    /// <summary>The bot of "fight --room boss/great-hall" with both hands (<see cref="FightBot"/>).</summary>
    Bot,

    /// <summary>That bot, but it never breaks the combo: no swing while the ranged hand is next (<see cref="ComboHands.Keep"/>).</summary>
    Strict,
}

/// <summary>The two weapons of a run.</summary>
internal readonly record struct GormSet(WeaponKind Melee, WeaponKind Ranged)
{
    public string Name => $"{Melee}+{Ranged}";
}

/// <summary>
/// What happened in one of Gorm's two phases. Only single values, so that two runs of the same seed compare equal.
/// </summary>
/// <param name="Ticks">Ticks of the fight in this phase.</param>
/// <param name="Taken">Damage the player took.</param>
/// <param name="Dealt">Damage Gorm took.</param>
/// <param name="Stucks">How often his club stuck.</param>
/// <param name="StuckDealt">Of <paramref name="Dealt"/>, what fell while the club stuck.</param>
/// <param name="TierSum">The combo tier, added up tick by tick (divided by <paramref name="Ticks"/> it is the mean).</param>
/// <param name="TopTierTicks">Ticks at the highest tier (3).</param>
internal readonly record struct GormPhase(long Ticks, int Taken, int Dealt, int Stucks, int StuckDealt, long TierSum, long TopTierTicks)
{
    public static GormPhase operator +(GormPhase a, GormPhase b) => new(
        a.Ticks + b.Ticks, a.Taken + b.Taken, a.Dealt + b.Dealt, a.Stucks + b.Stucks, a.StuckDealt + b.StuckDealt,
        a.TierSum + b.TierSum, a.TopTierTicks + b.TopTierTicks);
}

/// <summary>One fight against Gorm.</summary>
/// <param name="Mortal">The player of the game; otherwise one who cannot die, so the whole fight is seen.</param>
/// <param name="Taken">Damage taken by source ("Gorm (swing)=60;..."), sorted by source.</param>
internal sealed record GormResult(
    GormWay Way, GormSet Set, float Reaction, int Seed, bool Mortal, FightEnd End, GormPhase Phase1, GormPhase Phase2, int MaxTier, string Taken)
{
    public GormPhase Whole => Phase1 + Phase2;
}

/// <summary>
/// Measures one fight of a bot against Gorm in the boss room (issue #1877), tick by tick, from the moment the room seals.
/// </summary>
internal static class GormFight
{
    /// <summary>A fight ends after this many ticks (10 minutes of game time).</summary>
    public const int TickLimit = 60 * 60 * 10;

    /// <summary>
    /// One fight of <paramref name="way"/> in <paramref name="template"/>. <paramref name="trace"/> takes a line for every
    /// tick on which a button is pressed or something happens.
    /// </summary>
    public static GormResult Play(
        RoomTemplate template, GormWay way, GormSet set, float reaction, int seed, bool mortal, Balance balance, Report report,
        Action<string>? trace = null)
    {
        var values = mortal ? balance : balance with { Player = balance.Player with { MaxHealth = 1_000_000 } };
        var world = new RoomPreview(template).NewWorld(seed, values);
        FightMode.GiveStartWeapon(world, set.Melee);
        FightMode.GiveStartWeapon(world, set.Ranged);

        var play = new Play(world, report, $"seed {seed} gorm {way} {set.Name}");
        var next = Bot(play, way, set, values, reaction);
        var player = world.Player;
        var room = world.Rooms[0];
        var phases = new GormPhase[2];
        var sources = new SortedDictionary<string, int>(StringComparer.Ordinal);
        var progress = new FightMode.Progress(world);
        var entered = false;
        var maxTier = 0;
        var end = FightEnd.TickLimit;
        while (true)
        {
            if (player.IsDead || room.IsCleared)
            {
                end = player.IsDead ? FightEnd.Died : FightEnd.Won;
                break;
            }

            if (world.Ticks >= TickLimit || progress.TicksUnchanged(world) >= FightMode.StuckTicks)
            {
                end = world.Ticks >= TickLimit ? FightEnd.TickLimit : FightEnd.Stuck;
                break;
            }

            // The tick strikes before Gorm moves on: what he does now is what a hit of this tick falls into.
            var stuck = world.Gorm?.State == GormState.Stuck;
            var input = next();
            play.Tick(input);
            play.Events.Clear();
            entered |= world.Events.OfType<RoomSealed>().Any();
            var dealt = world.Events.OfType<GormHit>().Sum(hit => hit.Damage);
            if (!entered)
            {
                // A shot from the doorway hurts him before the room seals: its damage counts, its time does not.
                phases[0] += new GormPhase(0, 0, dealt, 0, 0, 0, 0);
                continue;
            }

            var index = world.Gorm is { IsInPhase2: true } ? 1 : 0;
            var taken = world.Events.OfType<PlayerHit>().Sum(hit => hit.Damage);
            var tier = player.Combo.Tier;
            maxTier = Math.Max(maxTier, tier);
            phases[index] += new GormPhase(
                1, taken, dealt, world.Events.OfType<ClubStuck>().Count(), stuck ? dealt : 0, tier, tier >= 3 ? 1 : 0);
            if (DamageSource.Of(world) is { } source)
            {
                sources[source] = sources.GetValueOrDefault(source) + taken;
            }

            if (trace is not null)
            {
                Trace(trace, world, input);
            }
        }

        return new GormResult(
            way, set, reaction, seed, mortal, end, phases[0], phases[1], maxTier,
            string.Join(';', sources.Select(each => $"{each.Key}={each.Value}")));
    }

    // The bot of a way, as one input per tick.
    private static Func<PlayerInput> Bot(Play play, GormWay way, GormSet set, Balance balance, float reaction)
    {
        var world = play.World;
        if (way is not (GormWay.Bot or GormWay.Strict))
        {
            var front = new FrontBot(
                world, balance, reaction, way != GormWay.Stand, steps: way == GormWay.Step, readsRaisedClub: way != GormWay.Late);
            return () =>
            {
                var slot = world.Player.RangedSlots.ToList().FindIndex(each => each?.Kind == set.Ranged);
                return world.Player.Ranged.Kind == set.Ranged ? front.Next() : PlayerInput.None with { SelectSlot = slot };
            };
        }

        var bot = new FightBot(play, set.Melee, balance, bothHands: true, reaction, set.Ranged);
        return way == GormWay.Bot ? bot.Next : () => ComboHands.Keep(world.Player, bot.Next());
    }

    private static void Trace(Action<string> trace, GameWorld world, PlayerInput input)
    {
        var player = world.Player;
        var pressed = string.Join('+', new[]
        {
            (input.Melee, "Melee"), (input.Shoot, "Shoot"), (input.Reload, "Reload"), (input.Jump, "Jump"), (input.Dash, "Dash"),
        }.Where(each => each.Item1).Select(each => each.Item2));
        var happened = string.Join(", ", world.Events
            .Where(e => e is GormHit or PlayerHit or ClubStuck or ComboTierReached or ComboEnded or ShockwaveHit or GormSwung
                or GormSlammed or GormSwingStarted or GormChargeStarted or GormChargeHit or GormRoared)
            .Select(e => e.ToString()!.Replace("PlayerId = PlayerId { Value = 0 }, ", "")));
        if (pressed.Length == 0 && happened.Length == 0 && world.Ticks % 60 != 0)
        {
            return;
        }

        var gorm = world.Gorm;
        var edge = gorm is null ? 0f : BotRun.Play.Distance(player.Position, gorm.Position) - BodySizes.Gorm.Radius;
        trace(string.Create(CultureInfo.InvariantCulture,
            $"tick {world.Ticks,6} | gorm {gorm?.State} {gorm?.Attack} | edge {edge,5:0.00} m | at {player.Position.X:0.00}/{player.Position.Y:0.00}/{player.Position.Z:0.00} | move {input.Move.X:0.0}/{input.Move.Y:0.0} | {pressed,-12} | combo {player.Combo.Hits} tier {player.Combo.Tier} next {player.Combo.NextHand} | {happened}"));
    }
}
