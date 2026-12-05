using System.IO;
using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;

namespace StarTrailStudio.App.Services;

public sealed record TimelapseCurves(double[] Original, double[] Corrected);
public sealed record TimelapseExportRequest(string[] Paths, ImageFrame[]? Corrections, ProjectDocument Document, int[] Indices, string Kind, string Output);
public enum TimelapseWork { Preparing, Analyzing, Rendering, Finishing }
public sealed record TimelapseProgress(TimelapseWork Work, int Done, int Total, int Phase, int Phases, string? CurrentPath = null);
// Owns one progressive render/export. The view model only presents progress and results.
public sealed class TimelapseExportService(IImageCodec codec, TimelapseExportRequest request, IProgress<TimelapseProgress> report, CancellationToken token)
{
    private TimelapseSettings settings => request.Document.Timelapse;

    public TimelapseCurves Run()
    {
        ValidateRequest();
        Report(TimelapseWork.Preparing, 0, 1);
        if (request.Kind != "mp4")
        {
            Directory.CreateDirectory(request.Output);
        }

        using var cache = CreateCache();
        var metadata = codec.ReadMetadata(request.Paths[0]);
        int? maximum = GetDecodeDimension(metadata);
        var pipeline = new FramePipeline(codec, request.Paths, request.Corrections, new FramePreparation(request.Document.Stacking.AlignFrames, maximum, settings.Processing.CadenceSeconds), token, preparedCache: cache);
        ConfigureDevelopment(pipeline);
        var renderer = CreateRenderer(pipeline);
        if (settings.Deflicker) { Report(TimelapseWork.Analyzing, 0, request.Indices.Length); }
        renderer.Analyze(request.Indices, settings, n => Report(TimelapseWork.Analyzing, n, request.Indices.Length, request.Paths[request.Indices[n - 1]]));
        MediaFoundationVideoWriter? writer = null;
        long diskBytes = 0;
        int outputWidth = 0, outputHeight = 0;
        var timeline = new TimelapseTimeline(settings, request.Indices.Length);
        TimelapseMoment? previous = null;
        LinearImage? cachedFrame = null;
        try
        {
            for (int i = 0; i < timeline.FrameCount; i++)
            {
                token.ThrowIfCancellationRequested();
                var moment = timeline.At(i);
                string currentPath = request.Paths[request.Indices[moment.Last]];
                Report(TimelapseWork.Rendering, i, timeline.FrameCount, currentPath);
                if (moment != previous)
                {
                    cachedFrame = renderer.Output(renderer.RenderMoment(request.Indices, moment, settings), settings, request.Document.Stacking.CropToCommonArea, request.Kind == "mp4");
                    previous = moment;
                }
                var frame = cachedFrame!;
                outputWidth = frame.Width; outputHeight = frame.Height;
                if (request.Kind == "mp4")
                {
                    writer ??= new(request.Output, frame.Width, frame.Height, settings.Fps);
                    writer.Write(frame, token);
                }
                else
                {
                    SaveSequenceFrame(ref diskBytes, i, frame);
                }

                Report(TimelapseWork.Rendering, i + 1, timeline.FrameCount, currentPath);
            }

            Report(TimelapseWork.Finishing, 0, 1);
            writer?.Complete(token);
        }
        finally
        {
            writer?.Dispose();
        }

        if (request.Kind != "preview") { TimelapseExportRecord.Save(request, outputWidth, outputHeight, token); }
        Report(TimelapseWork.Finishing, 1, 1);
        return new(renderer.Levels, renderer.Levels.Select((l, i) => l + renderer.Corrections[i]).ToArray());
    }

    private void Report(TimelapseWork work, int done, int total, string? path = null)
    {
        int phases = settings.Deflicker ? 4 : 3;
        int phase = work switch { TimelapseWork.Preparing => 1, TimelapseWork.Analyzing => 2, TimelapseWork.Rendering => phases - 1, _ => phases };
        report.Report(new(work, done, total, phase, phases, path));
    }

    private void ValidateRequest()
    {
        token.ThrowIfCancellationRequested();
        if (request.Kind is not ("preview" or "mp4" or "png" or "jpg" or "tif" or "tiff"))
        {
            throw new ArgumentException("Unsupported timelapse export format / Formato de exportación no compatible.");
        }
        _ = settings.Select(request.Paths.Length);
        if (request.Indices.Length == 0 || request.Indices.Any(i => i < 0 || i >= request.Paths.Length))
        {
            throw new ArgumentException("The export must contain valid input frames / La exportación debe contener fotogramas válidos.");
        }
    }

    private SequenceRenderer CreateRenderer(FramePipeline pipeline)
    {
        var processing = settings.Mode == TimelapseMode.Normal ? new AdvancedSettings { LightPollution = settings.Processing.LightPollution } : settings.Processing;
        return new SequenceRenderer(pipeline, processing, request.Document.Sky, token, request.Paths.Select(p => request.Document.Frames.FirstOrDefault(f => f.FilePath == p)?.TimelapseLightPollution).ToArray());
    }

    private PreparedFrameCache? CreateCache() => settings.Mode != TimelapseMode.Normal || settings.Deflicker ? new PreparedFrameCache() : null;

    private void ConfigureDevelopment(FramePipeline pipeline)
    {
        if (settings.UsePhotoDevelopment)
        {
            var photos = request.Document.Frames.ToDictionary(f => f.FilePath, StringComparer.OrdinalIgnoreCase);
            pipeline.DevelopFrame = (i, image) => photos.TryGetValue(request.Paths[i], out var photo)
                ? FrameDevelopment.Apply(image, photo, request.Document.Sky, pipeline, i, token) : image;
        }
    }

    private int? GetDecodeDimension(ImageMetadata metadata)
    {
        if (request.Kind == "preview")
        {
            return 960;
        }

        return settings.Height > 0 ? Math.Min(Math.Max(metadata.Width, metadata.Height), (int)Math.Ceiling(settings.Height / settings.Crop.Height * Math.Max(metadata.Width, metadata.Height) / (double)metadata.Height)) : null;
    }

    private void SaveSequenceFrame(ref long diskBytes, int i, LinearImage frame)
    {
        string file = Path.Combine(request.Output, $"{i:D6}." + (request.Kind == "preview" ? "jpg" : request.Kind));
        string temp = Path.Combine(request.Output, $".{i:D6}.{Guid.NewGuid():N}.partial." + (request.Kind == "preview" ? "jpg" : request.Kind));
        try
        {
            codec.EncodeLinear(frame, temp);
            token.ThrowIfCancellationRequested();
            File.Move(temp, file);
        }
        finally
        {
            if (File.Exists(temp))
            {
                File.Delete(temp);
            }
        }

        diskBytes += new FileInfo(file).Length;
        if (request.Kind == "preview" && diskBytes > 2L * 1024 * 1024 * 1024)
        {
            throw new IOException("Preview exceeds 2 GB. Reduce the selected range / Reduce el intervalo.");
        }
    }
}
