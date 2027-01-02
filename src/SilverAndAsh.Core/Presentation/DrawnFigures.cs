using System.Numerics;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The figures of a level as the picture shows them (issue #1875), by the number of the enemy or dummy: every view says
/// with <see cref="DrawnFigure.Show"/> where the parts of its model are. What sticks in a figure sits on that, not on the
/// round body of the rules. Picture only; the world does not know of it.
/// </summary>
public sealed class DrawnFigures
{
    private readonly Dictionary<int, DrawnFigure> _figures = [];

    /// <summary>The number of the picture that is being drawn.</summary>
    internal int Picture { get; private set; }

    /// <summary>The figure <paramref name="id"/>, for its view to show itself in; the same one every time.</summary>
    public DrawnFigure Of(int id)
    {
        if (!_figures.TryGetValue(id, out var figure))
        {
            _figures[id] = figure = new DrawnFigure(this);
        }

        return figure;
    }

    /// <summary>The figure <paramref name="id"/> if its view has drawn it in this picture; null for one out of sight or without a model.</summary>
    public DrawnFigure? InThisPicture(int id) => _figures.TryGetValue(id, out var figure) && figure.ShownIn == Picture ? figure : null;

    /// <summary>The figure <paramref name="id"/> if it was drawn in the last finished picture: between two pictures, where it was seen last.</summary>
    public DrawnFigure? InTheLastPicture(int id) => _figures.TryGetValue(id, out var figure) && figure.ShownIn >= Picture - 1 ? figure : null;

    /// <summary>This picture is done; what is shown from now on belongs to the next one.</summary>
    public void Finish() => Picture++;
}

/// <summary>One figure as it was last drawn: its skin and the frame of every part.</summary>
public sealed class DrawnFigure
{
    private readonly DrawnFigures _figures;
    private Matrix4x4[] _frames = [];

    internal DrawnFigure(DrawnFigures figures) => _figures = figures;

    /// <summary>The surface of its model; null before the first <see cref="Show"/>.</summary>
    public FigureSkin? Skin { get; private set; }

    /// <summary>Per part of the <see cref="Skin"/>: corner relative to the pivot -> world.</summary>
    public ReadOnlySpan<Matrix4x4> Frames => _frames;

    internal int ShownIn { get; private set; } = -2;

    /// <summary>
    /// The figure is drawn with <paramref name="skin"/> in these <paramref name="frames"/> (one for each of its parts; any
    /// further ones do not count). They are copied; only the first time makes room for them.
    /// </summary>
    public void Show(FigureSkin skin, ReadOnlySpan<Matrix4x4> frames)
    {
        ArgumentNullException.ThrowIfNull(skin);
        if (_frames.Length != skin.PartCount)
        {
            _frames = new Matrix4x4[skin.PartCount];
        }

        frames[..skin.PartCount].CopyTo(_frames);
        Skin = skin;
        ShownIn = _figures.Picture;
    }
}
