namespace StarTrailStudio.Core.Models;

public readonly record struct TimelapseMoment(int First, int Last, TimelapseMode Mode);

// Maps video time to source intervals. Shortening a growth never drops inputs.
public sealed class TimelapseTimeline
{
    public int IntroFrames { get; }
    public int GrowthFrames { get; }
    public int HoldFrames { get; }
    public int FrameCount => IntroFrames + GrowthFrames + HoldFrames;
    public int GrowthFirst { get; }
    private readonly int _inputs;
    private readonly int _introInputs;
    private readonly TimelapseMode _mode;

    public TimelapseTimeline(TimelapseSettings settings, int inputCount)
    {
        _ = settings.Select(0); // Validate even when the selection is empty.
        ArgumentOutOfRangeException.ThrowIfNegative(inputCount);
        _inputs = inputCount;
        _mode = settings.Mode;
        if (inputCount == 0) { return; }
        if (_mode == TimelapseMode.Normal) { GrowthFrames = inputCount; return; }
        IntroFrames = _mode == TimelapseMode.Accumulative && inputCount > 1 ? Frames(settings.IntroSeconds, settings.Fps) : 0;
        _introInputs = Math.Min(IntroFrames, inputCount - 1);
        GrowthFirst = Math.Max(0, _introInputs - 1);
        GrowthFrames = settings.GrowthSeconds == 0 ? inputCount - GrowthFirst : Frames(settings.GrowthSeconds, settings.Fps);
        HoldFrames = Frames(settings.HoldSeconds, settings.Fps);
    }

    private static int Frames(double seconds, int fps) => seconds == 0 ? 0 : Math.Max(1, checked((int)Math.Round(seconds * fps, MidpointRounding.AwayFromZero)));

    public TimelapseMoment At(int output)
    {
        if (output < 0 || output >= FrameCount) { throw new ArgumentOutOfRangeException(nameof(output)); }
        if (_mode == TimelapseMode.Normal) { return new(output, output, _mode); }
        if (output < IntroFrames)
        {
            int source = Math.Max(0, (int)((long)(output + 1) * _introInputs / IntroFrames) - 1);
            return new(source, source, TimelapseMode.Normal);
        }
        int position = Math.Min(output - IntroFrames, GrowthFrames - 1);
        int last = GrowthFirst + Math.Max(0, (int)((long)(position + 1) * (_inputs - GrowthFirst) / GrowthFrames) - 1);
        return new(GrowthFirst, last, _mode);
    }
}
