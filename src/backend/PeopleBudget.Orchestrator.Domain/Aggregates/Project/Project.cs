using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.SeedWork;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.Project;

public class Project : AggregateRoot<ProjectId>
{
  public string Name { get; private set; } = default!;
  public string Slug { get; private set; } = default!;
  public string Description { get; private set; } = default!;
  public bool IsActive { get; private set; }

  /// <summary>Rastreador de issues que o PROJETO usa (RIC-281). Antes essa escolha vivia so na
  /// configuracao pessoal de cada membro, e dois membros do mesmo projeto podiam divergir; o
  /// catalogo (skills com <c>tracker:jira</c>, <c>tracker:linear</c>) precisa de uma resposta
  /// por projeto. Nulo = nao declarado (o perfil cai na configuracao do membro).</summary>
  public Enums.ETrackerProvider? Tracker { get; private set; }

  /// <summary>Provedor de repositorio do projeto (RIC-281), pela mesma razao de <see cref="Tracker"/>.</summary>
  public Enums.ERepositoryProvider? Repository { get; private set; }

  private List<SubProject> _subProjects = new();
  public IReadOnlyCollection<SubProject> SubProjects => _subProjects.AsReadOnly();

  public DateTime CreatedAt { get; private set; }
  public DateTime? UpdatedAt { get; private set; }
  public Guid CreatedBy { get; private set; }
  public Guid? UpdatedBy { get; private set; }

  private Project() { }

  public static Project Create(
    string name,
    string slug,
    string description,
    Guid createdBy)
  {
    return new Project
    {
      Id = ValueObjects.ProjectId.CreateNew(),
      Name = name,
      Slug = slug,
      Description = description,
      IsActive = true,
      CreatedAt = DateTime.UtcNow,
      CreatedBy = createdBy
    };
  }

  public void Deactivate()
  {
    IsActive = false;
    UpdatedAt = DateTime.UtcNow;
  }

  public void Update(string name, string description, Guid updatedBy)
  {
    Name = name;
    Description = description;
    UpdatedBy = updatedBy;
    UpdatedAt = DateTime.UtcNow;
  }

  /// <summary>Declara as capacidades do projeto (RIC-281). Retorna false quando nada muda.
  /// A credencial continua sendo do membro; aqui so a escolha do produto.</summary>
  public bool SetCapabilities(Enums.ETrackerProvider? tracker, Enums.ERepositoryProvider? repository, Guid updatedBy)
  {
    if (Tracker == tracker && Repository == repository)
      return false;

    Tracker = tracker;
    Repository = repository;
    if (updatedBy != default)
      UpdatedBy = updatedBy;
    UpdatedAt = DateTime.UtcNow;
    return true;
  }


  public SubProject AddSubProject(
    string name,
    string? displayName,
    string description,
    TechnologyId? technologyId,
    string? repoPath,
    Guid createdBy)
  {
    var sub = SubProject.Create(name, displayName, description, technologyId, repoPath, createdBy);
    sub.AttachProject(Id);
    _subProjects.Add(sub);
    EnsureSingleDefaultSubProject();
    UpdatedAt = DateTime.UtcNow;
    return sub;
  }

  /// <summary>Subprojeto assumido do projeto: e dele que sai o caminho quando nada e
  /// escolhido. Null so quando o projeto nao tem subprojeto ativo.</summary>
  public SubProject? DefaultSubProject
    => _subProjects.FirstOrDefault(sub => sub.IsDefault && sub.IsActive);

  /// <summary>Elege o subprojeto padrao (RIC-218). Subprojeto inativo nao pode ser o
  /// padrao: seria eleger justamente o que esta fora de uso.</summary>
  public SubProject SetDefaultSubProject(SubProjectId id)
  {
    var target = Require(id);
    if (!target.IsActive)
      throw new DomainException($"O subprojeto '{target.Name}' esta inativo e nao pode ser o padrao.");

    foreach (var sub in _subProjects)
      sub.SetDefault(sub.Id == id);

    UpdatedAt = DateTime.UtcNow;
    return target;
  }

