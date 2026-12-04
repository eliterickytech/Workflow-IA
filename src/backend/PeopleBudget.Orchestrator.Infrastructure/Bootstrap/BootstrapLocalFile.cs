using PeopleBudget.Orchestrator.Application.Interfaces.Bootstrap;
using PeopleBudget.Orchestrator.Infrastructure.CatalogSync;

namespace PeopleBudget.Orchestrator.Infrastructure.Bootstrap;

/// <inheritdoc cref="IBootstrapLocalFile"/>
/// <remarks>Le da raiz que o <see cref="IRepoRootResolver"/> enxerga — a mesma raiz em que a
/// Sincronizacao do Ambiente grava. Hoje a API roda na maquina da pessoa, entao esta raiz e o
/// disco dela; se a API for para um servidor, a conferencia local passa a ser a do hook de
/// sessao, que compara pelo mesmo hash.</remarks>
public sealed class BootstrapLocalFile : IBootstrapLocalFile
{
  private readonly IRepoRootResolver _repoRoot;
  private readonly ICanonicalContentHasher _hasher;

  public BootstrapLocalFile(IRepoRootResolver repoRoot, ICanonicalContentHasher hasher)
  {
    _repoRoot = repoRoot;
    _hasher = hasher;
  }

  public async Task<string?> ReadContentHashAsync(string fileName, CancellationToken ct = default)
  {
    var root = _repoRoot.Resolve();
    if (string.IsNullOrWhiteSpace(root))
      return null;

    var absolute = Path.Combine(root, fileName.Replace('/', Path.DirectorySeparatorChar));
    if (!File.Exists(absolute))
      return null;

    var content = await File.ReadAllTextAsync(absolute, ct);
    return _hasher.ComputeHash(content);
  }
}
