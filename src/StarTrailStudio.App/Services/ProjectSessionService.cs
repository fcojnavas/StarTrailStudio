using System.IO;
using StarTrailStudio.Core.Models;
using StarTrailStudio.Infrastructure;

namespace StarTrailStudio.App.Services;

public sealed class ProjectSessionService(string? recoveryPath = null)
{
    private readonly ProjectDocumentStore _store = new();
    private readonly SemaphoreSlim _recoveryGate = new(1);
    public string RecoveryPath { get; } = recoveryPath ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "StarTrail Studio", "Autosave", "recovery.stproj");

    public Task SaveAsync(ProjectDocument document, string path, CancellationToken cancellationToken = default) => Task.Run(() => _store.SaveAsync(document, path, cancellationToken), cancellationToken);
    public Task<ProjectDocument> LoadAsync(string path, CancellationToken cancellationToken = default) => Task.Run(() => _store.LoadAsync(path, cancellationToken), cancellationToken);
    public async Task SaveRecoveryAsync(ProjectDocument document, CancellationToken cancellationToken = default)
    {
        await _recoveryGate.WaitAsync(cancellationToken);
        try { await Task.Run(() => _store.SaveAsync(document, RecoveryPath, cancellationToken), cancellationToken); }
        finally { _recoveryGate.Release(); }
    }

    public async Task ClearRecoveryAsync()
    {
        await _recoveryGate.WaitAsync();
        try { File.Delete(RecoveryPath); }
        finally { _recoveryGate.Release(); }
    }
}
