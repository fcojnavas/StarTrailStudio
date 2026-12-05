using System.Diagnostics;
using System.IO;
using System.Reflection;

namespace StarTrailStudio.Tests;

internal static partial class Program
{
    private static async Task<int> RunSelectedCasesAsync((string Name, Func<Task> Run)[] tests, string[] args)
    {
        int failures = 0;
        string? filter = args is ["--test-filter", var term] ? term : null;
        string? exactName = args is ["--test-case", var caseName] ? caseName : null;
        var selected = tests.Where(test => (filter is null || test.Name.Contains(filter, StringComparison.OrdinalIgnoreCase))
            && (exactName is null || test.Name == exactName)).ToArray();
        if (selected.Length == 0)
        {
            await Console.Error.WriteLineAsync("No tests match the requested filter.");
            return 2;
        }
        // WPF permits only one Application per process, including after Shutdown.
        if (selected.Length > 1) { return await RunIsolatedCasesAsync(selected.Select(test => test.Name)); }
        foreach ((string name, Func<Task> run) in selected)
        {
            try
            {
                await run();
                Console.WriteLine($"PASS  {name}");
            }
            catch (Exception exception)
            {
                failures++;
                Console.WriteLine($"FAIL  {name}");
                Console.WriteLine(exception);
            }
        }

        return failures == 0 ? 0 : 1;
    }

    private static async Task<int> RunIsolatedCasesAsync(IEnumerable<string> names)
    {
        int failures = 0, total = 0;
        foreach (string name in names)
        {
            var start = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false };
            if (string.Equals(Path.GetFileNameWithoutExtension(Environment.ProcessPath), "dotnet", StringComparison.OrdinalIgnoreCase))
            {
                start.ArgumentList.Add(Assembly.GetExecutingAssembly().Location);
            }
            start.ArgumentList.Add("--test-case");
            start.ArgumentList.Add(name);
            using var child = Process.Start(start) ?? throw new InvalidOperationException("Could not start regression case: " + name);
            await child.WaitForExitAsync();
            total++;
            if (child.ExitCode != 0)
            {
                failures++;
                Console.WriteLine($"Case process exited with {child.ExitCode}: {name}");
            }
        }
        Console.WriteLine($"Regression: {total - failures}/{total} passed; {failures} failed.");
        return failures == 0 ? 0 : 1;
    }
}
