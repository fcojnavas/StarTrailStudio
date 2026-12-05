using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;

namespace StarTrailStudio.Processing;

// Active edges avoid examining every polygon segment on every image row.
// Intersections retain the original expression: no incremental rounding drift.
internal static class SkyMaskScanlines
{
    private readonly record struct Edge(ImagePoint A, ImagePoint B, int First, int Last);

    public static void Fill(IReadOnlyList<ImagePoint> polygon, int width, int height, float[] pixels, CancellationToken token)
    {
        var edges = PrepareEdges(polygon, height, token);
        ImageParallel.ForRows(width, height, (start, end) => FillRange(edges, width, height, pixels, start, end, token), token);
    }

    private static Edge[] PrepareEdges(IReadOnlyList<ImagePoint> polygon, int height, CancellationToken token)
    {
        var edges = new List<Edge>();
        for (int i = 0, j = polygon.Count - 1; i < polygon.Count; j = i++)
        {
            token.ThrowIfCancellationRequested();
            var a = polygon[i];
            var b = polygon[j];
            int first = RowAtOrAbove(Math.Min(a.Y, b.Y), height), last = RowAtOrAbove(Math.Max(a.Y, b.Y), height);
            if (first < last) { edges.Add(new(a, b, first, last)); }
        }
        edges.Sort(static (a, b) => a.First.CompareTo(b.First));
        return edges.ToArray();
    }

    private static int RowAtOrAbove(double value, int height)
    {
        int row = (int)Math.Clamp(Math.Ceiling(value * height - .5), 0, height);
        // Correct the estimate at floating-point half-pixel boundaries using the
        // exact same row coordinate/comparison as the original scan converter.
        while (row > 0 && (row - .5) / height >= value) { row--; }
        while (row < height && (row + .5) / height < value) { row++; }
        return row;
    }

    private static void FillRange(Edge[] edges, int width, int height, float[] pixels, int start, int end, CancellationToken token)
    {
        var active = new List<Edge>();
        var crossings = new double[edges.Length];
        int next = 0;
        for (int row = start; row < end; row++)
        {
            token.ThrowIfCancellationRequested();
            while (next < edges.Length && edges[next].First <= row)
            {
                if (edges[next].Last > row) { active.Add(edges[next]); }
                next++;
            }
            int count = Crossings(active, row, height, crossings);
            Array.Sort(crossings, 0, count);
            for (int i = 0; i + 1 < count; i += 2)
            {
                int left = Math.Clamp((int)Math.Ceiling(crossings[i] * width - .5), 0, width);
                int right = Math.Clamp((int)Math.Ceiling(crossings[i + 1] * width - .5), 0, width);
                Array.Fill(pixels, 1f, row * width + left, right - left);
            }
        }
    }

    private static int Crossings(List<Edge> active, int row, int height, double[] crossings)
    {
        double y = (row + .5) / height;
        int count = 0;
        for (int i = active.Count - 1; i >= 0; i--)
        {
            var edge = active[i];
            if (edge.Last <= row)
            {
                active[i] = active[^1];
                active.RemoveAt(active.Count - 1);
            }
            else { crossings[count++] = (edge.B.X - edge.A.X) * (y - edge.A.Y) / (edge.B.Y - edge.A.Y) + edge.A.X; }
        }
        return count;
    }
}
