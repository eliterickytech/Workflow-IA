using PeopleBudget.Orchestrator.Application.Models.Rag;
namespace PeopleBudget.Orchestrator.Application.Interfaces.Rag;

/// <summary>
/// Conduz a entrevista iterativa de refinamento (modo "negocio" ou "tecnico"):
/// contexto RAG + templates editaveis em .ai/_shared/templates/spec-assistant/ + CLI.
/// Gatilho "/ISSUE CHAVE-123" em qualquer mensagem da PO importa descricao +
/// comentarios do Jira (tracker configurado do usuario) como contexto.
/// A resposta vem nas secoes [MENSAGEM]/[ARTEFATO]/[CERTEZA]/[PRONTO].
/// </summary>
public interface ISpecRefiner
{
  /// <param name="currentArtifact">
  /// SDD ja acordado, enviado UMA vez como estado. Antes ele so chegava ao modelo por
  /// acidente — vazado dentro do historico — e era reenviado a cada turno ate a conversa
  /// estourar o limite da linha de comando (RIC-121).
  /// </param>
  /// <param name="cliSession">
  /// Sessao devolvida pelo turno anterior. Havendo uma valida, so a fala nova da PO e
  /// enviada; null recomeca a conversa com o prompt completo.
  /// </param>
  Task<SpecTurnResult> NextTurnAsync(
    string mode,
    IReadOnlyList<SpecTurnMessage> conversation,
    string userId,
    string? currentArtifact = null,
    SpecCliSession? cliSession = null,
    CancellationToken ct = default);
}
