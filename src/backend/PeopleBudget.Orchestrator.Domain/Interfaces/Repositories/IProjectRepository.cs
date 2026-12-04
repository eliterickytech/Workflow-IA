using PeopleBudget.Orchestrator.Domain.Aggregates.Project;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

public interface IProjectRepository
{
  Task<Project?> GetByIdAsync(ProjectId id, CancellationToken ct = default);
  Task<Project?> GetBySlugAsync(string slug, CancellationToken ct = default);
  Task<Project?> GetByNameAsync(string name, CancellationToken ct = default);
  /// <summary>Projeto que contem o subprojeto informado (subProjects[] embutido).</summary>
  Task<Project?> GetBySubProjectIdAsync(SubProjectId subProjectId, CancellationToken ct = default);
  Task<IReadOnlyList<Project>> GetAllAsync(CancellationToken ct = default);
  Task AddAsync(Project project, CancellationToken ct = default);
  Task UpdateAsync(Project project, CancellationToken ct = default);
}
