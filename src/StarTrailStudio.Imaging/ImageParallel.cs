namespace StarTrailStudio.Imaging;

/// <summary>Bounded, synchronous processing of disjoint ranges; callers own all output buffers.</summary>
public static class ImageParallel
{
    public static void ForRows(int width, int height, Action<int, int> process, CancellationToken token = default)
        => ForRanges(height, width, process, token);

    public static void ForColumns(int width, int height, Action<int, int> process, CancellationToken token = default)
        => ForRanges(width, height, process, token);

    private static void ForRanges(int count, int itemsPerRange, Action<int, int> process, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        int workers = Math.Min(8, Environment.ProcessorCount);
        // Small previews stay serial; large images share buffers, not per-worker copies.
        if ((long)itemsPerRange * count < 262_144 || workers == 1)
        {
            process(0, count);
            token.ThrowIfCancellationRequested();
            return;
        }

        int partitions = Math.Min(count, workers * 4);
        Parallel.For(0, partitions, new ParallelOptions { MaxDegreeOfParallelism = workers, CancellationToken = token }, partition =>
        {
            int start = (int)((long)count * partition / partitions);
            int end = (int)((long)count * (partition + 1) / partitions);
            process(start, end);
        });
    }
}
