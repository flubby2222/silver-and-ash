using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests;

internal static partial class TestKit
{
    /// <summary>The name of a kind of prop in <c>props.silverChances</c> of the balancing file ("large crate" is largeCrate).</summary>
    public static string SilverKey(PropKind kind)
    {
        var words = kind.Name.Split(' ');
        return words[0] + string.Concat(words.Skip(1).Select(word => char.ToUpperInvariant(word[0]) + word[1..]));
    }

    /// <summary>The same chance of silver for every kind of prop that breaks (issue #1814).</summary>
    public static PropSilverBalance SilverChanceOfEveryKind(float chance) => new()
    {
        Barrel = chance,
        Pumpkin = chance,
        LargeCrate = chance,
        MediumCrate = chance,
        SmallCrate = chance,
        Table = chance,
        Chair = chance,
        Bucket = chance,
        Urn = chance,
        Jug = chance,
        Pew = chance,
    };
}
