using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Application.Queries.LlmProviders;

/// <summary>
/// Status das CLIs dos provedores LLM para a tela "Provedores LLM": CARREGA do
/// banco (snapshot em <c>users.projects[].llmProviders[]</c>) e sonda a CLI so na
/// 1a vez. Distinto de <see cref="GetLlmProviderReadinessQuery"/> (prontidao ao
/// vivo do gate de execucao/preflight).
/// </summary>
public record GetLlmProviderCliStatusQuery(Guid? ProjectId = null)
  : IRequest<IReadOnlyList<LlmProviderCliStatusDto>>;

public class GetLlmProviderCliStatusQueryHandler
  : IRequestHandler<GetLlmProviderCliStatusQuery, IReadOnlyList<LlmProviderCliStatusDto>>
{
  private readonly ILlmProviderCliStatusService _status;

  public GetLlmProviderCliStatusQueryHandler(ILlmProviderCliStatusService status)
  {
    _status = status;
  }

  public Task<IReadOnlyList<LlmProviderCliStatusDto>> Handle(
    GetLlmProviderCliStatusQuery query, CancellationToken ct)
    => _status.GetForUserAsync(query.ProjectId, ct);
}
