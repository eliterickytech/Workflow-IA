using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Events;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.SeedWork;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;

/// <summary>
/// registro de execucao de cada step — uma face do <see cref="WorkflowExecution"/>.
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
  /// <summary>Preserva consumo e saida de contrato invalido sem registrar entrega ou checkpoint de sucesso.</summary>
  public void RecordFailedStepUsage(Guid agentId, string agentName, int order, string output, int tokens, decimal cost,
    bool costReported, StepRunUsageDetail? usage, int? turns, long? apiDurationMs)
  {
    var run = EndStepRun(agentId, agentName, order, outputSummary: output, tokensUsed: tokens, costUsd: cost);
    run.Failed = true;
    run.CostReported = costReported;
    run.Turns = turns;
    run.ApiDurationMs = apiDurationMs;
    usage?.ApplyTo(run);
  }

  /// <summary>
  /// Registra o inicio de um step (driven pelo hook Python).
  /// Se ja existe step com mesmo agentId+stepOrder e sem EndedAt, mantem o existente.
  /// </summary>
  public ExecutionStepRun StartStepRun(
    Guid? agentId,
    string agentName,
    int stepOrder,
    DateTime? startedAt = null,
    Guid? subProjectId = null,
    string? subProjectName = null,
    string? executionMode = null,
    int? turnIndex = null)
  {
    if (string.IsNullOrWhiteSpace(agentName))
      throw new ArgumentException("agentName is required", nameof(agentName));

    EnsureRunning();

    var existing = FindStepRun(agentName, stepOrder, turnIndex, onlyOpen: true, allowTurnFallback: false);
    if (existing != null) return existing;

    var run = new ExecutionStepRun
    {
      Id = Guid.NewGuid(),
      AgentId = agentId,
      AgentName = agentName,
      StepOrder = stepOrder,
      TurnIndex = turnIndex,
      StartedAt = startedAt?.ToUniversalTime() ?? DateTime.UtcNow,
      Retries = 0,
      SubProjectId = subProjectId,
      SubProjectName = string.IsNullOrWhiteSpace(subProjectName) ? null : subProjectName.Trim(),
      ExecutionMode = NormalizeExecutionMode(executionMode),
    };
    _stepRuns.Add(run);
    return run;
  }

  private static string? NormalizeExecutionMode(string? raw)
  {
    if (string.IsNullOrWhiteSpace(raw)) return null;
    var v = raw.Trim();
    return v.Equals("cli", StringComparison.OrdinalIgnoreCase) ? "Cli"
         : v.Equals("maf", StringComparison.OrdinalIgnoreCase) ? "Maf"
         : v.Equals("chat", StringComparison.OrdinalIgnoreCase) ? "Chat"
         : null;
  }

  /// <summary>
  /// Localiza o stepRun alvo de um fechamento/retentativa.
  ///
  /// <para>Casa TAMBEM por <paramref name="turnIndex"/> (RIC-254): sem isso, fechar o turno
  /// 15 de uma mesa redonda fecharia o run do turno 11 do mesmo agente, que e o run aberto
  /// mais recente com aquele agentName+stepOrder.</para>
  ///
  /// <para><paramref name="allowTurnFallback"/> existe para o FECHAMENTO de quem nao conhece
  /// turnos: sem turno informado e sem run sem-turno, cai para qualquer run da etapa. A
  /// ABERTURA nao usa esse fallback — adotar um turno alheio ao iniciar faria dois turnos
  /// distintos virarem o mesmo run.</para>
  /// </summary>
  private ExecutionStepRun? FindStepRun(
    string agentName, int stepOrder, int? turnIndex, bool onlyOpen, bool allowTurnFallback)
  {
    bool Matches(ExecutionStepRun s)
      => s.AgentName == agentName && s.StepOrder == stepOrder && (!onlyOpen || s.EndedAt == null);

    var exact = _stepRuns.LastOrDefault(s => Matches(s) && s.TurnIndex == turnIndex);
    if (exact != null || turnIndex is not null || !allowTurnFallback) return exact;

    return _stepRuns.LastOrDefault(Matches);
  }

  /// <summary>
  /// Marca o fim do step ativo (sem EndedAt) que bate com agentId+stepOrder+turnIndex.
  /// Se nao existe, cria um step ja terminado.
  /// </summary>
  public ExecutionStepRun EndStepRun(
    Guid? agentId,
    string agentName,
    int stepOrder,
    DateTime? endedAt = null,
    int? durationSeconds = null,
    string? outputSummary = null,
    int? tokensUsed = null,
    decimal? costUsd = null,
    int? turnIndex = null)
  {
    if (string.IsNullOrWhiteSpace(agentName))
      throw new ArgumentException("agentName is required", nameof(agentName));

    var ended = endedAt?.ToUniversalTime() ?? DateTime.UtcNow;
    var target = FindStepRun(agentName, stepOrder, turnIndex, onlyOpen: true, allowTurnFallback: true);

    if (target == null)
    {
      target = new ExecutionStepRun
      {
        Id = Guid.NewGuid(),
        AgentId = agentId,
        AgentName = agentName,
        StepOrder = stepOrder,
        TurnIndex = turnIndex,
        StartedAt = ended,
        Retries = 0,
      };
      _stepRuns.Add(target);
    }

    target.EndedAt = ended;
    target.DurationSeconds = durationSeconds
      ?? (int)Math.Max(0, (ended - target.StartedAt).TotalSeconds);
    target.OutputSummary = outputSummary;

    if (tokensUsed.HasValue)
    {
      TotalTokens += tokensUsed.Value - target.TokensUsed;
      target.TokensUsed = tokensUsed.Value;
    }
    if (costUsd.HasValue)
    {
      TotalCostUsd += costUsd.Value - target.CostUsd;
      target.CostUsd = costUsd.Value;
    }

    return target;
  }

  /// <summary>
  /// Grava o ACUMULADO de uma etapa conduzida por uma CLI externa (sessao do harness), com
  /// semantica de SET: reenviar o mesmo acumulado nao muda nada, e um acumulado maior so soma a
  /// diferenca nos totais da execucao.
  ///
  /// <para>Compoe <see cref="StartStepRun"/> e <see cref="EndStepRun"/>, que ja fazem o delta
  /// dos totais. A unica coisa que eles nao cobrem e o reenvio: depois do primeiro fechamento o
  /// registro deixa de estar aberto, o <see cref="EndStepRun"/> nao o encontra e criaria outro,
  /// somando tudo de novo. Por isso o registro existente e reaberto antes do fechamento.</para>
  ///
  /// <para>Nao usa <see cref="AttributeStepRunUsage"/>: aquele caminho deixa a soma para o
  /// <c>AddStepResult</c> do MAF, que aqui nao existe.</para>
  /// </summary>
  /// <param name="agentName">Agente da etapa (Harness, agente ativo ou tipo do subagente).</param>
  /// <param name="stepOrder">Ordem da etapa.</param>
  /// <param name="turnIndex">Turno dentro da etapa; nulo na etapa principal.</param>
  /// <param name="startedAt">Inicio observado; o registro guarda o mais antigo.</param>
  /// <param name="endedAt">Fim observado ate agora.</param>
  /// <param name="tokensUsed">Tokens acumulados da etapa.</param>
  /// <param name="costUsd">Custo acumulado; nulo quando a CLI nao informa.</param>
  /// <param name="turns">Voltas de conversa acumuladas.</param>
  /// <param name="apiDurationMs">Tempo de API, quando conhecido.</param>
  /// <param name="outputSummary">Resumo da etapa (ferramentas usadas).</param>
  /// <param name="executionMode">Modo de execucao (Cli).</param>
  /// <param name="usage">Fonte, quebra e marcador de "nao medido"; nulo grava a etapa sem detalhe (semantica de SET).</param>
  /// <returns>O registro da etapa depois da gravacao.</returns>
  public ExecutionStepRun ReportExternalStepRun(
    string agentName,
    int stepOrder,
    int? turnIndex,
    DateTime? startedAt,
    DateTime? endedAt,
    int tokensUsed,
    decimal? costUsd,
    int? turns = null,
    long? apiDurationMs = null,
    string? outputSummary = null,
    string? executionMode = null,
    StepRunUsageDetail? usage = null)
  {
    if (string.IsNullOrWhiteSpace(agentName))
      throw new ArgumentException("agentName is required", nameof(agentName));

    var name = agentName.Trim();
    var existing = FindStepRun(name, stepOrder, turnIndex, onlyOpen: false, allowTurnFallback: false);
    if (existing is null)
    {
      StartStepRun(null, name, stepOrder, startedAt, executionMode: executionMode, turnIndex: turnIndex);
    }
    else
    {
      existing.EndedAt = null;
      existing.DurationSeconds = null;
      if (startedAt.HasValue && startedAt.Value.ToUniversalTime() < existing.StartedAt)
        existing.StartedAt = startedAt.Value.ToUniversalTime();
    }

    var run = EndStepRun(
      null, name, stepOrder, endedAt,
      outputSummary: outputSummary,
      tokensUsed: usage?.NotMeasured == true ? 0 : Math.Max(0, tokensUsed),
      costUsd: costUsd,
      turnIndex: turnIndex);

    run.CostReported = costUsd.HasValue;
    (usage ?? new StepRunUsageDetail()).ApplyTo(run);
    run.Turns = turns;
    run.ApiDurationMs = apiDurationMs;
    run.ExecutionMode ??= NormalizeExecutionMode(executionMode);
    return run;
  }

  /// <summary>
  /// Atribui a UMA etapa o consumo que ela causou (RIC-257), sem mexer nos totais.
  ///
  /// <para>Nao somar aqui e a regra, nao um esquecimento. Neste caminho quem soma e o
  /// <c>AddStepResult</c>, chamado logo antes com os mesmos valores; se este metodo somasse
  /// tambem, toda execucao passaria a relatar o dobro do que gastou. O outro caminho — o
  /// agente externo que reporta uso pela API de tracking — nao passa por <c>AddStepResult</c>,
  /// e por isso continua somando dentro do proprio <see cref="EndStepRun"/>.</para>
  ///
  /// <para>O motivo de existir: a execucao inteira sabia dizer 54 milhoes de tokens e US$ 40,
  /// mas TODA etapa gravava zero, entao nao havia como saber qual delas gastou. Achar a causa
  /// de um custo alto virava adivinhacao.</para>
  ///
  /// <para>Chamar antes de <see cref="EndStepRun"/>: procura o registro ainda ABERTO, que e o
  /// da etapa em curso. Depois do fechamento a busca poderia casar com a retentativa errada.
  /// Quando nao ha registro aberto, devolve null em vez de criar um — um registro de consumo
  /// sem inicio nem fim nao descreve etapa nenhuma.</para>
  /// </summary>
  /// <param name="agentName">Agente da etapa, como registrado na abertura.</param>
  /// <param name="stepOrder">Ordem da etapa.</param>
  /// <param name="turnIndex">Turno, quando a etapa e uma mesa redonda.</param>
  /// <param name="tokensUsed">Tokens que a etapa consumiu.</param>
  /// <param name="costUsd">Custo correspondente.</param>
  /// <param name="turns">Voltas de conversa, quando o provedor informa.</param>
  /// <param name="apiDurationMs">Tempo de API, quando o provedor informa.</param>
  /// <param name="costReported">Se o custo veio da ferramenta; nulo quando a origem e desconhecida.</param>
  /// <param name="usage">Fonte, quebra e marcador de estimativa; nulo mantem o registro sem detalhe.</param>
  /// <returns>O registro atribuido, ou null quando nao ha etapa aberta que corresponda.</returns>
  public ExecutionStepRun? AttributeStepRunUsage(
    string agentName,
    int stepOrder,
    int? turnIndex,
    int tokensUsed,
    decimal costUsd,
    int? turns = null,
    long? apiDurationMs = null,
    bool? costReported = null,
    StepRunUsageDetail? usage = null)
  {
    if (string.IsNullOrWhiteSpace(agentName)) return null;

    var target = FindStepRun(agentName, stepOrder, turnIndex, onlyOpen: true, allowTurnFallback: true);
    if (target == null) return null;

    target.TokensUsed = tokensUsed;
    target.CostUsd = costUsd;
    target.CostReported = costReported;
    if (turns.HasValue) target.Turns = turns;
    if (apiDurationMs.HasValue) target.ApiDurationMs = apiDurationMs;
    usage?.ApplyTo(target);

    return target;
  }

  /// <summary>
  /// Incrementa o contador de retentativas do step que bate com agentId+stepOrder.
  /// Se nao existe step, cria stub com Retries=1.
  /// </summary>
  /// <summary>
  /// Atribui (ou troca) o sub-projeto de um stepRun ja registrado. Usado para
  /// correcao manual via Portal Admin quando o agente esqueceu de passar
  /// `--sub-project-name`. Null em <paramref name="subProjectId"/> limpa.
  /// </summary>
  public ExecutionStepRun SetStepRunSubProject(Guid stepRunId, Guid? subProjectId, string? subProjectName)
  {
    var run = _stepRuns.FirstOrDefault(s => s.Id == stepRunId)
      ?? throw new InvalidOperationException($"StepRun '{stepRunId}' nao encontrado.");
    run.SubProjectId = subProjectId;
    run.SubProjectName = string.IsNullOrWhiteSpace(subProjectName) ? null : subProjectName.Trim();
    return run;
  }

  public ExecutionStepRun RecordStepRetry(
    Guid? agentId,
    string agentName,
    int stepOrder,
    string? reason = null,
    int? turnIndex = null)
  {
    if (string.IsNullOrWhiteSpace(agentName))
      throw new ArgumentException("agentName is required", nameof(agentName));

    var target = FindStepRun(agentName, stepOrder, turnIndex, onlyOpen: false, allowTurnFallback: true);

    if (target == null)
    {
      target = new ExecutionStepRun
      {
        Id = Guid.NewGuid(),
        AgentId = agentId,
        AgentName = agentName,
        StepOrder = stepOrder,
        TurnIndex = turnIndex,
        StartedAt = DateTime.UtcNow,
        Retries = 1,
        LastRetryReason = reason,
      };
      _stepRuns.Add(target);
    }
    else
    {
      target.Retries += 1;
      target.LastRetryReason = reason;
    }
    return target;
  }

  /// <summary>
  /// Marca como concluido qualquer stepRun que ainda esteja "Running"
  /// (EndedAt == null). Usado quando a execucao transiciona para um estado
  /// terminal (Complete/Fail/Cancel/Reject) — evita stepRuns orfaos.
  /// Sem mudar Status (que e derivado de EndedAt != null).
  /// </summary>
  private void CloseOpenStepRuns(DateTime when, bool markFailed = false)
  {
    foreach (var run in _stepRuns.Where(r => r.EndedAt == null))
    {
      run.EndedAt = when;
      run.DurationSeconds = run.DurationSeconds
        ?? (int)Math.Max(0, (when - run.StartedAt).TotalSeconds);
      if (markFailed)
        run.Failed = true;
    }
  }
}
