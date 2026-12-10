using System.Runtime.InteropServices;

namespace OutWit.Controller.AI.Vision.Spike;

/// <summary>
/// The shim over tinyexr 1.0.13 (native/vxexr.cc), built for the runner's platform and copied
/// beside the program: vxexr.dll, libvxexr.so or libvxexr.dylib.
/// </summary>
internal static class TinyExrNativeMethods
{
    #region Constants

    private const string LIBRARY = "vxexr";

    #endregion

    #region Functions

    [DllImport(LIBRARY, EntryPoint = "vx_open", CallingConvention = CallingConvention.Cdecl)]
    internal static extern int Open(byte[] path, out IntPtr handle, byte[] error, int length);

    [DllImport(LIBRARY, EntryPoint = "vx_width", CallingConvention = CallingConvention.Cdecl)]
    internal static extern int Width(IntPtr handle);

    [DllImport(LIBRARY, EntryPoint = "vx_height", CallingConvention = CallingConvention.Cdecl)]
    internal static extern int Height(IntPtr handle);

    [DllImport(LIBRARY, EntryPoint = "vx_part_count", CallingConvention = CallingConvention.Cdecl)]
    internal static extern int PartCount(IntPtr handle);

    [DllImport(LIBRARY, EntryPoint = "vx_channel_count", CallingConvention = CallingConvention.Cdecl)]
    internal static extern int ChannelCount(IntPtr handle);

    [DllImport(LIBRARY, EntryPoint = "vx_compression", CallingConvention = CallingConvention.Cdecl)]
    internal static extern int Compression(IntPtr handle);

    [DllImport(LIBRARY, EntryPoint = "vx_channel_name", CallingConvention = CallingConvention.Cdecl)]
    internal static extern int ChannelName(IntPtr handle, int index, byte[] name, int length);

    [DllImport(LIBRARY, EntryPoint = "vx_channel_read", CallingConvention = CallingConvention.Cdecl)]
    internal static extern int ChannelRead(IntPtr handle, int index, [Out] float[] destination, long count);

    [DllImport(LIBRARY, EntryPoint = "vx_close", CallingConvention = CallingConvention.Cdecl)]
    internal static extern void Close(IntPtr handle);

    #endregion
}
