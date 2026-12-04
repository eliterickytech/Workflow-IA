namespace PeopleBudget.Orchestrator.Hooks.Application.Abstractions;

/// <summary>Issue do Jira reduzida ao que o closure validator precisa.</summary>
public sealed record JiraIssueSnapshot(
  string? Description,
  IReadOnlyList<(string Author, string Body)> Comments);

/// <summary>Comentario da ISSUE com as datas que o gate de entrega confere.</summary>
/// <param name="Id">Id do comentario no tracker.</param>
/// <param name="Author">Autor (nome de exibicao).</param>
/// <param name="CreatedAt">Criacao.</param>
/// <param name="UpdatedAt">Ultima edicao (<c>jira_update_comment</c>), quando houver.</param>
/// <param name="Body">Texto.</param>
public sealed record TrackerComment(
  string Id, string? Author, DateTimeOffset? CreatedAt, DateTimeOffset? UpdatedAt, string Body);

/// <summary>Comentarios da ISSUE: a lista so vale quando <see cref="Verified"/>.</summary>
/// <param name="Verified">A API respondeu e leu o tracker.</param>
/// <param name="Comments">Comentarios da ISSUE.</param>
/// <param name="Problem">Motivo de nao ter verificado (sem sessao, API ou tracker fora).</param>
public sealed record TrackerCommentsQuery(bool Verified, IReadOnlyList<TrackerComment> Comments, string? Problem)
{
  /// <summary>Consulta que nao pode ser feita.</summary>
  /// <param name="problem">Motivo.</param>
  public static TrackerCommentsQuery Unverified(string problem) => new(false, [], problem);
}

/// <summary>
/// Porta do Jira (validacao do relatorio executivo publicado e comentario de entrega do gate),
/// servida pela API do orquestrador com a credencial do usuario no banco. O ma-hooks nao le token
/// do tracker. <see cref="GetIssue"/> devolve null em qualquer falha OU sem sessao do harness — o
/// hook cai no fallback local; <see cref="GetComments"/> devolve o motivo da falha.
/// </summary>
public interface IJiraGateway
{
  bool HasCredentials { get; }
  JiraIssueSnapshot? GetIssue(string issueKey);

  /// <summary>Comentarios da ISSUE com id e datas, para o gate de entrega.</summary>
  /// <param name="issueKey">Chave da ISSUE.</param>
  TrackerCommentsQuery GetComments(string issueKey);
}
