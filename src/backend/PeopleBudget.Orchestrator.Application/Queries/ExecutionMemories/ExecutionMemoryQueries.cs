using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Application.Queries.ExecutionMemories;

/// <summary>Memorias de execucao do escopo (inclusive descartadas), da mais recente para a mais antiga.</summary>
/// <param name="ProjectId">Projeto pedido (narrowing); nunca amplia alem do acessivel.</param>
/// <param name="Limit">Quantidade maxima devolvida; a tela agrega os KPIs no cliente sobre este recorte.</param>
public record ListExecutionMemoriesQuery(Guid? ProjectId, int Limit = 500)
  : IRequest<IReadOnlyList<ExecutionMemoryDto>>;

/// <summary>Detalhe de uma memoria; null quando nao existe ou esta fora do escopo.</summary>
public record GetExecutionMemoryByIdQuery(Guid Id, Guid? ProjectId) : IRequest<ExecutionMemoryDetailDto?>;
