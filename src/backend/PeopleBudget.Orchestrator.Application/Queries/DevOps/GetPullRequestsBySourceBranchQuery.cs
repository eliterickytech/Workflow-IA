using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Interfaces.Integrations;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Shared.Integrations;

namespace PeopleBudget.Orchestrator.Application.Queries.DevOps;

/// <summary>Situacao da consulta de PR, para o chamador distinguir "nao ha PR" de "nao deu para
/// perguntar".</summary>
public static class PullRequestLookupStatus
{
  /// <summary>Consulta feita; a lista e a verdade do provedor.</summary>
  public const string Ok = "ok";
  /// <summary>Repositorio nao casa subprojeto cadastrado.</summary>
  public const string UnknownRepository = "unknown-repository";
  /// <summary>Projeto sem organizacao/projeto do Azure DevOps cadastrados.</summary>
  public const string NotConfigured = "not-configured";
  /// <summary>Usuario sem PAT do repositorio cadastrado.</summary>
  public const string NoCredential = "no-credential";
  /// <summary>O provedor nao respondeu ou recusou.</summary>
  public const string ProviderError = "provider-error";
}

/// <summary>Resposta do <c>GET /api/devops/pull-requests</c>.</summary>
/// <param name="Repository">Repositorio consultado.</param>
/// <param name="SourceBranch">Branch de origem consultada.</param>
/// <param name="Status">Ver <see cref="PullRequestLookupStatus"/>.</param>
/// <param name="Message">Detalhe legivel quando a consulta nao e <c>ok</c>.</param>
/// <param name="PullRequests">PRs da branch (vazio quando nao ha).</param>
public sealed record PullRequestsBySourceDto(
  string Repository,
  string SourceBranch,
  string Status,
  string? Message,
  IReadOnlyList<PullRequestSummary> PullRequests);

/// <summary>PRs de uma branch de origem num repositorio do projeto, consultados com a credencial
/// do usuario autenticado.</summary>
/// <param name="Repository">Nome do repositorio (o <c>RepoPath</c> do subprojeto).</param>
/// <param name="SourceBranch">Branch de origem (ex.: a branch da ISSUE).</param>
public sealed record GetPullRequestsBySourceBranchQuery(string Repository, string SourceBranch)
  : IRequest<PullRequestsBySourceDto>;

/// <summary>
/// Resolve organizacao e projeto do Azure DevOps pelo cadastro do projeto (como o
/// <see cref="GetPrContextByRepoQuery"/>), o PAT do usuario pelo
/// <see cref="IIntegrationCredentialProvider"/> (papel repositorio) e pergunta ao provedor.
/// O PAT nunca sai da API.
/// </summary>
public sealed class GetPullRequestsBySourceBranchQueryHandler
  : IRequestHandler<GetPullRequestsBySourceBranchQuery, PullRequestsBySourceDto>
{
  private readonly ISubProjectRepository _subProjects;
  private readonly IProjectSettingsRepository _projectSettings;
  private readonly ICurrentUserService _currentUser;
  private readonly IIntegrationCredentialProvider _credentials;
  private readonly IPullRequestLookup _lookup;

  public GetPullRequestsBySourceBranchQueryHandler(
    ISubProjectRepository subProjects,
    IProjectSettingsRepository projectSettings,
    ICurrentUserService currentUser,
    IIntegrationCredentialProvider credentials,
    IPullRequestLookup lookup)
  {
    _subProjects = subProjects;
    _projectSettings = projectSettings;
    _currentUser = currentUser;
    _credentials = credentials;
    _lookup = lookup;
  }

  public async Task<PullRequestsBySourceDto> Handle(GetPullRequestsBySourceBranchQuery query, CancellationToken ct)
  {
    var repo = (query.Repository ?? string.Empty).Trim();
    var branch = StripRef((query.SourceBranch ?? string.Empty).Trim());

    var all = await _subProjects.GetAllAsync(ct);
    var sub = all.FirstOrDefault(s =>
      !string.IsNullOrWhiteSpace(s.RepoPath)
      && string.Equals(s.RepoPath, repo, StringComparison.OrdinalIgnoreCase));
    if (sub is null)
      return Fail(repo, branch, PullRequestLookupStatus.UnknownRepository, $"Subprojeto '{repo}' nao encontrado.");

    var devOps = sub.ProjectId is { } projectId
      ? (await _projectSettings.GetByProjectAsync(projectId.Value, ct))?.DevOps
      : null;

    if (_currentUser.UserId is not Guid userId)
      return Fail(repo, branch, PullRequestLookupStatus.NoCredential, "Sessao sem usuario.");

    var credential = await _credentials.GetAsync(
      IntegrationEnvironment.AzureDevOps, userId, sub.ProjectId?.Value, IntegrationRoles.Repository, ct);
    if (credential is null || string.IsNullOrWhiteSpace(credential.Secret))
      return Fail(repo, branch, PullRequestLookupStatus.NoCredential,
        "Sem PAT do Azure DevOps (repositorio) cadastrado em Configuracao pessoal.");

    var organization = devOps?.Organization ?? credential.Organization;
    if (string.IsNullOrWhiteSpace(organization) || string.IsNullOrWhiteSpace(devOps?.Project))
      return Fail(repo, branch, PullRequestLookupStatus.NotConfigured,
        "Organizacao ou projeto do Azure DevOps nao cadastrados no projeto.");

    var result = await _lookup.FindBySourceBranchAsync(
      new PullRequestLookupRequest(organization, devOps.Project, repo, branch, credential.Secret), ct);
    return result.Error is null
      ? new PullRequestsBySourceDto(repo, branch, PullRequestLookupStatus.Ok, null, result.PullRequests)
      : Fail(repo, branch, PullRequestLookupStatus.ProviderError, result.Error);
  }

  private static PullRequestsBySourceDto Fail(string repo, string branch, string status, string message)
    => new(repo, branch, status, message, []);

  private static string StripRef(string branch)
    => branch.StartsWith("refs/heads/", StringComparison.OrdinalIgnoreCase) ? branch["refs/heads/".Length..] : branch;
}
