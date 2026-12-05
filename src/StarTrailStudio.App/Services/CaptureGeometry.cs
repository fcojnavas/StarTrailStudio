using System.Globalization;
using System.IO;
using System.Windows.Media.Imaging;

namespace StarTrailStudio.App.Services;

public sealed record CaptureGeometry(double ExposureSeconds, double FocalLength35Mm, DateTime? CapturedAt)
{
    public static CaptureGeometry? Read(string path)
    {
        var exif = PhotoExif.Read(path);
        return exif.ExposureSeconds > 0 && exif.FocalLength35Mm > 0 ? new(exif.ExposureSeconds, exif.FocalLength35Mm, exif.CapturedAt) : null;
    }

    public int StarDisplacementRadius(int width, int height, CaptureGeometry? previous, CaptureGeometry? next, bool protectShortExposures = true)
    {
        double interval = ExposureSeconds;
        foreach (var other in new[]
        {
            previous,
            next
        }

        )
        {
            if (CapturedAt is DateTime date && other?.CapturedAt is DateTime neighbor)
            {
                interval = Math.Max(interval, Math.Abs((date - neighbor).TotalSeconds));
            }
        }

        // Sidereal angular speed, projected through a rectilinear lens. The image corner
        // supplies a conservative bound; 35mm-equivalent focal length includes crop factor.
        double diagonal = Math.Sqrt((double)width * width + (double)height * height);
        double focalPixels = diagonal * FocalLength35Mm / Math.Sqrt(36 * 36 + 24 * 24);
        double pixelsPerSecond = 2 * Math.PI / 86164.09 * focalPixels * (1 + Math.Pow(diagonal / (2 * focalPixels), 2));
        // Short exposures leave point-like stars. Expanding their mask due only to
        // a gap between frames would unnecessarily hide faint aircraft segments.
        if (protectShortExposures && pixelsPerSecond * ExposureSeconds <= 3)
        {
            return 1;
        }

        double displacement = pixelsPerSecond * interval;
        return (int)Math.Clamp(Math.Ceiling(displacement), 1, Math.Max(width, height));
    }
}
