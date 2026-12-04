using PeopleBudget.Orchestrator.Domain.Aggregates.Audit;

namespace PeopleBudget.Orchestrator.Application.Interfaces.Audit;

/// <summary>
/// Completa o contexto HTTP de um evento de auditoria com o que exige leitura de banco: o
/// nome legivel do alvo (agente, usuario, projeto, workflow, atividade, execucao) e a ISSUE
/// de origem (chave + titulo) a partir da execucao ou da atividade citada pela chamada.
///
/// <para>Roda em toda chamada auditada, inclusive nos hook-events, que sao muito frequentes:
/// a implementacao usa cache em memoria de vida curta por entidade e nunca lanca — sem
/// resolucao, devolve o contexto como recebeu.</para>
/// </summary>
public interface IAuditContextResolver
{
  /// <summary>Devolve o contexto enriquecido. <paramref name="requestBody"/> e
  /// <paramref name="responseBody"/> sao os corpos capturados (JSON, ainda sem redacao),
  /// usados para ler executionId/activityId e o id/nome da entidade criada.</summary>
  Task<AuditHttpSnapshot> EnrichAsync(
    AuditHttpSnapshot http,
    string? requestBody,
    string? responseBody,
    CancellationToken ct = default);
}
