using PeopleBudget.Orchestrator.Hooks.Domain.Tools.ReferenceBaseExport;

namespace PeopleBudget.Orchestrator.Hooks.Application.Tools.Abstractions;

/// <summary>
/// Leitura, somente leitura, do banco do produto (tenant do PeopleBudget) para reproduzir a
/// exportacao da Base de Referencia do worker-product. Cada metodo espelha uma consulta do
/// worker: mesmas colecoes, mesmos filtros, mesmos pipelines.
/// </summary>
public interface IReferenceBaseExportSource
{
  /// <summary>Documento <c>ExportQueue</c> usado como modelo; null quando nao existe.</summary>
  ExportQueueTemplate? GetExportQueue(Guid id);

  /// <summary><c>BudgetCycle</c> por <c>_id</c>, sem filtro de ativo; null quando nao existe.</summary>
  BudgetCycleInfo? GetBudgetCycle(Guid id);

  /// <summary>Ciclos que entram na consulta (o <c>GetBudgetCyclesAsync</c> do worker).</summary>
  IReadOnlyList<Guid> GetDashboardBudgetCycleIds(BudgetCycleInfo cycle);

  /// <summary>
  /// <c>PermissionDataAccess</c> ja com os ajustes de grupo de empresa e de grupo de centro de
  /// custo aplicados; null quando nao existe.
  /// </summary>
  PermissionScope? GetPermission(Guid id);

  /// <summary><c>CompanyGroup</c> por <c>_id</c>; null quando nao existe.</summary>
  CompanyGroupInfo? GetCompanyGroup(Guid id);

  /// <summary>Pacotes ativos do ciclo com o nome informado (comparacao exata).</summary>
  IReadOnlyList<PackageInfo> FindActivePackages(Guid budgetCycleId, string name);

  /// <summary>Nome da <c>ReferenceBase</c> (entra no nome do arquivo); null quando nao existe.</summary>
  string? GetReferenceBaseName(Guid id);

  /// <summary>Uma fatia de centros de custo distintos, em ordem decrescente (o <c>GetCostCenterIds</c>).</summary>
  IReadOnlyList<Guid> GetCostCenterIds(AllocationQuery query, int pageIndex, int pageSize);

  /// <summary>Quantidade de linhas que a consulta de dados devolve (o <c>GetTotalAllocationAsync</c>).</summary>
  long CountRows(AllocationQuery query);

  /// <summary>
  /// Uma pagina de linhas (o <c>GetAllocationsSalaryMassPaginated</c> ou o
  /// <c>GetAllocationsPackagesPaginated</c>, conforme o tipo da consulta).
  /// </summary>
  IReadOnlyList<ReferenceBaseExportRow> GetPage(AllocationQuery query, int pageIndex, int pageSize);
}
