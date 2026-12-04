using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
namespace PeopleBudget.Orchestrator.Application.Models.Rag;

/// <summary>
/// A query que o modelo propos, como ele a descreveu. <see cref="Operation"/> chega
/// crua de proposito: classificar e papel da guarda, e recusar um nome desconhecido faz
/// parte da validacao.
/// </summary>
public sealed record QueryValidationRequest(
  string Collection,
  string Operation,
  string? FilterJson = null,
  string? ProjectionJson = null,
  string? SortJson = null,
  /// <summary>Pipeline, quando a operacao e `aggregate`. Passa pela allowlist de
  /// estagios antes de qualquer conexao.</summary>
  string? PipelineJson = null);
