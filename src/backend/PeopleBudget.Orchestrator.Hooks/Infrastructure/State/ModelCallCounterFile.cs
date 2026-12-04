using System.Globalization;
using System.Text.RegularExpressions;
using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;

namespace PeopleBudget.Orchestrator.Hooks.Infrastructure.State;

/// <summary>
/// Contador em <c>~/.peoplebudget/model-calls/&lt;sessao&gt;.count</c>. Tolerante a falha: IO
/// quebrado devolve 0, e o hook deixa a chamada passar. Guardrail que trava o agente por erro
/// de disco seria pior que o teto ausente.
/// </summary>
/// <param name="homeDirectory">Raiz do <c>.peoplebudget</c>; os testes passam uma pasta temporaria.</param>
public sealed partial class ModelCallCounterFile(string? homeDirectory = null) : IModelCallCounter
{
  private static readonly TimeSpan Retention = TimeSpan.FromDays(2);

  private readonly string _directory = Path.Combine(
    homeDirectory ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".peoplebudget"),
    "model-calls");

  public int Increment(string sessionId)
  {
    try
    {
      Directory.CreateDirectory(_directory);
      var path = PathFor(sessionId);
      var current = File.Exists(path) && int.TryParse(File.ReadAllText(path).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : 0;
      var next = current + 1;
      File.WriteAllText(path, next.ToString(CultureInfo.InvariantCulture));
      return next;
    }
    catch (Exception)
    {
      return 0;
    }
  }

  public void Reset(string sessionId)
  {
    try
    {
      var path = PathFor(sessionId);
      if (File.Exists(path)) File.Delete(path);
      PurgeStale();
    }
    catch (Exception)
    {
    }
  }

  /// <summary>Sessoes encerradas sem novo prompt deixariam arquivo para sempre; limpa as antigas.</summary>
  private void PurgeStale()
  {
    if (!Directory.Exists(_directory)) return;
    var cutoff = DateTime.UtcNow - Retention;
    foreach (var file in Directory.EnumerateFiles(_directory, "*.count"))
    {
      if (File.GetLastWriteTimeUtc(file) < cutoff) File.Delete(file);
    }
  }

  private string PathFor(string sessionId) => Path.Combine(_directory, UnsafeFileChars().Replace(sessionId, "_") + ".count");

  [GeneratedRegex(@"[^A-Za-z0-9._-]")]
  private static partial Regex UnsafeFileChars();
}
