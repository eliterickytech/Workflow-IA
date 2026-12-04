using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Application.Commands.ExecutionMemories;

/// <summary>Acao de curadoria humana sobre uma memoria de execucao.</summary>
public enum ExecutionMemoryCuration
{
  /// <summary>Marca como validada por pessoa: pesa mais na recuperacao do RAG.</summary>
  Approve,

  /// <summary>Descarta (exclusao logica): a recuperacao do RAG passa a ignorar.</summary>
  Discard,

  /// <summary>Desfaz o descarte.</summary>
  Restore
}

/// <summary>Aplica a curadoria; null quando a memoria nao existe ou esta fora do escopo.</summary>
public record CurateExecutionMemoryCommand(Guid Id, Guid? ProjectId, ExecutionMemoryCuration Action)
  : IRequest<ExecutionMemoryDetailDto?>;
