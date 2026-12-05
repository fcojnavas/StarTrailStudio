using StarTrailStudio.Core.Models;

namespace StarTrailStudio.Processing;

public enum LinearStackingPhase { Measuring, Rejecting, Accumulating, Reference }
public enum LinearStackingZone { Image, Sky, Ground }
public readonly record struct LinearStackingStage(LinearStackingPhase Phase, int Pass, int Passes, LinearStackingZone Zone = LinearStackingZone.Image);

internal static class LinearStackingStages
{
    public static int Passes(GroundStackingMethod method, bool improved) => method == GroundStackingMethod.RejectionMean || improved && method == GroundStackingMethod.Lighten ? 3 : 1;
    public static void Report(Action<LinearStackingStage>? progress, LinearStackingPhase phase, int pass, int passes) => progress?.Invoke(new(phase, pass, passes));
}
