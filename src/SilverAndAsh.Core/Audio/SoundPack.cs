using System.Collections.Immutable;

namespace SilverAndAsh.Core.Audio;

/// <summary>
/// One set of files for the short sounds (issue #290): which files of assets/audio/ play for which
/// <see cref="SoundKind"/>. There are two - the first sounds (issue #267) and sound pack 1; the game plays
/// <see cref="Default"/> (issue #1572). Which one plays is presentation only: it never goes into the game state, the
/// same run sounds different but plays the same.
/// <para>
/// The loudness lives in the files (the audio designer set the peak per category, see
/// tools/audio/paket1/uebersicht.md), so no file has a volume of its own, only its group (<see cref="SoundBoard.VolumeOf"/>).
/// </para>
/// </summary>
public sealed class SoundPack
{
    private readonly ImmutableDictionary<SoundKind, ImmutableArray<string>> _files;

    private SoundPack(string name, ImmutableDictionary<SoundKind, ImmutableArray<string>> files)
    {
        Name = name;
        _files = files;
    }

    /// <summary>The name shown when the pack is switched on.</summary>
    public string Name { get; }

    /// <summary>The first sounds of the game (issue #267): pistol, blade hit, steps, the ghoul's wind-up - nothing else.</summary>
    public static SoundPack Old { get; } = new("old sounds", new Dictionary<SoundKind, ImmutableArray<string>>
    {
        // Before #290 every pistol shot played the same file, consecrated or not.
        [SoundKind.Pistol] = ["pistole.wav"],
        [SoundKind.ConsecratedShot] = ["pistole.wav"],
        [SoundKind.Blade] = ["klinge-1.wav", "klinge-2.wav", "klinge-3.wav"],

        // One set for both feet: the same files - so they share their last pick (see SoundCues).
        [SoundKind.StepLeft] = OldSteps,
        [SoundKind.StepRight] = OldSteps,
        [SoundKind.GhoulWindUp] = ["ghul-ankuendigung.wav"],
    }.ToImmutableDictionary());

