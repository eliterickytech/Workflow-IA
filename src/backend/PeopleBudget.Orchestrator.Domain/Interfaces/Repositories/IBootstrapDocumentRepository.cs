using PeopleBudget.Orchestrator.Domain.Aggregates.Bootstrap;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

/// <summary>Colecao <c>bootstrap_documents</c> (RIC-280): modelo compartilhado + um documento por projeto.</summary>
public interface IBootstrapDocumentRepository
{
  Task<BootstrapDocument?> GetByIdAsync(BootstrapDocumentId id, CancellationToken ct = default);

  /// <summary>Modelo compartilhado (<c>projectId</c> nulo) de um arquivo. Nulo se a carga inicial nao rodou.</summary>
  Task<BootstrapDocument?> GetSharedTemplateAsync(string fileName, CancellationToken ct = default);

  /// <summary>Documento de UM projeto para um arquivo. Nulo enquanto o projeto nunca foi renderizado.</summary>
  Task<BootstrapDocument?> GetByProjectAsync(Guid projectId, string fileName, CancellationToken ct = default);

  /// <summary>Todos os documentos ativos de um projeto.</summary>
  Task<IReadOnlyList<BootstrapDocument>> ListByProjectAsync(Guid projectId, CancellationToken ct = default);

  Task AddAsync(BootstrapDocument document, CancellationToken ct = default);
  Task UpdateAsync(BootstrapDocument document, CancellationToken ct = default);
}
