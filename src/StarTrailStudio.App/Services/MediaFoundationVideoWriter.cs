using System.IO;
using System.Runtime.InteropServices;
using StarTrailStudio.Imaging;

namespace StarTrailStudio.App.Services;
/// <summary>Small native COM bridge to the Windows sink writer. No external encoder is required.</summary>
public sealed class MediaFoundationVideoWriter : IDisposable
{
    private IntPtr _writer;
    private int _stream;
    private readonly int _width, _height, _fps;
    private long _index;
    private bool _started, _com;
    private readonly string _temporary, _destination;
    public bool HardwareRequested { get; private set; }

    public MediaFoundationVideoWriter(string path, int width, int height, int fps, bool preferHardware = true)
    {
        if (width < 2 || height < 2 || width % 2 != 0 || height % 2 != 0 || fps <= 0)
        {
            throw new ArgumentException("H.264 requires positive even dimensions and fps.");
        }

        _width = width;
        _height = height;
        _fps = fps;
        _destination = Path.GetFullPath(path);
        _temporary = Path.Combine(Path.GetDirectoryName(_destination)!, "." + Path.GetFileNameWithoutExtension(path) + "." + Guid.NewGuid().ToString("N") + ".partial.mp4");
        try
        {
            int hr = CoInitializeEx(IntPtr.Zero, 0);
            _com = hr >= 0;
            if (hr < 0 && hr != unchecked((int)0x80010106))
            {
                Check(hr);
            }

            Check(MFStartup(0x20070, 0));
            _started = true;
            try
            {
                Initialize(preferHardware);
                HardwareRequested = preferHardware;
            }
            catch (COMException)
            {
                Release(ref _writer);
                if (File.Exists(_temporary))
                {
                    File.Delete(_temporary);
                }

                Initialize(false);
            }
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    private void Initialize(bool hardware)
    {
        IntPtr attributes = IntPtr.Zero, output = IntPtr.Zero, input = IntPtr.Zero;
        try
        {
            Check(MFCreateAttributes(out attributes, 1));
            U32(attributes, "a634a91c-822b-41b9-a494-4de4643612b0", hardware ? 1 : 0);
            Check(MFCreateSinkWriterFromURL(_temporary, IntPtr.Zero, attributes, out _writer));
            Check(MFCreateMediaType(out output));
            Configure(output, "34363248-0000-0010-8000-00aa00389b71");
            U32(output, "20332624-fb0d-4d9e-bd0d-cbf6786c102e", _height > 1080 ? 45000000 : 16000000);
            Check(Call<AddStream>(_writer, 3)(_writer, output, out _stream));
            Check(MFCreateMediaType(out input));
            Configure(input, "3231564e-0000-0010-8000-00aa00389b71");
            Check(Call<SetInput>(_writer, 4)(_writer, _stream, input, IntPtr.Zero));
            Check(Call<NoArgs>(_writer, 5)(_writer));
        }
        finally
        {
            Release(ref input);
            Release(ref output);
            Release(ref attributes);
        }
    }

    private void Configure(IntPtr type, string subtype)
    {
        GuidValue(type, "48eba18e-f8c9-4687-bf11-0a74c9f96a8f", "73646976-0000-0010-8000-00aa00389b71");
        GuidValue(type, "f7e34c9a-42e8-4714-b74b-cb29d72c35e5", subtype);
        U32(type, "e2724bb8-e676-4806-b4b2-a8d6efb44ccd", 2); // progressive
        U32(type, "5fb0fce9-be5c-4935-a811-ec838f8eed93", 5); // BT.709 transfer
        U32(type, "dbfbe4d7-0740-4ee0-8192-850ab0e21935", 2); // BT.709 primaries
        U32(type, "3e23d450-2c75-4d25-a00e-b91670d12327", 1); // BT.709 matrix
        U32(type, "c21b8ee5-b956-4071-8daf-325edf5cab11", 2); // studio range
        U64(type, "1652c33d-d6b2-4012-b834-72030849a37d", ((long)_width << 32) | (uint)_height);
        U64(type, "c459a2e8-3d2c-4e44-b132-fee5156c7bb0", ((long)_fps << 32) | 1);
        U64(type, "c6376a1e-8d0a-4027-be45-6d9a0ad39bb6", (1L << 32) | 1);
    }

    public void Write(LinearImage image, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (_writer == IntPtr.Zero || image.Width != _width || image.Height != _height)
        {
            throw new InvalidOperationException("Invalid video frame or closed encoder.");
        }

        byte[] bytes = Nv12(image);
        IntPtr buffer = IntPtr.Zero, sample = IntPtr.Zero;
        try
        {
            Check(MFCreateMemoryBuffer(bytes.Length, out buffer));
            Check(Call<LockBuffer>(buffer, 3)(buffer, out var data, out _, out _));
            try
            {
                Marshal.Copy(bytes, 0, data, bytes.Length);
            }
            finally
            {
                Check(Call<NoArgs>(buffer, 4)(buffer));
            }

            Check(Call<IntValue>(buffer, 6)(buffer, bytes.Length));
            Check(MFCreateSample(out sample));
            Check(Call<PointerValue>(sample, 42)(sample, buffer));
            long start = _index * 10000000 / _fps, end = (_index + 1) * 10000000 / _fps;
            Check(Call<LongValue>(sample, 36)(sample, start));
            Check(Call<LongValue>(sample, 38)(sample, end - start));
            Check(Call<WriteSample>(_writer, 6)(_writer, _stream, sample));
            _index++;
        }
        finally
        {
            Release(ref sample);
            Release(ref buffer);
        }
    }

    public void Complete(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (_index == 0)
        {
            throw new InvalidOperationException("No video frames.");
        }

        Check(Call<NoArgs>(_writer, 11)(_writer));
        Release(ref _writer);
        token.ThrowIfCancellationRequested();
        File.Move(_temporary, _destination, true);
    }

    public void Dispose()
    {
        Release(ref _writer);
        if (_started)
        {
            MFShutdown();
            _started = false;
        }

        if (_com)
        {
            CoUninitialize();
            _com = false;
        }

        if (File.Exists(_temporary))
        {
            File.Delete(_temporary);
        }
    }

    public static byte[] Nv12(LinearImage image)
    {
        int w = image.Width, h = image.Height;
        var data = new byte[w * h * 3 / 2];
        if (w * (long)h >= 1_000_000)
        {
            // Each worker owns disjoint Y/UV rows. Arithmetic and rounding stay identical.
            Parallel.For(0, h / 2, new ParallelOptions { MaxDegreeOfParallelism = Math.Min(8, Environment.ProcessorCount) }, row => ConvertChromaRow(image, data, row * 2));
        }
        else
        {
            for (int y = 0; y < h; y += 2)
            {
                ConvertChromaRow(image, data, y);
            }
        }

        return data;
    }

    private static void ConvertChromaRow(LinearImage image, byte[] data, int y)
    {
        for (int x = 0; x < image.Width; x += 2)
        {
            ConvertChromaBlock(image, image.Width, image.Height, data, y, x);
        }
    }

    private static double Transfer(float v) => v < .018 ? Math.Clamp(v * 4.5, 0, 1) : Math.Clamp(1.099 * Math.Pow(v, .45) - .099, 0, 1);
    private static byte Byte(double v) => (byte)Math.Clamp(Math.Round(v), 0, 255);

    private static void Check(int hr) => Marshal.ThrowExceptionForHR(hr);
    private static void Release(ref IntPtr p)
    {
        if (p != IntPtr.Zero)
        {
            Marshal.Release(p);
            p = IntPtr.Zero;
        }
    }

    private static T Call<T>(IntPtr obj, int slot)
        where T : Delegate => Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(obj), slot * IntPtr.Size));
    private static void U32(IntPtr p, string key, int value)
    {
        var id = new Guid(key);
        Check(Call<Set32>(p, 21)(p, ref id, value));
    }

