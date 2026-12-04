using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Application.Models.CatalogSync;

namespace PeopleBudget.Orchestrator.Application.Interfaces.CatalogSync;

/// <summary>
/// Sincronizador de catalogos .ai/ &lt;-&gt; DB (RIC-63/RIC-176/RIC-179). Verificacao
/// somente leitura na abertura do portal e execucao three-way por escopo
/// (usuario, projeto), com direcao opcionalmente restrita e run OnActivity
/// opcional (projecao por atividade no CWD do subprojeto).
/// </summary>
public interface ICatalogSyncService
{
  /// <summary>Compara os conteudos atuais sem aplicar alteracoes nem registrar uma sincronizacao.</summary>
  Task<CatalogSyncStatus> GetStatusAsync(CatalogSyncScope scope, CancellationToken ct = default);

  /// <summary>
  /// Executa o sync no escopo: DryRun classifica e mostra a acao planejada;
  /// Apply projeta a verdade (lock single-flight por escopo); Prune remove os
  /// orfaos pendentes (acao explicita, tambem sob lock). <paramref name="direction"/>
  /// restringe o run as familias daquela direcao (null = todas).
  /// Com <paramref name="activity"/>, o run vira OnActivity (RIC-179): raiz-alvo =
  /// CWD do subprojeto, familias Trigger=OnActivity, historico normal e status
  /// cacheado INTOCADO (segue refletindo a raiz do hub).
  /// </summary>
  Task<CatalogSyncRunResult> RunAsync(
    ECatalogSyncMode mode,
    Guid actor,
    CatalogSyncScope scope,
    ESyncDirection? direction = null,
    CatalogSyncActivityContext? activity = null,
    CancellationToken ct = default);
}
