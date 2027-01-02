using System.Numerics;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// The skills in the world (issue #513): the window of the Ash Altar, the choices there - first the skill, then its status
/// effect (issue #514) - and setting a skill off. The altar itself stands in a room that does not exist yet (issue #511),
/// so nothing in the game opens the window: the altar will do it with one line, <see cref="OpenAltar"/>.
/// </summary>
public sealed partial class GameWorld
{
    // A player who is this far from where the window opened has walked away, whatever moved them.
    private const float AltarLeash = 0.1f;

    /// <summary>The skills an altar draws its offer from: all that are built. A test puts in more.</summary>
    internal IReadOnlyList<SkillKind> SkillPool { get; set; } = Skills.Kinds;

    /// <summary>
    /// Opens the Ash Altar for <paramref name="player"/>: who has no skill is offered skills, who has one without a status
    /// effect is offered effects, and after that there is nothing more. The first time draws an offer from a generator of
    /// the player's own (seeded by the run and the player); it then stays until they choose. The altar does not wear out.
    /// </summary>
    internal void OpenAltar(Player player)
    {
        ArgumentNullException.ThrowIfNull(player);
        if (player.IsDead)
        {
            return;
        }

        var drawsSkills = player.Skill is null && player.SkillOffer.Count == 0;
        var drawsEffects = player is { Skill: not null, SkillEffect: null, EffectOffer.Count: 0 };
        player.OpenAltar(
            drawsSkills ? DrawSkillOffer(player) : player.SkillOffer,
            drawsEffects ? DrawEffectOffer(player) : player.EffectOffer);
    }

    private IReadOnlyList<SkillKind> DrawSkillOffer(Player player)
    {
        player.SkillRandom ??= OfferRandom(SeedStream.Skills, player);
        return Skills.Draw(SkillPool, Balance.Skills.Offered, player.SkillRandom);
    }

    private IReadOnlyList<StatusKind> DrawEffectOffer(Player player)
    {
        player.EffectRandom ??= OfferRandom(SeedStream.SkillEffects, player);
        return Skills.Draw(WeaponEffects.Choosable, Balance.Skills.Offered, player.EffectRandom);
    }

    private Random OfferRandom(SeedStream stream, Player player) =>
        new(unchecked(SeedStreams.Of(stream, Seed) + (player.Id * 9973)));

    // The window first: who moves in the tick of a choice has walked away before it counts.
    private void UseSkills(Player player, PlayerInput input)
    {
        player.TickSkillCooldown();
        if (player.IsAtAltar && HasLeftTheAltar(player, input))
        {
            player.CloseAltar();
        }

        if (input.ChooseSkill is { } chosen && !player.IsDead && player.Learn(chosen))
        {
            _events.Add(new AltarChoice(player.Id, chosen) { Place = player.EyePosition });
        }

        if (input.ChooseEffect is { } effect && player.ChooseEffect(effect))
        {
            _events.Add(new AltarChoice(player.Id, player.Skill!.Value, effect) { Place = player.EyePosition });
        }

        if (input.UseSkill && !player.IsDead && player.Skill is { } skill && player.TryUseSkill())
        {
            _events.Add(new SkillUsed(player.Id, skill) { Place = player.Position });
            Skills.Of(skill).Cast(this, player);
        }
    }

    private static bool HasLeftTheAltar(Player player, PlayerInput input) =>
        input.Move != Vector2.Zero   // a jump or a dash moves the player at once: the distance sees it
        || Vector3.Distance(player.Position, player.AltarPosition) > AltarLeash;

    // Ash Nova: every target in the ring is hit once, and the enemies are pushed away from the player as by a blow -
    // whoever only a counter moves stands firm. No hand strikes, so it counts for nothing in the combo.
    internal void CastAshNova(Player player)
    {
        var values = Balance.Skills.AshNova;
        var struck = Targets.Where(target => target.IsHittable && IsInRing(player, target.Body, values.Radius)).ToList();
        var struckTogether = struck.Select(target => target.Id).ToHashSet();
        var kills = new AttackKills();
        var hits = new StruckTargets();
        foreach (var target in struck)
        {
            if (Damage(target, new Hit(Weapon.AshNova, HitZone.Body, values.Damage), player, kills, out var dealt))
            {
                hits.Add(target, dealt);
            }

            if (target is IEnemy { OnlyCountersMoveIt: false } && !AwaitsItsCounter(target))
            {
                KnockBack(target, player, values.Knockback, values.KnockbackTime, struckTogether);
            }
        }

        SetOffSkillEffect(hits, player);
        ReportKillBonus(kills, player);
    }

    /// <summary>
    /// After a whole use of a skill of <paramref name="player"/>: every hit that counted sets off the status effect chosen
    /// for the skill (issue #514), without a roll, with the player as its source. Else the rules are those of a weapon's
    /// effect (<see cref="SetOff"/>): it never raises the damage of the hits that set it off, Leech heals the player, and
    /// an enemy that takes no effect right now - dead, roaring, in the time of grace after a stun - takes none.
    /// </summary>
    private void SetOffSkillEffect(StruckTargets struck, Player player)
    {
        if (player.SkillEffect is not { } effect)
        {
            return;
        }

        foreach (var enemy in struck.Targets.OfType<IEnemy>())
        {
            foreach (var damage in struck.HitsOn(enemy))
            {
                SetOff(effect, enemy, player, damage);
            }
        }
    }

    // The ring spreads from the middle of the player's body to the surface of the other body, in all three directions,
    // and no wall may stand between the eyes and that point.
    private bool IsInRing(Player player, CylinderBody body, float radius)
    {
        var middle = player.Position + new Vector3(0f, player.CollisionHeight / 2f, 0f);
        var axis = body.Position with { Y = Math.Clamp(middle.Y, body.Position.Y, body.Position.Y + body.Height) };
        var away = (middle - axis) with { Y = 0f };
        var flat = away.Length();
        var surface = flat > body.Radius ? axis + (away / flat * body.Radius) : axis with { X = middle.X, Z = middle.Z };
        return Vector3.Distance(middle, surface) <= radius && LineOfSight.IsClearForBlows(Level, player.EyePosition, surface);
    }
}
