using System.Numerics;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// One part of a model that never moves, as it stands in the world (issue #1585): the views that know where it belongs hand
/// it over, <see cref="RoomFittingsView"/> puts it on the graphics card once.
/// </summary>
/// <param name="Model">The model the part belongs to. It stays its view's.</param>
/// <param name="Part">Which part of it (order of <see cref="TexturedModel.Rig"/>).</param>
/// <param name="Frame">From the part's own corners (relative to its pivot) into the world.</param>
internal readonly record struct StillPiece(TexturedModel Model, int Part, Matrix4x4 Frame);
