namespace PeopleBudget.Orchestrator.Hooks.Domain.Tools.ReferenceBaseExport;

/// <summary>
/// Regras de filtro da exportacao da Base de Referencia, copiadas do
/// <c>ConsumerExportQueueCommandHandler</c> do worker-product. Mantem inclusive as assimetrias
/// do original: empresa e estabelecimento respeitam <c>AllowAll</c>; departamento, centro de
/// custo, item contabil e classe de valor usam sempre <c>Items</c> (lista vazia = sem filtro).
/// </summary>
public static class ReferenceBaseFilterRules
{
  /// <summary>
  /// Centros de custo permitidos pela permissao, cruzados com os do filtro quando houver
  /// (o <c>filteredConstCenterIds</c> do worker).
  /// </summary>
  public static List<Guid> FilteredCostCenterIds(PermissionScope permission, ExportFilter filter)
  {
    var allowed = Require(permission.CostCenters, nameof(permission.CostCenters)).Items;
    return filter.CostCenterIds.Count > 0
      ? allowed.Where(filter.CostCenterIds.Contains).ToList()
      : allowed.ToList();
  }

  /// <summary>
  /// Contas contabeis consideradas: no pacote, as do <c>PackageIds[0]</c> (cruzadas com as do
  /// filtro quando o filtro traz alguma); na massa salarial, as do filtro sem alteracao.
  /// </summary>
  public static List<Guid> LedgerAccountIds(ReferenceBaseExportType exportType, ExportFilter filter, PackageInfo? package)
  {
    if (exportType != ReferenceBaseExportType.Package)
      return filter.LedgerAccountIds.ToList();
    if (package is null)
      return [];
    return filter.LedgerAccountIds.Count == 0
      ? package.LedgerAccountIds.ToList()
      : filter.LedgerAccountIds.Where(package.LedgerAccountIds.Contains).ToList();
  }

  /// <summary>
  /// Consulta da primeira fatia de centros de custo: filtro cru do <c>ExportQueue</c> mais os
  /// grupos de centro de custo e os centros de custo permitidos.
  /// </summary>
  public static AllocationQuery FirstSliceQuery(
    ReferenceBaseExportType exportType,
    ExportFilter filter,
    IReadOnlyList<Guid> budgetCycleIds,
    IReadOnlyList<Guid> filteredCostCenterIds,
    IReadOnlyList<Guid> ledgerAccountIds,
    int startDate,
    int endDate)
    => new()
    {
      ExportType = exportType,
      BudgetCycleIds = budgetCycleIds,
      EmployerIds = filter.EmployerIds,
      EstablishmentIds = filter.EstablishmentIds,
      DepartmentIds = filter.DepartmentIds,
      CostCenterGroupIds = filter.CostCenterGroupIds,
      CostCenterIds = filteredCostCenterIds,
      AccountItemIds = filter.AccountItemIds,
      ValueClassIds = filter.ValueClassIds,
      LedgerAccountIds = ledgerAccountIds,
      BudgetAllocationSituation = filter.BudgetAllocationSituation,
      BudgetAllocationType = filter.BudgetAllocationType,
      StartDate = startDate,
      EndDate = endDate,
    };

  /// <summary>
  /// Filtro restrito pela permissao (o <c>GetFilterWithPermissionDataAccess</c> do worker), ja com
  /// os ciclos. Sem grupos de centro de custo; os centros de custo sao trocados a cada fatia.
  /// </summary>
  public static AllocationQuery RestrictedQuery(
    ReferenceBaseExportType exportType,
    PermissionScope permission,
    ExportFilter filter,
    IReadOnlyList<Guid> ledgerAccountIds,
    IReadOnlyList<Guid> budgetCycleIds,
    CompanyGroupInfo? companyGroup,
    ExportYearMonth start,
    ExportYearMonth end)
  {
    var employers = Require(permission.Employers, nameof(permission.Employers));
    var establishments = Require(permission.Establishments, nameof(permission.Establishments));

    return new AllocationQuery
    {
      ExportType = exportType,
      BudgetCycleIds = budgetCycleIds,
      EmployerIds = Scope(employers, filter.EmployerIds, companyGroup?.Employers, "Employers"),
      EstablishmentIds = Scope(establishments, filter.EstablishmentIds, companyGroup?.Establishments, "Establishments"),
      DepartmentIds = ItemsOnly(Require(permission.Departments, nameof(permission.Departments)), filter.DepartmentIds),
      CostCenterIds = ItemsOnly(Require(permission.CostCenters, nameof(permission.CostCenters)), filter.CostCenterIds),
      AccountItemIds = ItemsOnly(Require(permission.AccountingItems, nameof(permission.AccountingItems)), filter.AccountItemIds),
      ValueClassIds = ItemsOnly(Require(permission.ValueClass, nameof(permission.ValueClass)), filter.ValueClassIds),
      LedgerAccountIds = ledgerAccountIds,
      BudgetAllocationSituation = filter.BudgetAllocationSituation,
      BudgetAllocationType = filter.BudgetAllocationType,
      StartDate = start.ToKey(),
      EndDate = end.ToKey(),
    };
  }

  private static List<Guid> Scope(DataAccessScope scope, List<Guid> requested, List<Guid>? companyGroupItems, string axis)
  {
    IEnumerable<Guid> source;
    if (!scope.AllowAll)
      source = scope.Items;
    else
      source = companyGroupItems
        ?? throw new InvalidOperationException(
          $"Permissao com {axis}.AllowAll exige o CompanyGroup do filtro, que nao foi encontrado.");

    return requested.Count > 0 ? source.Where(requested.Contains).ToList() : source.ToList();
  }

  private static List<Guid> ItemsOnly(DataAccessScope scope, List<Guid> requested)
    => requested.Count > 0 ? scope.Items.Where(requested.Contains).ToList() : scope.Items.ToList();

  private static DataAccessScope Require(DataAccessScope? scope, string axis)
    => scope ?? throw new InvalidOperationException($"Permissao de dados sem o eixo {axis}.");
}
