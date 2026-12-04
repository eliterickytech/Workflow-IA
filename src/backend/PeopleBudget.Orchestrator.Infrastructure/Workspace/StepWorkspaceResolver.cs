using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.Execution;
using PeopleBudget.Orchestrator.Application.Models.Execution;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Domain.Exceptions;

namespace PeopleBudget.Orchestrator.Infrastructure.Workspace;

/// <summary>
/// Resolve o repositorio do RAMO a partir do subprojeto declarado no agente (RIC-234).
///
/// <para>Reusa a mesma fonte que o <see cref="WorkspaceResolver"/> ja consulta — o caminho que o
/// usuario cadastrou por subprojeto em Configuracao pessoal. Nao inventa convencao de pasta:
/// caminho de repositorio varia por maquina, e adivinhar acertaria na do desenvolvedor que
/// escreveu o codigo e erraria nas outras.</para>
/// </summary>
public sealed class StepWorkspaceResolver : IStepWorkspaceResolver
{
  private readonly ISubProjectRepository _subProjects;
  private readonly IUserRepository _users;
  private readonly ILogger<StepWorkspaceResolver> _logger;

  public StepWorkspaceResolver(
    ISubProjectRepository subProjects,
    IUserRepository users,
    ILogger<StepWorkspaceResolver> logger)
  {
    _subProjects = subProjects;
    _users = users;
    _logger = logger;
  }

  public async Task<ExecutionWorkspaceInfo?> ResolveForStepAsync(
    ExecutionWorkspaceInfo? executionWorkspace,
    string? subProjectScope,
    Guid? ownerUserId,
    CancellationToken ct = default,
    IReadOnlyCollection<string>? projectReferences = null,
    Guid? projectId = null,
    bool allowMultipleRepositories = false,
    bool requiresRepository = false)
  {
    var references = (projectReferences ?? []).Where(r => !string.IsNullOrWhiteSpace(r))
      .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    if (references.Count == 0 && executionWorkspace?.SubProjectId is { } selectedId)
      references.Add(selectedId.ToString());
    if (references.Count == 0)
    {
      if (requiresRepository || !string.IsNullOrWhiteSpace(subProjectScope))
        throw new DomainException("Selecione o subprojeto de destino da atividade no Portal. O padrao do agente nao pode definir o repositorio.");
      return executionWorkspace;
    }
    if (executionWorkspace is null)
    {
      if (references.Count > 0) throw new DomainException("Workspace nao resolvido para os subprojetos da atividade; nenhuma chamada de agente foi iniciada.");
      return null;
    }
    if (ownerUserId is not { } owner) throw new DomainException("Dono da execucao obrigatorio para consultar os caminhos cadastrados no Portal.");

    var available = (await _subProjects.GetAllAsync(ct))
      .Where(sp => sp.IsActive && (projectId is null || sp.ProjectId?.Value == projectId)).ToList();
    bool Matches(Domain.Aggregates.Project.SubProject sp, string reference) =>
      string.Equals(sp.Name, reference, StringComparison.OrdinalIgnoreCase)
      || string.Equals(sp.DisplayName, reference, StringComparison.OrdinalIgnoreCase)
      || string.Equals(sp.RepoPath, reference, StringComparison.OrdinalIgnoreCase)
      || string.Equals(sp.Id.Value.ToString(), reference, StringComparison.OrdinalIgnoreCase);

    var selected = available.Where(sp => references.Any(r => Matches(sp, r))).ToList();
    if (references.Any(r => !selected.Any(sp => Matches(sp, r))))
      throw new DomainException("Subprojeto da atividade nao encontrado ou inativo no projeto cadastrado no Portal.");
    if (allowMultipleRepositories && selected.Count > 1 && string.IsNullOrWhiteSpace(subProjectScope))
    {
      var paths = new List<string>();
      foreach (var subProject in selected) paths.Add(await ResolvePathAsync(subProject.Id, subProject.Name, owner, projectId, ct));
      var source = Path.GetFullPath(executionWorkspace.SourceRepositoryPath);
      if (!paths.Contains(source, StringComparer.OrdinalIgnoreCase)) throw new DomainException("Workspace de revisao fora dos subprojetos selecionados no Portal.");
      return executionWorkspace with { RepositoryPath = source, SubProjectId = null, SubProjectName = null };
    }
    var candidates = selected.Count == 1 && references.Count > 0
      ? selected : selected.Where(sp => !string.IsNullOrWhiteSpace(subProjectScope) && Matches(sp, subProjectScope)).ToList();
    if (candidates.Count != 1)
      throw new DomainException("Destino do passo ambiguo: selecione no Portal o subprojeto atendido por este ramo; o escopo padrao do agente nao pode escolher outro repositorio.");
    var target = candidates[0];
    var path = await ResolvePathAsync(target.Id, target.Name, owner, projectId, ct);
    _logger.LogInformation("Workspace do passo: subprojeto={SubProject}, usuario={Owner}, host={Host}, caminho={Path}.",
      target.Name, owner, Environment.MachineName, path);
    return executionWorkspace with { RepositoryPath = path, SourceRepositoryPath = path,
      SubProjectId = target.Id.Value, SubProjectName = target.Name };
  }

  /// <summary>
  /// Casa o escopo do agente com um subprojeto cadastrado e devolve o caminho que o DONO da
  /// execucao registrou para ele. Casa por nome, nome de exibicao ou repositorio, na mesma ordem
  /// que o <see cref="WorkspaceResolver"/> usa — dois criterios diferentes para a mesma pergunta
  /// divergiriam no dia em que alguem renomeasse um subprojeto.
  /// </summary>
  private async Task<string> ResolvePathAsync(SubProjectId subProjectId, string name, Guid ownerUserId, Guid? projectId, CancellationToken ct)
  {
    var user = await _users.GetByIdAsync(new UserId(ownerUserId), ct);
    var configured = user?.Projects
      .Where(project => project.IsActive && (projectId is null || project.ProjectId.Value == projectId))
      .SelectMany(project => project.SubProjectPaths)
      .FirstOrDefault(entry => entry.IsActive && entry.SubProjectId == subProjectId)?.Path;
    if (string.IsNullOrWhiteSpace(configured))
      throw new DomainException($"Subprojeto '{name}' sem caminho ativo cadastrado no Portal para o dono da execucao.");
    if (!Directory.Exists(configured))
      throw new DomainException($"Caminho cadastrado no Portal para '{name}' indisponivel no host '{Environment.MachineName}': '{configured}'. Nao sera usado outro repositorio.");
    return Path.GetFullPath(configured);
  }
}
