using System.Buffers.Binary;
using System.IO.Compression;

namespace OutWit.Controller.AI.Vision.Spike.Png;

/// <summary>
/// A minimal 8-bit RGB PNG writer: IHDR, IDAT, IEND and nothing else (no text, no time, no colour
/// profile), each row filtered with the filter that gives the smallest sum of absolute values (libpng's
/// heuristic), the rows deflated by .NET's zlib at the level asked.
/// </summary>
internal static class PngWriter
{
    #region Constants

    private static readonly byte[] SIGNATURE = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    private static readonly uint[] CRC_TABLE = BuildCrcTable();

    #endregion

    #region Functions

    public static byte[] Encode(byte[] rgb, int width, int height, CompressionLevel level)
    {
        var stride = width * 3;
        var filtered = new byte[(stride + 1) * height];
        var candidate = new byte[stride];
        var best = new byte[stride];
        for (var y = 0; y < height; y++)
        {
            var row = rgb.AsSpan(y * stride, stride);
            var above = y == 0 ? Span<byte>.Empty : rgb.AsSpan((y - 1) * stride, stride);
            var bestFilter = 0;
            var bestScore = long.MaxValue;
            for (var filter = 0; filter <= 4; filter++)
            {
                Filter(filter, row, above, candidate);
                var score = Score(candidate);
                if (score < bestScore)
                {
                    bestScore = score;
                    bestFilter = filter;
                    candidate.AsSpan().CopyTo(best);
                }
            }
            filtered[y * (stride + 1)] = (byte)bestFilter;
            best.AsSpan().CopyTo(filtered.AsSpan(y * (stride + 1) + 1, stride));
        }

        using var compressed = new MemoryStream();
        using (var zlib = new ZLibStream(compressed, level, leaveOpen: true))
            zlib.Write(filtered);

        var header = new byte[13];
        BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(0), (uint)width);
        BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(4), (uint)height);
        header[8] = 8;
        header[9] = 2;

        using var output = new MemoryStream();
        output.Write(SIGNATURE);
        WriteChunk(output, "IHDR", header);
        WriteChunk(output, "IDAT", compressed.ToArray());
        WriteChunk(output, "IEND", []);
        return output.ToArray();
    }

    #endregion

    #region Tools

    private static void Filter(int filter, ReadOnlySpan<byte> row, ReadOnlySpan<byte> above, Span<byte> output)
    {
        for (var i = 0; i < row.Length; i++)
        {
            int left = i >= 3 ? row[i - 3] : 0;
            int up = above.IsEmpty ? 0 : above[i];
            int upLeft = i >= 3 && !above.IsEmpty ? above[i - 3] : 0;
            int predicted = filter switch
            {
                0 => 0,
                1 => left,
                2 => up,
                3 => (left + up) / 2,
                _ => Paeth(left, up, upLeft)
            };
            output[i] = (byte)(row[i] - predicted);
        }
    }

    private static int Paeth(int a, int b, int c)
    {
        var p = a + b - c;
        var pa = Math.Abs(p - a);
        var pb = Math.Abs(p - b);
        var pc = Math.Abs(p - c);
        if (pa <= pb && pa <= pc)
            return a;
        return pb <= pc ? b : c;
    }

    private static long Score(ReadOnlySpan<byte> filtered)
    {
        long sum = 0;
        foreach (var value in filtered)
            sum += value < 128 ? value : 256 - value;
        return sum;
    }

    private static void WriteChunk(Stream output, string type, byte[] data)
    {
        Span<byte> number = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(number, (uint)data.Length);
        output.Write(number);
        var typeBytes = System.Text.Encoding.ASCII.GetBytes(type);
        output.Write(typeBytes);
        output.Write(data);
        var crc = Crc(Crc(0xFFFFFFFFu, typeBytes), data) ^ 0xFFFFFFFFu;
        BinaryPrimitives.WriteUInt32BigEndian(number, crc);
        output.Write(number);
    }

    private static uint Crc(uint crc, ReadOnlySpan<byte> data)
    {
        foreach (var value in data)
            crc = CRC_TABLE[(crc ^ value) & 0xFF] ^ (crc >> 8);
        return crc;
    }

    private static uint[] BuildCrcTable()
    {
        var table = new uint[256];
        for (uint n = 0; n < 256; n++)
        {
            var c = n;
            for (var k = 0; k < 8; k++)
                c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            table[n] = c;
        }
        return table;
    }

    #endregion
}
