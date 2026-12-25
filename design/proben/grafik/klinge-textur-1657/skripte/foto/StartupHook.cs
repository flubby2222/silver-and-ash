// Picture tool only (issue #1657): the photo scene loot-shimmer-blade-2m as a film of one full turn, so that a frame can be chosen
// in which the flash in the colour of the tier is at its lowest and the metal shows.
// DOTNET_STARTUP_HOOKS=<absolute path of BeuteSzene.dll>, then --clip loot-blade-turn --hidden --out <folder>
using System.Reflection;
using SilverAndAsh.Core.Photos;

internal class StartupHook
{
    private const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;

    public static void Initialize()
    {
        var still = PhotoScenes.All.Single(s => s.Name == "loot-shimmer-blade-2m");
        var turn = new MotionScene("loot-blade-turn", "loot-blade-turn", studio => still.Build(studio) with { Ticks = 324 }, 4);
        var all = MotionScenes.All;
        var list = all as List<MotionScene>
            ?? (List<MotionScene>)all.GetType().GetFields(Hidden).Single(f => f.FieldType == typeof(List<MotionScene>)).GetValue(all)!;
        list.Clear();
        list.Add(turn);
    }
}
