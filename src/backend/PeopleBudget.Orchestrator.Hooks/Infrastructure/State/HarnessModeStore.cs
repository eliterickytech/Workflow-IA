using System.Text.Json.Nodes;
using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Domain.Harness;

namespace PeopleBudget.Orchestrator.Hooks.Infrastructure.State;

/// <summary>
/// Respostas do harness em <c>~/.peoplebudget/harness/&lt;sessao&gt;.json</c>.
///
/// <para>Fica na pasta do usuario, e nao no repositorio, porque e estado de uma sessao desta
/// maquina: nada ali deve ir para o git nem para a Sincronizacao do Ambiente. Arquivos com mais de
/// sete dias sao apagados ao gravar um novo, para a pasta nao crescer com sessoes encerradas.</para>
/// </summary>
/// <param name="homeDirectory">Raiz do <c>.peoplebudget</c>; nulo usa a pasta do usuario.</param>
public sealed class HarnessModeStore(string? homeDirectory = null) : IHarnessModeStore
{
  private static readonly TimeSpan Retention = TimeSpan.FromDays(7);

  private readonly string _folder = Path.Combine(
    homeDirectory ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".peoplebudget"),
    "harness");

  /// <inheritdoc />
  public EHarnessMode Get(string? sessionId)
  {
    try
    {
      var path = PathFor(sessionId);
      if (!File.Exists(path)) return EHarnessMode.Undecided;

      var mode = (JsonNode.Parse(File.ReadAllText(path)) as JsonObject)?["mode"]?.GetValue<string>();
      return Enum.TryParse<EHarnessMode>(mode, ignoreCase: true, out var parsed) ? parsed : EHarnessMode.Undecided;
    }
    catch (Exception)
    {
      return EHarnessMode.Undecided;
    }
  }

  /// <inheritdoc />
  public void Set(string? sessionId, EHarnessMode mode)
  {
    Directory.CreateDirectory(_folder);
    RemoveExpired();
    File.WriteAllText(PathFor(sessionId), new JsonObject
    {
      ["mode"] = mode.ToString(),
      ["session"] = HarnessSessionKey.Of(sessionId),
      ["decidedAt"] = DateTime.UtcNow.ToString("o"),
    }.ToJsonString());
  }

  private string PathFor(string? sessionId) => Path.Combine(_folder, HarnessSessionKey.Of(sessionId) + ".json");

  private void RemoveExpired()
  {
    foreach (var file in Directory.EnumerateFiles(_folder, "*.json"))
    {
      try
      {
        if (DateTime.UtcNow - File.GetLastWriteTimeUtc(file) > Retention)
          File.Delete(file);
      }
      catch (Exception)
      {
        continue;
      }
    }
  }
}
