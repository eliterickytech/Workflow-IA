using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Application.Queries.LlmProviders;

/// <summary>
/// Prontidao dos providers para o usuario atual (RIC-117 Fase 1). Alimenta o
/// modal de execucao (habilitar so o que da pra usar). A regra vive em
/// <see cref="ILlmProviderReadinessService"/> — a mesma usada pela barreira de
/// preflight no disparo, para as duas nao divergirem.
/// </summary>
public record GetLlmProviderReadinessQuery(Guid? ProjectId = null)
  : IRequest<IReadOnlyList<LlmProviderReadinessDto>>;

public class GetLlmProviderReadinessQueryHandler
  : IRequestHandler<GetLlmProviderReadinessQuery, IReadOnlyList<LlmProviderReadinessDto>>
{
  private readonly ILlmProviderReadinessService _readiness;

  public GetLlmProviderReadinessQueryHandler(ILlmProviderReadinessService readiness)
  {
    _readiness = readiness;
  }

  public Task<IReadOnlyList<LlmProviderReadinessDto>> Handle(
    GetLlmProviderReadinessQuery query, CancellationToken ct)
    => _readiness.ListAsync(query.ProjectId, ct);
}
