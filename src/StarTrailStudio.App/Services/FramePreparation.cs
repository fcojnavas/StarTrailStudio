namespace StarTrailStudio.App.Services;

public sealed record FramePreparation(bool Align, int? Maximum, double Cadence, int? SequenceCount = null, FramePipeline.PreparationState? Reuse = null);
