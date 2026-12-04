using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Shared.Git;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Shared.IO;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.Interfaces.Services;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Infrastructure.Workspace;

public class WorkspaceResolver : IWorkspaceResolver
{
  private readonly ISubProjectRepository _subProjectRepository;
  private readonly IUserRepository _userRepository;
  private readonly ISquadRepository _squadRepository;
  private readonly IProjectRepository _projectRepository;
  private readonly IConfiguration _configuration;
  private readonly ILogger<WorkspaceResolver> _logger;

  public WorkspaceResolver(
    ISubProjectRepository subProjectRepository,
    IUserRepository userRepository,
    ISquadRepository squadRepository,
    IProjectRepository projectRepository,
    IConfiguration configuration,
    ILogger<WorkspaceResolver> logger)
  {
    _subProjectRepository = subProjectRepository;
    _userRepository = userRepository;
    _squadRepository = squadRepository;
    _projectRepository = projectRepository;
    _configuration = configuration;
    _logger = logger;
  }

  public async Task<ExecutionWorkspaceInfo> ResolveAsync(
    Guid executionId,
    IReadOnlyCollection<string> projects,
    string activity,
    UserId? userId = null,
    CancellationToken ct = default,
    Guid? projectId = null)
  {
    var repositoriesRoot = ResolveRepositoriesRoot();
    var executionRoot = ResolveExecutionRoot();
    var workspaceSlug = executionId.ToString("N")[..8];
    var workspaceRoot = Path.Combine(executionRoot, workspaceSlug);
    var artifactsPath = Path.Combine(workspaceRoot, "artifacts");
    var logsPath = Path.Combine(workspaceRoot, "logs");

    Directory.CreateDirectory(workspaceRoot);
    Directory.CreateDirectory(artifactsPath);
    Directory.CreateDirectory(logsPath);

    var sourceRepositoryPath = await ResolveRepositoryPathAsync(projects, repositoriesRoot, userId, ct, projectId);

    if (projects.Count > 0 && string.IsNullOrWhiteSpace(sourceRepositoryPath))
    {
      throw new DomainException(
        $"Nenhum repositorio local foi encontrado para: {string.Join(", ", projects)}. "
        + "Cadastre o caminho do subprojeto em Configuracao pessoal > Caminhos dos subprojetos "
        + "antes de executar — sem isso os agentes rodariam fora do repositorio de destino.");
    }

    var workingBranch = ResolveWorkingBranch(activity);
    var knowledgeBasePath = await ResolveKnowledgeBasePathAsync(userId, ct, projectId);
    var deliverablesPath = await ResolveDeliverablesPathAsync(projectId, activity, artifactsPath, ct, knowledgeBasePath);

    return new ExecutionWorkspaceInfo(
      workspaceRoot,
      sourceRepositoryPath ?? string.Empty,
      sourceRepositoryPath ?? string.Empty,
      workingBranch,
      artifactsPath,
      logsPath,
      deliverablesPath,
      knowledgeBasePath);
  }

  /// <summary>Nome do subprojeto que hospeda a base de conhecimento. E cadastro, nao convencao
  /// de pasta: o operador aponta onde o repo do orquestrador vive na maquina dele.</summary>
  private const string KnowledgeBaseSubProjectName = "AI";

