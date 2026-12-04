using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Domain.Aggregates.KnowledgeQa;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Commands.AskAi;

/// <summary>Desfecho do voto no comparativo Vetorial x BM25.</summary>
public enum KnowledgeComparisonVoteOutcome
{
  /// <summary>Voto gravado (ou sobrescrito).</summary>
  Saved,

  /// <summary>Troca inexistente, de outro usuario ou que nao e um comparativo.</summary>
  NotFound,

  /// <summary>Vencedor fora de <c>vector</c>, <c>bm25</c>, <c>tie</c>, <c>none</c>.</summary>
  InvalidWinner,
}

/// <summary>"Qual respondeu melhor?" de um comparativo: um voto por troca, do proprio autor;
/// votar de novo sobrescreve.</summary>
/// <param name="MessageId">Id da troca no historico.</param>
/// <param name="Winner"><c>vector</c>, <c>bm25</c>, <c>tie</c> ou <c>none</c>.</param>
public record VoteKnowledgeComparisonCommand(Guid MessageId, string? Winner) : IRequest<KnowledgeComparisonVoteOutcome>;

public class VoteKnowledgeComparisonCommandHandler
  : IRequestHandler<VoteKnowledgeComparisonCommand, KnowledgeComparisonVoteOutcome>
{
  private readonly IKnowledgeQaMessageRepository _messages;
  private readonly ICurrentUserService _currentUser;

  public VoteKnowledgeComparisonCommandHandler(
    IKnowledgeQaMessageRepository messages,
    ICurrentUserService currentUser)
  {
    _messages = messages;
    _currentUser = currentUser;
  }

  /// <summary>
  /// Confere a posse como o apagar: troca alheia e troca inexistente devolvem o mesmo
  /// <see cref="KnowledgeComparisonVoteOutcome.NotFound"/>, para nao revelar que o id existe.
  /// </summary>
  public async Task<KnowledgeComparisonVoteOutcome> Handle(VoteKnowledgeComparisonCommand command, CancellationToken ct)
  {
    if (!KnowledgeQaComparison.IsValidWinner(command.Winner))
      return KnowledgeComparisonVoteOutcome.InvalidWinner;

    if (_currentUser.UserId is not { } userId)
      return KnowledgeComparisonVoteOutcome.NotFound;

    var message = await _messages.GetByIdAsync(new KnowledgeQaMessageId(command.MessageId), ct);
    if (message?.Comparison is null || !message.BelongsTo(userId))
      return KnowledgeComparisonVoteOutcome.NotFound;

    message.Comparison.CastVote(command.Winner!, DateTime.UtcNow);
    await _messages.SaveComparisonVoteAsync(message, ct);
    return KnowledgeComparisonVoteOutcome.Saved;
  }
}
