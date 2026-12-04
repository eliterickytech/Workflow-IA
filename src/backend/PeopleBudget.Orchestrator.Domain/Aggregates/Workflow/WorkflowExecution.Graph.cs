using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Events;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.SeedWork;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;

/// <summary>
/// plano, travessia de arestas e convergencia de joins — uma face do <see cref="WorkflowExecution"/>.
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
  /// Fotografa o plano do workflow (steps[]) na execucao no momento do registro.
  /// Da o esqueleto da timeline (1 card por step do workflow) antes de qualquer
  /// stepRun existir.
  ///
  /// <para>A `Order` e o inteiro do cadastro, copiado como esta. Houve um encoding
  /// "x10" aqui — o seed gravava 35 para dizer "3.5" e este metodo dividia por 10 na
  /// leitura. Ele custou caro: 35 ordena DEPOIS de 5, entao o passo de branch setup do
  /// workflow `middle` rodava no fim do fluxo, e todo consumidor precisava conhecer a
  /// convencao para nao errar. Passo tem ordem inteira e consecutiva; sub-etapa que
  /// precise de granularidade vira step proprio.</para>
  ///
  /// Idempotente: se ja ha plano fotografado, nao refaz.
  /// </summary>
  public void SnapshotPlan(IEnumerable<WorkflowStep> steps)
  {
    if (steps == null || _plannedSteps.Count > 0) return;

    foreach (var s in steps.OrderBy(s => s.Order))
    {
      _plannedSteps.Add(new ExecutionPlannedStep
      {
        StepId = s.Id.Value,
        Order = s.Order,
        AgentName = s.AgentName,
        RequiresApproval = s.RequiresApproval,
        StepType = s.StepType.ToString(),
        ConditionalField = s.ConditionalField,
        NextStepIdOnFailure = s.NextStepIdOnFailure?.Value,
        JoinPolicy = s.JoinPolicy?.ToString(),
        Routes = s.Routes.Select(r => new ExecutionPlannedRoute
        {
          Field = r.Field,
          Operator = r.Operator.ToString(),
          Value = r.Value,
          TargetStepId = r.TargetStepId.Value,
          IsDefault = r.IsDefault,
          Verdict = r.Verdict?.ToString(),
          MaxIterations = r.MaxIterations,
        }).ToList(),
      });
    }
  }

  /// <summary>
  /// Marca as etapas do plano que o fluxo NAO percorreu (RIC-227, Frente 3).
  ///
  /// Quando uma rota leva o fluxo por um atalho, as etapas contornadas simplesmente nao
  /// apareciam: a timeline ficava com buracos e, olhando depois, nao dava para distinguir
  /// "foi pulada" de "nunca existiu no fluxo". Cada etapa nao visitada passa a constar com
  /// o motivo do desvio.
  ///
  /// So roda no encerramento, quando ja se sabe o caminho percorrido, e ignora as etapas que
  /// ja rodaram — inclusive as que viraram no de decisao ou convergencia.
  ///
  /// O registro entra como <c>stepRun</c>, e nao como resultado de step, porque e a lista
  /// que a timeline le.
  /// </summary>
  /// <param name="reason">Por que o fluxo desviou, em linguagem de quem le a tela.</param>
  /// <returns>Quantas etapas foram marcadas.</returns>
  public int MarkUnvisitedPlannedStepsAsSkipped(string reason)
  {
    if (_plannedSteps.Count == 0)
      return 0;

    var visited = _stepRuns.Select(run => run.StepOrder)
      .Concat(_steps.Select(step => step.StepOrder))
      .ToHashSet();

    var marked = 0;

    foreach (var planned in _plannedSteps.Where(planned => !visited.Contains(planned.Order)))
    {
      var now = DateTime.UtcNow;

      _stepRuns.Add(new ExecutionStepRun
      {
        Id = Guid.NewGuid(),
        AgentId = null,
        AgentName = string.IsNullOrWhiteSpace(planned.AgentName) ? "(etapa do plano)" : planned.AgentName,
        StepOrder = planned.Order,
        StartedAt = now,
        EndedAt = now,
        DurationSeconds = 0,
        OutputSummary = reason,
        IsSkipped = true,
      });

      marked++;
    }

    return marked;
  }

  /// <summary>
  /// Registra a travessia de uma aresta do grafo e devolve quantas vezes essa
  /// aresta ja foi percorrida nesta execucao (incluindo a atual). Chamado pelo
  /// no de DESTINO, que e quem conhece a origem e o proprio id.
  /// </summary>
  public int RegisterEdgeTraversal(Guid? fromStepId, Guid toStepId)
  {
    var edge = _loopIterations.FirstOrDefault(
      iteration => iteration.FromStepId == fromStepId && iteration.ToStepId == toStepId);

    if (edge is null)
    {
      edge = new ExecutionLoopIteration
      {
        FromStepId = fromStepId,
        ToStepId = toStepId,
        Count = 0
      };
      _loopIterations.Add(edge);
    }

    edge.Count++;
    return edge.Count;
  }

  /// <summary>Quantas vezes a aresta ja foi percorrida nesta execucao. Zero
  /// quando nunca foi.</summary>
  public int EdgeTraversalCount(Guid? fromStepId, Guid toStepId)
    => _loopIterations
      .FirstOrDefault(iteration => iteration.FromStepId == fromStepId && iteration.ToStepId == toStepId)
      ?.Count ?? 0;

  /// <summary>
  /// Registra a chegada de um ramo num Join e decide se o fluxo segue. Acumula
  /// os envelopes (uniao dos campos, output rotulado pela origem), conta as
  /// chegadas e zera a rodada quando ela completa — o que torna o Join
  /// reentrante em loops, ja que cada iteracao vira uma rodada nova.
  /// </summary>
  /// <param name="joinStepId">Id do step de Join.</param>
  /// <param name="expected">Ramos esperados (o fork carimbou no envelope). No
  /// minimo 1.</param>
  /// <param name="policy">AllOf espera todos; AnyOf segue na primeira.</param>
  /// <param name="fromStepId">Origem desta chegada, para rotular o output.</param>
  /// <param name="output">Saida do ramo que chegou.</param>
  /// <param name="fields">Campos estruturados do ramo que chegou.</param>
  public JoinArrivalResult RegisterJoinArrival(
    Guid joinStepId,
    int expected,
    EJoinPolicy policy,
    Guid? fromStepId,
    string? output,
    IReadOnlyDictionary<string, IReadOnlyList<string>>? fields)
  {
    var target = Math.Max(1, expected);

    var state = _joinStates.FirstOrDefault(join => join.JoinStepId == joinStepId);
    if (state is null)
    {
      state = new ExecutionJoinState { JoinStepId = joinStepId };
      _joinStates.Add(state);
    }

    if (state.Arrived >= state.Expected && state.Expected > 0)
      state.Reset();

    state.Expected = target;
    state.Arrived++;
    state.Record(fromStepId, output, fields);

    var shouldEmit = policy switch
    {
      EJoinPolicy.AnyOf => !state.Fired,
      _ => state.Arrived >= state.Expected
    };

    JoinArrivalResult result;
    if (shouldEmit)
    {
      state.Fired = true;
      result = new JoinArrivalResult(true, state.MergedOutput(), state.MergedFields());
    }
    else
    {
      result = new JoinArrivalResult(false, null, null);
    }

    if (state.Arrived >= state.Expected)
      state.Reset();

    return result;
  }
}
