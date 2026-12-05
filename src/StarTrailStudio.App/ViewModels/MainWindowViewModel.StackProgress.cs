using System.IO;
using StarTrailStudio.App.Services;
using StarTrailStudio.Core.Models;
using StarTrailStudio.Processing;

namespace StarTrailStudio.App.ViewModels;

public sealed partial class MainWindowViewModel
{
    private bool _stackProgressActive;
    private StillStackPhasePlan? _stackPhasePlan;

    private static StillStackPhasePlan CreateStillPhasePlan(ProjectDocument document, int frames, bool save, int every)
    {
        var stacking = new LinearStackingOptions(document.Advanced.Improved, document.Stacking.GroundMethod, document.Stacking.SkyMethod);
        int outputs = save ? (frames - 1) / every + 1 : 1;
        bool reconstruct = document.Stacking.SkyMethod == GroundStackingMethod.Lighten && (document.Stacking.FillGaps || document.Advanced.Gaps != GapMethod.Off);
        return new(LinearStacker.StageCount(stacking), outputs, reconstruct, save);
    }
    private StillStackPhasePlan ActiveStackPhasePlan(ProjectDocument document, int frames, CumulativeOutput? output)
        => _stackPhasePlan ?? CreateStillPhasePlan(document, frames, output is not null, CumulativeEvery);

    private StillStackPhasePlan InitialStackPhasePlan(string[] paths)
    {
        SelectStillFrames(paths, new TimelapseSettings { Mode = TimelapseMode.Accumulative }, out var indices);
        return CreateStillPhasePlan(CreateDocument(), indices.Length, CumulativeEnabled, CumulativeEvery) with
        {
            DetectTrails = NeedsTrailAnalysis(paths, GetCorrections(paths))
        };
    }

    private string TrailAnalysisStatusText(string text)
    {
        int total = _stackPhasePlan is { DetectTrails: true } phases ? phases.Total : 0;
        if (_videoDetectTrails) { total = _videoPhaseTotal; }
        if (total == 0) { return text; }
        string phase = GetResourceText("StackTrailAnalysisPhase", "Trail detection");
        string detail = text == GetResourceText("DetectingTrails", "Detecting trails…") ? phase : phase + " · " + text;
        return PhaseStatusText(detail, 1, total);
    }

    private string PreparingStackStatusText()
    {
        string text = GetResourceText("StackPreparingInputs", "Preparing input frames");
        return _stackPhasePlan is { } phases ? PhaseStatusText(text, phases.Phase(StillStackWork.Preparing, null, 1), phases.Total) : text;
    }

    private static string PhaseStatusText(string text, int phase, int total)
        => string.Format(GetResourceText("StackPhaseFormat", "Phase {0}/{1}"), phase, total) + " · " + text;
    private string StillProgressText(StackProgress update)
    {
        var info = update.Details;
        if (info is null) { return GetResourceText("Stacking", "Stacking") + " · " + StillFrameProgressText(update); }
        string text = WorkText(info, update.PreparingAlignment);
        if (info.Work == StillStackWork.Stacking && info.Stage is { } stage)
        {
            text = ZoneText(stage) + " · " + text;
            if (stage.Passes > 1) { text += " · " + string.Format(GetResourceText("StackPassFormat", "Pass {0}/{1}"), stage.Pass, stage.Passes); }
        }
        if (info.ReducingSkyNoise || info.Work is StillStackWork.Preparing or StillStackWork.Stacking)
        {
            text += " · " + StillFrameProgressText(update);
        }
        if (info.Outputs > 1) { text = string.Format(GetResourceText("StackOutputFormat", "Cumulative image {0}/{1}"), info.Output, info.Outputs) + " · " + text; }
        if (info.Phases > 0)
        {
            text = PhaseStatusText(text, info.Phase, info.Phases);
        }
        return text;
    }

    private string StillFrameProgressText(StackProgress update)
    {
        var frame = Frames.FirstOrDefault(f => string.Equals(f.FilePath, update.CurrentPath, StringComparison.OrdinalIgnoreCase));
        var work = update.Details?.Work ?? (update.PreparingAlignment ? StillStackWork.Preparing : StillStackWork.Stacking);
        string counter = $"{update.Completed}/{update.Total}";
        if (frame is not null)
        {
            string position = string.Format(GetResourceText("StackFramePositionFormat", "Frame {0}/{1}"), frame.FrameNumber, Frames.Count);
            string key = work == StillStackWork.Preparing ? "StackPreparationProgressFormat" : "StackPassProgressFormat";
            string progress = string.Format(GetResourceText(key, "Progress {0}/{1}"), update.Completed, update.Total);
            counter = position + " · " + progress;
        }
        if (work == StillStackWork.Stacking && UseEndpointsAsReferences && CanUseEndpointsAsReferences)
        {
            counter += " · " + GetResourceText("StackEndpointReferencesNote", "First and last photos used only as references");
        }
        return counter + " · " + Path.GetFileName(update.CurrentPath);
    }

    private static double StackProgressPercent(StackProgress update) => update.Details?.Percent ?? update.Completed * 100d / update.Total;

    private static string ZoneText(LinearStackingStage stage)
    {
        string key = stage.Zone switch { LinearStackingZone.Sky => "SkyStacking", LinearStackingZone.Ground => "GroundStacking", _ => "StackBothZones" };
        return GetResourceText(key, key);
    }

    private static string WorkText(StillStackProgressInfo info, bool align)
    {
        string key = info.Work switch
        {
            StillStackWork.Preparing => align ? "StackPreparingAlignment" : "StackPreparingInputs",
            StillStackWork.Reconstructing => "StackReconstructing",
            StillStackWork.Saving => "StackSavingCumulative",
            StillStackWork.OutputReady => "StackOutputReady",
            StillStackWork.Developing => "StackDeveloping",
            _ => StageTextKey(info.Stage)
        };
        string text = GetResourceText(key, key);
        if (info.ReducingSkyNoise) { text += " · " + GetResourceText("StackReducingSkyNoise", "Reducing sky noise (aligning and combining neighboring frames)"); }
        return text;
    }

    private static string StageTextKey(LinearStackingStage? stage) => stage?.Phase switch
    {
        LinearStackingPhase.Measuring => "StackMeasuring",
        LinearStackingPhase.Rejecting => "StackRejecting",
        LinearStackingPhase.Accumulating => "StackCombining",
        LinearStackingPhase.Reference => "StackUsingReference",
        _ => "StackPreparingStack"
    };
}





