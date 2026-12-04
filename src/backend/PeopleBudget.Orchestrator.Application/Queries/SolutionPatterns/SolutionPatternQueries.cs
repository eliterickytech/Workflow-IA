using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Application.Queries.SolutionPatterns;

/// <summary>Padroes de solucao do escopo, do mais recente para o mais antigo.</summary>
/// <param name="ProjectId">Projeto pedido (narrowing); nunca amplia alem do acessivel.</param>
/// <param name="IsActive">Ativos/arquivados; null = todos.</param>
public record ListSolutionPatternsQuery(Guid? ProjectId, bool? IsActive = null)
  : IRequest<IReadOnlyList<SolutionPatternDto>>;

/// <summary>Um padrao de solucao; null quando nao existe ou esta fora do escopo.</summary>
public record GetSolutionPatternByIdQuery(Guid Id, Guid? ProjectId) : IRequest<SolutionPatternDto?>;
