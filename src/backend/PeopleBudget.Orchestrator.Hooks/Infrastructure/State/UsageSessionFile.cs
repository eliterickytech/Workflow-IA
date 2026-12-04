using System.Text.Json;
using System.Text.Json.Nodes;
using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Domain.Harness;

namespace PeopleBudget.Orchestrator.Hooks.Infrastructure.State;

/// <summary>
/// Numeracao das sessoes do harness por execucao, em <c>~/.peoplebudget/usage/{execucao}.json</c>
/// (<c>{"sessions": ["sessao-a", "sessao-b"]}</c>). A posicao na lista e a ordem da etapa.
///
/// <para>Fica por EXECUCAO, e nao no <c>active-execution.json</c>, porque aquele arquivo e
/// reescrito quando o <c>start-harness</c> retoma a mesma execucao: a numeracao recomecaria em 1
/// e a sessao nova sobrescreveria o acumulado da anterior. Nao guarda token nem credencial.</para>
///
/// <para>Guarda tambem, em <c>sources</c>, o id e o arquivo de cada sessao, para o <c>end-activity</c>
/// reler o consumo fora de um hook. E so cursor: o consumo em si vive no banco, na execucao.</para>
///
/// <para>Falha de leitura ou escrita devolve 1: no pior caso duas sessoes dividem a etapa, e o
/// hook nunca deixa de rodar por causa disso.</para>
/// </summary>
/// <param name="directory">Pasta dos arquivos; nulo usa <c>~/.peoplebudget/usage</c>. Existe para teste.</param>
public sealed class UsageSessionFile(string? directory = null) : IUsageSessionRegistry
{
  private readonly string _directory = directory
    ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".peoplebudget", "usage");

  /// <inheritdoc />
  public int OrdinalOf(string executionId, string sessionKey)
  {
    try
    {
      var path = PathOf(executionId);
      var data = Load(path);

      if (data["sessions"] is not JsonArray list)
      {
        list = new JsonArray();
        data["sessions"] = list;
      }

      for (var i = 0; i < list.Count; i++)
      {
        if (list[i] is JsonValue v && v.TryGetValue<string>(out var s) && s == sessionKey) return i + 1;
      }

      list.Add(sessionKey);
      Save(path, data);
      return list.Count;
    }
    catch (Exception)
    {
      return 1;
    }
  }

  /// <summary>
  /// Grava em <c>sources.{sessao}</c> o id e o arquivo da sessao. So escreve quando muda: o hook
  /// chama a cada comando de shell, e reescrever o arquivo toda vez seria custo a toa.
  /// </summary>
  /// <inheritdoc />
  public void RememberSource(string executionId, string sessionKey, string? sessionId, string? transcriptPath)
  {
    if (string.IsNullOrWhiteSpace(sessionId) && string.IsNullOrWhiteSpace(transcriptPath)) return;
    try
    {
      OrdinalOf(executionId, sessionKey);
      var path = PathOf(executionId);
      var data = Load(path);
      if (data["sources"] is not JsonObject sources)
      {
        sources = new JsonObject();
        data["sources"] = sources;
      }

      var current = sources[sessionKey] as JsonObject;
      var knownPath = current?["transcriptPath"]?.GetValue<string>();
      var knownId = current?["sessionId"]?.GetValue<string>();
      var newPath = string.IsNullOrWhiteSpace(transcriptPath) ? knownPath : transcriptPath;
      var newId = string.IsNullOrWhiteSpace(sessionId) ? knownId : sessionId;
      if (current is not null && knownPath == newPath && knownId == newId) return;

      sources[sessionKey] = new JsonObject { ["sessionId"] = newId, ["transcriptPath"] = newPath };
      Save(path, data);
    }
    catch (Exception)
    {
    }
  }

  /// <inheritdoc />
  public IReadOnlyList<UsageSessionSource> SourcesOf(string executionId)
  {
    try
    {
      var data = Load(PathOf(executionId));
      if (data["sessions"] is not JsonArray list) return [];
      var sources = data["sources"] as JsonObject;

      var result = new List<UsageSessionSource>();
      for (var i = 0; i < list.Count; i++)
      {
        if (list[i] is not JsonValue v || !v.TryGetValue<string>(out var key)) continue;
        var source = sources?[key] as JsonObject;
        result.Add(new UsageSessionSource(
          key, i + 1,
          source?["sessionId"]?.GetValue<string>(),
          source?["transcriptPath"]?.GetValue<string>()));
      }
      return result;
    }
    catch (Exception)
    {
      return [];
    }
  }

  private string PathOf(string executionId) => Path.Combine(_directory, $"{HarnessSessionKey.Of(executionId)}.json");

  private static JsonObject Load(string path)
    => (File.Exists(path) ? JsonNode.Parse(File.ReadAllText(path)) as JsonObject : null) ?? new JsonObject();

  private void Save(string path, JsonObject data)
  {
    Directory.CreateDirectory(_directory);
    File.WriteAllText(path, data.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
  }
}
