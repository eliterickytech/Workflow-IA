using PeopleBudget.Orchestrator.Application.Interfaces.CatalogSync;
using PeopleBudget.Orchestrator.Application.Models.CatalogSync;
namespace PeopleBudget.Orchestrator.Infrastructure.CatalogSync;

/// <summary>
/// Adapter de uma familia de catalogo para o sincronizador (RIC-63/RIC-176). Sabe
/// enumerar os itens (arquivo + DB + baseline) e executar as primitivas de projecao.
/// QUEM decide qual primitiva chamar e o motor, via <see cref="CatalogSyncActionPlanner"/>
/// e a direcao declarada em catalog_families — a familia nao contem politica.
/// </summary>
public interface ICatalogSyncFamily
{
  /// <summary>Chave tecnica da familia; deve casar com catalog_families.name.</summary>
  string Family { get; }

  /// <summary>Enumera os itens da familia com FileContent/DbContent/BaselineHash
  /// preenchidos. Os hashes e a classificacao ficam a cargo do CatalogSyncService.</summary>
  Task<IReadOnlyList<CatalogSyncItem>> ScanAsync(string repoRoot, CatalogSyncScope scope, CatalogSyncActivityContext? activity, CancellationToken ct = default);

  /// <summary>Arquivo sobrescreve o banco. Retorna false quando faltam precondicoes (no-op).</summary>
  Task<bool> ImportAsync(CatalogSyncItem item, string repoRoot, Guid actor, CancellationToken ct = default);

  /// <summary>Banco sobrescreve o arquivo. Retorna false quando faltam precondicoes (no-op).</summary>
  Task<bool> ExportAsync(CatalogSyncItem item, string repoRoot, Guid actor, CancellationToken ct = default);

  /// <summary>Adota o hash atual como baseline quando os dois lados ja coincidem.</summary>
  Task<bool> AdoptBaselineAsync(CatalogSyncItem item, Guid actor, CancellationToken ct = default);

  Task<bool> AdoptBaselineAsync(CatalogSyncItem item, string repoRoot, Guid actor, CancellationToken ct = default)
    => AdoptBaselineAsync(item, actor, ct);

  /// <summary>Remove o orfao do lado em que ele existe (arquivo-so: apaga o arquivo;
  /// doc-so: apaga o doc). Chamado pelo motor no modo Prune, para itens planejados como
  /// PendingRemoval, e tambem no Apply quando a familia declara
  /// <see cref="RemovesOrphansOnApply"/>. Retorna false quando a familia nao suporta
  /// remover aquele lado.</summary>
  Task<bool> RemoveOrphanAsync(CatalogSyncItem item, string repoRoot, CancellationToken ct = default);

  /// <summary>
  /// True quando o orfao da familia nunca e trabalho de alguem e pode sair no proprio Apply.
  ///
  /// <para>A regra geral segue: o Apply nao apaga, o Prune e a acao destrutiva explicita. Ela
  /// protege familias em que um arquivo sem banco pode ser trabalho novo feito a mao. Uma familia
  /// cuja pasta e so projecao, e em que o import nao cria item a partir do disco, so tem orfao
  /// como resto de item apagado no Portal; deixa-lo ate um Prune que a maioria nao pode rodar e
  /// manter no disco, e no harness, o que ja nao existe.</para>
  /// </summary>
  bool RemovesOrphansOnApply => false;
}
