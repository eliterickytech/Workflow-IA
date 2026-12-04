using PeopleBudget.Orchestrator.Application.Models.Preflight;
namespace PeopleBudget.Orchestrator.Application.Interfaces.Preflight;

/// <summary>
/// Confirma que uma CLI esta FUNCIONAL rodando um prompt trivial (smoke test).
/// Usado para os providers cujo status nao e verificavel por subcomando
/// (copilot/gemini): resolve o tri-state "nao verificavel" em true/false.
/// </summary>
public interface ICliSmokeTester
{
  /// <summary>Roda <paramref name="prompt"/> pela CLI <paramref name="cliTool"/>.
  /// <c>true</c> = respondeu (exit 0 + saida nao-vazia); <c>false</c> = falhou;
  /// <c>null</c> = nao foi possivel testar (ex.: CLI ausente).</summary>
  Task<bool?> SmokeAsync(string cliTool, string prompt, CancellationToken ct = default);
}
