namespace SilverAndAsh.Core.Presentation;

/// <summary>Which death a ghoul dies (issue #1264).</summary>
public enum GhoulDeathStyle
{
    /// <summary>The last reach: one arm gives way, the other still grasps ahead, and the ghoul drops onto its belly.</summary>
    A,

    /// <summary>Knocked off its feet: one side folds, the ghoul tips over it and lies on its flank, drawn together.</summary>
    B,

    /// <summary>Astra's version (rounds 1 and 2 of the issue): rears its head, then slumps straight ahead over its feet, both arms spread.</summary>
    Astra,
}
