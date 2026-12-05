using System.IO;
using StarTrailStudio.Core.Models;
using StarTrailStudio.Infrastructure;

namespace StarTrailStudio.Tests;

internal static class ProjectDocumentStoreTests
{
    public static async Task Run()
    {
        IProjectDocumentStore store = new ProjectDocumentStore();
        var project = new ProjectDocument();
        var modifiedAt = project.ModifiedAt;
        string path = Path.Combine(Path.GetTempPath(), "StarTrailStudio.Tests", Guid.NewGuid().ToString("N"), "missing.stproj");

        ExpectArgumentException(() => store.SaveAsync(null!, path), "project", typeof(ArgumentNullException));
        foreach (string? invalidPath in new string?[] { null, "", " \t" })
        {
            Type expected = invalidPath is null ? typeof(ArgumentNullException) : typeof(ArgumentException);
            ExpectArgumentException(() => store.SaveAsync(project, invalidPath!), "filePath", expected);
            ExpectArgumentException(() => store.LoadAsync(invalidPath!), "filePath", expected);
        }

        if (project.ModifiedAt != modifiedAt || File.Exists(path) || Directory.Exists(Path.GetDirectoryName(path)))
        {
            throw new InvalidOperationException("Invalid arguments must not modify the project or create files.");
        }

        // Calling with valid arguments must still return a task, even when IO fails.
        Task<ProjectDocument> loading = store.LoadAsync(path);
        try
        {
            await loading;
        }
        catch (DirectoryNotFoundException)
        {
            return;
        }

        throw new InvalidOperationException("Missing project IO errors must be reported by the returned task.");
    }

    private static void ExpectArgumentException(Func<Task> call, string parameterName, Type exceptionType)
    {
        try
        {
            _ = call();
        }
        catch (ArgumentException exception)
        {
            if (exception.GetType() == exceptionType && exception.ParamName == parameterName)
            {
                return;
            }
            throw new InvalidOperationException("Argument validation reported the wrong exception or parameter.", exception);
        }

        throw new InvalidOperationException("Argument validation must throw before returning a task.");
    }
}
