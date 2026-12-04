using System.Text.Json.Nodes;
using PeopleBudget.Orchestrator.Hooks.Application.Tools.Abstractions;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.Tools;

/// <summary>
/// Colecao das classes que redirecionam <c>Console.Out</c> para inspecionar a saida das tools.
///
/// <para>O xUnit roda classes de teste em PARALELO por padrao. Com duas classes redirecionando
/// o console ao mesmo tempo, uma restaura a saida original enquanto a outra ainda captura, e a
/// segunda enxerga buffer vazio — falha intermitente, que aparece e some conforme o escalonador.
/// Aconteceu de verdade: a asserção de <c>GATE_ID</c> quebrou uma vez em quatro rodadas.</para>
///
/// <para>Classes na MESMA colecao nunca rodam em paralelo entre si, o que basta aqui. Toda
/// classe nova que capturar console precisa entrar nesta colecao.</para>
/// </summary>
[CollectionDefinition(ConsoleCaptureCollection.Name, DisableParallelization = true)]
public sealed class ConsoleCaptureCollection
{
  public const string Name = "console-capture";
}

/// <summary>Espelho por ISSUE em memoria, sem tocar o disco.</summary>
internal sealed class InMemoryMirror : ILocalMirror
{
  private readonly Dictionary<string, JsonObject> _store = new(StringComparer.Ordinal);

  public string PathFor(string issue) => $"mem://{issue}";

  public JsonObject Load(string issue) => _store.TryGetValue(issue, out var s) ? s : new JsonObject();

  public void Save(string issue, JsonObject state) => _store[issue] = state;

  public void Delete(string issue) => _store.Remove(issue);

  /// <summary>Ha espelho gravado para a ISSUE.</summary>
  /// <param name="issue">Chave da ISSUE.</param>
  public bool Has(string issue) => _store.ContainsKey(issue);
}

/// <summary>
/// Estado da execucao ativa em memoria. <c>Patch</c> reproduz a regra do adaptador real: sem
/// estado gravado, nao cria nada — do contrario um patch solto produziria execucao ativa sem
/// execucao registrada.
/// </summary>
internal sealed class InMemoryActiveExecution : IActiveExecutionWriter
{
  public JsonObject? State { get; private set; }

  public void Write(ActiveExecutionSnapshot snapshot)
    => State = new JsonObject
    {
      ["issue"] = snapshot.Issue,
      ["activityCode"] = snapshot.Issue,
      ["activityId"] = snapshot.ActivityId,
      ["executionId"] = snapshot.ExecutionId,
      ["startedAt"] = snapshot.StartedAt,
      ["currentStepOrder"] = null,
      ["currentStepOpen"] = false,
      ["readyToClose"] = false,
    };

  public void Patch(string key, JsonNode? value)
  {
    if (State is null) return;
    State[key] = value;
  }

  public void Clear() => State = null;
}
