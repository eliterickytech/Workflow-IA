using PeopleBudget.Orchestrator.Domain.Aggregates.Audit;

namespace PeopleBudget.Orchestrator.Application.Interfaces.Audit;

/// <summary>
/// Contexto de auditoria por requisicao HTTP (scoped). O middleware de captura
/// preenche request/response/status/erro e a elegibilidade; o
/// <c>IAuditLogService</c> anexa esse payload ao evento de dominio gravado
/// durante a requisicao e marca que houve evento (para evitar duplicacao com o
/// evento http fallback). Em contextos sem HTTP (ex.: execucoes CLI de fundo),
/// os campos ficam vazios e sao ignorados.
/// </summary>
public interface IAuditRequestContext
{
  /// <summary>Rota deve gerar evento de auditoria (mutante ou com falha/negacao).</summary>
  bool IsEligible { get; set; }

  /// <summary>Corpo da requisicao capturado (ja limitado em tamanho).</summary>
  string? Request { get; set; }

  /// <summary>Corpo da resposta capturado (ja limitado em tamanho).</summary>
  string? Response { get; set; }

  /// <summary>Status HTTP da resposta.</summary>
  int? StatusCode { get; set; }

  /// <summary>Detalhe do erro quando a resposta falhou (status >= 400).</summary>
  string? Error { get; set; }

  /// <summary>Contexto HTTP da chamada (metodo, caminho real, rota, perfil, alvo, origem/ISSUE,
  /// status e duracao). Preenchido pelo middleware ANTES do pipeline com o que a rota e os
  /// claims ja dizem, para o evento de dominio gravado durante a requisicao ja nascer com
  /// ele; completado depois do pipeline com status, duracao e o que exige consulta.</summary>
  AuditHttpSnapshot? Http { get; set; }

  /// <summary>Id do evento de dominio HTTP gravado nesta requisicao (para enriquecer com o response).</summary>
  string? RecordedHttpLogId { get; set; }

  /// <summary>Houve evento de dominio gravado nesta requisicao.</summary>
  bool DomainRecorded { get; }

  /// <summary>Marca que um evento de dominio foi gravado nesta requisicao.</summary>
  void MarkDomainRecorded();
}
