using System.Text.RegularExpressions;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Each view of an enemy draws the ring of Marked and Leech exactly once (issue #1529): a second one stood at the old place
/// while the figure trembled. Reads the source, because the views cannot be drawn in a test.
/// </summary>
public class StatusRingSourceTests
{
    [Theory]
    [InlineData("BatViews")]
    [InlineData("GhoulViews")]
    [InlineData("ModelGormView")]
    public void A_view_draws_the_status_ring_once(string view)
    {
        var source = File.ReadAllText(RepositoryFiles.Find($"src/SilverAndAsh.Game/Rendering/{view}.cs"));

        Assert.Single(Regex.Matches(source, @"StatusOutlineView\.Draw\("));
    }
}
