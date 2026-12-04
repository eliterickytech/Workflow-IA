using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Application.Queries.Playbooks;

/// <summary>Playbooks do escopo, do mais recente para o mais antigo.</summary>
/// <param name="ProjectId">Projeto pedido (narrowing); nunca amplia alem do acessivel.</param>
/// <param name="IsActive">Ativos/arquivados; null = todos.</param>
public record ListPlaybooksQuery(Guid? ProjectId, bool? IsActive = null)
  : IRequest<IReadOnlyList<PlaybookDto>>;

/// <summary>Um playbook; null quando nao existe ou esta fora do escopo.</summary>
public record GetPlaybookByIdQuery(Guid Id, Guid? ProjectId) : IRequest<PlaybookDto?>;
