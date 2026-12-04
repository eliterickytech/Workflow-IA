namespace PeopleBudget.Orchestrator.Hooks.Application.Abstractions;

/// <summary>Resultado do gate de cobertura da entrega.</summary>
public enum EDeliveryCoverageStatus
{
  /// <summary>Gate nao se aplica: sem ISSUE, sem tecnico.md ou sem tarefas reconheciveis.</summary>
  NotApplicable = 0,
  /// <summary>Cobertura completa e parecer do CodeReviewer valido (ou nada a revisar).</summary>
  Ok = 1,
  /// <summary>Ha tarefa ou repositorio do tecnico.md sem implementacao.</summary>
  Pending = 2,
  /// <summary>Cobertura completa, sem parecer do CodeReviewer.</summary>
  ReviewMissing = 3,
  /// <summary>Cobertura completa, parecer anterior a ultima alteracao do diff.</summary>
  ReviewStale = 4,
  /// <summary>Codigo e parecer ok, mas falta push ou PR para a base de origem (ou nao deu para
  /// verificar o PR).</summary>
  DeliveryPending = 5,
  /// <summary>O diff altera acesso ao MongoDB sem parecer do MongoDbSpecialist ou sem capturas
  /// antes/depois comparaveis das consultas alteradas (ou nao deu para verificar).</summary>
  MongoBaselinePending = 6,
  /// <summary>PR verificado, mas a ISSUE nao tem comentario de entrega no tracker que cite cada PR
  /// com resumo minimo, feito depois da abertura do PR.</summary>
  TrackerCommentPending = 7,
  /// <summary>PR verificado, mas o tracker (ou a API) nao respondeu: o comentario nao foi conferido.</summary>
  TrackerUnverifiable = 8,
  /// <summary>Entrega completa (PR e comentario no tracker): falta so concluir a atividade no
  /// Portal. Nao recusa o end-activity; no fim do turno o hook pede o fechamento.</summary>
  DeliveryComplete = 9,
  /// <summary>O checklist obrigatorio da execucao (linha do tempo no Portal) tem item pendente:
  /// criterio de aceite, passo do agente ou item fixo sem evidencia.</summary>
  ChecklistPending = 10,
  /// <summary>A API nao respondeu: o checklist obrigatorio nao foi conferido.</summary>
  ChecklistUnverifiable = 11,
  /// <summary>Os caminhos dos repositorios do Portal estao indisponiveis.</summary>
  WorkspaceUnverifiable = 12,
}

/// <summary>Veredito do gate com a instrucao pronta para o agente.</summary>
/// <param name="Status">Situacao.</param>
/// <param name="Message">Instrucao acionavel (vazia quando nao bloqueia).</param>
/// <param name="Hash">Hash do conjunto de pendencias (anti-loop do hook).</param>
/// <param name="WorkStarted">Algum repositorio do tecnico.md ja tem alteracao.</param>
/// <param name="PendingSummary">Pendencias em uma linha, para auditoria do override.</param>
public sealed record DeliveryCoverageVerdict(
  EDeliveryCoverageStatus Status,
  string Message,
  string Hash,
  bool WorkStarted,
  string PendingSummary)
{
  /// <summary>So ha pendencia nao verificavel (PR ou revisao MongoDB; API ou provedor fora): no fim do turno vira
  /// aviso; no end-activity continua recusando, com override.</summary>
  public bool SoftOnTurnEnd { get; init; }

  /// <summary>PRs exigidos e verificados (URL, ou repositorio e numero quando a API nao informa a
  /// URL). Preenchido a partir da etapa do comentario no tracker.</summary>
  public IReadOnlyList<string> PullRequestUrls { get; init; } = [];

  /// <summary>Comentario de entrega no tracker que cumpre o criterio, quando ha.</summary>
  public string? TrackerCommentId { get; init; }

  /// <summary>Resumo da entrega para o veredito final da execucao: PRs e comentario.</summary>
  public string DeliverySummary => PullRequestUrls.Count == 0
    ? string.Empty
    : $"[ENTREGA] PRs: {string.Join(", ", PullRequestUrls)}"
      + (TrackerCommentId is null ? string.Empty : $" | comentario no tracker: {TrackerCommentId}");

  /// <summary>Gate nao aplicavel.</summary>
  public static DeliveryCoverageVerdict Skip { get; } = new(EDeliveryCoverageStatus.NotApplicable, string.Empty, string.Empty, false, string.Empty);

  /// <summary>Impede encerrar a ISSUE.</summary>
  public bool Blocks => Status is EDeliveryCoverageStatus.Pending
    or EDeliveryCoverageStatus.ReviewMissing or EDeliveryCoverageStatus.ReviewStale
    or EDeliveryCoverageStatus.DeliveryPending or EDeliveryCoverageStatus.MongoBaselinePending
    or EDeliveryCoverageStatus.TrackerCommentPending or EDeliveryCoverageStatus.TrackerUnverifiable
    or EDeliveryCoverageStatus.ChecklistPending or EDeliveryCoverageStatus.ChecklistUnverifiable
    or EDeliveryCoverageStatus.WorkspaceUnverifiable;
}

/// <summary>
/// Gate de cobertura da entrega, compartilhado pelo hook de fim de turno
/// (<c>delivery_coverage_gate</c>) e pelo <c>ma-hooks track_activity end-activity</c>: as duas
/// pontas aplicam a MESMA regra e a MESMA mensagem.
/// </summary>
public interface IDeliveryCoverage
{
  /// <summary>Avalia a ISSUE.</summary>
  /// <param name="issue">Chave da ISSUE.</param>
  /// <param name="executionStartedAt">Inicio da execucao: referencia do comentario no tracker
  /// quando a data de abertura do PR nao esta disponivel.</param>
  /// <param name="executionId">Execucao no Portal: com ela o gate confere (e marca, quando verificou a
  /// evidencia) o checklist obrigatorio da execucao.</param>
  DeliveryCoverageVerdict Evaluate(string issue, DateTimeOffset? executionStartedAt = null, string? executionId = null);
}
