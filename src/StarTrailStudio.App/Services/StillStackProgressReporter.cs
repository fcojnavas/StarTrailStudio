using System.Diagnostics;
using StarTrailStudio.Imaging;
using StarTrailStudio.Processing;

namespace StarTrailStudio.App.Services;

public enum StillStackWork { Preparing, Stacking, Reconstructing, Saving, OutputReady, Developing }
public sealed record StillStackProgressInfo(StillStackWork Work, LinearStackingStage? Stage, double Percent, int Output, int Outputs, int Phase = 0, int Phases = 0, bool ReducingSkyNoise = false);

// One reporter owns the progress of the still operation, including all passes and cumulative outputs.
public sealed class StillStackProgressReporter(string[] paths, IProgress<StackProgress> progress, CancellationToken token, bool align = false, string? referencePath = null, StillStackPhasePlan? phases = null)
{
    private string[] _prepared = paths;
    private int[] _order = Enumerable.Range(0, paths.Length).ToArray();
    private int _done, _current, _output = 1, _outputs = 1, _nativeWidth;
    private LinearStackingStage? _stage;
    private StillStackWork _work = StillStackWork.Preparing;
    private bool _reducingSkyNoise;
    private double _percent = 10;
    private readonly Stopwatch _previewClock = Stopwatch.StartNew();
    private readonly Stopwatch _statusClock = Stopwatch.StartNew();

    public void PreparedPaths(string[] prepared) => _prepared = prepared;
    public void Prepared(int nativeWidth = 0) { _nativeWidth = nativeWidth; _work = StillStackWork.Stacking; _done = 0; Publish(null, true); }
    public void Read(int index)
    {
        // Neighbor reads belong to the current target, not to stack advancement.
        if (_reducingSkyNoise) { token.ThrowIfCancellationRequested(); return; }
        _current = index;
        if (_work == StillStackWork.Preparing) { _done = index + 1; }
        else if (_stage is not null) { _done = Math.Max(_done, Array.IndexOf(_order, index) + 1); }
        Publish(null, false);
    }
    public void SkyNoise(int index, bool active)
    {
        _reducingSkyNoise = active;
        _current = index;
        if (_work == StillStackWork.Stacking && _stage is not null)
        {
            _done = Math.Max(_done, Array.IndexOf(_order, index) + 1);
        }
        Publish(null, true);
    }
    public void BeginOutput(int[] order, int output, int outputs)
    {
        _order = order; _output = output; _outputs = outputs;
        _done = 0; _stage = null; _work = StillStackWork.Stacking;
        Publish(null, true);
    }
    public void Stage(LinearStackingStage stage)
    {
        // Cached regions are already complete. Keep the original plan and count
        // their passes before the remaining work instead of shrinking the total.
        int cachedPasses = Math.Max(0, (phases?.StackPasses ?? stage.Passes) - stage.Passes);
        _stage = stage with { Pass = stage.Pass + cachedPasses, Passes = stage.Passes + cachedPasses };
        _done = 0; _current = _order[0]; _work = StillStackWork.Stacking;
        if (stage.Phase == LinearStackingPhase.Reference && referencePath is not null) { _current = Math.Max(0, Array.IndexOf(_prepared, referencePath)); }
        Publish(null, true);
    }
    public void Preview(int completed, LinearImage image)
    {
        _done = Math.Max(_done, completed);
        if (_stage?.Phase != LinearStackingPhase.Reference) { _current = _order[Math.Clamp(completed - 1, 0, _order.Length - 1)]; }
        if (completed != 1 && completed != _order.Length && _previewClock.ElapsedMilliseconds < 250) { return; }
        _previewClock.Restart();
        Publish(image, true);
    }
    public void Work(StillStackWork work) { _work = work; Publish(null, true); }
    public void CompleteOutput(LinearImage image) { _work = StillStackWork.OutputReady; _done = _order.Length; Publish(image, true); }

    private double Percent()
    {
        if (_work == StillStackWork.Preparing) { return 10 + 10d * _done / _prepared.Length; }
        if (_work == StillStackWork.Developing) { return 99; }
        double part = _work switch
        {
            StillStackWork.OutputReady => 1,
            StillStackWork.Saving => .97,
            StillStackWork.Reconstructing => .93,
            _ => _stage is { } stage ? .9 * (stage.Pass - 1 + _done / (double)_order.Length) / stage.Passes : 0
        };
        return 20 + 70 * (_output - 1 + part) / _outputs;
    }

    private int DisplayTotal()
    {
        if (_work == StillStackWork.Preparing) { return _prepared.Length; }
        return _stage?.Phase == LinearStackingPhase.Reference ? 1 : _order.Length;
    }

    private StillStackProgressInfo ProgressInfo() => new StillStackProgressInfo(_work, _stage, _percent, _output, _outputs, phases?.Phase(_work, _stage, _output) ?? 0, phases?.Total ?? 0, _reducingSkyNoise);

    private void Publish(LinearImage? image, bool force)
    {
        token.ThrowIfCancellationRequested();
        if (!force && _statusClock.ElapsedMilliseconds < 100) { return; }
        _statusClock.Restart();
        _percent = Math.Clamp(Math.Max(_percent, Percent()), 0, 99);
        PixelBuffer? preview = null;
        if (image is not null)
        {
            int width = Math.Min(1200, image.Width), height = Math.Max(1, (int)(width * (double)image.Height / image.Width));
            preview = image.Resample(width, height).ToPixels();
        }
        int total = DisplayTotal();
        var info = ProgressInfo();
        progress.Report(new(Math.Min(_done, total), total, _prepared[Math.Clamp(_current, 0, _prepared.Length - 1)], preview, PreparingAlignment: _work == StillStackWork.Preparing && align, NativePixelWidth: _nativeWidth > 0 ? _nativeWidth : image?.Width ?? 0, Details: info));
    }
}