  /// <summary>
  /// Raiz da base de conhecimento, lida do subprojeto <c>AI</c> cadastrado (RIC-227).
  ///
  /// <para>Sem ela no envelope o agente deduz <c>.ai/</c> a partir do repositorio onde esta
  /// pisando e sai caçando: medido em 05/08, nove chamadas de ferramenta desperdicadas ate
  /// achar o hub por tentativa e erro, com o caminho ja cadastrado o tempo todo.</para>
  ///
  /// <para>Ausencia nao derruba a execucao — quem trabalha so no repositorio de destino nao
  /// precisa da base. Devolve vazio e o prompt diz que nao foi resolvida.</para>
  /// </summary>
  /// <summary>
  /// Caminho do repositorio CENTRALIZADOR — onde `.ai/` e `data/` moram de verdade.
  ///
  /// <para>A fonte de verdade e a marca <c>isDefaultForAI</c> do caminho cadastrado (RIC-235).
  /// O nome do subprojeto e apenas o fallback, para quem ainda nao marcou: casar por nome fixo
  /// quebra no dia em que alguem renomear o subprojeto, e nao acomoda quem tenha o hub em outro
  /// lugar.</para>
  ///
  /// <para>Por que isso importa: nao existem mais juncoes. O modelo de satelites com `.ai/` e
  /// `data/` apontando para o hub foi substituido pela materializacao sob demanda (RIC-148), mas
  /// os `AGENTS.md` dos repositorios irmaos ainda descrevem o mundo antigo. Em 10/08/2026 um
  /// ProductOwner seguiu aquela instrucao, nao achou as pastas, saiu procurando e escreveu (e
  /// REMOVEU arquivos) no `hr-peoplebudget-instructions`. O caminho oficial e este — o
  /// cadastrado e marcado, nao o que o agente encontrar pelo disco.</para>
  /// </summary>
  private async Task<string> ResolveKnowledgeBasePathAsync(UserId? userId, CancellationToken ct, Guid? projectId = null)
  {
    if (userId is null)
      return string.Empty;

    if (await ResolveMarkedAiPathAsync(userId, ct, projectId) is { } marked)
      return marked;

    var subProjects = await _subProjectRepository.GetAllAsync(ct);
    var knowledgeBase = subProjects.FirstOrDefault(sp =>
      sp.IsActive && (projectId is null || sp.ProjectId?.Value == projectId)
      && string.Equals(sp.Name, KnowledgeBaseSubProjectName, StringComparison.OrdinalIgnoreCase));

    if (knowledgeBase is null)
      return string.Empty;

    var configuredPath = await ResolveConfiguredPathAsync(userId, knowledgeBase.Id, ct, projectId);
    if (string.IsNullOrWhiteSpace(configuredPath) || !Directory.Exists(configuredPath))
    {
      _logger.LogWarning(
        "Nenhum subprojeto marcado como centralizador de IA, e '{SubProject}' esta sem caminho "
        + "local valido. O agente vai PROCURAR a base sozinho — foi assim que uma execucao "
        + "acabou escrevendo em repositorio de terceiro. Marque o centralizador em "
        + "Configuracao pessoal > Caminhos dos subprojetos.",
        KnowledgeBaseSubProjectName);
      return string.Empty;
    }

    return Path.GetFullPath(configuredPath);
  }

  /// <summary>Caminho marcado com <c>isDefaultForAI</c> nos vinculos do usuario. Null quando
  /// ninguem foi marcado ou quando a pasta nao existe nesta maquina — nos dois casos o chamador
  /// cai no fallback por nome.</summary>
  private async Task<string?> ResolveMarkedAiPathAsync(UserId userId, CancellationToken ct, Guid? projectId = null)
  {
    var user = await _userRepository.GetByIdAsync(userId, ct);

    var marked = user?.Projects
      .Where(membership => membership.IsActive && (projectId is null || membership.ProjectId.Value == projectId))
      .Select(membership => membership.DefaultAIPath)
      .FirstOrDefault(path => !string.IsNullOrWhiteSpace(path));

    return !string.IsNullOrWhiteSpace(marked) && Directory.Exists(marked)
      ? Path.GetFullPath(marked)
      : null;
  }

