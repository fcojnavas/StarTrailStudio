using System.IO;
using System.Text.Json;
using StarTrailStudio.App.Services;
using StarTrailStudio.App.ViewModels;
using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;
using StarTrailStudio.Processing;

namespace StarTrailStudio.Tests;

internal static partial class Program
{
    private static void TestAutomaticPhotoSettingsSync(WpfImageCodec codec, string directory)
    {
        var model = new MainWindowViewModel(codec, new StackPreviewDialogs(), new ProjectSessionService(Path.Combine(directory, "sync-recovery.stproj")), new ThemeService(), new LanguageService());
        for (int i = 0; i < 3; i++)
        {
            string path = Path.Combine(directory, "sync-" + i + ".tiff");
            codec.EncodeLinear(SelectionLandscape(.1 + i * .01, true), path);
            model.Frames.Add(new FrameItemViewModel(new ImageFrame { FilePath = path, IsIncluded = i < 2 }));
        }
        model.SelectedFrame = model.Frames[0];
        WaitDevelopPreview(model);
        Assert(model.Frames[0].Model.LightPollution is null, "Viewing a legacy photo must preserve inherited settings without creating an edit.");
        Assert(!model.SynchronizeDevelopAutomatically && !model.SynchronizePollutionAutomatically, "Automatic synchronization must start off.");
        model.Develop.Exposure = .2;
        model.SynchronizeDevelopAutomatically = true;
        Assert(Numeric.NearlyEqual(model.Frames[1].Model.Development.Full.Exposure, .2), "Enabling development synchronization did not copy current settings.");
        model.Develop.Exposure = .4;
        model.DevelopChanged();
        Assert(Numeric.NearlyEqual(model.Frames[1].Model.Development.Full.Exposure, .4) && model.Frames[2].Model.Development.IsNeutral, "Development synchronization ignored marked scope.");
        model.SynchronizeDevelopAutomatically = false;
        model.Develop.Exposure = .6;
        model.DevelopChanged();
        Assert(Numeric.NearlyEqual(model.Frames[1].Model.Development.Full.Exposure, .4), "Disabling development synchronization still changed another photo.");
        foreach (var frame in model.Frames) { frame.Model.Development = new(); }
        model.ActiveLightPollution.Enabled = true;
        model.ActiveLightPollution.Strength = 0;
        model.ActiveLightPollution.SkyExposure = 1;
        model.ActiveLightPollution.Mask = new() { Polygon = [new(0, 0), new(1, 0), new(1, .5), new(0, .5)], Feather = 0 };
        model.SynchronizePollutionAutomatically = true;
        Assert(Numeric.NearlyEqual(model.Frames[1].Model.LightPollution!.SkyExposure, 1) && model.Frames[2].Model.LightPollution is null, "Enabling pollution synchronization ignored checked photos.");
        Assert(!ReferenceEquals(model.Frames[0].Model.LightPollution!.Mask, model.Frames[1].Model.LightPollution!.Mask), "Synchronized pollution masks share mutable state.");
        model.ActiveLightPollution.SkyExposure = 2;
        model.StudioChanged("ActiveLightPollution.SkyExposure");
        Assert(Numeric.NearlyEqual(model.Frames[1].Model.LightPollution!.SkyExposure, 2), "Pollution changes did not synchronize.");
        model.SynchronizePollutionAutomatically = false;
        model.ActiveLightPollution.SkyExposure = 1;
        model.StudioChanged("ActiveLightPollution.SkyExposure");
        Assert(Numeric.NearlyEqual(model.Frames[1].Model.LightPollution!.SkyExposure, 2), "Independent pollution editing changed another photo.");
        model.IsTimelapse = true;
        Assert(!model.ActiveLightPollution.Enabled, "Trails pollution leaked into Timelapse.");
        model.IsTimelapse = false;
        model.SynchronizePollutionAutomatically = true;
        model.RecordUndoCheckpoint();
        model.ActiveLightPollution.SkyExposure = .5;
        model.StudioChanged("ActiveLightPollution.SkyExposure");
        model.RecordUndoCheckpoint();
        model.UndoCommand.Execute(null);
        Assert(model.Frames.Take(2).All(f => Numeric.NearlyEqual(f.Model.LightPollution!.SkyExposure, 1)), "Undo did not restore all synchronized photos.");
        model.SynchronizePollutionAutomatically = false;
        model.Frames[1].Model.LightPollution!.SkyExposure = 2;
        VerifyPerPhotoPollutionRendering(codec, model, directory);
        VerifyAlignedPhotoPollution(codec, directory);
        model.SelectedFrame = null;
        WaitDevelopPreview(model);
    }

