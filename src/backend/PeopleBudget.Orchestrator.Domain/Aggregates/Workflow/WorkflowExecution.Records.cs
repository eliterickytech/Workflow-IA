using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Events;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.SeedWork;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;

/// <summary>
/// acumulados da execucao: custo, resultados, avisos, acoes e artefatos — uma face do <see cref="WorkflowExecution"/>.
///
/// <para>Particao por EIXO, nao extracao de entidade: os campos continuam no aggregate porque
/// sao gravados PLANOS no documento do Mongo (<c>stepRuns</c>, <c>loopIterations</c>,
/// <c>totalCostUsd</c>...). Mover esse estado para entidades internas aninharia o BSON e
/// tornaria ilegiveis as execucoes ja gravadas — custo alto para um ganho que ninguem
/// pediu. O que se ganha aqui e navegacao: cada eixo em um arquivo, sem tocar em
/// serializacao nem no contrato publico.</para>
/// </summary>
public partial class WorkflowExecution
{
  /// <summary>
  /// A execucao ja gastou o que podia? (RIC-233)
  ///
  /// <para><b>Protecao UNIVERSAL, valida para as quatro CLIs.</b> O argumento
  /// <c>--max-budget-usd</c> so existe no <c>claude</c> e protege dentro de uma invocacao;
  /// esta guarda vive no orquestrador, e conferida entre steps e por isso independe do que
  /// cada ferramenta oferece. Sao camadas complementares, nao alternativas — sem esta,
  /// codex, gemini e copilot ficariam sem teto nenhum.</para>
  ///
  /// <para>Motivo: em 09/08/2026 uma unica execucao consumiu 13.265.663 tokens e US$ 14,32 em
  /// 173 voltas, e nada no caminho poderia te-la interrompido.</para>
  ///
  /// <para>Zero ou negativo desliga — nao e "teto de zero dolar", que impediria qualquer
  /// trabalho.</para>
  /// </summary>
  public bool HasExceededBudget(decimal maxCostUsd)
    => maxCostUsd > 0 && TotalCostUsd >= maxCostUsd;

  /// <summary>
  /// A execucao ja consumiu os tokens que podia? (RIC-271)
  ///
  /// <para>Par do <see cref="HasExceededBudget"/> medido em token: nas CLIs de assinatura de
  /// valor fixo o que se esgota e a cota, nao o dolar. Mesmas regras: vale para as quatro
  /// CLIs, e conferido entre steps, e zero ou negativo desliga.</para>
  /// </summary>
  public bool HasExceededTokenBudget(int maxTokens)
    => maxTokens > 0 && TotalTokens >= maxTokens;

  public void AddStepResult(
    AgentId agentId,
    string agentName,
    int stepOrder,
    int tokensUsed,
    decimal costUsd,
    string output,
    EStepVerdict verdict = EStepVerdict.None,
    IReadOnlyDictionary<string, IReadOnlyList<string>>? fields = null,
    string? feedback = null,
    EStepExecutionKind kind = EStepExecutionKind.AgentRun,
    int? turns = null,
    long? apiDurationMs = null)
  {
    var finishingParallelRun = HumanHandoffsRequired && Status == EExecutionStatus.AwaitingApproval
      && PendingHumanHandoff is not null && StepRuns.Any(r => r.StepOrder == stepOrder && r.AgentName == agentName && r.EndedAt is null);
    if (Status != EExecutionStatus.Running && !finishingParallelRun)
      throw new DomainException("Cannot add step to a non-running execution.");

    var stepResult = new ExecutionStepResult(
      Guid.NewGuid(),
      agentId,
      agentName,
      stepOrder,
      tokensUsed,
      costUsd,
      output,
      DateTime.UtcNow)
    {
      Verdict = verdict,
      Fields = fields,
      Feedback = feedback,
      Kind = kind,
      Turns = turns,
      ApiDurationMs = apiDurationMs
    };

    _steps.Add(stepResult);
    TotalTokens += tokensUsed;
    TotalCostUsd += costUsd;

    AddDomainEvent(new WorkflowStepCompletedEvent(
      Id, stepOrder, agentName, tokensUsed));
  }

  /// <summary>
  /// Registra uma anomalia do fluxo. Idempotente por codigo + alvo: retomada de gate
  /// reexecuta o trecho e nao pode multiplicar o mesmo aviso na tela.
  /// </summary>
  public void AddHealthWarning(string code, string target, string message)
  {
    if (string.IsNullOrWhiteSpace(code))
      throw new DomainException("Health warning requires a code.");

    if (_healthWarnings.Any(warning =>
          string.Equals(warning.Code, code, StringComparison.OrdinalIgnoreCase)
          && string.Equals(warning.Target, target, StringComparison.OrdinalIgnoreCase)))
      return;

    _healthWarnings.Add(new ExecutionHealthWarning(code, target, message, DateTime.UtcNow));
  }

  public void AddActionResult(
    string actionType,
    string target,
    string status,
    string? output,
    string? error,
    DateTime startedAt,
    DateTime completedAt)
  {
    _actions.Add(new ExecutionActionResult(
      Guid.NewGuid(),
      actionType,
      target,
      status,
      output,
      error,
      startedAt,
      completedAt));
  }

  public void AddArtifact(string name, string path, string artifactType)
  {
    _artifacts.Add(new ExecutionArtifact(
      Guid.NewGuid(),
      name,
      path,
      artifactType,
      DateTime.UtcNow));
  }
}
