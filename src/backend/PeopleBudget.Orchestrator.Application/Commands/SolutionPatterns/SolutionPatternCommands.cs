using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Application.Commands.SolutionPatterns;

/// <summary>Cria um padrao de solucao no projeto ativo da sessao.</summary>
public record CreateSolutionPatternCommand(Guid ProjectId, CreateSolutionPatternRequest Request, Guid ActorUserId)
  : IRequest<SolutionPatternDto>;

/// <summary>Edita um padrao de solucao; null quando nao existe ou esta fora do escopo.</summary>
public record UpdateSolutionPatternCommand(Guid Id, Guid? ProjectId, UpdateSolutionPatternRequest Request, Guid ActorUserId)
  : IRequest<SolutionPatternDto?>;

/// <summary>Arquiva (exclusao logica) um padrao de solucao; false quando nao existe ou esta fora do escopo.</summary>
public record DeleteSolutionPatternCommand(Guid Id, Guid? ProjectId, Guid ActorUserId) : IRequest<bool>;
