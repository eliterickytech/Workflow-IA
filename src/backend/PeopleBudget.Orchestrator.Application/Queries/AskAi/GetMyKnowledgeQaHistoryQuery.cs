using MediatR;
using PeopleBudget.Orchestrator.Application.Commands.AskAi;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Application.Queries.AskAi;

/// <summary>Historico do "Pergunte para IA" do usuario autenticado (RIC-229).</summary>
public record GetMyKnowledgeQaHistoryQuery(int Limit = 50) : IRequest<IReadOnlyList<KnowledgeQaMessageDto>>;

public class GetMyKnowledgeQaHistoryQueryHandler
  : IRequestHandler<GetMyKnowledgeQaHistoryQuery, IReadOnlyList<KnowledgeQaMessageDto>>
{
  private readonly IKnowledgeQaMessageRepository _messages;
  private readonly ICurrentUserService _currentUser;

  public GetMyKnowledgeQaHistoryQueryHandler(
    IKnowledgeQaMessageRepository messages,
    ICurrentUserService currentUser)
  {
    _messages = messages;
    _currentUser = currentUser;
  }

  /// <summary>Sempre filtrado pelo usuario do TOKEN, nunca por um id que chegue na
  /// requisicao: a conversa costuma conter recorte de dado do produto.</summary>
  public async Task<IReadOnlyList<KnowledgeQaMessageDto>> Handle(
    GetMyKnowledgeQaHistoryQuery query, CancellationToken ct)
  {
    if (_currentUser.UserId is not { } userId)
      return Array.Empty<KnowledgeQaMessageDto>();

    var messages = await _messages.ListByUserAsync(userId, _currentUser.ActiveProjectId, query.Limit, ct);

    return messages.Select(message => new KnowledgeQaMessageDto(
      message.Id.Value,
      message.Mode,
      message.Question,
      message.Answer,
      message.HasAnswer,
      message.ElapsedMs,
      message.CreatedAt,
      message.Queries
        .Select(q => new KnowledgeQueryDto(
          q.Database, q.Collection, q.Operation, q.FilterJson, q.MongoShell, q.Outcome,
          q.ProjectionJson, q.SortJson, q.Limit,
          q.Translations?.ToDictionary(e => e.Key, e => (IReadOnlyDictionary<string, string>)e.Value)))
        .ToList(),
      message.Kind,
      message.Script,
      message.Comparison is { } comparison ? KnowledgeComparisonMapping.ToDto(comparison) : null,
      message.GenerationChannel))
      .ToList();
  }
}
