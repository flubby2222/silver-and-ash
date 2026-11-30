namespace SilverAndAsh.Core.Tests;

/// <summary>
/// Issue #886: <see cref="StandardHandles"/> decides which standard streams of the game have no target and so get the console
/// of the terminal. A wrong answer either leaves a failed start silent or bends a redirected stream (a bot run with
/// <c>&gt; file</c>) onto the console.
/// </summary>
public class StandardHandlesTests
{
    [Fact]
    public void The_numbers_are_the_ones_Windows_knows()
    {
        // GetStdHandle(STD_OUTPUT_HANDLE = -11, STD_ERROR_HANDLE = -12), AttachConsole(ATTACH_PARENT_PROCESS = -1).
        Assert.Equal(-11, StandardHandles.Output);
        Assert.Equal(-12, StandardHandles.Error);
        Assert.Equal(-1, StandardHandles.ParentProcess);
    }

    [Theory]
    [InlineData(0L, false)]
    [InlineData(-1L, false)]
    [InlineData(1L, true)]
    [InlineData(7L, true)]
    [InlineData(0x1F4L, true)]
    [InlineData(long.MaxValue, true)]
    [InlineData(-2L, true)]
    public void A_handle_leads_somewhere_unless_it_is_none_or_invalid(long handle, bool expected)
    {
        Assert.Equal(expected, StandardHandles.HasTarget(handle));
    }

    [Theory]
    [InlineData(0L, 0L, new[] { -11, -12 })]
    [InlineData(-1L, -1L, new[] { -11, -12 })]
    [InlineData(5L, 0L, new[] { -12 })]
    [InlineData(0L, 6L, new[] { -11 })]
    [InlineData(5L, 6L, new int[0])]
    public void Missing_names_exactly_the_streams_without_a_target(long output, long error, int[] expected)
    {
        var missing = StandardHandles.Missing(which => which == StandardHandles.Output ? output : error);

        Assert.Equal(expected, missing);
    }

    [Fact]
    public void Missing_asks_for_the_output_and_the_error_stream_once_each()
    {
        var asked = new List<int>();

        StandardHandles.Missing(which =>
        {
            asked.Add(which);
            return 1;
        });

        Assert.Equal([-11, -12], asked);
    }

    [Fact]
    public void Missing_needs_a_way_to_ask()
    {
        Assert.Throws<ArgumentNullException>(() => StandardHandles.Missing(null!));
    }
}
