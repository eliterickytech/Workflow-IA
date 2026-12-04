using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Application.Commands.Playbooks;

/// <summary>Cria um playbook no projeto ativo da sessao.</summary>
public record CreatePlaybookCommand(Guid ProjectId, CreatePlaybookRequest Request, Guid ActorUserId)
  : IRequest<PlaybookDto>;

/// <summary>Edita um playbook; null quando nao existe ou esta fora do escopo.</summary>
public record UpdatePlaybookCommand(Guid Id, Guid? ProjectId, UpdatePlaybookRequest Request, Guid ActorUserId)
  : IRequest<PlaybookDto?>;

/// <summary>Arquiva (exclusao logica) um playbook; false quando nao existe ou esta fora do escopo.</summary>
public record DeletePlaybookCommand(Guid Id, Guid? ProjectId, Guid ActorUserId) : IRequest<bool>;
