using System.IO;
using StarTrailStudio.Processing;

namespace StarTrailStudio.App.ViewModels;

public sealed partial class MainWindowViewModel
{
    private SkyNoiseReductionReport? _skyNoiseReport;
    private string[] _skyNoiseSkippedFiles = [];
    public bool HasSkyNoiseReport => _skyNoiseReport is not null;
    public string SkyNoiseReportText => _skyNoiseReport is { } report
        ? string.Format(GetResourceText("SkyNoiseReportFormat", "Last stack: noise reduced in {0}/{1} photos. Untreated: {2}. Sky coverage: {3:P0}."), report.ReducedFrames, report.TotalFrames, report.SkippedFrames, report.Coverage) : "";
    public string SkyNoiseReportDetails
    {
        get
        {
            if (_skyNoiseSkippedFiles.Length == 0) { return GetResourceText("SkyNoiseReportComplete", "Valid neighboring samples were used in every photo. Coverage may vary near mask boundaries and rejected samples."); }
            string files = string.Join(Environment.NewLine, _skyNoiseSkippedFiles.Take(10).Select(Path.GetFileName));
            if (_skyNoiseSkippedFiles.Length > 10) { files += Environment.NewLine + string.Format(GetResourceText("SkyNoiseReportMore", "And {0} more."), _skyNoiseSkippedFiles.Length - 10); }
            return GetResourceText("SkyNoiseReportSkipped", "These photos were left untreated because reliable references, alignment or neighboring samples were unavailable:") + Environment.NewLine + files;
        }
    }

    private void StoreSkyNoiseReport(SkyNoiseReductionReport? report, string[] paths, int[] indices)
    {
        _skyNoiseReport = report;
        _skyNoiseSkippedFiles = report?.Frames.Where(frame => frame.ReducedPixels == 0).Select(frame => paths[indices[frame.Index]]).ToArray() ?? [];
    }

    private void NotifySkyNoiseReport()
    {
        OnPropertyChanged(nameof(HasSkyNoiseReport));
        OnPropertyChanged(nameof(SkyNoiseReportText));
        OnPropertyChanged(nameof(SkyNoiseReportDetails));
    }

    private string StackCompletionText(int count)
    {
        string text = string.Format(GetResourceText("StackCompletedFormat", "Stack completed · {0:N0} frames"), count);
        if (_skyNoiseReport is { SkippedFrames: > 0 } report)
        {
            text += " · " + string.Format(GetResourceText("SkyNoiseSkippedWarningFormat", "Sky noise reduction skipped in {0}/{1} photos. See Sky noise reduction."), report.SkippedFrames, report.TotalFrames);
        }
        return text;
    }
}
