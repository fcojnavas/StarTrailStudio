using StarTrailStudio.Core.Models;

namespace StarTrailStudio.Infrastructure;

public interface IProjectDocumentStore
{
    Task SaveAsync(ProjectDocument project, string filePath, CancellationToken cancellationToken = default);
    Task<ProjectDocument> LoadAsync(string filePath, CancellationToken cancellationToken = default);
}
