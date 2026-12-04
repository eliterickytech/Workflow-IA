using MediatR;
using PeopleBudget.Orchestrator.Application.Commands.AskAi;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Domain.Aggregates.KnowledgeQa;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Application.Queries.AskAi;

/// <summary>Placar do comparativo Vetorial x BM25 no projeto ativo: o do usuario e o geral.</summary>
public record GetKnowledgeComparisonSummaryQuery : IRequest<KnowledgeComparisonSummaryDto>;

public class GetKnowledgeComparisonSummaryQueryHandler
  : IRequestHandler<GetKnowledgeComparisonSummaryQuery, KnowledgeComparisonSummaryDto>
{
  private readonly IKnowledgeQaMessageRepository _messages;
  private readonly ICurrentUserService _currentUser;

  public GetKnowledgeComparisonSummaryQueryHandler(
    IKnowledgeQaMessageRepository messages,
    ICurrentUserService currentUser)
  {
    _messages = messages;
    _currentUser = currentUser;
  }

  /// <summary>
  /// O placar geral expoe so contagens e tempos, nunca pergunta ou resposta de ninguem: e o
  /// que deixa agregar o projeto inteiro sem quebrar a regra de que a conversa e privada.
  /// </summary>
  public async Task<KnowledgeComparisonSummaryDto> Handle(GetKnowledgeComparisonSummaryQuery query, CancellationToken ct)
  {
    var projectId = _currentUser.ActiveProjectId;

    var mine = _currentUser.UserId is { } userId
      ? await _messages.GetComparisonStatsAsync(projectId, userId, ct)
      : KnowledgeQaComparisonStats.Empty;
    var project = await _messages.GetComparisonStatsAsync(projectId, null, ct);

    return new KnowledgeComparisonSummaryDto(
      KnowledgeComparisonMapping.ToDto(mine),
      KnowledgeComparisonMapping.ToDto(project));
  }
}
