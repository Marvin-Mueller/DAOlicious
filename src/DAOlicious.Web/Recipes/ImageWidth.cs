using System.Buffers.Binary;

namespace DAOlicious.Web.Recipes;

/// <summary>Reads how wide a stored picture is from its first bytes, without decoding it.</summary>
public static class ImageWidth
{
    /// <summary>The width in pixels; null when the format is unknown or the file is cut off.</summary>
    /// <param name="picture">A stream that can seek, at its start.</param>
    public static int? Read(Stream picture)
    {
        ArgumentNullException.ThrowIfNull(picture);
        Span<byte> head = stackalloc byte[30];
        var read = picture.ReadAtLeast(head, head.Length, throwOnEndOfStream: false);
        return head[..read] switch
        {
            [0xFF, 0xD8, 0xFF, ..] => OfJpeg(picture),
            [0x89, 0x50, 0x4E, 0x47, _, _, _, _, _, _, _, _, _, _, _, _, var a, var b, var c, var d, ..] => (a << 24) | (b << 16) | (c << 8) | d,
            [0x47, 0x49, 0x46, 0x38, _, _, var low, var high, ..] => low | (high << 8),
            [0x52, 0x49, 0x46, 0x46, _, _, _, _, 0x57, 0x45, 0x42, 0x50, ..] when read == head.Length => OfWebP(head),
            _ => null,
        };
    }

    /// <summary>Three kinds: with extras ("VP8X"), lossless ("VP8L") and plain ("VP8 ").</summary>
    private static int? OfWebP(ReadOnlySpan<byte> head) => head[15] switch
    {
        (byte)'X' => 1 + (head[24] | (head[25] << 8) | (head[26] << 16)),
        (byte)'L' => 1 + (BinaryPrimitives.ReadUInt16LittleEndian(head[21..]) & 0x3FFF),
        (byte)' ' => BinaryPrimitives.ReadUInt16LittleEndian(head[26..]) & 0x3FFF,
        _ => null,
    };

    /// <summary>The size stands in the frame header, behind blocks of any length (a preview, the camera's notes).</summary>
    private static int? OfJpeg(Stream picture)
    {
        picture.Position = 2;
        Span<byte> block = stackalloc byte[9];
        while (picture.ReadAtLeast(block, block.Length, throwOnEndOfStream: false) == block.Length && block[0] == 0xFF)
        {
            if (block[1] is >= 0xC0 and <= 0xCF and not (0xC4 or 0xC8 or 0xCC))
            {
                return BinaryPrimitives.ReadUInt16BigEndian(block[7..]);
            }

            // A fill byte before the marker, else the whole block: its two length bytes count themselves.
            picture.Position += block[1] == 0xFF ? 1 - block.Length : 2 + BinaryPrimitives.ReadUInt16BigEndian(block[2..]) - block.Length;
        }

        return null;
    }
}