    private static void VerifyAlignedPhotoPollution(WpfImageCodec codec, string directory)
    {
        var first = new LinearImage(256, 192);
        Array.Fill(first.Data, .02f);
        uint textureState = 982;
        for (int y = 100; y < 192; y++)
        {
            for (int x = 0; x < 256; x++)
            {
                for (int c = 0; c < 3; c++)
                {
                    textureState = unchecked(textureState * 1664525 + 1013904223);
                    first.Data[(y * 256 + x) * 3 + c] = (float)(.1 + textureState / (double)uint.MaxValue * .5);
                }
            }
        }
        string a = Path.Combine(directory, "pollution-align-a.png"), b = Path.Combine(directory, "pollution-align-b.png");
        codec.Encode(first.ToPixels(), a);
        codec.Encode(FrameAlignment.Translate(first.ToPixels(), new(-3, 2)), b);
        var pipeline = new FramePipeline(codec, [a, b], null, new(true, null, 30), CancellationToken.None);
        var mask = new SkyMask { Feather = 0, Polygon = [new(0, 0), new(1, 0), new(1, .5), new(0, .5)] };
        var shiftedMask = new SkyMask { Feather = 0, Polygon = mask.Polygon.Select(p => new ImagePoint(p.X + 3d / 256, p.Y - 2d / 192)).ToList() };
        var settings = new LightPollutionSettings { Enabled = true, Strength = 0, SkyExposure = 1, Mask = shiftedMask };
        var renderer = new SequenceRenderer(pipeline, new(), new(), CancellationToken.None, [new(), settings]);
        var prepared = pipeline.Read(1);
        var reference = pipeline.ReadLightPollutionReference(1);
        for (int y = 10; y < 180; y++)
        {
            for (int x = 10; x < 240; x++)
            {
                int p = (y * 256 + x) * 3;
                Assert(Math.Abs(prepared.Data[p] - reference.Data[p]) < 1e-6, "Per-photo background reference did not follow alignment.");
            }
        }
        var expected = prepared.Copy();
        new LightPollutionCorrection(reference, new() { Enabled = true, Strength = 0, SkyExposure = 1, Mask = mask }).Apply(expected);
        var actual = renderer.Render([0, 1], 1, new() { Mode = TimelapseMode.Normal, Height = 0 });
        Assert(actual.Data.Zip(expected.Data).All(p => Math.Abs(p.First - p.Second) < 1e-6), "Per-photo pollution mask did not follow camera alignment.");
    }

    private static void VerifyPerPhotoSubtraction(WpfImageCodec codec, string[] paths, ProjectDocument document)
    {
        for (int i = 0; i < 2; i++)
        {
            document.Frames[i].LightPollution!.Strength = 40 + i * 40;
            document.Frames[i].LightPollution!.SkyExposure = 0;
            document.Frames[i].LightPollution!.Mask.Polygon = [new(0, 0), new(1, 0), new(1, .5 - i * .1), new(0, .5 - i * .1)];
        }
        var pipeline = new FramePipeline(codec, paths, null, new(false, null, 30), CancellationToken.None);
        var renderer = new SequenceRenderer(pipeline, document.Advanced, new(), CancellationToken.None, document.Frames.Take(2).Select(f => f.LightPollution).ToArray());
        for (int i = 0; i < 2; i++)
        {
            var expected = codec.DecodeLinear(paths[i]);
            new LightPollutionCorrection(codec.DecodeLinear(paths[i], 1200), document.Frames[i].LightPollution!).Apply(expected);
            var actual = renderer.Render([0, 1], i, new() { Mode = TimelapseMode.Normal, Height = 0 });
            Assert(actual.Data.Zip(expected.Data).All(p => Math.Abs(p.First - p.Second) < 1e-6), "Per-photo subtraction ignored individual strength or mask.");
        }
    }

