using StarTrailStudio.Core.Models;

namespace StarTrailStudio.Infrastructure;

internal static class ProjectDocumentValidation
{
    public static void Validate(ProjectDocument project)
    {
        if (project.FormatVersion < 1 || project.Frames.Any(f => f is null) || project.StackVersions.Any(v => v is null))
        {
            throw new InvalidDataException("Invalid project structure.");
        }
        ValidateMask(project.Sky);
        ValidateAdvanced(project.Advanced);
        ValidateAdvanced(project.Timelapse.Processing);
        foreach (var frame in project.Frames) { ValidateFrame(frame); }
        foreach (var version in project.StackVersions)
        {
            if (version.Settings.StackVersions.Count != 0) { throw new InvalidDataException("Nested stack versions are not supported."); }
            Validate(version.Settings);
            ValidateMask(version.Mask);
        }
    }

    private static void ValidateFrame(ImageFrame frame)
    {
        if (string.IsNullOrWhiteSpace(frame.FilePath) || frame.Trails.Any(t => t is null)) { throw new InvalidDataException("Invalid project frame."); }
        if (frame.DevelopMask is not null) { ValidateMask(frame.DevelopMask); }
        if (frame.LightPollution is not null) { ValidateMask(frame.LightPollution.Mask); }
        if (frame.TimelapseLightPollution is not null) { ValidateMask(frame.TimelapseLightPollution.Mask); }
    }

    private static void ValidateAdvanced(AdvancedSettings settings) => ValidateMask(settings.LightPollution.Mask);

    private static void ValidateMask(SkyMask mask)
    {
        if (mask.Polygon.Any(p => p is null) || mask.Strokes.Any(s => s is null || s.Points.Any(p => p is null)))
        {
            throw new InvalidDataException("Invalid project mask.");
        }
    }
}
