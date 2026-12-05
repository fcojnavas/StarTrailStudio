namespace StarTrailStudio.App.Services;

public enum ImageExportFormat
{
    Jpeg,
    Png,
    Tiff
}

public sealed record ExportOptions(string FilePath, ImageExportFormat Format, int JpegQuality);
