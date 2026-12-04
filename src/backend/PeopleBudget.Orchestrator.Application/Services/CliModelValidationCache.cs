using System.Collections.Concurrent;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
namespace PeopleBudget.Orchestrator.Application.Services;

/// <summary>
/// Implementacao em memoria do <see cref="ICliModelValidationCache"/>.
///
/// <para>A entrada e um <see cref="Lazy{T}"/> de <see cref="Task{TResult}"/> com
/// <see cref="LazyThreadSafetyMode.ExecutionAndPublication"/>: sob concorrencia o par e
/// sondado UMA vez e os demais chamadores aguardam a mesma sondagem. Guardar o resultado
/// pronto (e nao a Task) daria a janela em que dois disparos simultaneos spawnam duas CLIs
/// para a mesma pergunta.</para>
///
/// <para>Veredito "nao verificavel" tambem e memorizado: repetir a sondagem a cada consulta
/// devolveria o custo que este cache existe para evitar, e <c>null</c> nao bloqueia nada de
/// qualquer forma.</para>
/// </summary>
public sealed class CliModelValidationCache : ICliModelValidationCache
{
  private readonly ConcurrentDictionary<string, Lazy<Task<CliModelValidation>>> _entries =
    new(StringComparer.Ordinal);

  private readonly ICliModelProbe _probe;

  public CliModelValidationCache(ICliModelProbe probe)
  {
    _probe = probe;
  }

  /// <inheritdoc />
  public CliModelValidation? TryGet(string cliTool, string model)
  {
    if (!TryBuildKey(cliTool, model, out var key)) return null;

    return _entries.TryGetValue(key, out var entry)
      && entry.IsValueCreated
      && entry.Value.IsCompletedSuccessfully
        ? entry.Value.Result
        : null;
  }

  /// <inheritdoc />
  public Task<CliModelValidation> GetOrProbeAsync(
    string cliTool, string model, CancellationToken ct = default)
  {
    if (!TryBuildKey(cliTool, model, out var key))
      return Task.FromResult(CliModelValidation.Unknown("CLI ou modelo nao informado."));

    var entry = _entries.GetOrAdd(
      key,
      _ => new Lazy<Task<CliModelValidation>>(
        () => _probe.ProbeAsync(cliTool, model, ct),
        LazyThreadSafetyMode.ExecutionAndPublication));

    return entry.Value;
  }

  /// <summary>Chave canonica do par. A comparacao e case-insensitive porque o nome da CLI e
  /// o do modelo chegam do cadastro com a caixa que o operador digitou.</summary>
  private static bool TryBuildKey(string cliTool, string model, out string key)
  {
    key = string.Empty;
    if (string.IsNullOrWhiteSpace(cliTool) || string.IsNullOrWhiteSpace(model)) return false;

    key = $"{cliTool.Trim().ToLowerInvariant()}|{model.Trim().ToLowerInvariant()}";
    return true;
  }
}
