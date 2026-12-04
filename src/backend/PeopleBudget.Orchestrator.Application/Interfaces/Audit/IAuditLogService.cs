namespace PeopleBudget.Orchestrator.Application.Interfaces.Audit;

/// <summary>
/// Servico para gravar entradas estruturadas no audit log.
/// Implementacao em Infrastructure deve capturar IP/User-Agent via
/// IHttpContextAccessor automaticamente.
///
/// Os handlers devem chamar RecordAsync APOS o efeito (commit/update),
/// para nao logar acoes que falharam antes de persistir.
/// </summary>
public interface IAuditLogService
{
  /// <summary>Prazo de uma gravacao de auditoria. A gravacao nao usa o token de quem chama:
  /// numa requisicao HTTP ele e o <c>RequestAborted</c>, cancelado quando o cliente fecha a
  /// conexao, e o registro se perderia.</summary>
  static readonly TimeSpan WriteTimeout = TimeSpan.FromSeconds(10);

  Task RecordAsync(
    string action,
    string actorUserId,
    string actorEmail,
    string? targetUserId = null,
    string? targetEmail = null,
    IReadOnlyDictionary<string, string>? details = null,
    CancellationToken ct = default);

  /// <summary>
  /// Grava um evento de execucao de CLI (channel=cli) com o prompt de entrada,
  /// a saida e, quando houver, o erro. Usado pelo caminho de execucao de
  /// agentes via CLI, onde nao ha usuario HTTP (ator padrao = system).
  /// </summary>
  Task RecordCliAsync(
    string action,
    string actorUserId,
    string actorEmail,
    string prompt,
    string? output,
    string? error,
    string result,
    IReadOnlyDictionary<string, string>? details = null,
    CancellationToken ct = default);
}
