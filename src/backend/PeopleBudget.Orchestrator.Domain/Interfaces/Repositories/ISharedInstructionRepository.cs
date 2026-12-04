using PeopleBudget.Orchestrator.Domain.Aggregates.SharedInstruction;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

/// <summary>Acesso aos blocos de instrucao compartilhados entre agentes (RIC-213).</summary>
public interface ISharedInstructionRepository
{
  Task<SharedInstruction?> GetByIdAsync(SharedInstructionId id, CancellationToken ct = default);

  /// <summary>Blocos ativos que valem para a execucao deste projeto: os globais
  /// (sem projeto) mais os do projeto informado.</summary>
  Task<IReadOnlyList<SharedInstruction>> ListForProjectAsync(
    Guid? projectId, CancellationToken ct = default);

  Task<IReadOnlyList<SharedInstruction>> ListAllAsync(CancellationToken ct = default);

  Task AddAsync(SharedInstruction instruction, CancellationToken ct = default);

  Task UpdateAsync(SharedInstruction instruction, CancellationToken ct = default);
}
