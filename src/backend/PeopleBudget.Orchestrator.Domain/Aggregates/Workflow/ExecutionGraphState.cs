using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.SeedWork;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;

/// <summary>
/// Quantas vezes uma aresta do grafo foi percorrida nesta execucao. Mutavel e
/// nao-readonly por exigencia do driver do Mongo. A contagem e por aresta
/// (par origem/destino) e nao global: duas arestas de retorno distintas contam
/// separado, e a contagem sobrevive a pausa por aprovacao e a retomada, ja que
/// vive no aggregate e nao no escopo em memoria do run.
/// </summary>
public class ExecutionLoopIteration
{
  /// <summary>Step de origem da aresta. Null quando a mensagem entrou no grafo
  /// pela raiz (nao houve aresta percorrida).</summary>
  public Guid? FromStepId { get; set; }

  /// <summary>Step de destino da aresta.</summary>
  public Guid ToStepId { get; set; }

  /// <summary>Quantidade de travessias registradas.</summary>
  public int Count { get; set; }
}

/// <summary>
/// Estado de convergencia de UM no de Join numa rodada. Mutavel e nao-readonly
/// por exigencia do driver do Mongo. Uma rodada e o conjunto de chegadas entre
/// dois <see cref="Reset"/>: em loop, cada iteracao e uma rodada nova.
/// </summary>

/// <summary>
/// Estado de convergencia de UM no de Join numa rodada. Mutavel e nao-readonly
/// por exigencia do driver do Mongo. Uma rodada e o conjunto de chegadas entre
/// dois <see cref="Reset"/>: em loop, cada iteracao e uma rodada nova.
/// </summary>
public class ExecutionJoinState
{
  public Guid JoinStepId { get; set; }

  /// <summary>Ramos esperados nesta rodada (carimbado pelo fork no envelope).</summary>
  public int Expected { get; set; }

  /// <summary>Ramos ja chegados nesta rodada.</summary>
  public int Arrived { get; set; }

  /// <summary>Se o Join ja emitiu nesta rodada. Impede o AnyOf de re-emitir nas
  /// chegadas seguintes.</summary>
  public bool Fired { get; set; }

  /// <summary>Outputs recebidos, cada um rotulado pela origem, na ordem de
  /// chegada.</summary>
  public List<string> Outputs { get; set; } = new();

  /// <summary>Uniao dos campos estruturados recebidos, sem diferenciar caixa no
  /// valor.</summary>
  public Dictionary<string, List<string>> Fields { get; set; } = new(StringComparer.OrdinalIgnoreCase);

  /// <summary>Acumula uma chegada: output rotulado + uniao dos campos.</summary>
  public void Record(Guid? fromStepId, string? output, IReadOnlyDictionary<string, IReadOnlyList<string>>? fields)
  {
    var label = fromStepId is { } id ? $"[{id:N}]" : "[root]";
    Outputs.Add($"{label} {output ?? string.Empty}".TrimEnd());

    if (fields is null)
      return;

    foreach (var pair in fields)
    {
      if (!Fields.TryGetValue(pair.Key, out var values))
      {
        values = new List<string>();
        Fields[pair.Key] = values;
      }

      foreach (var value in pair.Value)
      {
        if (!values.Contains(value, StringComparer.OrdinalIgnoreCase))
          values.Add(value);
      }
    }
  }

  /// <summary>Output fundido: os blocos de ramo separados por linha em branco.</summary>
  public string MergedOutput() => string.Join("\n\n", Outputs);

  /// <summary>Campos fundidos como <see cref="IReadOnlyList{T}"/>, casando com o
  /// envelope.</summary>
  public IReadOnlyDictionary<string, IReadOnlyList<string>> MergedFields()
    => Fields.ToDictionary(
      pair => pair.Key,
      pair => (IReadOnlyList<string>)pair.Value.ToList(),
      StringComparer.OrdinalIgnoreCase);

  /// <summary>Zera a rodada, preservando <see cref="JoinStepId"/>.</summary>
  public void Reset()
  {
    Expected = 0;
    Arrived = 0;
    Fired = false;
    Outputs = new List<string>();
    Fields = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
  }
}

/// <summary>Resultado de <see cref="WorkflowExecution.RegisterJoinArrival"/>:
/// se o Join deve emitir agora e, em caso afirmativo, o envelope fundido.</summary>

/// <summary>Resultado de <see cref="WorkflowExecution.RegisterJoinArrival"/>:
/// se o Join deve emitir agora e, em caso afirmativo, o envelope fundido.</summary>
public sealed record JoinArrivalResult(
  bool ShouldEmit,
  string? MergedOutput,
  IReadOnlyDictionary<string, IReadOnlyList<string>>? MergedFields);

/// <summary>
/// Step driven pelo hook Python (track_activity.py). Mutavel: comeca como
/// "iniciado" e e atualizado quando termina ou quando ocorre uma retentativa.
/// Distinto de <see cref="ExecutionStepResult"/> que registra resultado MAF.
/// </summary>
