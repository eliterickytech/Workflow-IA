namespace PeopleBudget.Orchestrator.Infrastructure.CatalogSync;

/// <summary>
/// Resolve a raiz do repo (pasta que contem .ai/) uma unica vez. Unifica a
/// logica de walk-up antes duplicada (M007 / M100 / CliAnswerGenerator).
/// Retorna null quando .ai/ nao e encontravel — a feature de sync vira no-op
/// (a API nao pode quebrar por ausencia do checkout, ex.: exe em Production).
/// </summary>
public interface IRepoRootResolver
{
  /// <summary>Caminho absoluto da raiz do repo, ou null se .ai/ nao existe.</summary>
  string? Resolve();
}
