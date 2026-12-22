using Raylib_cs;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Recording;

/// <summary>
/// The camera of the recording (issue #1038): the graphics card scales the drawn screen into a small picture of its own,
/// then copies that into a buffer on the card ("pixel pack buffer"). The copy runs while the game goes on; only the next
/// picture or the hand-over fetches it. Reading the screen at once would make the game wait for the card every time.
/// Raylib has no call for this, so the few OpenGL functions are asked for by name.
/// </summary>
internal sealed unsafe class ScreenCamera : IClipCamera, IDisposable
{
    private const uint ReadFramebuffer = 0x8CA8;
    private const uint DrawFramebuffer = 0x8CA9;
    private const uint Framebuffer = 0x8D40;
    private const uint PixelPackBuffer = 0x88EB;
    private const uint StreamRead = 0x88E1;
    private const uint ColourBufferBit = 0x4000;
    private const uint Linear = 0x2601;
    private const uint Rgba = 0x1908;
    private const uint UnsignedByte = 0x1401;

    private delegate* unmanaged<uint, uint, void> bindFramebuffer;
    private delegate* unmanaged<int, int, int, int, int, int, int, int, uint, uint, void> blitFramebuffer;
    private delegate* unmanaged<int, int, int, int, uint, uint, void*, void> readPixels;
    private delegate* unmanaged<int, uint*, void> genBuffers;
    private delegate* unmanaged<uint, uint, void> bindBuffer;
    private delegate* unmanaged<uint, nint, void*, uint, void> bufferData;
    private delegate* unmanaged<uint, nint, nint, void*, void> getBufferSubData;
    private delegate* unmanaged<int, uint*, void> deleteBuffers;

    private RenderTexture2D picture;
    private uint pixels;
    private bool loaded;

    public void Shoot(int width, int height)
    {
        Fit(width, height);

        // Everything drawn so far must be in the screen's buffer before it is copied.
        Rlgl.DrawRenderBatchActive();
        bindFramebuffer(ReadFramebuffer, 0);
        bindFramebuffer(DrawFramebuffer, picture.Id);

        // Linear, so lines one pixel wide do not vanish at half the size (the text of the HUD).
        // The target rectangle runs from bottom to top: the rows then come out from top to bottom.
        blitFramebuffer(0, 0, Raylib.GetRenderWidth(), Raylib.GetRenderHeight(), 0, height, width, 0, ColourBufferBit, Linear);

        bindFramebuffer(ReadFramebuffer, picture.Id);
        bindBuffer(PixelPackBuffer, pixels);
        readPixels(0, 0, width, height, Rgba, UnsignedByte, null);
        bindBuffer(PixelPackBuffer, 0);
        bindFramebuffer(Framebuffer, 0);
    }

    public void Fetch(Span<byte> target)
    {
        fixed (byte* data = target)
        {
            bindBuffer(PixelPackBuffer, pixels);
            getBufferSubData(PixelPackBuffer, 0, target.Length, data);
            bindBuffer(PixelPackBuffer, 0);
        }
    }

    /// <summary>Lets the card's memory go; the next picture takes it again. Only while the window is open.</summary>
    public void Dispose()
    {
        if (pixels == 0)
        {
            return;
        }

        var id = pixels;
        deleteBuffers(1, &id);
        pixels = 0;
        Raylib.UnloadRenderTexture(picture);
        picture = default;
    }

    private void Fit(int width, int height)
    {
        Load();
        if (pixels != 0 && picture.Texture.Width == width && picture.Texture.Height == height)
        {
            return;
        }

        Dispose();
        picture = Raylib.LoadRenderTexture(width, height);
        uint id;
        genBuffers(1, &id);
        pixels = id;
        bindBuffer(PixelPackBuffer, pixels);
        bufferData(PixelPackBuffer, width * height * ClipFormat.BytesPerPixel, null, StreamRead);
        bindBuffer(PixelPackBuffer, 0);
    }

    private void Load()
    {
        if (loaded)
        {
            return;
        }

        bindFramebuffer = (delegate* unmanaged<uint, uint, void>)Function("glBindFramebuffer");
        blitFramebuffer = (delegate* unmanaged<int, int, int, int, int, int, int, int, uint, uint, void>)Function("glBlitFramebuffer");
        readPixels = (delegate* unmanaged<int, int, int, int, uint, uint, void*, void>)Function("glReadPixels");
        genBuffers = (delegate* unmanaged<int, uint*, void>)Function("glGenBuffers");
        bindBuffer = (delegate* unmanaged<uint, uint, void>)Function("glBindBuffer");
        bufferData = (delegate* unmanaged<uint, nint, void*, uint, void>)Function("glBufferData");
        getBufferSubData = (delegate* unmanaged<uint, nint, nint, void*, void>)Function("glGetBufferSubData");
        deleteBuffers = (delegate* unmanaged<int, uint*, void>)Function("glDeleteBuffers");
        loaded = true;
    }

    private static void* Function(string name)
    {
        Span<sbyte> ascii = stackalloc sbyte[name.Length + 1];
        for (var i = 0; i < name.Length; i++)
        {
            ascii[i] = (sbyte)name[i];
        }

        ascii[name.Length] = 0;
        fixed (sbyte* start = ascii)
        {
            var address = Rlgl.GetProcAddress(start);
            return address is not null ? address : throw new InvalidOperationException($"OpenGL has no {name}.");
        }
    }
}
