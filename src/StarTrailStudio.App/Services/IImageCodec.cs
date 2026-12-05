using System.Windows.Media.Imaging;
using StarTrailStudio.Imaging;

namespace StarTrailStudio.App.Services;

public interface IImageCodec
{
    ImageMetadata ReadMetadata(string path);
    PixelBuffer Decode(string path, int? maxDimension = null);
    PixelBuffer DecodePreview(string path, int maximum = 2200);
    LinearImage DecodeLinear(string path, int? maximum = null);
    BitmapSource ToBitmapSource(PixelBuffer buffer);
    void Encode(PixelBuffer buffer, string path, int jpegQuality = 90);
    void EncodeLinear(LinearImage image, string path, int quality = 90);
}