  private async Task<string?> ResolveRepositoryPathAsync(
    IReadOnlyCollection<string> projects,
    string repositoriesRoot,
    UserId? userId,
    CancellationToken ct,
    Guid? projectId = null)
  {
    var subProjects = (await _subProjectRepository.GetAllAsync(ct))
      .Where(sp => sp.IsActive && (projectId is null || sp.ProjectId?.Value == projectId)).ToList();
    string? firstPath = null;

    foreach (var projectRef in projects)
    {
      if (string.IsNullOrWhiteSpace(projectRef))
        continue;

      var matching = subProjects.Where(sp =>
        string.Equals(sp.RepoPath, projectRef, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(sp.Name, projectRef, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(sp.DisplayName, projectRef, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(sp.Id.Value.ToString(), projectRef, StringComparison.OrdinalIgnoreCase)).ToList();
      if (matching.Count > 1) throw new DomainException($"Subprojeto '{projectRef}' ambiguo no Portal; informe o projeto da atividade.");
      var matchedSubProject = matching.SingleOrDefault();

      if (matchedSubProject is not null)
      {
        if (userId is null)
        {
          throw new DomainException(
            $"UserId is required to resolve the managed subproject '{matchedSubProject.Name}'.");
        }

        var configuredPath = await ResolveConfiguredPathAsync(userId, matchedSubProject.Id, ct, projectId);
        if (string.IsNullOrWhiteSpace(configuredPath))
        {
          throw new DomainException(
            $"O subprojeto '{matchedSubProject.Name}' nao tem caminho local cadastrado para este usuario. "
            + "Preencha em Configuracao pessoal > Caminhos dos subprojetos.");
        }

        if (!Directory.Exists(configuredPath))
        {
          throw new DomainException(
            $"O caminho cadastrado no Portal para o subprojeto '{matchedSubProject.Name}' nao existe no host '{Environment.MachineName}': "
            + $"'{configuredPath}'.");
        }

        firstPath ??= Path.GetFullPath(configuredPath);
        continue;
      }
      throw new DomainException($"Nenhum repositorio local cadastrado no Portal para '{projectRef}' no projeto ativo. Confira Configuracao pessoal > Caminhos dos subprojetos; caminhos inferidos ou enviados diretamente nao sao aceitos.");
    }

    if (firstPath is null)
      _logger.LogWarning("No repository path could be resolved for project references: {Projects}", string.Join(", ", projects));

    return firstPath;
  }

  /// <summary>
  /// Le o caminho local do subprojeto no CADASTRO DO USUARIO (RIC-227, Frente 1).
  ///
  /// Antes isto vinha de <c>user_project_workspaces</c>, uma colecao que a tela de
  /// Configuracao pessoal nunca alimentou — ela grava em <c>projects[].subProjectPaths</c>
  /// do proprio usuario. Eram dois cadastros para o mesmo dado, e quem executava lia o
  /// que estava vazio: o operador preenchia os caminhos na tela e a execucao continuava
  /// sem repositorio. Fonte unica agora e o cadastro do usuario.
  /// </summary>
  private async Task<string?> ResolveConfiguredPathAsync(
    UserId userId,
    SubProjectId subProjectId,
    CancellationToken ct,
    Guid? projectId = null)
  {
    var user = await _userRepository.GetByIdAsync(userId, ct);

    return user?.Projects
      .Where(membership => membership.IsActive && (projectId is null || membership.ProjectId.Value == projectId))
      .SelectMany(membership => membership.SubProjectPaths)
      .Where(path => path.IsActive && path.SubProjectId == subProjectId)
      .Select(path => path.Path)
      .FirstOrDefault(path => !string.IsNullOrWhiteSpace(path));
  }

  /// <summary>
  /// Endereco ESTAVEL da entrega da atividade: <c>{raiz do repo}/data/{slug}/out/{ISSUE}</c>
  /// (RIC-227, Frente 14).
  ///
  /// <para>Ate aqui a entrega ia para o mesmo lugar do rascunho — um diretorio efemero por
  /// execucao (<c>C:\pb-exec\{id}</c>), que nem sequer estava cadastrado: e o default de
  /// <see cref="ResolveExecutionRoot"/> quando ninguem configura <c>Workspace:ExecutionRoot</c>.
  /// O resultado e que cada rodada da mesma issue gravava num canto diferente, nada ficava
  /// versionado e nao havia sobre o que montar busca.</para>
  ///
  /// <para>Sem projeto resolvido, cai no workspace da execucao: gravar em lugar efemero e
  /// melhor que nao gravar, e o log diz por que aconteceu.</para>
  /// </summary>
  private async Task<string> ResolveDeliverablesPathAsync(
    Guid? projectId,
    string activity,
    string fallbackPath,
    CancellationToken ct,
    string? knowledgeBasePath = null)
  {
    var repositoryRoot = !string.IsNullOrWhiteSpace(knowledgeBasePath) ? knowledgeBasePath : RepositoryRootLocator.TryLocate();
    var issue = WorkingBranchName.IssueKeyOf(activity);

    if (projectId is null || string.IsNullOrWhiteSpace(repositoryRoot) || string.IsNullOrWhiteSpace(issue))
    {
      _logger.LogWarning(
        "Entrega sem endereco estavel (projeto={Project}, raiz={Root}, issue='{Issue}'): os "
        + "artefatos ficam em '{Fallback}', que e descartado com a execucao.",
        projectId, repositoryRoot, issue, fallbackPath);
      return fallbackPath;
    }

    var project = await _projectRepository.GetByIdAsync(new ProjectId(projectId.Value), ct);
    var slug = project?.Slug;

    if (string.IsNullOrWhiteSpace(slug))
    {
      _logger.LogWarning(
        "Projeto {Project} sem slug: a entrega da {Issue} fica em '{Fallback}', que e descartado "
        + "com a execucao.",
        projectId, issue, fallbackPath);
      return fallbackPath;
    }

    var path = Path.Combine(repositoryRoot, "data", slug, "out", issue);
    Directory.CreateDirectory(path);

    _logger.LogInformation("Entrega da {Issue} sera materializada em '{Path}'.", issue, path);

    return path;
  }

  /// <summary>
  /// Nome da branch de trabalho: delega ao ponto unico do ecossistema (RIC-227, Frente 10).
  ///
  /// <para>Ate aqui montava <c>{squad}/{ISSUE}</c>, com o squad lido do PRIMEIRO projeto do
  /// PRIMEIRO squad do usuario — quem pertence a dois squads via o prefixo mudar conforme a
  /// ordem no documento. Pior: o proprio guardrail do sistema (<c>branch_name_guard</c>)
  /// recusa qualquer branch que nao seja exatamente a ISSUE, ou seja, bloqueava o nome que
  /// este metodo gerava e o prompt injetava. Squad deixou de influenciar o nome.</para>
  /// </summary>
  private static string ResolveWorkingBranch(string activity)
    => WorkingBranchName.For(activity);

  private string ResolveRepositoriesRoot()
  {
    var configured = _configuration["Workspace:RepositoriesRoot"];
    if (!string.IsNullOrWhiteSpace(configured))
      return configured;

    var repoRoot = RepositoryRootLocator.TryLocate();
    if (!string.IsNullOrWhiteSpace(repoRoot))
    {
      var parent = Directory.GetParent(repoRoot);
      if (parent != null)
        return parent.FullName;
    }

    return Directory.GetCurrentDirectory();
  }

  private string ResolveExecutionRoot()
  {
    var configured = _configuration["Workspace:ExecutionRoot"];
    if (!string.IsNullOrWhiteSpace(configured))
      return configured;

    var repoRoot = RepositoryRootLocator.TryLocate();
    if (!string.IsNullOrWhiteSpace(repoRoot) && OperatingSystem.IsWindows())
    {
      var driveRoot = Path.GetPathRoot(repoRoot);
      if (!string.IsNullOrWhiteSpace(driveRoot))
        return Path.Combine(driveRoot, "pb-exec");
    }

    return Path.Combine(Path.GetTempPath(), "pb-exec");
  }
}
