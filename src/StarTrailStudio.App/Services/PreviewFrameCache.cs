using System.IO;
using StarTrailStudio.Imaging;

namespace StarTrailStudio.App.Services;
// Accessed only under the view model's preview decode gate. Four reduced frames
// cover adjacent current/previous/next requests without retaining the whole sequence.
public sealed class PreviewFrameCache(IImageCodec codec)
{
    private readonly LinkedList<(string Path, long Length, DateTime Modified, PixelBuffer Image)> _entries = new();
    public PixelBuffer Get(string path)
    {
        var info = new FileInfo(path);
        var node = _entries.First;
        while (node is not null)
        {
            var next = node.Next;
            if (string.Equals(node.Value.Path, path, StringComparison.OrdinalIgnoreCase))
            {
                var entry = node.Value;
                _entries.Remove(node);
                if (entry.Length == info.Length && entry.Modified == info.LastWriteTimeUtc)
                {
                    _entries.AddFirst(entry);
                    return entry.Image;
                }
            }

            node = next;
        }

        PixelBuffer image = codec.DecodePreview(path);
        _entries.AddFirst((path, info.Length, info.LastWriteTimeUtc, image));
        while (_entries.Count > 4)
        {
            _entries.RemoveLast();
        }

        return image;
    }
}