  /// <summary>
  /// Garante a invariante (RIC-218): havendo subprojeto ATIVO, exatamente um e o
  /// padrao. Promove o primeiro ativo quando o padrao sumiu (desativado, ou projeto
  /// que nunca teve padrao) e derruba duplicidade — nada impedia dois antes deste
  /// campo existir.
  /// </summary>
  private void EnsureSingleDefaultSubProject()
  {
    var active = _subProjects.Where(sub => sub.IsActive).ToList();
    if (active.Count == 0)
    {
      foreach (var sub in _subProjects) sub.SetDefault(false);
      return;
    }

    var elected = active.FirstOrDefault(sub => sub.IsDefault) ?? active[0];
    foreach (var sub in _subProjects)
      sub.SetDefault(sub.Id == elected.Id);
  }

  public SubProject UpdateSubProject(
    SubProjectId id,
    string name,
    string? displayName,
    string description,
    TechnologyId? technologyId,
    string? repoPath,
    Guid updatedBy)
  {
    var sub = Require(id);
    sub.Update(name, displayName, description, technologyId, repoPath, updatedBy);
    UpdatedAt = DateTime.UtcNow;
    return sub;
  }

  public SubProject DeactivateSubProject(SubProjectId id)
  {
    var sub = Require(id);
    sub.Deactivate();
    sub.SetDefault(false);
    EnsureSingleDefaultSubProject();
    UpdatedAt = DateTime.UtcNow;
    return sub;
  }

  public SubProject AddSubProjectInstruction(SubProjectId id, string category, string title, string content, int order)
  {
    var sub = Require(id);
    sub.AddInstruction(category, title, content, order);
    UpdatedAt = DateTime.UtcNow;
    return sub;
  }

  public SubProject UpdateSubProjectInstruction(SubProjectId id, SubProjectInstructionId instructionId, string category, string title, string content, int order)
  {
    var sub = Require(id);
    sub.UpdateInstruction(instructionId, category, title, content, order);
    UpdatedAt = DateTime.UtcNow;
    return sub;
  }

  public SubProject RemoveSubProjectInstruction(SubProjectId id, SubProjectInstructionId instructionId)
  {
    var sub = Require(id);
    sub.RemoveInstruction(instructionId);
    UpdatedAt = DateTime.UtcNow;
    return sub;
  }

  public SubProject ReorderSubProjectInstructions(SubProjectId id, IReadOnlyList<SubProjectInstructionId> orderedIds)
  {
    var sub = Require(id);
    sub.ReorderInstructions(orderedIds);
    UpdatedAt = DateTime.UtcNow;
    return sub;
  }

  public SubProject AddSubProjectDiagram(SubProjectId id, string name, string content, string format)
  {
    var sub = Require(id);
    sub.AddDiagram(name, content, format);
    UpdatedAt = DateTime.UtcNow;
    return sub;
  }

  public SubProject UpdateSubProjectDiagram(SubProjectId id, SubProjectDiagramId diagramId, string name, string content, string format)
  {
    var sub = Require(id);
    sub.UpdateDiagram(diagramId, name, content, format);
    UpdatedAt = DateTime.UtcNow;
    return sub;
  }

  public SubProject RemoveSubProjectDiagram(SubProjectId id, SubProjectDiagramId diagramId)
  {
    var sub = Require(id);
    sub.RemoveDiagram(diagramId);
    UpdatedAt = DateTime.UtcNow;
    return sub;
  }

  public SubProject SetSubProjectStackKey(SubProjectId id, string? stackKey)
  {
    var sub = Require(id);
    sub.SetStackKey(stackKey);
    UpdatedAt = DateTime.UtcNow;
    return sub;
  }

  /// <summary>Hidrata o `ProjectId` transiente de cada subprojeto (usado pela
  /// fachada de leitura apos desserializar o Project).</summary>
  public void HydrateSubProjects()
  {
    foreach (var sub in _subProjects) sub.AttachProject(Id);
  }

  private SubProject Require(SubProjectId id)
  {
    var sub = _subProjects.FirstOrDefault(s => s.Id == id)
      ?? throw new InvalidOperationException($"SubProject '{id.Value}' nao encontrado no projeto '{Id.Value}'.");
    sub.AttachProject(Id);
    return sub;
  }
}
