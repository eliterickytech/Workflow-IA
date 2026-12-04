namespace PeopleBudget.Orchestrator.Application.Interfaces.Integrations;

/// <summary>Pull Request encontrado no provedor.</summary>
/// <param name="Id">Numero do PR.</param>
/// <param name="Status">Situacao normalizada: <c>active</c>, <c>completed</c> ou <c>abandoned</c>.</param>
/// <param name="SourceBranch">Branch de origem, sem <c>refs/heads/</c>.</param>
/// <param name="TargetBranch">Branch de destino, sem <c>refs/heads/</c>.</param>
/// <param name="Url">Endereco do PR, quando o provedor informa.</param>
/// <param name="CreatedAt">Abertura do PR no provedor (<c>creationDate</c>), quando informada: o gate
/// de entrega do harness exige o comentario no tracker feito depois dela.</param>
public sealed record PullRequestSummary(
  int Id, string Status, string SourceBranch, string TargetBranch, string? Url, DateTimeOffset? CreatedAt = null);

/// <summary>Pergunta ao provedor: PRs de uma branch de origem num repositorio.</summary>
/// <param name="Organization">Organizacao do Azure DevOps.</param>
/// <param name="Project">Projeto do Azure DevOps.</param>
/// <param name="Repository">Nome do repositorio.</param>
/// <param name="SourceBranch">Branch de origem, sem <c>refs/heads/</c>.</param>
/// <param name="Pat">PAT do usuario, lido do banco pelo resolvedor unico; so em memoria.</param>
public sealed record PullRequestLookupRequest(
  string Organization, string Project, string Repository, string SourceBranch, string Pat);

/// <summary>Resposta do provedor: os PRs, ou o motivo de nao conseguir consultar.</summary>
/// <param name="PullRequests">PRs encontrados (vazio quando nao ha nenhum).</param>
/// <param name="Error">Falha de consulta; null quando a resposta e confiavel.</param>
public sealed record PullRequestLookupResult(IReadOnlyList<PullRequestSummary> PullRequests, string? Error = null);

/// <summary>
/// Consulta de Pull Requests por branch de origem no provedor de repositorio, usada pelo gate de
/// entrega do harness (o hook nao le PAT: pergunta a API, que usa a credencial do usuario).
/// </summary>
public interface IPullRequestLookup
{
  /// <summary>PRs (ativos, concluidos e abandonados) cuja origem e a branch informada.</summary>
  /// <param name="request">Repositorio, branch e credencial.</param>
  /// <param name="ct">Token de cancelamento.</param>
  Task<PullRequestLookupResult> FindBySourceBranchAsync(PullRequestLookupRequest request, CancellationToken ct = default);
}
