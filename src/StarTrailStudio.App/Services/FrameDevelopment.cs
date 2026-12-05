using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;
using StarTrailStudio.Processing;

namespace StarTrailStudio.App.Services;

public static class FrameDevelopment
{
    public static LinearImage Apply(LinearImage image, ImageFrame frame, SkyMask commonMask, FramePipeline pipeline, int index, CancellationToken token)
    {
        if (frame.Development.IsNeutral) { return image; }
        var mask = frame.DevelopMask is { } photoMask ? pipeline.MaskInReference(index, photoMask) : commonMask;
        return RegionalDevelop.Apply(image, frame.Development, mask, token);
    }
}
