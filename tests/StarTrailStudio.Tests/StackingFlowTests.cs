using StarTrailStudio.App.Services;
using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;
using StarTrailStudio.Processing;

namespace StarTrailStudio.Tests;

internal static class StackingFlowTests
{
    public static IEnumerable<(string Name, Func<Task> Run)> Cases() =>
        [("Stacking flow preserves pixels while reporting passes and regional previews", Numerics), ("Stacking flow progress remains monotonic across cumulative outputs and cancellation", Reporter), ("Stacking flow keeps sky-noise neighbor reads on their target frame", SkyNoiseProgress), ("Stacking flow phase numbering follows enabled operations", PhaseNumbering)];

    private static void Check(bool condition, string message)
    {
        if (!condition) { throw new InvalidOperationException(message); }
    }

    private static Task Numerics()
    {
        var frames = RegionalStackingTests.Fixtures();
        var reference = new LinearImage(3, 1);
        Array.Fill(reference.Data, .23456789f);
        float[] mask = [1, 0, .35f];
        foreach (var sky in Enum.GetValues<GroundStackingMethod>())
        {
            foreach (var ground in Enum.GetValues<GroundStackingMethod>())
            {
                CheckStages(frames, reference, mask, sky, ground, false);
                CheckStages(frames, reference, mask, sky, ground, true);
            }
        }
        CheckLargePreview();
        return Task.CompletedTask;
    }

    private static void CheckStages(LinearImage[] frames, LinearImage reference, float[] mask, GroundStackingMethod sky, GroundStackingMethod ground, bool improved)
    {
        var stages = new List<LinearStackingStage>();
        var previews = new List<(int Completed, float[] Pixels)>();
        var options = new LinearStackingOptions(improved, ground, sky, reference);
        var expected = LinearStacker.Stack(frames.Length, i => frames[i], mask, options);
        var result = LinearStacker.Stack(frames.Length, i => frames[i], mask, options with { StageProgress = stages.Add }, progress: (n, image) => previews.Add((n, image.Data.ToArray())));
        Check(result.Data.SequenceEqual(expected.Data), "Reporting changed the stack samples.");
        Check(previews[^1].Pixels.SequenceEqual(result.Data), "Last preview differs from the completed composition.");
        Check(stages.Count == LinearStacker.StageCount(options), "Planned phases differ from the actual processing stages.");
        Check(stages.Count > 0 && stages[0].Pass == 1 && stages[^1].Pass == stages[^1].Passes, "The stage range is incomplete.");
        Check(stages.All(s => s.Passes == stages[^1].Passes) && stages.Select(s => s.Pass).SequenceEqual(stages.Select(s => s.Pass).Order()), "Stage counts changed or moved backwards.");
        if (sky == GroundStackingMethod.Lighten && ground == GroundStackingMethod.SingleFrame)
        {
            Check(previews.Any(p => p.Completed < frames.Length && p.Pixels[0] < result.Data[0]), "Regional lighten does not show evolving trails.");
            Check(previews.All(p => BitConverter.SingleToInt32Bits(p.Pixels[3]) == BitConverter.SingleToInt32Bits(reference.Data[3])), "Regional previews changed the reference ground.");
        }
    }

    private static void CheckLargePreview()
    {
        var frames = Enumerable.Range(0, 3).Select(i => { var image = new LinearImage(1400, 8); Array.Fill(image.Data, .1f + i * .1f); return image; }).ToArray();
        var mask = Enumerable.Range(0, 1400 * 8).Select(i => i < 1400 * 4 ? 1f : 0f).ToArray();
        var options = new LinearStackingOptions(false, GroundStackingMethod.SingleFrame, GroundStackingMethod.Lighten, frames[0]);
        var expected = LinearStacker.Stack(3, i => frames[i], mask, options);
        var widths = new List<int>();
        var result = LinearStacker.Stack(3, i => frames[i], mask, options, progress: (_, image) => widths.Add(image.Width));
        Check(widths.Contains(1200) && widths[^1] == 1400, "Regional previews are not bounded or final native dimensions were lost.");
        Check(result.Data.SequenceEqual(expected.Data), "Preview reduction changed the full resolution stack.");
    }

