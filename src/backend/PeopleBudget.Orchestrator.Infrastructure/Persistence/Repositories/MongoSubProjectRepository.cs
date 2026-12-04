using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.Aggregates.Project;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;

/// <summary>Fachada de LEITURA sobre `projects`: os subprojetos vivem embutidos em
/// `projects.subProjects[]`. Achata os subprojetos de todos os projetos e hidrata o
/// `ProjectId` transiente de cada um. Escritas passam pelo aggregate Project.</summary>
public class MongoSubProjectRepository : ISubProjectRepository
{
  private readonly IMongoCollection<Project> _projects;

  public MongoSubProjectRepository(IMongoDatabase database)
  {
    _projects = database.GetCollection<Project>("projects");
  }

  private async Task<List<SubProject>> FlattenAsync(CancellationToken ct)
  {
    var projects = await _projects.Find(_ => true).ToListAsync(ct);
    var subs = new List<SubProject>();
    foreach (var p in projects)
    {
      p.HydrateSubProjects();
      subs.AddRange(p.SubProjects);
    }
    return subs;
  }

  public async Task<SubProject?> GetByIdAsync(SubProjectId id, CancellationToken ct = default)
    => (await FlattenAsync(ct)).FirstOrDefault(s => s.Id == id);

  public async Task<SubProject?> GetByNameAsync(string name, CancellationToken ct = default)
  {
    if (string.IsNullOrWhiteSpace(name)) return null;
    var trimmed = name.Trim();
    return (await FlattenAsync(ct))
      .FirstOrDefault(s => s.IsActive && string.Equals(s.Name, trimmed, StringComparison.OrdinalIgnoreCase));
  }

  public async Task<IReadOnlyList<SubProject>> GetByProjectIdAsync(ProjectId projectId, CancellationToken ct = default)
  {
    var project = await _projects.Find(p => p.Id == projectId).FirstOrDefaultAsync(ct);
    if (project is null) return Array.Empty<SubProject>();
    project.HydrateSubProjects();
    return project.SubProjects.Where(s => s.IsActive).ToList();
  }

  public async Task<IReadOnlyList<SubProject>> GetAllAsync(CancellationToken ct = default)
    => await FlattenAsync(ct);
}
