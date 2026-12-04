using Microsoft.Extensions.Diagnostics.HealthChecks;
using PeopleBudget.Orchestrator.Infrastructure.CatalogSync;
namespace PeopleBudget.Orchestrator.API.Health;

/// <summary>
/// Disponibilidade local do catalogo. A inspecao completa de divergencias pertence
/// a tela de sincronizacao; o endpoint de saude nao varre arquivos nem consulta o banco.
/// </summary>
public sealed class CatalogSyncHealthCheck : IHealthCheck
{
  private readonly IRepoRootResolver _repoRoot;

  public CatalogSyncHealthCheck(IRepoRootResolver repoRoot) => _repoRoot = repoRoot;

  public Task<HealthCheckResult> CheckHealthAsync(
    HealthCheckContext context,
    CancellationToken cancellationToken = default)
  {
    cancellationToken.ThrowIfCancellationRequested();
    var root = _repoRoot.Resolve();
    var result = root is not null && Directory.Exists(Path.Combine(root, ".ai"))
      ? HealthCheckResult.Healthy("Raiz local do catalogo disponivel. Divergencias sao verificadas na sincronizacao.")
      : HealthCheckResult.Degraded("Repo (.ai/) indisponivel; sincronizacao em no-op.");
    return Task.FromResult(result);
  }
}
