using System.IO;
using StarTrailStudio.Imaging;

namespace StarTrailStudio.App.Services;

public sealed record CumulativeOptions(string Directory, string Format = "png", int Every = 1);
public sealed class CumulativeOutput
{
    private readonly IImageCodec _codec;
    private readonly CumulativeOptions _options;
    private int _savedCount;
    public string DirectoryPath { get; }

    public CumulativeOutput(IImageCodec codec, CumulativeOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.Directory))
        {
            throw new ArgumentException("Choose a folder for the cumulative sequence.");
        }

        if (options.Every < 1 || options.Format is not ("png" or "jpg"))
        {
            throw new ArgumentException("Invalid cumulative output options.");
        }

        _codec = codec;
        _options = options;
        DirectoryPath = Path.Combine(Path.GetFullPath(options.Directory), $"StarTrail_{DateTime.Now:yyyyMMdd_HHmmss}_{Guid.NewGuid():N}");
        Directory.CreateDirectory(DirectoryPath);
    }

    public bool ShouldSave(int completed, int total) => completed % _options.Every == 0 || completed == total;
    public void Save(PixelBuffer image, int completed, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        int number = _savedCount + 1;
        string path = Path.Combine(DirectoryPath, $"{number:D6}.{_options.Format}");
        string temporary = Path.Combine(DirectoryPath, $"{number:D6}.{Guid.NewGuid():N}.partial.{_options.Format}");
        try
        {
            _codec.Encode(image, temporary, 95);
            token.ThrowIfCancellationRequested();
            File.Move(temporary, path);
            _savedCount = number;
        }
        finally
        {
            if (File.Exists(temporary))
            {
                File.Delete(temporary);
            }
        }
    }
}
