namespace PeopleBudget.Orchestrator.Hooks.Domain.Tools;

/// <summary>
/// Resultado puro de um validador de qualidade (substitui a lista de findings +
/// flags fail/warn dos .py). As linhas ja vem formatadas (com prefixo
/// <c>[OK  ]/[WARN]/[FAIL]</c>) como no relatorio original; a tool so imprime e
/// devolve <see cref="Exit"/>. Convencao: 1 = reprovado, 0 = ok (pode ter WARN).
/// </summary>
public sealed class ValidationResult
{
  private readonly List<string> _lines = [];

  public IReadOnlyList<string> Lines => _lines;
  public bool Failed { get; private set; }
  public bool Warned { get; private set; }

  public void Line(string text) => _lines.Add(text);

  public void MarkFailed() => Failed = true;

  public void MarkWarned() => Warned = true;

  /// <summary>1 se algo reprovou; 0 caso contrario (mesmo com avisos).</summary>
  public int Exit => Failed ? 1 : 0;
}
