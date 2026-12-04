using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
namespace PeopleBudget.Orchestrator.Application.Models.Rag;

/// <summary>Um turno da entrevista de refinamento de ISSUE (Spec Assistant).</summary>
public sealed record SpecTurnMessage(string Role, string Content);

/// <summary>ISSUE do Jira importada via gatilho /ISSUE neste turno.</summary>
public sealed record SpecIssueRef(string Key, string Summary, int CommentCount);

public sealed record SpecTurnResult(
  string Message,
  string Artifact,
  int Certainty,
  bool Ready,
  IReadOnlyList<KeywordKnowledgeHit> Sources,
  SpecIssueRef? IssueLoaded = null,
  string? IssueError = null,
  SpecCliSession? CliSession = null);

/// <summary>
/// Sessao de CLI que carrega a entrevista entre um turno e outro. Vai e volta pela tela e
/// e persistida no refinamento, para que reabrir pela sidebar continue a mesma conversa em
/// vez de reenviar tudo (RIC-173).
/// </summary>
/// <param name="ArtifactHash">
/// Artefato que a sessao ja conhece. So quando ele diverge do artefato da tela — a PO editou
/// o SDD na mao — vale a pena reenviar o documento inteiro no turno.
/// </param>
public sealed record SpecCliSession(Guid Id, string Tool, string? ArtifactHash = null);
