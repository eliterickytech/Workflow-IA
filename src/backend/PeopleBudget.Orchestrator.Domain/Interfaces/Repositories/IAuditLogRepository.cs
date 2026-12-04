using PeopleBudget.Orchestrator.Domain.Aggregates.Audit;

namespace PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

public interface IAuditLogRepository
{
  Task AddAsync(AuditLog log, CancellationToken ct = default);

  /// <summary>
  /// Lista audit logs com filtros opcionais + paginacao.
  /// Retorna (items, totalCount). totalCount considera os filtros aplicados.
  /// Ordenacao: timestamp DESC (mais recente primeiro).
  /// <paramref name="originIssueKey"/> filtra pela ISSUE de origem (chave exata, sem caixa);
  /// fica depois do token para nao quebrar quem ja chama com o token posicional.
  /// </summary>
  Task<(IReadOnlyList<AuditLog> Items, int Total)> ListAsync(
    string? action,
    string? actorUserId,
    string? targetUserId,
    DateTime? from,
    DateTime? to,
    int page,
    int pageSize,
    IReadOnlyCollection<Guid>? allowedProjectIds = null,
    CancellationToken ct = default,
    string? originIssueKey = null);

  /// <summary>
  /// Entradas de uma acao desde um instante, mais recentes primeiro, ate <paramref name="limit"/>.
  /// <paramref name="detailKey"/>/<paramref name="detailPattern"/> (regex, sem caixa) filtram por
  /// um campo de <c>details</c>. Usado pela tela de Tools para dizer quem invocou cada tool pelo
  /// gateway MCP (acao <c>mcp tool call</c>, <c>details.tool</c> = <c>{servidor}__{tool}</c>).
  /// </summary>
  Task<IReadOnlyList<AuditLog>> ListByActionSinceAsync(
    string action,
    DateTime sinceUtc,
    string? detailKey,
    string? detailPattern,
    IReadOnlyCollection<Guid>? allowedProjectIds,
    int limit,
    CancellationToken ct = default);

  /// <summary>
  /// Conta entradas de uma acao especifica para um email-alvo desde um instante.
  /// Usado pelo AccountLockoutService para contar login_failed em janela movel.
  /// </summary>
  Task<int> CountByActionAndTargetEmailAsync(
    string action,
    string targetEmail,
    DateTime sinceUtc,
    CancellationToken ct = default);

  /// <summary>
  /// Retorna o timestamp mais recente de uma acao especifica para um email-alvo.
  /// Usado pelo AccountLockoutService para identificar quando o ultimo
  /// account_locked ou account_unlocked ocorreu.
  /// </summary>
  Task<AuditLog?> GetLatestByActionAndTargetEmailAsync(
    string action,
    string targetEmail,
    CancellationToken ct = default);

  /// <summary>
  /// Contagens agregadas para os KPIs, sobre os mesmos filtros/escopo do list:
  /// total, eventos de hoje (>= inicio do dia UTC), falhas (result=failure),
  /// negados (result=denied) e acoes sensiveis (category=security).
  /// </summary>
  Task<AuditSummaryCounts> SummaryAsync(
    string? action,
    string? actorUserId,
    string? targetUserId,
    DateTime? from,
    DateTime? to,
    IReadOnlyCollection<Guid>? allowedProjectIds,
    DateTime todayStartUtc,
    CancellationToken ct = default);

  /// <summary>
  /// Enriquece um evento HTTP ja gravado com o corpo da resposta, o erro e o
  /// resultado derivado do status (o response so existe apos o pipeline) e, quando
  /// informado, o contexto HTTP completo (status, duracao, perfil, alvo, origem/ISSUE).
  /// </summary>
  Task SetHttpResponseAsync(
    string id,
    string? response,
    string? error,
    int statusCode,
    AuditHttpSnapshot? http = null,
    CancellationToken ct = default);
}

/// <summary>Contagens agregadas da trilha de auditoria (KPIs).</summary>
public record AuditSummaryCounts(int Today, int Failures, int Denied, int Sensitive, int Total);