    /// <summary>
    /// Sound pack 1 (issue #290), built by the audio designer from five sampled sources in SoundCraft. The mapping is
    /// the one of the hand-over (design/uebergabe/README-audio-paket-1.md, commit 2a87efb), for every event Core has.
    /// </summary>
    public static SoundPack Pack1 { get; } = new("sound pack 1", new Dictionary<SoundKind, ImmutableArray<string>>
    {
        [SoundKind.Pistol] = ["p1-schuss-1.wav", "p1-schuss-2.wav", "p1-schuss-3.wav"],

        // The audio designer's suggestion (not ordered): the same shot with a short bell, so the consecration is heard.
        [SoundKind.ConsecratedShot] = ["p1-schuss-geweiht-1.wav", "p1-schuss-geweiht-2.wav"],
        [SoundKind.ReloadStarted] = ["p1-nachladen-start.wav"],
        [SoundKind.ReloadFinished] = ["p1-nachladen-bereit.wav"],
        [SoundKind.BladeSwing] = ["p1-schwung-1.wav", "p1-schwung-2.wav"],
        [SoundKind.Blade] = ["p1-treffer-1.wav", "p1-treffer-2.wav", "p1-treffer-3.wav"],
        [SoundKind.StepLeft] = ["p1-schritt-l1.wav", "p1-schritt-l2.wav", "p1-schritt-l3.wav"],
        [SoundKind.StepRight] = ["p1-schritt-r1.wav", "p1-schritt-r2.wav", "p1-schritt-r3.wav"],
        [SoundKind.PlayerHurt] = ["p1-schmerz.wav"],
        [SoundKind.GhoulWindUp] = ["p1-ghul-ankuendigung.wav"],
        [SoundKind.GhoulDied] = ["p1-ghul-sterben.wav", "p1-ghul-sterben-2.wav"],
        [SoundKind.DoorOpened] = ["p1-tuer-oeffnen.wav"],
        [SoundKind.ChestOpened] = ["p1-kiste-oeffnen.wav"],
        // Issue #1587: three takes of one "pling" that take turns, so many coins in a row do not sound like one file.
        [SoundKind.SilverTaken] = ["aufheben-silber-1.wav", "aufheben-silber-2.wav", "aufheben-silber-3.wav"],
        [SoundKind.BloodVialTaken] = ["p1-aufheben-phiole.wav"],
        [SoundKind.ConsecratedAmmoTaken] = ["p1-aufheben-weihmunition.wav"],
        [SoundKind.KeyTaken] = ["p1-aufheben-schluessel.wav"],

        // Issue #291: the events that came after the pack. Sound pack 1.1 added a second take for noticing and dying.
        [SoundKind.Jump] = ["p1-sprung.wav"],
        [SoundKind.Dash] = ["p1-dash.wav"],
        [SoundKind.Land] = ["p1-landung.wav"],
        [SoundKind.GhoulNoticed] = ["p1-ghul-entdecken.wav", "p1-ghul-entdecken-2.wav"],
        [SoundKind.ConsecrationEnded] = ["p1-weihe-ende.wav"],
        [SoundKind.MenuClick] = ["p1-menue-klick.wav"],

        // Issue #297: the bat, from sound pack 1.1 (commit db7c912). Its warnings come from other sources than the
        // ghoul's voice - a bell before the spit, a whistle before the dive - and lie higher.
        [SoundKind.BatFlap] = ["p1-fledermaus-flattern-1.wav", "p1-fledermaus-flattern-2.wav"],
        [SoundKind.BatSpitWindUp] = ["p1-fledermaus-spuck-ankuendigung.wav"],
        [SoundKind.BatSpat] = ["p1-fledermaus-spucken.wav"],
        [SoundKind.BatScreech] = ["p1-fledermaus-kreischen.wav"],
        [SoundKind.BatBite] = ["p1-fledermaus-biss.wav"],
        [SoundKind.BatDiveMissed] = ["p1-fledermaus-fehlsturz.wav"],
        [SoundKind.BatHurt] = ["p1-fledermaus-treffer.wav"],
        [SoundKind.BatDied] = ["p1-fledermaus-sterben.wav"],

        // Issue #298: Gorm, from sound pack 1.1 (commit db7c912) - deep and heavy. Each attack has a warning from
        // another source (a swelling low whistle, a whirling rush, a low bell), so the three can be told apart.
        [SoundKind.GormStep] = ["p1-gorm-schritt-1.wav", "p1-gorm-schritt-2.wav"],
        [SoundKind.GormHammerWindUp] = ["p1-gorm-ankuendigung-hammer.wav"],
        [SoundKind.GormSwingWindUp] = ["p1-gorm-ankuendigung-schwung.wav"],
        [SoundKind.GormThrowWindUp] = ["p1-gorm-ankuendigung-wurf.wav"],
        [SoundKind.GormSlam] = ["p1-gorm-aufschlag.wav"],
        [SoundKind.GormChain] = ["p1-gorm-kette.wav"],
        [SoundKind.GormThrow] = ["p1-gorm-haken-wurf.wav"],
        [SoundKind.GormHookHit] = ["p1-gorm-haken-treffer.wav"],
        [SoundKind.GormHurt] = ["p1-gorm-treffer-1.wav", "p1-gorm-treffer-2.wav"],
        [SoundKind.GormHeadHurt] = ["p1-gorm-treffer-kopf.wav"],
        [SoundKind.GormRoar] = ["p1-gorm-bruellen.wav"],
        [SoundKind.GormDied] = ["p1-gorm-sterben.wav"],

        // Issue #317: taking equipment with F. The Vampiric tier is to get a sound of its own - an open job for the
        // audio designer (a file like "p1-aufheben-vampirisch.wav"); until then it plays the same file.
        [SoundKind.EquipmentTaken] = ["p1-aufheben-ausruestung.wav"],
        [SoundKind.VampiricEquipmentTaken] = ["p1-aufheben-ausruestung.wav"],

        // Issues #1340 and #1801: the reveal of a chest's contents, one file per tier from the lid being open; each tier plays
        // the lower ones through and draws a breath before every strike (tools/audio/kistenklang.py). F3 of the listening test
        // of issue #1310 is for the first find.
        [SoundKind.ChestRevealCommon] = ["kiste-enthuellung-1-common.wav"],
        [SoundKind.ChestRevealRare] = ["kiste-enthuellung-2-rare.wav"],
        [SoundKind.ChestRevealEpic] = ["kiste-enthuellung-3-epic.wav"],
        [SoundKind.ChestRevealLegendary] = ["kiste-enthuellung-4-legendary.wav"],
        [SoundKind.ChestRevealVampiric] = ["kiste-enthuellung-5-vampiric.wav"],
        [SoundKind.PieceUnlocked] = ["kiste-freigeschaltet.wav"],

        // Issue #1333: set J-b of the listening test of issue #1262 (tools/audio/levelaufstieg.py): the level up's run, and
        // after it the skill point's answer. Several level ups in one tick play each once, like every other set.
        [SoundKind.LevelUp] = ["levelaufstieg.wav"], // since issue #1589 a tower bell, no longer the run of J-b
        [SoundKind.SkillPoint] = ["skillpunkt-erhalten.wav"],

        // Issue #605: the breaking column, from round 4 of its listening test (tools/audio/saeulenklang.py). Stage 2 is
        // on purpose the brighter take, stage 1 and the break the duller one - the human's choice, not to be evened out.
        [SoundKind.ColumnHit1] = ["saeule-treffer-stufe1.wav"],
        [SoundKind.ColumnHit2] = ["saeule-treffer-stufe2.wav"],
        [SoundKind.ColumnBroke] = ["saeule-bruch.wav"],

        // Issue #1443: the breaking props, "passen so" of the listening test of issue #1458 (commit 3cd30d7f, streuen.py
        // and astra_bruch.py there), unchanged: the level against blade and pistol is in the files.
        [SoundKind.PropBreakLargeWood] = ["bruch-holz-gross-1.wav", "bruch-holz-gross-2.wav", "bruch-holz-gross-3.wav", "bruch-holz-gross-4.wav"],
        [SoundKind.PropBreakSmallWood] = ["bruch-holz-klein-1.wav", "bruch-holz-klein-2.wav", "bruch-holz-klein-3.wav", "bruch-holz-klein-4.wav"],
        [SoundKind.PropBreakClay] = ["bruch-ton-1.wav", "bruch-ton-2.wav", "bruch-ton-3.wav", "bruch-ton-4.wav"],
        [SoundKind.PropBreakSoft] = ["bruch-weich-1.wav", "bruch-weich-2.wav", "bruch-weich-3.wav", "bruch-weich-4.wav"],

        // Issue #1535: stone, iron, coffin pile and straw bed, as accepted in the listening test of #1523 (tools/audio/trefferklang.py).
        [SoundKind.PropHitStone] = ["treffer-stein-1.wav", "treffer-stein-2.wav", "treffer-stein-3.wav", "treffer-stein-4.wav"],
        [SoundKind.PropHitIron] = ["treffer-eisen-1.wav", "treffer-eisen-2.wav", "treffer-eisen-3.wav", "treffer-eisen-4.wav"],
        [SoundKind.PropBreakWoodPile] = ["bruch-sargstapel-1.wav", "bruch-sargstapel-2.wav", "bruch-sargstapel-3.wav", "bruch-sargstapel-4.wav"],
        [SoundKind.PropBreakStraw] = ["bruch-stroh-1.wav", "bruch-stroh-2.wav", "bruch-stroh-3.wav", "bruch-stroh-4.wav"],

        // Issue #569: the boss door, from round 2 of its listening test in issue #549 (tools/audio/bosstuer_klang.py).
        // Closing is take 2 (strong rumble, long echo) with the slam 78 ticks in, opening take 1 (fine rubble).
        [SoundKind.BossDoorClosing] = ["bosstuer-schliessen.wav"],
        [SoundKind.BossDoorOpening] = ["bosstuer-oeffnen.wav"],

        // Issue #558: the portcullis, from round 2 of its listening test in issue #540 (tools/audio/fallgitterklang.py).
        // Falling is "1 - without chain", rising "2 - smoother". Iron slides on stone; nothing here is operated.
        [SoundKind.GrateFalling] = ["fallgitter-fallen.wav"],
        [SoundKind.GrateRising] = ["fallgitter-heben.wav"],

        // Issue #776: the hunter's axe, from the listening test of issue #201 (tools/audio/axtklang.py). Swing "C air
        // pressure", hit "C wet", hard hit "B haft rebounds" (round 1), charge "B fist blow" (round 2).
        [SoundKind.AxeSwing] = ["axt-hieb.wav"],
        [SoundKind.AxeHit] = ["axt-treffer-fleisch.wav"],
        [SoundKind.AxeHardHit] = ["axt-treffer-hart.wav"],
        [SoundKind.AxeCharge] = ["axt-aufladen.wav"],

        // Issue #786: the whip, from round 1 of the listening test of issue #202 (tools/audio/peitschenklang.py). Swing "C
        // long hiss", hit "B weal", hard hit "C stone trickles", charge "B whirl", pull "C leather jerk".
        [SoundKind.WhipSwing] = ["peitsche-schlag.wav"],
        [SoundKind.WhipHit] = ["peitsche-treffer-fleisch.wav"],
        [SoundKind.WhipHardHit] = ["peitsche-treffer-hart.wav"],
        [SoundKind.WhipCharge] = ["peitsche-aufladen.wav"],
        [SoundKind.WhipPull] = ["peitsche-heranziehen.wav"],

        // Issue #793: the stake crossbow, from round 2 of the listening test of issue #203 (tools/audio/armbrustklang.py). Shot
        // "A string hiss", flesh "A stab", hard "B stone breaks", reload "B rope pull" (built to the reload time of balance.json).
        [SoundKind.CrossbowShot] = ["armbrust-schuss.wav"],
        [SoundKind.CrossbowHit] = ["armbrust-treffer-fleisch.wav"],
        [SoundKind.CrossbowHardHit] = ["armbrust-treffer-hart.wav"],
        [SoundKind.CrossbowReload] = ["armbrust-nachladen.wav"],

        // Issue #1565: the shots of the two long guns (tools/audio/klaenge_uebernehmen.py).
        [SoundKind.RifleShot] = ["gewehr-schuss.wav"],
        [SoundKind.BlunderbussShot] = ["donnerbuechse-schuss.wav"],

        // Issue #815: Sirius' Relief, from the listening test of issue #438 (tools/audio/brunnenklang.py). Throw "A coin
        // plops", luck "A sparkle rises"; no luck stays silent. The water is a loop, not an event: see SoundLoops.
        [SoundKind.WellThrow] = ["brunnen-wurf.wav"],
        [SoundKind.WellLuck] = ["brunnen-glueck.wav"],

        // Issue #820: the throwing knives, from the listening test of issue #204 (tools/audio/messerklang.py). Throw "A cloth,
        // whirring", in a target "A stab, quivers", in stone "B glancing off, scraping". A knife at the end of its range is silent.
        [SoundKind.KnifeThrow] = ["wurfmesser-wurf.wav"],
        [SoundKind.KnifeHit] = ["wurfmesser-treffer-gegner.wav"],
        [SoundKind.KnifeStoneHit] = ["wurfmesser-treffer-stein.wav"],

        // Issue #854: the teleporter, from the listening test of issue #476 (tools/audio/teleporterklang.py). Waking "A horn
        // with glimmer", journey "B crystal pull" - the departure and the arrival, one file each.
        [SoundKind.TeleporterUnlocked] = ["teleporter-freischalten.wav"],
        [SoundKind.TeleporterDeparture] = ["teleporter-abreise.wav"],
        [SoundKind.TeleporterArrival] = ["teleporter-ankunft.wav"],
        // The light ring of the crypt warden (issue #1608, variant A of the listening test of #1332).
        [SoundKind.CryptWardenRingWindUp] = ["lichtring-ankuendigung.wav"],
        [SoundKind.CryptWardenRingRelease] = ["lichtring-ausloesung.wav"],
        [SoundKind.CryptWardenRingHeal] = ["lichtring-heilung.wav"],

        // Issue #1559: the crossbow skeleton and the death of the crypt warden, variant A of the listening test of #1553
        // (tools/audio/klaenge_uebernehmen.py).
        [SoundKind.CrossbowSkeletonWindUp] = ["skelett-ansage.wav"],
        [SoundKind.CrossbowSkeletonShot] = ["skelett-schuss.wav"],
        [SoundKind.CrossbowSkeletonHurt] = ["skelett-treffer-1.wav", "skelett-treffer-2.wav", "skelett-treffer-3.wav"],
        [SoundKind.CrossbowSkeletonStep] = ["skelett-schritt-1.wav", "skelett-schritt-2.wav", "skelett-schritt-3.wav"],
        [SoundKind.CrossbowSkeletonFlee] = ["skelett-flucht.wav"],
        [SoundKind.CrossbowSkeletonDied] = ["skelett-tod.wav"],
        [SoundKind.CryptWardenDied] = ["waechter-tod.wav"],

        // Issue #1567: the call of the crypt warden, version D1 of the listening test (tools/audio/klaenge_uebernehmen.py).
        [SoundKind.CryptWardenSummonWindUp] = ["waechter-ruf.wav"],

        // Issue #1581: the announcement of the stronger ghoul's leap, variant B of the listening test (tools/audio/ghulsprungklang.py).
        [SoundKind.GhoulLeapAnnounced] = ["ghul-sprung-ansage.wav"],
    }.ToImmutableDictionary());

