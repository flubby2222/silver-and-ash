using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// One row of the value panel of the level up window: a name, the value now and - when the previewed boon (or the level
/// up itself) changes it - the value after.
/// </summary>
public readonly record struct LevelUpRow(string Label, string Before, string? After)
{
    /// <summary>Whether the row changes (the game draws it on a gold band).</summary>
    public bool Changed => After is not null;
}

/// <summary>
/// The values the level up window shows (issue #1326): the rows of the panel, the level before and after and the line
/// under the rows.
/// </summary>
public sealed record LevelUpValues(IReadOnlyList<LevelUpRow> Rows, int FromLevel, int ToLevel, string Footer, bool NewSkillPoint);

/// <summary>
/// The value list of the level up window (issue #1326, design A of #1262): a player's values and, for the previewed
/// boon, what they become. Everything is read from the game state and its rules - the damage through the world's own
/// damage rules, like the map page - so no number lives in the drawing code. Pure text; the Game project draws it.
/// </summary>
public static class LevelUpSheet
{
    /// <summary>The level the waiting level up starts from: several may wait, the window handles the oldest first.</summary>
    public static int FromLevel(Player player)
    {
        ArgumentNullException.ThrowIfNull(player);
        return Math.Max(0, player.Level - player.PendingBoons);
    }

    /// <summary>
    /// The panel for <paramref name="player"/>'s waiting level up: with <paramref name="preview"/> the rows that boon
    /// changes carry an "after" value, without it only the level (and a new skill point) does.
    /// </summary>
    public static LevelUpValues For(GameWorld world, Player player, Boon? preview)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(player);
        var from = FromLevel(player);
        var to = from + 1;
        var step = world.Balance.Skills.LevelsPerPoint;
        var newPoint = step > 0 && to % step == 0;
        var now = Values(world, player, null);
        var then = preview is { } boon ? Values(world, player, boon) : now;

        var rows = new List<LevelUpRow> { new("Level", Number(from), Number(to)) };
        for (var i = 0; i < now.Count; i++)
        {
            rows.Add(new LevelUpRow(now[i].Label, now[i].Value, now[i].Value == then[i].Value ? null : then[i].Value));
        }

        if (newPoint)
        {
            rows.Add(new LevelUpRow("Skill points", Number(from / step), Number(to / step)));
        }

        return new LevelUpValues(rows, from, to, Footer(step, to, newPoint), newPoint);
    }

    private static string Footer(int step, int to, bool newPoint)
    {
        if (step <= 0)
        {
            return string.Empty;
        }

        return newPoint ? "New skill point" : CharacterSheet.Text($"Next skill point: level {((to / step) + 1) * step}");
    }

    // The values of the rows between level and skill points, with one more of boon `add` (or as they are).
    private static List<SheetLine> Values(GameWorld world, Player player, Boon? add)
    {
        var boons = world.Balance.Boons;
        var extra = (Boon boon) => add == boon ? 1 : 0;
        var health = player.Health + (extra(Boon.Health) * boons.Health);
        var maxHealth = player.MaxHealth + (extra(Boon.Health) * boons.Health);
        var damageBoons = player.BoonCount(Boon.Damage) + extra(Boon.Damage);
        var melee = world.Balance.Melee(player.Melee);
        var ranged = world.Balance.Ranged(player.Ranged.Kind);
        var meleeDamage = CharacterSheet.HitDamage(world, Weapons.ForDamage(player.Melee), melee.Damage, damageBoons);
        var rangedDamage = CharacterSheet.HitDamage(world, Weapons.ForDamage(player.Ranged.Kind), ranged.Damage, damageBoons);
        var perShot = ranged.Pellets > 1 ? CharacterSheet.Text($"{rangedDamage} x {ranged.Pellets}") : CharacterSheet.Text($"{rangedDamage}");

        return
        [
            new("Health", CharacterSheet.Text($"{health} / {maxHealth}")),
            new("Stamina", CharacterSheet.StaminaOfBars(player.Stamina)),
            new("Stamina regen", CharacterSheet.Percent(player.Stamina.RegenMultiplier + (extra(Boon.StaminaRegen) * boons.StaminaRegen))),
            new("Melee", CharacterSheet.Text($"{meleeDamage}")),
            new("Ranged", perShot),
            new("Crit damage", CharacterSheet.Percent(player.CritDamage + (extra(Boon.CritDamage) * boons.CritDamage))),
            new("Stagger chance", BoonTexts.Amount(Boon.Stagger, boons, player.BoonCount(Boon.Stagger) + extra(Boon.Stagger))),
            new("Speed", CharacterSheet.Text($"{player.WalkSpeed:0.#} m/s")),
            new("Experience", CharacterSheet.Percent(player.ExperienceMultiplier + (extra(Boon.Experience) * boons.Experience))),
        ];
    }

    private static string Number(int value) => CharacterSheet.Text($"{value}");
}
