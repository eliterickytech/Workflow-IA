using PeopleBudget.Orchestrator.Shared.Text;

namespace PeopleBudget.Orchestrator.Infrastructure.CatalogSync;

/// <inheritdoc cref="ICanonicalContentHasher" />
/// <remarks>Delega para <see cref="CanonicalContent"/> (Shared): a regra de canonicalizacao e
/// uma so para o sincronizador, o renderizador do AGENTS.md e o hook de sessao (RIC-280).</remarks>
public sealed class CanonicalContentHasher : ICanonicalContentHasher
{
  public string Canonicalize(string? content) => CanonicalContent.Canonicalize(content);

  public string ComputeHash(string? content) => CanonicalContent.Hash(content);
}