    /// <summary>The pack the game plays: the new one.</summary>
    public static SoundPack Default => Pack1;

    /// <summary>Every pack, starting with <see cref="Default"/>.</summary>
    public static ImmutableArray<SoundPack> All => [Pack1, Old];

    /// <summary>
    /// The files of sound pack 1 that no event plays yet. Empty since #317: the last one, picking up equipment, has its
    /// event now. A file checked in ahead of its event goes here until the event comes.
    /// </summary>
    public static ImmutableArray<string> Pack1WithoutEvent => [];

    /// <summary>
    /// The files of <paramref name="kind"/> in this pack: one of them plays each time, never the same twice in a row.
    /// Empty if the pack has no sound for it.
    /// </summary>
    public ImmutableArray<string> Variants(SoundKind kind) => _files.TryGetValue(kind, out var files) ? files : [];

    /// <summary>Every file this pack plays.</summary>
    public ImmutableArray<string> Files => [.. Enum.GetValues<SoundKind>().SelectMany(kind => Variants(kind)).Distinct()];

    /// <summary>The pack after <paramref name="pack"/> in <see cref="All"/> (after the last one comes the first again).</summary>
    public static SoundPack After(SoundPack pack)
    {
        ArgumentNullException.ThrowIfNull(pack);
        var index = All.IndexOf(pack);
        return All[(index + 1) % All.Length];
    }

