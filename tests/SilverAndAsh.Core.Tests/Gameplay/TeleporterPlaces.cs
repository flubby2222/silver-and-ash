using System.Globalization;
using System.Numerics;
using System.Text;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// The surroundings the walker tests need at the teleporter of their seed (issue #1011): every new room moves the levels,
/// and a walker test whose wall or chest is gone passes without testing anything. <c>teleporter-places.txt</c> has a map for
/// each seed, and the tests compare it first. If one no longer fits, <c>tools/teleporter-places.cs</c> finds a new seed.
/// </summary>
public static class TeleporterPlaces
{
    public const string File = "tests/SilverAndAsh.Core.Tests/Gameplay/teleporter-places.txt";

    private static readonly Lazy<IReadOnlyList<TeleporterPlace>> Recorded =
        new(() => Parse(System.IO.File.ReadAllLines(RepositoryFiles.Find(File))));

    /// <summary>Fails unless the surroundings of the teleporter are the recorded ones, facing included.</summary>
    public static void AssertAsRecorded(GeneratedLevel level, TeleporterPlan plan, int seed)
    {
        var place = Recorded.Value.Single(each => each.Seed == seed);
        Assert.True(
            place.Site == plan.Site && Fits(place, level, plan),
            $"The rooms have changed, and the test proves nothing at seed {seed}. Facing {plan.Facing} there is now\n" +
            $"{string.Join('\n', Around(level, plan, place))}\nin place of, facing {place.Facing},\n{string.Join('\n', place.Rows)}");
    }

    public static bool Fits(TeleporterPlace place, GeneratedLevel level, TeleporterPlan plan) =>
        Vector2.Distance(place.Facing, plan.Facing) < 0.001f && Around(level, plan, place).SequenceEqual(place.Rows);

    /// <summary>The teleporter a place is recorded for; the midway one stands where <see cref="FarthestMidway"/> puts it.</summary>
    public static TeleporterPlan PlanOf(GeneratedLevel level, TeleporterSite site) =>
        site == TeleporterSite.Midway ? FarthestMidway.Of(level) : level.Teleporters!.Single(plan => plan.Site == site);

    /// <summary>Places of the form <c>seed site facingX facingZ</c> and the rows of the map, up to an empty line.</summary>
    public static IReadOnlyList<TeleporterPlace> Parse(IEnumerable<string> lines)
    {
        var places = new List<TeleporterPlace>();
        List<string>? rows = null;
        foreach (var line in lines.Where(line => !line.StartsWith("//", StringComparison.Ordinal)))
        {
            if (line.Length == 0)
            {
                rows = null;
            }
            else if (rows is not null)
            {
                rows.Add(line);
            }
            else
            {
                var head = line.Split(' ');
                rows = [];
                var facing = new Vector2(float.Parse(head[2], CultureInfo.InvariantCulture), float.Parse(head[3], CultureInfo.InvariantCulture));
                places.Add(new TeleporterPlace(int.Parse(head[0], CultureInfo.InvariantCulture), Enum.Parse<TeleporterSite>(head[1]), facing, rows));
            }
        }

        return places;
    }

    // The same cells around this teleporter as the map has around its T.
    private static IEnumerable<string> Around(GeneratedLevel level, TeleporterPlan plan, TeleporterPlace place)
    {
        var top = place.Rows.ToList().FindIndex(row => row.Contains('T'));
        var left = place.Rows[top].IndexOf('T');
        for (var z = 0; z < place.Rows.Count; z++)
        {
            var row = new StringBuilder();
            for (var x = 0; x < place.Rows[z].Length; x++)
            {
                row.Append(Sign(level, plan, plan.X + x - left, plan.Z + z - top));
            }

            yield return row.ToString();
        }
    }

    private static char Sign(GeneratedLevel level, TeleporterPlan plan, int x, int z)
    {
        var cell = level.Level[x, z];
        if (cell.IsSolid)
        {
            return '#';
        }

        if ((x, z) == (plan.X, plan.Z))
        {
            return 'T';
        }

        if (level.Chests!.Any(chest => (chest.X, chest.Z) == (x, z)))
        {
            return 'C';
        }

        var middle = level.Level.CellCenter(x, z);
        if (level.Level.Solids.Any(solid => solid.Covers(new Vector2(middle.X, middle.Z), Level.CellSize / 2f, 0f)))
        {
            return 'o';
        }

        return cell.FloorHeight == 0f ? '.' : '^';
    }
}

/// <summary>A recorded place: '#' wall, 'T' the teleporter, 'C' chest, 'o' another solid thing, '^' raised or sunken floor, '.' floor.</summary>
public sealed record TeleporterPlace(int Seed, TeleporterSite Site, Vector2 Facing, IReadOnlyList<string> Rows);
