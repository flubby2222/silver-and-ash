namespace SilverAndAsh.BotRun;

/// <summary>The modes of the bot run, in the order "all" plays them (issue #629, #805: its own class so a test can reach the table).</summary>
internal static class BotModes
{
    /// <summary>A new mode is one more line here, not one more branch in Program.cs.</summary>
    public static BotMode[] Create(HangingEnemies stuck, FightMode fight, FurnishedMode? furnished = null, HuntMode? hunt = null, RunMode? run = null, GormMode? gorm = null)
    {
        var halls = furnished ?? new FurnishedMode();
        var chase = hunt ?? new HuntMode();
        var levels = run ?? new RunMode();
        var boss = gorm ?? new GormMode();
        return
        [
            new("arena", "every arena door: seal, escape attempts, clear, walk out; two arenas side by side; the boss door", ArenaDoors.Run),
            new("death", "die in a sealed arena and in the boss fight, restart, walk in again", DeathAndRestart.Run),
            new("boss", "run to the boss (antechamber, teleporters, boss door), win, climb the stairs", BossRun.Run),
            new("slam", "the boss door slams shut with a body in its doorway (player, ghoul, bat, Gorm): nobody in the stone", DoorSlam.Run),
            new("bat", "a bat at the boss portal: knocked at the stone, flying round a player there, falling dead beside and onto a buttress", PortalBat.Run),
            new("stuck", "stand still in every arena and the boss room: no enemy that hunts a player may hang without attacking", stuck.Run, stuck.PrintLongest),
            new("knives", "the throwing knives from the start and from the middle of every room, all round, level, up and down: stuck limit, range, no knife in the stone", KnifeThrows.Run),
            new("seeds", "build every level twice: failures, generator tries, same level for the same seed", SeedProbe.Run, SeedProbe.PrintAttemptNote),
            new("prints", "one fingerprint line per seed for the level and for its loot (the loot report's play): diff main against a branch", Prints.Run),
            new("furnished", "halls with random props, every kind of enemy on its own, a player who stands still: none may stay away or turn back and forth", halls.Run, halls.PlayAndPrint),
            new("hunt", "a hunt round the teleporter of a generated level, the player standing and walking off first: no enemy may stay away that gets there without it, and no bat may hang still or only spit", chase.Run, chase.PlayAndPrint),
            new("run", "whole levels from the start to the stairs (--order shortest|all): keys, silver, chests, loot by tier, time", levels.Run, levels.PlayAndPrint),
            new("fight", "a mortal player fights from the start to Gorm with a real weapon (--weapon blade|pistol|axe|whip|crossbow|all), or with --room single rooms three ways; not in all", fight.Run, fight.PrintWinRates, InAll: false),
            new("gorm", "stand in front of Gorm and keep the combo going, against the bot that moves: time, damage, combo tiers, stuck club (--ways, --sets, --reaction); not in all", boss.Run, boss.PlayAndPrint, InAll: false),
        ];
    }
}
