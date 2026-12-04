using PeopleBudget.Orchestrator.Domain.ValueObjects;
using DomainAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Domain.Domain;

namespace PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

public interface IDomainRepository
{
  Task<DomainAggregate?> GetByIdAsync(DomainId id, CancellationToken ct = default);

  /// <summary>Dominio (mapeamento de URLs) de um projeto. 1 doc por projeto.</summary>
  Task<DomainAggregate?> GetByProjectIdAsync(ProjectId projectId, CancellationToken ct = default);

  /// <summary>Resolve o dominio dono de uma URL ATIVA. Coracao do roteamento:
  /// recebe a URL, descobre o projectId atrelado. A URL e normalizada antes do
  /// match (ver DomainUrl.Normalize).</summary>
  Task<DomainAggregate?> ResolveByUrlAsync(string url, CancellationToken ct = default);

  Task AddAsync(DomainAggregate domain, CancellationToken ct = default);
  Task UpdateAsync(DomainAggregate domain, CancellationToken ct = default);
}
