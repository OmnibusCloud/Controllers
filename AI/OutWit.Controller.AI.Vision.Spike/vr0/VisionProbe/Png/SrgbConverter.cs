using System.Runtime.InteropServices;
using TinyEXR;

namespace OutWit.Controller.AI.Vision.Spike.Png;

/// <summary>
/// The fallback (B): scene-linear Rec.709 to 8-bit sRGB, Blender's "Standard" view on an sRGB display.
/// <para>
/// The piecewise sRGB curve (12.92 v below 0.0031308, 1.055 v^(1/2.4) - 0.055 above), clamped, then
/// Blender's float-to-byte rounding: 0 at or below 0, 255 above 1 - 0.5/255, else floor(255 v + 0.5).
/// No dither. A half channel goes through a 65,536-entry table, so the result is exact and cheap.
/// </para>
/// </summary>
internal static class SrgbConverter
{
    #region Fields

    private static readonly byte[] HALF_TABLE = BuildHalfTable();

    #endregion

    #region Functions

    /// <summary>
    /// R, G and B channels of one frame to interleaved RGB bytes, row-major from the top.
    /// </summary>
    public static byte[] ToRgb(ChannelBuffer red, ChannelBuffer green, ChannelBuffer blue, int pixels)
    {
        var rgb = new byte[pixels * 3];
        Convert(red, rgb, 0, pixels);
        Convert(green, rgb, 1, pixels);
        Convert(blue, rgb, 2, pixels);
        return rgb;
    }

    public static byte FromLinear(double linear)
    {
        if (double.IsNaN(linear) || linear <= 0.0)
            return 0;
        var encoded = linear <= 0.0031308 ? linear * 12.92 : 1.055 * Math.Pow(linear, 1.0 / 2.4) - 0.055;
        var single = (float)encoded;
        if (single <= 0.0f)
            return 0;
        if (single > 1.0f - 0.5f / 255.0f)
            return 255;
        return (byte)(255.0f * single + 0.5f);
    }

    #endregion

    #region Tools

    private static void Convert(ChannelBuffer channel, byte[] rgb, int offset, int pixels)
    {
        switch (channel.PixelType)
        {
            case PixelType.Half:
            {
                var halves = MemoryMarshal.Cast<byte, ushort>(channel.Data);
                for (var i = 0; i < pixels; i++)
                    rgb[i * 3 + offset] = HALF_TABLE[halves[i]];
                break;
            }

            case PixelType.Float:
            {
                var floats = MemoryMarshal.Cast<byte, float>(channel.Data);
                for (var i = 0; i < pixels; i++)
                    rgb[i * 3 + offset] = FromLinear(floats[i]);
                break;
            }

            default:
                throw new InvalidDataException($"pixel type {channel.PixelType} for a colour channel");
        }
    }

    private static byte[] BuildHalfTable()
    {
        var table = new byte[65536];
        for (var bits = 0; bits < table.Length; bits++)
            table[bits] = FromLinear((double)BitConverter.UInt16BitsToHalf((ushort)bits));
        return table;
    }

    #endregion
}
