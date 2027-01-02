using System.Numerics;
using SilverAndAsh.Core.Audio;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Audio;

/// <summary>
/// Issue #1162 (part 1): <see cref="SoundBoard.KindFor"/> is a table, not a long branch - this pins down which sound
/// each event asks for, over every value of the enums the events carry, so the table says exactly what the branch said.
/// </summary>
public class KindForTableTests
{
    private static IEnumerable<(string Label, GameEvent Event)> Events()
    {
        var column = Column.AtCell(3, 6);
        const int breaks = 3; // the event carries it: no balancing value in the snapshot
        foreach (var weapon in Enum.GetValues<WeaponKind>())
        {
            yield return ($"ShotFired {weapon}", new ShotFired(0, Vector3.Zero, Vector3.UnitZ, Consecrated: false, Weapon: weapon));
            yield return ($"ShotFired {weapon} consecrated", new ShotFired(0, Vector3.Zero, Vector3.UnitZ, Consecrated: true, Weapon: weapon));
            yield return ($"ReloadStarted {weapon}", new ReloadStarted(0, weapon));
            yield return ($"ReloadFinished {weapon}", new ReloadFinished(0, weapon));
            yield return ($"MeleeSwung {weapon}", new MeleeSwung(0, Vector3.Zero, Vector3.UnitZ, Weapon: weapon));
            yield return ($"MeleePulled {weapon}", new MeleePulled(1, 0, weapon, 2f));
            yield return ($"BulletImpact {weapon}", new BulletImpact(Vector3.Zero, Vector3.UnitY, weapon));
            yield return ($"KnifeStuck {weapon}", new KnifeStuck(1, 0, weapon, Vector3.Zero, Vector3.UnitZ));
            yield return ($"KnifeStuck {weapon} in-target", new KnifeStuck(1, 0, weapon, Vector3.Zero, Vector3.UnitZ, TargetId: 4));
            yield return ($"KnifeRicocheted {weapon}", new KnifeRicocheted(1, 0, weapon, Vector3.Zero, Vector3.UnitY, Vector3.UnitZ, 1));
            yield return ($"EquipmentTaken {weapon}", new EquipmentTaken(1, 0, Equipment.Of(weapon), Vector3.Zero));
        }

        foreach (var item in Enum.GetValues<ItemKind>())
            yield return ($"EquipmentTaken item {item}", new EquipmentTaken(1, 0, Equipment.Of(item), Vector3.Zero));
        foreach (var weapon in Enum.GetValues<Weapon>())
        {
            yield return ($"TargetHitBy {weapon}", new TargetHitBy(1, 0, weapon));
            yield return ($"TargetHitBy {weapon} hard", new TargetHitBy(1, 0, weapon) { Hard = true });
        }

        foreach (var foot in Enum.GetValues<Foot>())
            yield return ($"PlayerStepped {foot}", new PlayerStepped(0, foot));
        foreach (var kind in Enum.GetValues<ConsumableKind>())
            yield return ($"PickupTaken {kind}", new PickupTaken(1, 0, kind));
        foreach (var attack in Enum.GetValues<GormAttack>())
            yield return ($"GormWindUp {attack}", new GormWindUp(1, attack));
        foreach (var damage in Enum.GetValues<DamageKind>())
        {
            yield return ($"BatHit {damage}", new BatHit(1, 5) { Kind = damage });
            yield return ($"GormHit {damage}", new GormHit(1, 5) { Kind = damage });
            yield return ($"GormHit {damage} critical", new GormHit(1, 5, Critical: true) { Kind = damage });
        }

        foreach (var height in new[] { 0f, SoundBoard.LandingSoundMinimumFallHeight - 0.01f, SoundBoard.LandingSoundMinimumFallHeight, 3f })
            yield return ($"PlayerLanded {height.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)}", new PlayerLanded(0, height));
        foreach (var flag in new[] { false, true })
        {
            yield return ($"DoorSwingStarted {flag}", new DoorSwingStarted(1, flag));
            yield return ($"GrateStarted {flag}", new GrateStarted(1, flag));
        }

        for (var hits = 0; hits <= breaks + 1; hits++)
            yield return ($"ColumnHit {hits}", new ColumnHit(column, hits, breaks));

        yield return ("ColumnBroke", new ColumnBroke(column));
        yield return ("PlayerHit", new PlayerHit(0, 5));
        yield return ("GhoulWindUp", new GhoulWindUp(1));
        yield return ("GhoulDied", new GhoulDied(1));
        yield return ("GhoulNoticed", new GhoulNoticed(1, 0));
        yield return ("GhoulLeapAnnounced", new GhoulLeapAnnounced(1));
        yield return ("GhoulLeapBrokenOff", new GhoulLeapBrokenOff(1));
        yield return ("DoorOpened", new DoorOpened(1));
        yield return ("ChestOpened", new ChestOpened(1, 0));
        yield return ("ChestRevealStarted Common", new ChestRevealStarted(1, ItemTier.Common));
        yield return ("ChestRevealStarted Vampiric", new ChestRevealStarted(1, ItemTier.Vampiric));
        yield return ("SilverTaken", new SilverTaken(1, 0, 5));
        yield return ("KeyTaken", new KeyTaken(1, 0));
        yield return ("PlayerJumped", new PlayerJumped(0));
        yield return ("PlayerDashed", new PlayerDashed(0));
        yield return ("PlayerDodged", new PlayerDodged(0));
        yield return ("ConsecrationEnded", new ConsecrationEnded(0));
        yield return ("BatFlapped", new BatFlapped(1, Vector3.Zero));
        yield return ("BatSpitWindUp", new BatSpitWindUp(1));
        yield return ("BatSpat", new BatSpat(1, Vector3.Zero, Vector3.UnitZ));
        yield return ("BatScreeched", new BatScreeched(1));
        yield return ("BatBit", new BatBit(1, 0));
        yield return ("BatDiveMissed", new BatDiveMissed(1));
        yield return ("BatDied", new BatDied(1));
        yield return ("GormStepped", new GormStepped(1));
        yield return ("GormSlammed", new GormSlammed(1));
        yield return ("GormSwingStarted", new GormSwingStarted(1));
        yield return ("GormThrew", new GormThrew(1, Vector3.Zero, Vector3.UnitZ));
        yield return ("HookHit", new HookHit(0));
        yield return ("GormRoarBroke", new GormRoarBroke(1));
        yield return ("GormDied", new GormDied(1));
        yield return ("GormChargeCrashed", new GormChargeCrashed(1, null));
        yield return ("GormChargeCrashed column", new GormChargeCrashed(1, column));
        yield return ("LevelUp", new LevelUp(0, 2));
        yield return ("SkillPointGained", new SkillPointGained(0, 1));
        yield return ("WellOfSiriusUsed", new WellOfSiriusUsed(0));
        yield return ("WellOfSiriusGave", new WellOfSiriusGave(0, 0, Equipment.Of(WeaponKind.Rifle)));
        yield return ("TeleporterUnlocked", new TeleporterUnlocked(1, 0, Vector3.Zero));
        yield return ("PlayerTeleported", new PlayerTeleported(0, 1, 2, Vector3.Zero, Vector3.UnitX));
        yield return ("PlayerArrived", new PlayerArrived(0, 2));
        // Events no sound asks for.
        yield return ("WeaponSwitched", new WeaponSwitched(0, 1, WeaponKind.Pistol));
        yield return ("GormSwung", new GormSwung(1, true));
        yield return ("GormRoared", new GormRoared(1));
        yield return ("GormChargeStarted", new GormChargeStarted(1));
        yield return ("GormChargeHit", new GormChargeHit(1, 0));
        // Issue #1584: an attack bouncing off Gorm sounds the glance off stone; a knife's ricochet already does.
        foreach (var weapon in Enum.GetValues<WeaponKind>())
            yield return ($"AttackDeflected {weapon}", new AttackDeflected(1, 0, weapon, Vector3.Zero, Vector3.UnitZ));
        // Issue #1802: a hit on a guarded front only throws sparks.
        yield return ("HitGuarded", new HitGuarded(1, 0, WeaponKind.Pistol, Vector3.Zero, Vector3.UnitZ));
    }