    private static void U64(IntPtr p, string key, long value)
    {
        var id = new Guid(key);
        Check(Call<Set64>(p, 22)(p, ref id, value));
    }

    private static void GuidValue(IntPtr p, string key, string value)
    {
        var id = new Guid(key);
        var v = new Guid(value);
        Check(Call<SetGuid>(p, 24)(p, ref id, ref v));
    }

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int NoArgs(IntPtr p);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int Set32(IntPtr p, ref Guid key, int value);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int Set64(IntPtr p, ref Guid key, long value);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int SetGuid(IntPtr p, ref Guid key, ref Guid value);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int AddStream(IntPtr p, IntPtr type, out int stream);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int SetInput(IntPtr p, int stream, IntPtr type, IntPtr attributes);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int WriteSample(IntPtr p, int stream, IntPtr sample);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int LockBuffer(IntPtr p, out IntPtr data, out int maximum, out int current);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int IntValue(IntPtr p, int value);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int LongValue(IntPtr p, long value);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int PointerValue(IntPtr p, IntPtr value);
    [DllImport("ole32.dll")]
    private static extern int CoInitializeEx(IntPtr reserved, int flags);
    [DllImport("ole32.dll")]
    private static extern void CoUninitialize();
    [DllImport("mfplat.dll")]
    private static extern int MFStartup(int version, int flags);
    [DllImport("mfplat.dll")]
    private static extern int MFShutdown();
    [DllImport("mfplat.dll")]
    private static extern int MFCreateAttributes(out IntPtr attributes, int size);
    [DllImport("mfplat.dll")]
    private static extern int MFCreateMediaType(out IntPtr type);
    [DllImport("mfplat.dll")]
    private static extern int MFCreateMemoryBuffer(int size, out IntPtr buffer);
    [DllImport("mfplat.dll")]
    private static extern int MFCreateSample(out IntPtr sample);
    [DllImport("mfreadwrite.dll", CharSet = CharSet.Unicode)]
    private static extern int MFCreateSinkWriterFromURL(string path, IntPtr stream, IntPtr attributes, out IntPtr writer);
    private static void ConvertChromaBlock(LinearImage image, int w, int h, byte[] data, int y, int x)
    {
        double cb = 0, cr = 0;
        for (int v = 0; v < 2; v++)
        {
            for (int u = 0; u < 2; u++)
            {
                int p = (y + v) * w + x + u;
                double r = Transfer(image.Data[p * 3]), g = Transfer(image.Data[p * 3 + 1]), b = Transfer(image.Data[p * 3 + 2]);
                double l = .2126 * r + .7152 * g + .0722 * b;
                data[p] = Byte(16 + 219 * l);
                cb += (b - l) / 1.8556;
                cr += (r - l) / 1.5748;
            }
        }

        int uv = w * h + y / 2 * w + x;
        data[uv] = Byte(128 + 224 * cb / 4);
        data[uv + 1] = Byte(128 + 224 * cr / 4);
    }
}