    private static Task Reporter()
    {
        var reports = new List<StackProgress>();
        using var cancellation = new CancellationTokenSource();
        var reporter = new StillStackProgressReporter(["first", "second", "reference"], new ImmediateProgress(reports.Add), cancellation.Token, phases: new(3, 2, true, true));
        reporter.Work(StillStackWork.Preparing);
        reporter.Read(0); reporter.Read(1); reporter.Read(2); reporter.Prepared();
        for (int output = 1; output <= 2; output++) { ReportOutput(reporter, output); }
        reporter.Work(StillStackWork.Developing);
        var phaseNumbers = reports.Select(p => p.Details!.Phase).ToArray();
        Check(phaseNumbers.SequenceEqual(phaseNumbers.Order()) && phaseNumbers[0] == 1 && phaseNumbers[^1] == 12, "Phase numbering resets or misses the first/final phase.");
        Check(reports.All(p => p.Details!.Phases == 12), "The phase total changes during processing.");
        var values = reports.Select(p => p.Details!.Percent).ToArray();
        Check(values.SequenceEqual(values.Order()) && values.All(v => v < 100), "A phase resets overall progress or reports premature completion.");
        Check(reports.Any(p => p.Details!.Outputs == 2 && p.Details.Output == 2), "Cumulative output is not identified.");
        Check(reports.Any(p => p.Preview is not null && p.Completed == 1), "The first accumulated preview is missing.");
        var referenceReports = new List<StackProgress>();
        var referenceReporter = new StillStackProgressReporter(["first", "second", "reference"], new ImmediateProgress(referenceReports.Add), cancellation.Token, referencePath: "reference");
        referenceReporter.Prepared(1400); referenceReporter.BeginOutput([1, 0], 1, 1);
        referenceReporter.Stage(new(LinearStackingPhase.Reference, 1, 1));
        referenceReporter.Preview(2, new LinearImage(1200, 8));
        var last = referenceReports[^1];
        Check(last.Total == 1 && last.CurrentPath == "reference" && last.NativePixelWidth == 1400, "Reference progress lost its photo or native dimensions.");
        int count = reports.Count;
        cancellation.Cancel();
        try { reporter.Read(0); throw new InvalidOperationException("Cancelled progress was accepted."); }
        catch (OperationCanceledException) { Check(reports.Count == count, "Cancellation published another preview."); }
        return Task.CompletedTask;
    }

    private static Task SkyNoiseProgress()
    {
        string[] paths = Enumerable.Range(0, 15).Select(i => $"frame-{i}").ToArray();
        foreach (bool reverse in new[] { false, true })
        {
            int[] order = Enumerable.Range(1, 13).ToArray();
            if (reverse) { Array.Reverse(order); }
            var reports = new List<StackProgress>();
            var reporter = new StillStackProgressReporter(paths, new ImmediateProgress(reports.Add), CancellationToken.None);
            reporter.Prepared();
            reporter.BeginOutput(order, 1, 1);
            for (int pass = 1; pass <= 3; pass++)
            {
                reporter.Stage(new(LinearStackingPhase.Measuring, pass, 3));
                for (int position = 0; position < order.Length; position++)
                {
                    ReportNoiseTarget(reporter, reports, paths, order[position], position);
                }
            }
            var percent = reports.Select(report => report.Details!.Percent).ToArray();
            Check(percent.SequenceEqual(percent.Order()), "Sky-noise progress moved the overall percentage backwards.");
        }
        return Task.CompletedTask;
    }

    private static void ReportNoiseTarget(StillStackProgressReporter reporter, List<StackProgress> reports, string[] paths, int target, int position)
    {
        reporter.SkyNoise(target, true);
        int count = reports.Count;
        for (int source = Math.Max(0, target - 2); source <= Math.Min(14, target + 2); source++) { reporter.Read(source); }
        Check(reports.Count == count, "Neighbor reads published stack advancement or changed the target photo.");
        var active = reports[^1];
        Check(active.Details!.ReducingSkyNoise && active.CurrentPath == paths[target] && active.Completed == position + 1 && active.Total == 13, "Sky-noise progress lost its target, reverse ordering or reference-only endpoints.");
        reporter.SkyNoise(target, false);
        Check(!reports[^1].Details!.ReducingSkyNoise && reports[^1].CurrentPath == active.CurrentPath && reports[^1].Completed == active.Completed, "Finishing noise reduction moved the frame counter.");
    }

