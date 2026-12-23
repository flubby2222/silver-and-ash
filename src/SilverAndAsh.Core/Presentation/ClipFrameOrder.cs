namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The order of one frame on the screen and the moment its picture goes into the recording (issue #1040): once everything
/// is drawn, or - without the HUD - straight after the 3D picture, before the HUD, the windows and the messages lie on it.
/// Either way each part is drawn once.
/// </summary>
public static class ClipFrameOrder
{
    public static void Draw(bool withoutHud, Action drawPicture, Action drawHud, Action takePicture)
    {
        ArgumentNullException.ThrowIfNull(drawPicture);
        ArgumentNullException.ThrowIfNull(drawHud);
        ArgumentNullException.ThrowIfNull(takePicture);

        drawPicture();
        if (withoutHud)
        {
            takePicture();
        }

        drawHud();
        if (!withoutHud)
        {
            takePicture();
        }
    }
}
