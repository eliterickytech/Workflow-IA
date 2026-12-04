using PeopleBudget.Orchestrator.Domain.Aggregates.Project;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

/// <summary>Leitura de subprojetos. Apos o embed em `projects.subProjects[]`, esta
/// interface e uma FACHADA de leitura sobre a collection `projects` (achata os
/// subprojetos). Escritas passam pelo aggregate Project (IProjectRepository).</summary>
public interface ISubProjectRepository
{
  Task<SubProject?> GetByIdAsync(SubProjectId id, CancellationToken ct = default);
  Task<SubProject?> GetByNameAsync(string name, CancellationToken ct = default);
  Task<IReadOnlyList<SubProject>> GetByProjectIdAsync(ProjectId projectId, CancellationToken ct = default);
  Task<IReadOnlyList<SubProject>> GetAllAsync(CancellationToken ct = default);
}
