using StarTrailStudio.Core.Models;

namespace StarTrailStudio.Processing;

internal static class SkyMaskContour
{
    public static List<ImagePoint> Trace(byte[] pixels, int width, int height, CancellationToken token)
    {
        var edges = new Dictionary<int, List<int>>();
        for (int y = 0; y < height; y++)
        {
            token.ThrowIfCancellationRequested();
            for (int x = 0; x < width; x++)
            {
                if (pixels[y * width + x] == 3) { AddPixelEdges(pixels, width, height, x, y, edges); }
            }
        }
        var polygon = new List<ImagePoint>();
        while (edges.Count > 0)
        {
            token.ThrowIfCancellationRequested();
            var contour = TraceBoundary(edges, edges.Keys.First(), width + 1);
            polygon.AddRange(contour.Select(p => new ImagePoint(p % (width + 1) / (double)width, p / (width + 1) / (double)height)));
            // Closed loops are joined by doubled bridges, preserving even/odd fill semantics.
            polygon.Add(polygon[0]);
        }
        return polygon;
    }

    private static void AddPixelEdges(byte[] pixels, int width, int height, int x, int y, Dictionary<int, List<int>> edges)
    {
        int p = y * width + x, v = y * (width + 1) + x, stride = width + 1;
        if (y == 0 || pixels[p - width] != 3) { AddEdge(edges, v, v + 1); }
        if (x + 1 == width || pixels[p + 1] != 3) { AddEdge(edges, v + 1, v + 1 + stride); }
        if (y + 1 == height || pixels[p + width] != 3) { AddEdge(edges, v + 1 + stride, v + stride); }
        if (x == 0 || pixels[p - 1] != 3) { AddEdge(edges, v + stride, v); }
    }

    private static void AddEdge(Dictionary<int, List<int>> edges, int a, int b)
    {
        if (!edges.TryGetValue(a, out var successors)) { successors = []; edges.Add(a, successors); }
        successors.Add(b);
    }

    private static List<int> TraceBoundary(Dictionary<int, List<int>> edges, int first, int stride)
    {
        var vertices = new List<int> { first };
        int current = first;
        do
        {
            var successors = edges[current];
            int next = successors[^1];
            successors.RemoveAt(successors.Count - 1);
            if (successors.Count == 0) { edges.Remove(current); }
            AppendVertex(vertices, next, stride);
            current = next;
        } while (current != first);
        return vertices;
    }

    private static void AppendVertex(List<int> vertices, int next, int stride)
    {
        if (vertices.Count >= 2 && Collinear(vertices[^2], vertices[^1], next, stride)) { vertices[^1] = next; }
        else { vertices.Add(next); }
    }

    private static bool Collinear(int a, int b, int c, int stride) =>
        (a % stride == b % stride && b % stride == c % stride) || (a / stride == b / stride && b / stride == c / stride);
}
