using System.IO;
using StarTrailStudio.App.Services;
using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;

namespace StarTrailStudio.Tests;

internal static class StackResultCacheTests
{
    public static async Task Run()
    {
        string directory = Path.Combine(Path.GetTempPath(), "StarTrailStudio.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var codec = new WpfImageCodec();
            string path = Path.Combine(directory, "input.png");
            var source = new PixelBuffer(2400, 8, Enumerable.Range(0, 2400 * 8).SelectMany(_ => new byte[] { 30, 60, 90, 255 }).ToArray());
            codec.Encode(source, path);
            var cache = new StackResultCache();
            var coordinator = new StackingCoordinator(codec);
            var settings = new StackSettings(false, 70, false, false, true, false);
            int renders = 0;
            var previews = new List<PixelBuffer>();
            Task<PixelBuffer> Render()
            {
                renders++;
                return coordinator.StackAsync([path], null, new InlineProgress(p =>
                {
                    if (p.Preview is not null)
                    {
                        previews.Add(p.Preview);
                    }
                }), CancellationToken.None);
            }

            Task<PixelBuffer> Get(ImageFrame[]? corrections = null, CancellationToken token = default) => cache.GetOrCreateAsync([path], corrections, settings, Render, token);
            var result = await Get();
            Check(result.Width == 2400 && result.Pixels.SequenceEqual(source.Pixels), "Stack lost native resolution or pixels.");
            Check(previews.Count > 0 && previews.All(p => p.Width <= 2200), "Native stack needs bounded progress previews.");
            Check(ReferenceEquals(result, await Get()) && renders == 1, "Export would repeat the stack.");
            string output = Path.Combine(directory, "output.png");
            codec.Encode(await Get(), output);
            Check(codec.Decode(output).Pixels.SequenceEqual(source.Pixels) && renders == 1, "Export changed the cached pixels or rendered again.");
            settings = settings with
            {
                CometEnabled = true
            };
            await Get();
            Check(renders == 2, "Settings change reused stale pixels.");
            var corrections = new[]
            {
                new ImageFrame
                {
                    FilePath = path,
                    TrailsAnalyzed = true,
                    Trails = [new TrailCandidate
                    {
                        X1 = .1,
                        Radius = .01
                    }

                    ]
                }
            };
            await Get(corrections);
            corrections[0].Trails[0].IsEnabled = false;
            await Get(corrections);
            Check(renders == 4, "Mask selection change reused stale pixels.");
            File.SetLastWriteTimeUtc(path, File.GetLastWriteTimeUtc(path).AddSeconds(10));
            await Get(corrections);
            Check(renders == 5, "Modified source reused stale pixels.");
            bool stopped = await VerifyCancellationAsync(Get, corrections, cache, path, settings);
            await Get();
            Check(stopped && renders == 6, "Cancelled render was cached.");
            settings = settings with
            {
                ReverseOrder = true
            };
            await Get();
            Check(renders == 7, "Reversing the sequence must invalidate the cached stack.");
            settings = settings with
            {
                UseEndpointsAsReferences = true
            };
            await Get();
            Check(renders == 8, "Changing reference-only endpoints must invalidate the cached stack.");
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    private static async Task<bool> VerifyCancellationAsync(Func<ImageFrame[]?, CancellationToken, Task<PixelBuffer>> Get, ImageFrame[] corrections, StackResultCache cache, string path, StackSettings settings)
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        bool stopped = false;
        try
        {
            await Get(corrections, cancelled.Token);
        }
        catch (OperationCanceledException)
        {
            stopped = true;
        }

        Check(stopped, "Cache hit ignored cancellation.");
        cache.Clear();
        stopped = false;
        try
        {
            await cache.GetOrCreateAsync([path], null, settings, () => Task.FromCanceled<PixelBuffer>(cancelled.Token), CancellationToken.None);
        }
        catch (OperationCanceledException)
        {
            stopped = true;
        }

        return stopped;
    }

    private static void Check(bool value, string message)
    {
        if (!value)
        {
            throw new InvalidOperationException(message);
        }
    }

    private sealed class InlineProgress(Action<StackProgress> report) : IProgress<StackProgress>
    {
        public void Report(StackProgress value) => report(value);
    }
}

