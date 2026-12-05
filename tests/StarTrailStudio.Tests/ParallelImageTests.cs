using StarTrailStudio.Imaging;

namespace StarTrailStudio.Tests;

internal static class ParallelImageTests
{
    public static Task Run()
    {
        foreach (int height in new[] { 17, 541 })
        {
            var rows = new int[height];
            ImageParallel.ForRows(1920, height, (start, end) =>
            {
                for (int y = start; y < end; y++) { Interlocked.Increment(ref rows[y]); }
            });
            Check(rows.All(count => count == 1), "Row partitions omitted or overlapped pixels.");
            VerifyCancellation(height);
        }
        return Task.CompletedTask;
    }

    private static void VerifyCancellation(int height)
    {
        using var cancellation = new CancellationTokenSource();
        bool stopped = false;
        try
        {
            ImageParallel.ForRows(1920, height, (_, _) => cancellation.Cancel(), cancellation.Token);
        }
        catch (OperationCanceledException) { stopped = true; }
        Check(stopped, "Cancellation during image processing was ignored.");
        stopped = false;
        bool invoked = false;
        try
        {
            ImageParallel.ForRows(1920, height, (_, _) => invoked = true, cancellation.Token);
        }
        catch (OperationCanceledException) { stopped = true; }
        Check(stopped && !invoked, "Canceled processing executed a pixel callback.");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) { throw new InvalidOperationException(message); }
    }
}