    private static Task PhaseNumbering()
    {
        CheckCachedPhasePlan();
        foreach (int passes in new[] { 1, 3, 4, 6 })
        {
            foreach (bool reconstruct in new[] { false, true })
            {
                foreach (bool save in new[] { false, true })
                {
                    CheckPhasePlan(passes, reconstruct, save, false);
                    CheckPhasePlan(passes, reconstruct, save, true);
                }
            }
        }
        return Task.CompletedTask;
    }

    private static void CheckCachedPhasePlan()
    {
        var reports = new List<StackProgress>();
        var plan = new StillStackPhasePlan(4, 1, false, false);
        var reporter = new StillStackProgressReporter(["first", "second"], new ImmediateProgress(reports.Add), CancellationToken.None, phases: plan);
        reporter.Work(StillStackWork.Preparing);
        reporter.Prepared();
        reporter.BeginOutput([0, 1], 1, 1);
        reporter.Stage(new(LinearStackingPhase.Measuring, 1, 3, LinearStackingZone.Ground));
        reporter.Stage(new(LinearStackingPhase.Rejecting, 2, 3, LinearStackingZone.Ground));
        reporter.Stage(new(LinearStackingPhase.Accumulating, 3, 3, LinearStackingZone.Ground));
        reporter.CompleteOutput(new LinearImage(1, 1));
        reporter.Work(StillStackWork.Developing);
        Check(reports.All(p => p.Details!.Phases == plan.Total), "Cached sky changed the planned phase total.");
        var stages = reports.Where(p => p.Details!.Stage is not null).Select(p => p.Details!.Stage!.Value).ToArray();
        Check(stages.Take(3).Select(s => s.Pass).SequenceEqual(new[] { 2, 3, 4 }) && stages.All(s => s.Passes == 4), "Cached sky passes were not counted before the remaining ground passes.");
        var numbers = reports.Select(p => p.Details!.Phase).ToArray();
        Check(numbers.SequenceEqual(numbers.Order()) && numbers[^1] == plan.Total, "Cached phases moved backwards or missed final development.");
    }

    private static void CheckPhasePlan(int passes, bool reconstruct, bool save, bool detectTrails)
    {
        var plan = new StillStackPhasePlan(passes, 2, reconstruct, save, detectTrails);
        var numbers = new List<int>();
        if (detectTrails) { numbers.Add(1); }
        numbers.Add(plan.Phase(StillStackWork.Preparing, null, 1));
        for (int output = 1; output <= 2; output++)
        {
            for (int pass = 1; pass <= passes; pass++)
            {
                numbers.Add(plan.Phase(StillStackWork.Stacking, new(LinearStackingPhase.Accumulating, pass, passes), output));
            }
            if (reconstruct) { numbers.Add(plan.Phase(StillStackWork.Reconstructing, null, output)); }
            if (save) { numbers.Add(plan.Phase(StillStackWork.Saving, null, output)); }
            Check(plan.Phase(StillStackWork.OutputReady, null, output) == numbers[^1], "Output completion adds a fictitious phase.");
        }
        numbers.Add(plan.Phase(StillStackWork.Developing, null, 2));
        Check(numbers.SequenceEqual(Enumerable.Range(1, plan.Total)), "Enabled phases contain gaps, repetitions or an incorrect total.");
    }
    private static void ReportOutput(StillStackProgressReporter reporter, int output)
    {
        reporter.BeginOutput([1, 0], output, 2);
        reporter.Stage(new(LinearStackingPhase.Measuring, 1, 3)); reporter.Read(1); reporter.Read(0);
        reporter.Stage(new(LinearStackingPhase.Rejecting, 2, 3)); reporter.Read(1); reporter.Read(0);
        reporter.Stage(new(LinearStackingPhase.Accumulating, 3, 3));
        reporter.Preview(1, new LinearImage(3, 1)); reporter.Preview(2, new LinearImage(3, 1));
        reporter.Work(StillStackWork.Reconstructing); reporter.Read(1); reporter.Read(0);
        reporter.Work(StillStackWork.Saving); reporter.CompleteOutput(new LinearImage(3, 1));
    }

    private sealed class ImmediateProgress(Action<StackProgress> action) : IProgress<StackProgress>
    {
        public void Report(StackProgress value) => action(value);
    }
}