    public override string ToString() => Name;

    private static ImmutableArray<string> OldSteps => ["schritt-1.wav", "schritt-2.wav", "schritt-3.wav", "schritt-4.wav"];
}

/// <summary>
/// Which sound pack plays (issue #290) and the short note that names it after a switch. Presentation only - the
/// game keeps one of these next to the sound player, never in the world (a second computer may play the other pack).
/// </summary>
public sealed class SoundPackSwitch
{
    /// <summary>Seconds the name of the pack stays on screen after a switch.</summary>
    public const float NoticeSeconds = 2.5f;

    /// <summary>The pack that plays now; the game starts with <see cref="SoundPack.Default"/>.</summary>
    public SoundPack Current { get; private set; } = SoundPack.Default;

    /// <summary>Seconds the note is still shown (0 = hidden).</summary>
    public float NoticeSecondsLeft { get; private set; }

    /// <summary>The note to show, e.g. "Sounds: sound pack 1".</summary>
    public string Notice => $"Sounds: {Current.Name}";

    /// <summary>The key was pressed: the next pack plays, and its name shows for <see cref="NoticeSeconds"/>.</summary>
    public void Toggle()
    {
        Current = SoundPack.After(Current);
        NoticeSecondsLeft = NoticeSeconds;
    }

    /// <summary>Once per drawn frame: counts the note down by <paramref name="frameSeconds"/>.</summary>
    public void Update(float frameSeconds) => NoticeSecondsLeft = MathF.Max(0f, NoticeSecondsLeft - frameSeconds);
}
