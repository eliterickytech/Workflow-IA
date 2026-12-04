using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Commands.AskAi;

/// <summary>
/// Apaga uma troca do historico — a pergunta e, junto, a resposta que ela produziu
/// (RIC-229). Sao um documento so, entao nao ha como uma sobreviver a outra.
/// </summary>
public record DeleteKnowledgeQaMessageCommand(Guid Id) : IRequest<bool>;

public class DeleteKnowledgeQaMessageCommandHandler : IRequestHandler<DeleteKnowledgeQaMessageCommand, bool>
{
  private readonly IKnowledgeQaMessageRepository _messages;
  private readonly ICurrentUserService _currentUser;

  public DeleteKnowledgeQaMessageCommandHandler(
    IKnowledgeQaMessageRepository messages,
    ICurrentUserService currentUser)
  {
    _messages = messages;
    _currentUser = currentUser;
  }

  /// <summary>
  /// Confere a POSSE antes de apagar e devolve o mesmo `false` tanto para "nao existe"
  /// quanto para "nao e seu". Distinguir os dois casos contaria a um curioso que
  /// aquele id existe.
  /// </summary>
  public async Task<bool> Handle(DeleteKnowledgeQaMessageCommand command, CancellationToken ct)
  {
    if (_currentUser.UserId is not { } userId)
      return false;

    var id = new KnowledgeQaMessageId(command.Id);
    var message = await _messages.GetByIdAsync(id, ct);

    if (message is null || !message.BelongsTo(userId))
      return false;

    await _messages.DeleteAsync(id, ct);
    return true;
  }
}
