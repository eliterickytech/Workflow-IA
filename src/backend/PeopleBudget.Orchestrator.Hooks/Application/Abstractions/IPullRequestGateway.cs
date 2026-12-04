namespace PeopleBudget.Orchestrator.Hooks.Application.Abstractions;

/// <summary>Pull Request como a API o devolve.</summary>
/// <param name="Id">Numero do PR.</param>
/// <param name="Status">active, completed ou abandoned.</param>
/// <param name="SourceBranch">Branch de origem, sem refs/heads/.</param>
/// <param name="TargetBranch">Branch de destino, sem refs/heads/.</param>
/// <param name="Url">Endereco do PR, quando houver.</param>
/// <param name="CreatedAt">Abertura do PR no provedor, quando a API informa.</param>
public sealed record RemotePullRequest(
  int Id, string Status, string SourceBranch, string TargetBranch, string? Url, DateTimeOffset? CreatedAt = null);

/// <summary>Resultado da consulta: a lista so vale quando <see cref="Verified"/>.</summary>
/// <param name="Verified">A API respondeu e consultou o provedor.</param>
/// <param name="PullRequests">PRs da branch de origem.</param>
/// <param name="Problem">Motivo de nao ter verificado (sem rede, sem sessao, sem PAT...).</param>
public sealed record PullRequestQuery(bool Verified, IReadOnlyList<RemotePullRequest> PullRequests, string? Problem)
{
  /// <summary>Consulta que nao pode ser feita.</summary>
  /// <param name="problem">Motivo.</param>
  public static PullRequestQuery Unverified(string problem) => new(false, [], problem);
}

/// <summary>
/// PRs de uma branch pelo orquestrador (<c>GET /api/devops/pull-requests</c>). O ma-hooks nao le
/// PAT nem token de provedor: a API consulta com a credencial do usuario guardada no banco. Toda
/// falha vira <see cref="PullRequestQuery.Unverified"/>, nunca excecao.
/// </summary>
public interface IPullRequestGateway
{
  /// <summary>PRs cuja origem e a branch informada.</summary>
  /// <param name="repo">Repositorio (nome do subprojeto).</param>
  /// <param name="sourceBranch">Branch de origem.</param>
  PullRequestQuery Find(string repo, string sourceBranch);
}
