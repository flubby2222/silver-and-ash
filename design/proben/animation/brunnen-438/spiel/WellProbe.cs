using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// PROBE (issue #438) - never for the game: the one throw a motion scene is showing. The rules (price, chances, spent)
/// come later from a code session; this only says what the picture shows.
/// </summary>
public static class WellProbe
{
    public static WellProbeThrow? Current { get; set; }

    /// <summary>The hint at the well while a probe scene runs; empty hides it; null keeps the game's own.</summary>
    public static string? Prompt { get; set; }
}

/// <summary>PROBE: hit or miss, the piece, the world tick of the throw, the hand it left and where it comes up.</summary>
public sealed record WellProbeThrow(bool Hit, Equipment Piece, long ThrowTick, Vector3 From, float EmergeAngle);
