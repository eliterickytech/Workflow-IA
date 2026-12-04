using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.Capabilities;
using PeopleBudget.Orchestrator.Application.Interfaces.Execution;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Application.Services.Skills;
using PeopleBudget.Orchestrator.Domain.Aggregates.Agent;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Shared.IO;

namespace PeopleBudget.Orchestrator.Infrastructure.Workspace;

/// <summary>
/// Materializa conteudo e anexos atuais das skills do Portal para
/// <c>{workspace}/.claude/skills</c>, <c>.github/skills</c> e <c>.agents/skills</c>: o passo pode rodar em
/// Claude, Copilot, Codex ou Gemini, e cada CLI procura na sua pasta.
///
/// <para>Copia SO o que o agente tem atribuido no banco E que o projeto da execucao enxerga:
/// skill de outro projeto ou com <c>Requires</c> que o projeto nao satisfaz fica de fora, mesmo
/// atribuida. As skills <c>workflow-*</c> nunca entram por consequencia direta disso: nenhum
/// agente de passo as tem atribuidas — elas pertencem a quem conduz o fluxo, e quem conduz o
/// fluxo e o orquestrador, nao o agente.</para>
///
/// <para>O conteudo e os anexos vem do cadastro atual do Portal, inclusive para chamadores legados.</para>
/// </summary>
public class AgentWorkspaceEnvelope : IAgentWorkspaceEnvelope
{
  /// <summary>Pastas de skill de cada CLI, relativas ao workspace.</summary>
  private static readonly string[] HarnessSkillDirs = [".claude/skills", ".github/skills", ".agents/skills", ".kiro/skills"];

  private readonly ISkillRepository _skillRepository;
  private readonly ILogger<AgentWorkspaceEnvelope> _logger;
  private readonly IProjectRepository? _projects;
  private readonly IProjectCapabilityProfileResolver? _capabilities;

  /// <param name="repositoryRoot">Compatibilidade com chamadores antigos; o conteudo vem do banco,
  /// nunca deste caminho.</param>
  public AgentWorkspaceEnvelope(
    ISkillRepository skillRepository,
    ILogger<AgentWorkspaceEnvelope> logger,
    IProjectRepository? projects = null,
    IProjectCapabilityProfileResolver? capabilities = null,
    string? repositoryRoot = null)
  {
    _skillRepository = skillRepository;
    _logger = logger;
    _projects = projects;
    _capabilities = capabilities;
  }

  public Task<IReadOnlyList<string>> MaterializeAsync(
    Agent agent,
    string workspaceRoot,
    CancellationToken ct = default)
    => MaterializeAsync(agent, workspaceRoot, projectId: null, ct);

  public async Task<IReadOnlyList<string>> MaterializeAsync(
    Agent agent,
    string workspaceRoot,
    Guid? projectId,
    CancellationToken ct = default)
    => (await MaterializeResourcesAsync(agent, workspaceRoot, projectId, ct)).Select(skill => skill.Name).ToArray();

  public async Task<IReadOnlyList<CliSkillResource>> MaterializeResourcesAsync(
    Agent agent, string workspaceRoot, Guid? projectId, CancellationToken ct = default)
  {
    if (string.IsNullOrWhiteSpace(workspaceRoot) || !Directory.Exists(workspaceRoot))
    {
      if (agent.Skills.Any(s => s.IsActive)) throw new InvalidOperationException("Workspace do passo indisponivel para receber as habilidades do Portal; nenhuma chamada deve iniciar.");
      return Array.Empty<CliSkillResource>();
    }

    var scope = await ResolveScopeAsync(projectId, ct);

    var targets = HarnessSkillDirs
      .Select(dir => Path.Combine(workspaceRoot, dir.Replace('/', Path.DirectorySeparatorChar)))
      .ToList();
    targets.ForEach(dir => Directory.CreateDirectory(dir));
    var target = targets[0];

    var materialized = new List<CliSkillResource>();

    foreach (var assignment in agent.Skills.Where(skill => skill.IsActive && (projectId is null || skill.ProjectId is null || skill.ProjectId == projectId)))
    {
      var skill = await _skillRepository.GetByIdAsync(assignment.SkillId, ct);
      if (skill is null || !skill.IsActive)
        continue;
      if (scope is not null && !SkillApplicability.IsVisibleTo(skill, scope))
      {
        _logger.LogInformation(
          "Skill '{Skill}' do agente {Agent} nao vale para o projeto {Project}; fora do envelope.",
          skill.Name, agent.Name, scope.ProjectSlug);
        continue;
      }

      if (string.IsNullOrWhiteSpace(skill.Content))
      {
        if (skill.Name is "git-branch-setup" or "git-pr-open" or "backend-pr-description" or "frontend-pr-description")
          throw new InvalidOperationException($"Habilidade '{skill.Name}' sem procedimento no Portal; nenhuma copia local antiga sera utilizada.");
        continue;
      }
      foreach (var dir in targets)
      {
        var folder = ContainedPath(dir, skill.Name);
        Directory.CreateDirectory(folder);
        await File.WriteAllTextAsync(ContainedPath(folder, "SKILL.md"), skill.Content, new System.Text.UTF8Encoding(false), ct);
        foreach (var attachment in skill.Attachments)
        {
          var attachmentPath = ContainedPath(folder, Domain.Aggregates.Skill.SkillAttachment.Normalize(attachment.Path));
          Directory.CreateDirectory(Path.GetDirectoryName(attachmentPath)!);
          await File.WriteAllTextAsync(attachmentPath, attachment.Content, new System.Text.UTF8Encoding(false), ct);
        }
      }
      materialized.Add(new(skill.Name, skill.Description ?? string.Empty, skill.Content,
        skill.Attachments.Select(attachment => new CliSkillAttachment(attachment.Path, attachment.Content)).ToArray()));
    }

    _logger.LogInformation(
      "Envelope do agente {Agent} em '{Target}': {Count} skill(s) — {Skills}.",
      agent.Name, target, materialized.Count,
      materialized.Count == 0 ? "(nenhuma)" : string.Join(", ", materialized.Select(skill => skill.Name)));

    return materialized;
  }

  private async Task<SkillScope?> ResolveScopeAsync(Guid? projectId, CancellationToken ct)
  {
    if (projectId is not { } id || _projects is null)
      return null;

    var project = await _projects.GetByIdAsync(new ProjectId(id), ct);
    if (project is null || string.IsNullOrWhiteSpace(project.Slug))
      return null;

    var profile = _capabilities is null
      ? UserCapabilityProfile.Empty
      : await _capabilities.ResolveAsync(id, ct);
    return new SkillScope(id, project.Slug, profile);
  }

  private static string ContainedPath(string root, string relative)
  {
    var prefix = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
    var path = Path.GetFullPath(Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar)));
    if (!path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
      throw new InvalidOperationException("Arquivo de habilidade fora do envelope autorizado.");
    return path;
  }
}