    private static void VerifyPerPhotoPollutionRendering(WpfImageCodec codec, MainWindowViewModel model, string directory)
    {
        var document = JsonSerializer.Deserialize<ProjectDocument>(JsonSerializer.Serialize(new ProjectDocument { Frames = model.Frames.Select(f => f.Model).ToList() }))!;
        Assert(Numeric.NearlyEqual(document.Frames[0].LightPollution!.SkyExposure, 1) && Numeric.NearlyEqual(document.Frames[1].LightPollution!.SkyExposure, 2) && document.Frames[2].LightPollution is null, "Project roundtrip lost per-photo settings or inheritance.");
        string[] paths = document.Frames.Take(2).Select(f => f.FilePath).ToArray();
        var pipeline = new FramePipeline(codec, paths, null, new(false, null, 30), CancellationToken.None);
        var renderer = new SequenceRenderer(pipeline, document.Advanced, new(), CancellationToken.None, document.Frames.Take(2).Select(f => f.LightPollution).ToArray());
        var legacy = new AdvancedSettings { LightPollution = new() { Enabled = true, Strength = 0, SkyExposure = 1, Mask = document.Frames[0].LightPollution!.Mask } };
        var inheritance = new SequenceRenderer(pipeline, legacy, new(), CancellationToken.None, [null, new()]);
        var neutral = new TimelapseSettings { Mode = TimelapseMode.Normal, Height = 0 };
        var uncorrected = codec.DecodeLinear(paths[1]);
        Assert(inheritance.Render([0, 1], 1, neutral).Data.SequenceEqual(uncorrected.Data), "Explicit disabled per-photo settings did not override inherited correction.");
        var inherited = codec.DecodeLinear(paths[0]);
        new LightPollutionCorrection(codec.DecodeLinear(paths[0], 1200), legacy.LightPollution).Apply(inherited);
        Assert(inheritance.Render([0, 1], 0, neutral).Data.SequenceEqual(inherited.Data), "An unedited legacy photo lost sequence correction.");
        var normal = new TimelapseSettings { Mode = TimelapseMode.Normal, Height = 0 };
        var expected = new List<LinearImage>();
        for (int i = 0; i < paths.Length; i++)
        {
            var original = codec.DecodeLinear(paths[i]);
            var image = original.Copy();
            new LightPollutionCorrection(codec.DecodeLinear(paths[i], 1200), document.Frames[i].LightPollution!).Apply(image);
            expected.Add(image);
            Assert(renderer.Render([0, 1], i, normal).Data.Zip(image.Data).All(p => Math.Abs(p.First - p.Second) < 1e-6), "Rendering ignored the individual photo's pollution settings.");
            int ground = (180 * image.Width + 160) * 3;
            Assert(image.Data.AsSpan(ground, 3).SequenceEqual(original.Data.AsSpan(ground, 3)), "Per-photo sky gain affected protected ground.");
        }
        var stack = renderer.Render([0, 1], 1, new() { Mode = TimelapseMode.Accumulative, Height = 0 }, true);
        Assert(stack.Data.Select((value, i) => Math.Abs(value - Math.Max(expected[0].Data[i], expected[1].Data[i]))).All(error => error < 1e-6), "Stack did not compose independently corrected photos.");
        foreach (var frame in document.Frames) { frame.TimelapseLightPollution = frame.LightPollution; }
        document.Timelapse.Height = 0;
        string output = Path.Combine(directory, "per-photo-export");
        new TimelapseExportService(codec, new(paths, null, document, [0, 1], "tiff", output), new Progress<TimelapseProgress>(), CancellationToken.None).Run();
        for (int i = 0; i < 2; i++)
        {
            var actual = codec.DecodeLinear(Path.Combine(output, $"{i:D6}.tiff"));
            Assert(actual.Data.Zip(expected[i].Data).All(p => Math.Abs(p.First - p.Second) < .0001), "Timelapse export ignored per-photo pollution.");
        }
        VerifyPerPhotoSubtraction(codec, paths, document);
    }
}
