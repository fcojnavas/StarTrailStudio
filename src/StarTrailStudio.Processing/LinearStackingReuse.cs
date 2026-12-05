using StarTrailStudio.Imaging;

namespace StarTrailStudio.Processing;

// The caller owns input/settings identities and storage. Store must snapshot the samples:
// completed region buffers can subsequently be reused for composition.
public sealed record LinearStackingReuse(
    Func<LinearStackingZone, LinearImage?> Read,
    Action<LinearStackingZone, LinearImage> Store);
