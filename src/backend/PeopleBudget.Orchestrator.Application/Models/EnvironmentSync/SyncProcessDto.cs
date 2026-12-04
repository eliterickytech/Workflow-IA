using PeopleBudget.Orchestrator.Application.Interfaces.EnvironmentSync;
namespace PeopleBudget.Orchestrator.Application.Models.EnvironmentSync;

/// <summary>Um processo do catalogo da Sincronizacao do Ambiente, como exibido na
/// tela (RIC-197). <c>TargetPaths</c> alimenta a quantidade de arquivos do grupo.</summary>
public sealed record SyncProcessDto(
  string Key,
  string DisplayName,
  string ToolTip,
  string Status,
  string? ContentHash,
  IReadOnlyList<string> TargetPaths,
  string? Error,
  DateTime UpdatedAt,
  int? DriftCount = null);

/// <summary>Estado da sincronizacao do ambiente de um usuario em um projeto.</summary>
public sealed record SyncStateDto(
  string ProjectId,
  DateTime? UpdatedAt,
  bool AllCompleted,
  IReadOnlyList<SyncProcessDto> Processes,
  Models.CatalogSync.CatalogSyncStatus? Catalog = null,
  string? CatalogError = null);

/// <summary>Evento de progresso emitido DURANTE o sync (RIC-197): alem do status do
/// processo, carrega o item corrente e o total do grupo — e o que permite o contador
/// assertivo "N de M" na tela.</summary>
public sealed record SyncProgressEvent(
  string ProcessKey,
  string Status,
  int ItemIndex,
  int ItemTotal,
  string? CurrentItem,
  string? Error);
