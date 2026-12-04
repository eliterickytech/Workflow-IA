namespace PeopleBudget.Orchestrator.Domain.Aggregates.Audit;

/// <summary>
/// Contexto HTTP de um evento de auditoria: a chamada real (metodo, caminho com os ids,
/// rota normalizada para agrupar, query), o desfecho (status, duracao), o perfil do ator,
/// o alvo (entidade afetada) e a origem (a ISSUE que motivou a acao).
///
/// <para>Montado pelo middleware de captura em duas etapas: antes do pipeline (o que se le
/// da rota e dos claims, sem consulta a banco) e depois dele (status, duracao e o que exige
/// consulta: nome do alvo e ISSUE, resolvidos com cache). Nao e persistido como documento
/// proprio: <see cref="AuditLog"/> copia os campos para propriedades planas, para o filtro
/// por ISSUE usar indice simples.</para>
/// </summary>
public sealed record AuditHttpSnapshot
{
  /// <summary>Metodo HTTP (GET, POST...).</summary>
  public string? Method { get; init; }

  /// <summary>Caminho real chamado, com os ids (ex.: /api/executions/3f2.../hook-events).</summary>
  public string? Path { get; init; }

  /// <summary>Caminho normalizado, ids trocados por {id}: agrupa chamadas iguais.</summary>
  public string? RouteTemplate { get; init; }

  /// <summary>Query string redigida (sem o '?').</summary>
  public string? QueryString { get; init; }

  /// <summary>Status HTTP da resposta.</summary>
  public int? StatusCode { get; init; }

  /// <summary>Duracao da chamada em milissegundos.</summary>
  public long? DurationMs { get; init; }

  /// <summary>Perfil(is) do ator no projeto ativo (codes: desenvolvedor, administrador...).</summary>
  public IReadOnlyList<string>? ActorRoles { get; init; }

  /// <summary>Tipo da entidade afetada (execution, agent, user, activity...).</summary>
  public string? TargetType { get; init; }

  /// <summary>Id da entidade afetada.</summary>
  public string? TargetId { get; init; }

  /// <summary>Nome legivel da entidade afetada (nome do agente, e-mail, "RIC-282 - Titulo").</summary>
  public string? TargetLabel { get; init; }

  /// <summary>Execucao que originou a acao (da rota, da query ou do corpo).</summary>
  public string? OriginExecutionId { get; init; }

  /// <summary>Atividade citada pela chamada. So guia a resolucao da ISSUE; nao e persistida.</summary>
  public string? OriginActivityId { get; init; }

  /// <summary>Chave da ISSUE de origem (ex.: RIC-282).</summary>
  public string? OriginIssueKey { get; init; }

  /// <summary>Titulo da ISSUE de origem.</summary>
  public string? OriginIssueTitle { get; init; }
}
