using System.Numerics;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// What a player has of the skills (issue #513): the one learned and its status effect (issue #514), what the altar offers
/// them, its window.
/// </summary>
public sealed partial class Player
{
    private Cooldown? _skillCooldown;

    /// <summary>The skill learned at an Ash Altar; null: none yet. Gone with the run (a new world).</summary>
    public SkillKind? Skill { get; private set; }

    /// <summary>What the altar offers this player until they choose; empty before they first open it and after the choice.</summary>
    public IReadOnlyList<SkillKind> SkillOffer { get; private set; } = [];

    /// <summary>The status effect that every hit of the skill sets off, chosen at an Ash Altar (issue #514); null: none yet.</summary>
    public StatusKind? SkillEffect { get; private set; }

    /// <summary>
    /// The status effects the altar offers this player for their skill until they choose; empty before they first open it
    /// with a skill and after the choice.
    /// </summary>
    public IReadOnlyList<StatusKind> EffectOffer { get; private set; } = [];

    /// <summary>Whether this player has the window of the Ash Altar open. The world goes on meanwhile (decision record 0005).</summary>
    public bool IsAtAltar { get; private set; }

    /// <summary>The generator of this player's offers, seeded at the first draw; every further draw goes on from there.</summary>
    internal Random? SkillRandom { get; set; }

    /// <summary>The same for the offers of status effects: a generator of its own.</summary>
    internal Random? EffectRandom { get; set; }

    /// <summary>Where this player stood when they opened the window.</summary>
    internal Vector3 AltarPosition { get; private set; }

    /// <summary>Seconds until the skill can be set off again (0 = ready, or no skill yet).</summary>
    public float SkillCooldownSeconds => _skillCooldown?.RemainingSeconds ?? 0f;

    /// <summary>How much of the skill's wait is left: 1 = just used, 0 = ready. For the HUD.</summary>
    public float SkillCooldownFraction => _skillCooldown?.RemainingFraction ?? 0f;

    internal void OpenAltar(IReadOnlyList<SkillKind> skills, IReadOnlyList<StatusKind> effects)
    {
        SkillOffer = skills;
        EffectOffer = effects;
        AltarPosition = Position;
        IsAtAltar = true;
    }

    internal void CloseAltar() => IsAtAltar = false;

    /// <summary>
    /// Learns <paramref name="kind"/> for one skill point and closes the window. False, and nothing changes, if the
    /// window is not open, the skill is not on offer or there is no point to pay with.
    /// </summary>
    internal bool Learn(SkillKind kind)
    {
        if (!IsAtAltar || !SkillOffer.Contains(kind) || SkillPoints < 1)
        {
            return false;
        }

        SkillPoints--;
        Skill = kind;
        _skillCooldown = new Cooldown(Skills.Of(kind).Cooldown(_skills));
        SkillOffer = [];
        CloseAltar();
        return true;
    }

    /// <summary>
    /// Gives the skill <paramref name="effect"/> for one skill point and closes the window. False, and nothing changes, if
    /// the window is not open, the effect is not on offer or there is no point to pay with.
    /// </summary>
    internal bool ChooseEffect(StatusKind effect)
    {
        if (!IsAtAltar || !EffectOffer.Contains(effect) || SkillPoints < 1)
        {
            return false;
        }

        SkillPoints--;
        SkillEffect = effect;
        EffectOffer = [];
        CloseAltar();
        return true;
    }

    internal void TickSkillCooldown() => _skillCooldown?.Tick();

    /// <summary>Starts the wait of the skill. False if there is none or it still waits.</summary>
    internal bool TryUseSkill() => _skillCooldown?.TryUse() ?? false;
}
