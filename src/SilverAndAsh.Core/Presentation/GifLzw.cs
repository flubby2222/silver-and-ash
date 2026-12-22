namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The compression of one picture of a GIF (LZW, issue #1039) for a table of 256 colours: codes grow from 9 to 12 bits,
/// and when the table is full it starts afresh with a clear code. The bits go out in blocks of at most 255 bytes.
/// </summary>
internal sealed class GifLzw
{
    private const int LeastBitsPerColour = 8;
    private const int ClearCode = 1 << LeastBitsPerColour;
    private const int EndCode = ClearCode + 1;
    private const int FirstCode = EndCode + 1;
    private const int FirstWidth = LeastBitsPerColour + 1;
    private const int LastWidth = 12;

    // The last code of 12 bits is never given out: some decoders cannot take a completely full table.
    private const int FullAt = (1 << LastWidth) - 1;

    private const int SlotBits = 13;
    private const int Slots = 1 << SlotBits;
    private const int BlockLength = 255;

    // The table of the codes: what a slot stands for (code before and colour, plus one; 0 = free) and its code.
    private readonly int[] keys = new int[Slots];
    private readonly short[] codes = new short[Slots];
    private readonly byte[] block = new byte[BlockLength];

    private int filled;
    private int bits;
    private int bitCount;
    private int width;
    private int nextCode;

    /// <summary>Writes the image data of <paramref name="indices"/> (at least one pixel) into <paramref name="target"/>.</summary>
    public void Write(ReadOnlySpan<byte> indices, Stream target)
    {
        ArgumentOutOfRangeException.ThrowIfZero(indices.Length);
        filled = 0;
        bits = 0;
        bitCount = 0;
        target.WriteByte(LeastBitsPerColour);
        Reset();
        Emit(ClearCode, target);

        int prefix = indices[0];
        for (var pixel = 1; pixel < indices.Length; pixel++)
        {
            var colour = indices[pixel];
            var key = ((prefix << 8) | colour) + 1;
            var slot = SlotOf(key);
            if (keys[slot] == key)
            {
                prefix = codes[slot];
                continue;
            }

            Emit(prefix, target);
            Learn(slot, key, target);
            prefix = colour;
        }

        Emit(prefix, target);

        // The reader learns one more code from this last one and may read the end code a bit wider.
        Widen();
        Emit(EndCode, target);

        if (bitCount > 0)
        {
            Put((byte)bits, target);
        }

        FlushBlock(target);
        target.WriteByte(0);
    }

    private void Reset()
    {
        Array.Clear(keys);
        width = FirstWidth;
        nextCode = FirstCode;
    }

    private void Learn(int slot, int key, Stream target)
    {
        if (nextCode == FullAt)
        {
            Emit(ClearCode, target);
            Reset();
            return;
        }

        keys[slot] = key;
        codes[slot] = (short)nextCode;
        Widen();
        nextCode++;
    }

    // Codes get a bit wider once the code just given out no longer fits.
    private void Widen()
    {
        if (nextCode == 1 << width && width < LastWidth)
        {
            width++;
        }
    }

    private int SlotOf(int key)
    {
        var slot = (int)(unchecked((uint)key * 2654435761u) >> (32 - SlotBits));
        while (keys[slot] != 0 && keys[slot] != key)
        {
            slot = (slot + 1) & (Slots - 1);
        }

        return slot;
    }

    // Lowest bit first.
    private void Emit(int code, Stream target)
    {
        bits |= code << bitCount;
        bitCount += width;
        while (bitCount >= 8)
        {
            Put((byte)bits, target);
            bits >>= 8;
            bitCount -= 8;
        }
    }

    private void Put(byte value, Stream target)
    {
        block[filled++] = value;
        if (filled == BlockLength)
        {
            FlushBlock(target);
        }
    }

    private void FlushBlock(Stream target)
    {
        if (filled == 0)
        {
            return;
        }

        target.WriteByte((byte)filled);
        target.Write(block, 0, filled);
        filled = 0;
    }
}
