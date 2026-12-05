using StarTrailStudio.Processing;

namespace StarTrailStudio.App.Services;

// Preparation and final development run once; each cumulative output runs its own passes.
public sealed record StillStackPhasePlan(int StackPasses, int Outputs, bool Reconstruct, bool Save, bool DetectTrails = false)
{
    private int PerOutput => StackPasses + (Reconstruct ? 1 : 0) + (Save ? 1 : 0);
    private int InitialPhases => DetectTrails ? 2 : 1;
    public int Total => InitialPhases + 1 + Outputs * PerOutput;

    public int Phase(StillStackWork work, LinearStackingStage? stage, int output)
    {
        if (work == StillStackWork.Preparing) { return InitialPhases; }
        if (work == StillStackWork.Developing) { return Total; }
        int preceding = InitialPhases + (output - 1) * PerOutput;
        int step = work switch
        {
            StillStackWork.Stacking => stage?.Pass ?? 1,
            StillStackWork.Reconstructing => StackPasses + 1,
            StillStackWork.Saving => StackPasses + (Reconstruct ? 1 : 0) + 1,
            _ => PerOutput
        };
        return preceding + step;
    }
}