    [Fact]
    public void Every_event_asks_for_the_sound_it_always_did()
    {
        var actual = string.Join("\n", Events().Select(row => $"{row.Label} => {SoundBoard.KindFor(row.Event)?.ToString() ?? "-"}"));
        Assert.Equal(Expected.ReplaceLineEndings("\n"), actual);
    }

    /// <summary>The sound each event asked for before <see cref="SoundBoard.KindFor"/> became a table ("-": none).</summary>
    private const string Expected = """
        ShotFired SilverBlade => -
        ShotFired SilverBlade consecrated => -
        ReloadStarted SilverBlade => ReloadStarted
        ReloadFinished SilverBlade => ReloadFinished
        MeleeSwung SilverBlade => BladeSwing
        MeleePulled SilverBlade => -
        BulletImpact SilverBlade => -
        KnifeStuck SilverBlade => -
        KnifeStuck SilverBlade in-target => -
        KnifeRicocheted SilverBlade => -
        EquipmentTaken SilverBlade => EquipmentTaken
        ShotFired Pistol => Pistol
        ShotFired Pistol consecrated => ConsecratedShot
        ReloadStarted Pistol => ReloadStarted
        ReloadFinished Pistol => ReloadFinished
        MeleeSwung Pistol => -
        MeleePulled Pistol => -
        BulletImpact Pistol => -
        KnifeStuck Pistol => -
        KnifeStuck Pistol in-target => -
        KnifeRicocheted Pistol => -
        EquipmentTaken Pistol => EquipmentTaken
        ShotFired Club => -
        ShotFired Club consecrated => -
        ReloadStarted Club => ReloadStarted
        ReloadFinished Club => ReloadFinished
        MeleeSwung Club => -
        MeleePulled Club => -
        BulletImpact Club => -
        KnifeStuck Club => -
        KnifeStuck Club in-target => -
        KnifeRicocheted Club => -
        EquipmentTaken Club => EquipmentTaken
        ShotFired Rifle => RifleShot
        ShotFired Rifle consecrated => RifleShot
        ReloadStarted Rifle => ReloadStarted
        ReloadFinished Rifle => ReloadFinished
        MeleeSwung Rifle => -
        MeleePulled Rifle => -
        BulletImpact Rifle => -
        KnifeStuck Rifle => -
        KnifeStuck Rifle in-target => -
        KnifeRicocheted Rifle => -
        EquipmentTaken Rifle => EquipmentTaken
        ShotFired Blunderbuss => BlunderbussShot
        ShotFired Blunderbuss consecrated => BlunderbussShot
        ReloadStarted Blunderbuss => ReloadStarted
        ReloadFinished Blunderbuss => ReloadFinished
        MeleeSwung Blunderbuss => -
        MeleePulled Blunderbuss => -
        BulletImpact Blunderbuss => -
        KnifeStuck Blunderbuss => -
        KnifeStuck Blunderbuss in-target => -
        KnifeRicocheted Blunderbuss => -
        EquipmentTaken Blunderbuss => EquipmentTaken
        ShotFired HuntersAxe => -
        ShotFired HuntersAxe consecrated => -
        ReloadStarted HuntersAxe => ReloadStarted
        ReloadFinished HuntersAxe => ReloadFinished
        MeleeSwung HuntersAxe => AxeSwing
        MeleePulled HuntersAxe => -
        BulletImpact HuntersAxe => -
        KnifeStuck HuntersAxe => -
        KnifeStuck HuntersAxe in-target => -
        KnifeRicocheted HuntersAxe => -
        EquipmentTaken HuntersAxe => EquipmentTaken
        ShotFired Whip => -
        ShotFired Whip consecrated => -
        ReloadStarted Whip => ReloadStarted
        ReloadFinished Whip => ReloadFinished
        MeleeSwung Whip => WhipSwing
        MeleePulled Whip => WhipPull
        BulletImpact Whip => -
        KnifeStuck Whip => -
        KnifeStuck Whip in-target => -
        KnifeRicocheted Whip => -
        EquipmentTaken Whip => EquipmentTaken
        ShotFired StakeCrossbow => CrossbowShot
        ShotFired StakeCrossbow consecrated => CrossbowShot
        ReloadStarted StakeCrossbow => CrossbowReload
        ReloadFinished StakeCrossbow => -
        MeleeSwung StakeCrossbow => -
        MeleePulled StakeCrossbow => -
        BulletImpact StakeCrossbow => CrossbowHardHit
        KnifeStuck StakeCrossbow => -
        KnifeStuck StakeCrossbow in-target => -
        KnifeRicocheted StakeCrossbow => -
        EquipmentTaken StakeCrossbow => VampiricEquipmentTaken
        ShotFired ThrowingKnives => KnifeThrow
        ShotFired ThrowingKnives consecrated => KnifeThrow
        ReloadStarted ThrowingKnives => ReloadStarted
        ReloadFinished ThrowingKnives => ReloadFinished
        MeleeSwung ThrowingKnives => -
        MeleePulled ThrowingKnives => -
        BulletImpact ThrowingKnives => -
        KnifeStuck ThrowingKnives => KnifeStoneHit
        KnifeStuck ThrowingKnives in-target => KnifeHit
        KnifeRicocheted ThrowingKnives => KnifeStoneHit
        EquipmentTaken ThrowingKnives => VampiricEquipmentTaken
        EquipmentTaken item HuntersBoots => EquipmentTaken
        EquipmentTaken item IronFlask => EquipmentTaken
        EquipmentTaken item SilverRosary => EquipmentTaken
        EquipmentTaken item QuickdrawHolster => EquipmentTaken
        EquipmentTaken item BladeParry => EquipmentTaken
        EquipmentTaken item HuntersEye => EquipmentTaken
        EquipmentTaken item Leech => VampiricEquipmentTaken
        EquipmentTaken item AshenHeart => VampiricEquipmentTaken
        TargetHitBy Blade => Blade
        TargetHitBy Blade hard => Blade
        TargetHitBy Pistol => -
        TargetHitBy Pistol hard => -
        TargetHitBy Club => -
        TargetHitBy Club hard => -
        TargetHitBy Rifle => -
        TargetHitBy Rifle hard => -
        TargetHitBy Blunderbuss => -
        TargetHitBy Blunderbuss hard => -
        TargetHitBy CleansingFlame => -
        TargetHitBy CleansingFlame hard => -
        TargetHitBy HuntersAxe => AxeHit
        TargetHitBy HuntersAxe hard => AxeHardHit
        TargetHitBy Whip => WhipHit
        TargetHitBy Whip hard => WhipHardHit
        TargetHitBy StakeCrossbow => CrossbowHit
        TargetHitBy StakeCrossbow hard => CrossbowHardHit
        TargetHitBy ThrowingKnives => -
        TargetHitBy ThrowingKnives hard => -
        TargetHitBy AshNova => -
        TargetHitBy AshNova hard => -
        PlayerStepped Left => StepLeft
        PlayerStepped Right => StepRight
        PickupTaken BloodVial => BloodVialTaken
        PickupTaken ConsecratedAmmo => ConsecratedAmmoTaken
        GormWindUp Hammer => GormHammerWindUp
        GormWindUp Swing => GormSwingWindUp
        GormWindUp Throw => GormThrowWindUp
        GormWindUp Charge => GormRoar
        BatHit Strike => BatHurt
        GormHit Strike => GormHurt
        GormHit Strike critical => GormHeadHurt
        BatHit Burn => -
        GormHit Burn => -
        GormHit Burn critical => -
        PlayerLanded 0.00 => -
        PlayerLanded 0.59 => -
        PlayerLanded 0.60 => Land
        PlayerLanded 3.00 => Land
        DoorSwingStarted False => BossDoorOpening
        GrateStarted False => GrateRising
        DoorSwingStarted True => BossDoorClosing
        GrateStarted True => GrateFalling
        ColumnHit 0 => -
        ColumnHit 1 => ColumnHit1
        ColumnHit 2 => ColumnHit2
        ColumnHit 3 => -
        ColumnHit 4 => -
        ColumnBroke => ColumnBroke
        PlayerHit => PlayerHurt
        GhoulWindUp => GhoulWindUp
        GhoulDied => GhoulDied
        GhoulNoticed => GhoulNoticed
        GhoulLeapAnnounced => GhoulLeapAnnounced
        GhoulLeapBrokenOff => -
        DoorOpened => DoorOpened
        ChestOpened => ChestOpened
        ChestRevealStarted Common => ChestRevealCommon
        ChestRevealStarted Vampiric => ChestRevealVampiric
        SilverTaken => SilverTaken
        KeyTaken => KeyTaken
        PlayerJumped => Jump
        PlayerDashed => Dash
        PlayerDodged => Dash
        ConsecrationEnded => ConsecrationEnded
        BatFlapped => BatFlap
        BatSpitWindUp => BatSpitWindUp
        BatSpat => BatSpat
        BatScreeched => BatScreech
        BatBit => BatBite
        BatDiveMissed => BatDiveMissed
        BatDied => BatDied
        GormStepped => GormStep
        GormSlammed => GormSlam
        GormSwingStarted => GormChain
        GormThrew => GormThrow
        HookHit => GormHookHit
        GormRoarBroke => GormRoar
        GormDied => GormDied
        GormChargeCrashed => GormSlam
        GormChargeCrashed column => GormSlam
        LevelUp => LevelUp
        SkillPointGained => SkillPoint
        WellOfSiriusUsed => WellThrow
        WellOfSiriusGave => WellLuck
        TeleporterUnlocked => TeleporterUnlocked
        PlayerTeleported => TeleporterDeparture
        PlayerArrived => TeleporterArrival
        WeaponSwitched => -
        GormSwung => -
        GormRoared => -
        GormChargeStarted => -
        GormChargeHit => -
        AttackDeflected SilverBlade => KnifeStoneHit
        AttackDeflected Pistol => KnifeStoneHit
        AttackDeflected Club => KnifeStoneHit
        AttackDeflected Rifle => KnifeStoneHit
        AttackDeflected Blunderbuss => KnifeStoneHit
        AttackDeflected HuntersAxe => KnifeStoneHit
        AttackDeflected Whip => KnifeStoneHit
        AttackDeflected StakeCrossbow => KnifeStoneHit
        AttackDeflected ThrowingKnives => -
        HitGuarded => -
        """;
}
