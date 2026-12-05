using System.Runtime.InteropServices;

namespace StarTrailStudio.Tests;

/// <summary>Independent Media Foundation decoder used to verify encoded pixels, not just MP4 metadata.</summary>
internal static class VideoPixelReader
{
    internal sealed record Frame(long Time, byte[] Luma);
    internal sealed record Video(int Width, int Height, List<Frame> Frames);
    private const int VideoStream = unchecked((int)0xfffffffc);

    public static Video Decode(string path)
    {
        int hr = CoInitializeEx(0, 0);
        bool ownsCom = hr >= 0;
        if (hr < 0 && hr != unchecked((int)0x80010106)) { Check(hr); }
        Check(MFStartup(0x20070, 0));
        nint reader = 0, type = 0, current = 0;
        try
        {
            Check(MFCreateSourceReaderFromURL(path, 0, out reader));
            Check(MFCreateMediaType(out type));
            Set(type, "48eba18e-f8c9-4687-bf11-0a74c9f96a8f", "73646976-0000-0010-8000-00aa00389b71");
            Set(type, "f7e34c9a-42e8-4714-b74b-cb29d72c35e5", "3231564e-0000-0010-8000-00aa00389b71");
            Check(Call<SetType>(reader, 7)(reader, VideoStream, 0, type));
            Check(Call<GetMediaType>(reader, 6)(reader, VideoStream, out current));
            var key = new Guid("1652c33d-d6b2-4012-b834-72030849a37d");
            Check(Call<Get64>(current, 8)(current, ref key, out long size));
            int width = (int)(size >> 32), height = (int)(size & uint.MaxValue);
            return new(width, height, ReadFrames(reader, width, height));
        }
        finally
        {
            Release(ref current); Release(ref type); Release(ref reader);
            MFShutdown();
            if (ownsCom) { CoUninitialize(); }
        }
    }

    private static List<Frame> ReadFrames(nint reader, int width, int height)
    {
        var frames = new List<Frame>();
        while (true)
        {
            Check(Call<Read>(reader, 9)(reader, VideoStream, 0, out _, out int flags, out long time, out nint sample));
            try
            {
                if (sample != 0) { frames.Add(new(time, ReadLuma(sample, width, height))); }
            }
            finally { Release(ref sample); }
            if ((flags & 2) != 0) { return frames; }
            if (frames.Count > 1000) { throw new InvalidOperationException("Unexpectedly long test video."); }
        }
    }

    private static byte[] ReadLuma(nint sample, int width, int height)
    {
        nint buffer = 0, twoD = 0;
        try
        {
            Check(Call<Buffer>(sample, 41)(sample, out buffer));
            var iid = new Guid("7DC9D5F9-9ED9-44ec-9BBF-0600BB589FBB");
            Check(Marshal.QueryInterface(buffer, in iid, out twoD));
            Check(Call<Lock2D>(twoD, 3)(twoD, out nint scanline, out int pitch));
            try
            {
                var bytes = new byte[width * height];
                for (int y = 0; y < height; y++) { Marshal.Copy(scanline + y * pitch, bytes, y * width, width); }
                return bytes;
            }
            finally { Check(Call<NoArgs>(twoD, 4)(twoD)); }
        }
        finally { Release(ref twoD); Release(ref buffer); }
    }

    private static void Check(int hr) => Marshal.ThrowExceptionForHR(hr);
    private static void Release(ref nint pointer)
    {
        if (pointer != 0) { Marshal.Release(pointer); pointer = 0; }
    }
    private static T Call<T>(nint pointer, int index) where T : Delegate =>
        Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(pointer), index * IntPtr.Size));
    private static void Set(nint pointer, string key, string value)
    {
        var k = new Guid(key); var v = new Guid(value);
        Check(Call<SetGuid>(pointer, 24)(pointer, ref k, ref v));
    }

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int SetGuid(nint pointer, ref Guid key, ref Guid value);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int SetType(nint pointer, int stream, nint reserved, nint type);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int GetMediaType(nint pointer, int stream, out nint type);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int Get64(nint pointer, ref Guid key, out long value);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int Read(nint pointer, int stream, int control, out int actual, out int flags, out long time, out nint sample);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int Buffer(nint pointer, out nint buffer);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int Lock2D(nint pointer, out nint scanline, out int pitch);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int NoArgs(nint pointer);
    [DllImport("ole32.dll")]
    private static extern int CoInitializeEx(nint pointer, int flags);
    [DllImport("ole32.dll")]
    private static extern void CoUninitialize();
    [DllImport("mfplat.dll")]
    private static extern int MFStartup(int version, int flags);
    [DllImport("mfplat.dll")]
    private static extern int MFShutdown();
    [DllImport("mfplat.dll")]
    private static extern int MFCreateMediaType(out nint pointer);
    [DllImport("mfreadwrite.dll", CharSet = CharSet.Unicode)]
    private static extern int MFCreateSourceReaderFromURL(string path, nint attributes, out nint reader);
}
