using PeopleBudget.Orchestrator.Application.Interfaces.CatalogSync;
using PeopleBudget.Orchestrator.Application.Models.CatalogSync;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.Specifications;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Infrastructure.CatalogSync;

/// <summary>
/// Familia "agents" (OnActivity, RIC-179): o recorte do AGENTE para a atividade -
/// as definicoes .agent.md dos agentes da atividade, as
/// skills desses agentes, sem copiar memorias do operador (o contexto que o
/// MaterializationSubsetResolver projetava, preservado 1:1).
/// </summary>
public sealed class AgentsActivityCatalogSyncFamily : ActivitySubsetFamilyBase
{
  private readonly IProjectRepository _projects;
  private readonly IAgentRepository _agents;
  private readonly ISkillRepository _skills;

  public AgentsActivityCatalogSyncFamily(
    IProjectRepository projects,
    IAgentRepository agents,
    ISkillRepository skills)
  {
    _projects = projects;
    _agents = agents;
    _skills = skills;
  }

  public override string Family => "agents";

  protected override async Task<IReadOnlyList<(string RelativePath, string Content)>> ResolveSubsetAsync(
    CatalogSyncScope scope,
    CatalogSyncActivityContext activity,
    CancellationToken ct)
  {
    var files = new List<(string, string)>();
    var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    var project = await _projects.GetByIdAsync(new ProjectId(scope.ProjectId), ct);
    var skillIds = new HashSet<Guid>();
    foreach (var agentId in activity.AgentIds)
    {
      var agent = await _agents.GetByIdAsync(new AgentId(agentId), ct);
      if (agent is null)
        continue;

      foreach (var instruction in agent.Instructions)
      {
        if (instruction.Provenance is not { } prov || string.IsNullOrWhiteSpace(prov.SourcePath))
          continue;
        var normalized = prov.SourcePath.Replace('\\', '/');
        var belongsToSibling =
          normalized.Contains("/instructions/", StringComparison.OrdinalIgnoreCase) ||
          normalized.Contains("/guardrails/", StringComparison.OrdinalIgnoreCase);
        if (!belongsToSibling)
          Add(files, seen, normalized, instruction.Content);
      }

      foreach (var skill in agent.Skills)
        if (skill.IsActive)
          skillIds.Add(skill.SkillId.Value);
    }

    if (skillIds.Count > 0 && project is not null)
    {
      var allSkills = await _skills.FindAsync(new AllSkillsSpecification(), ct);
      foreach (var skill in allSkills)
      {
        if (!skillIds.Contains(skill.Id.Value) || skill.Content is not { } content || !skill.BelongsToOrShared(project.Id.Value))
          continue;

        Add(files, seen, SkillCatalogPath.SkillFile(project.Slug, skill.Name), content);
        foreach (var attachment in skill.Attachments)
          Add(files, seen, SkillCatalogPath.AttachmentFile(project.Slug, skill.Name, attachment.Path), attachment.Content);
      }
    }

    return files;
  }


  private static void Add(List<(string, string)> files, HashSet<string> seen, string path, string content)
  {
    var normalized = path.Replace('\\', '/');
    if (seen.Add(normalized))
      files.Add((normalized, content));
  }
}

/// <summary>
/// Base das familias do trio por caminho (RIC-179): blobs de instrucao dos agentes
/// da atividade cujo Provenance.SourcePath cai na pasta da familia.
/// </summary>
public abstract class AgentInstructionPathFamilyBase : ActivitySubsetFamilyBase
{
  private readonly IAgentRepository _agents;

  protected AgentInstructionPathFamilyBase(IAgentRepository agents) => _agents = agents;

  /// <summary>Segmento do caminho que identifica a familia (ex.: "/instructions/").</summary>
  protected abstract string PathSegment { get; }

  protected override async Task<IReadOnlyList<(string RelativePath, string Content)>> ResolveSubsetAsync(
    CatalogSyncScope scope,
    CatalogSyncActivityContext activity,
    CancellationToken ct)
  {
    var files = new List<(string, string)>();
    var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    foreach (var agentId in activity.AgentIds)
    {
      var agent = await _agents.GetByIdAsync(new AgentId(agentId), ct);
      if (agent is null)
        continue;

      foreach (var instruction in agent.Instructions)
      {
        if (instruction.Provenance is not { } prov || string.IsNullOrWhiteSpace(prov.SourcePath))
          continue;
        var normalized = prov.SourcePath.Replace('\\', '/');
        if (normalized.Contains(PathSegment, StringComparison.OrdinalIgnoreCase) && seen.Add(normalized))
          files.Add((normalized, instruction.Content));
      }
    }

    return files;
  }
}

/// <summary>Familia "instructions" (OnActivity): blobs .instructions.md dos agentes da atividade.</summary>
public sealed class InstructionsActivityCatalogSyncFamily : AgentInstructionPathFamilyBase
{
  public InstructionsActivityCatalogSyncFamily(IAgentRepository agents) : base(agents) { }

  public override string Family => "instructions";

  protected override string PathSegment => "/instructions/";
}

/// <summary>Familia "guardrails" (OnActivity): blobs .guardrails.md dos agentes da atividade.</summary>
public sealed class GuardrailsActivityCatalogSyncFamily : AgentInstructionPathFamilyBase
{
  public GuardrailsActivityCatalogSyncFamily(IAgentRepository agents) : base(agents) { }

  public override string Family => "guardrails";

  protected override string PathSegment => "/guardrails/";
}
