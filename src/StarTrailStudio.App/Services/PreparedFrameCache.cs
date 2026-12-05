using System.IO;
using System.Runtime.InteropServices;
using StarTrailStudio.Imaging;

namespace StarTrailStudio.App.Services;

/// <summary>Bounded temporary disk cache preserving float samples exactly.</summary>
public sealed class PreparedFrameCache(long budget = 8L * 1024 * 1024 * 1024) : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "StarTrailStudio.Frames", Guid.NewGuid().ToString("N"));
    private readonly Dictionary<int, (int Width, int Height)> _frames = [];
    private long _bytes;
    private bool _disabled;
    public string DirectoryPath => _directory;
    public bool Contains(int index) => _frames.ContainsKey(index);

    public void Remove(int index)
    {
        if (!_frames.Remove(index, out var size)) { return; }
        _bytes -= (long)size.Width * size.Height * 3 * sizeof(float);
        try { File.Delete(FilePath(index)); }
        catch (IOException) { Disable(); }
        catch (UnauthorizedAccessException) { Disable(); }
    }

    public LinearImage? Read(int index, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!_frames.TryGetValue(index, out var size)) { return null; }
        try
        {
            var image = new LinearImage(size.Width, size.Height);
            using var file = File.OpenRead(FilePath(index));
            var bytes = MemoryMarshal.AsBytes(image.Data.AsSpan());
            for (int offset = 0; offset < bytes.Length; offset += 65536)
            {
                token.ThrowIfCancellationRequested();
                file.ReadExactly(bytes.Slice(offset, Math.Min(65536, bytes.Length - offset)));
            }
            return image;
        }
        catch (IOException) { Disable(); return null; }
        catch (UnauthorizedAccessException) { Disable(); return null; }
    }

    public void Store(int index, LinearImage image, CancellationToken token)
    {
        long bytes = image.Data.LongLength * sizeof(float);
        if (_disabled || _frames.ContainsKey(index) || bytes > budget - _bytes) { return; }
        token.ThrowIfCancellationRequested();
        try
        {
            Directory.CreateDirectory(_directory);
            using (var file = new FileStream(FilePath(index), FileMode.CreateNew, FileAccess.Write))
            {
                var samples = MemoryMarshal.AsBytes(image.Data.AsSpan());
                for (int offset = 0; offset < samples.Length; offset += 65536)
                {
                    token.ThrowIfCancellationRequested();
                    file.Write(samples.Slice(offset, Math.Min(65536, samples.Length - offset)));
                }
            }
            _frames.Add(index, (image.Width, image.Height));
            _bytes += bytes;
        }
        catch (OperationCanceledException) { RemovePartial(index); throw; }
        catch (IOException) { Disable(); }
        catch (UnauthorizedAccessException) { Disable(); }
    }

    private string FilePath(int index) => Path.Combine(_directory, $"{index}.float");
    private void RemovePartial(int index)
    {
        try { File.Delete(FilePath(index)); }
        catch (IOException) { Disable(); }
        catch (UnauthorizedAccessException) { Disable(); }
    }
    private void Disable()
    {
        _disabled = true;
        _frames.Clear();
        if (!Directory.Exists(_directory)) { return; }
        try { Directory.Delete(_directory, true); }
        catch (IOException) { /* The cache is optional; never interrupt an export for cleanup. */ }
        catch (UnauthorizedAccessException) { /* A later OS cleanup can reclaim locked temporary files. */ }
    }
    public void Dispose() => Disable();
}
