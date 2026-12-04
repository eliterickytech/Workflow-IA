using PeopleBudget.Orchestrator.Hooks.Application.Tools.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Domain.Tools.ReferenceBaseExport;

namespace PeopleBudget.Orchestrator.Hooks.Application.Tools;

/// <summary>Pedido de extracao: modelo, tipo, pacote (so no tipo Pacote) e periodo opcional.</summary>
public sealed record ReferenceBaseExportRequest(
  Guid TemplateExportQueueId,
  ReferenceBaseExportType ExportType,
  string? PackageName,
  ExportYearMonth? Start,
  ExportYearMonth? End);

/// <summary>Uma fatia de centros de custo processada, com o total esperado e o obtido.</summary>
public sealed record ReferenceBaseSliceReport(int Index, int CostCenters, long ExpectedRows, int Rows);

/// <summary>Resultado da extracao: linhas do CSV (cabecalho incluso) e numeros de conferencia.</summary>
public sealed record ReferenceBaseExportResult(
  IReadOnlyList<string> Lines,
  string FileName,
  ExportYearMonth Start,
  ExportYearMonth End,
  IReadOnlyList<ReferenceBaseSliceReport> Slices)
{
  /// <summary>Soma das contagens de cada fatia (o <c>TotalProcessing</c> do worker).</summary>
  public long ExpectedRows => Slices.Sum(s => s.ExpectedRows);

  /// <summary>Linhas de dados efetivamente lidas (o <c>TotalProcessed</c> do worker).</summary>
  public int DataRows => Slices.Sum(s => s.Rows);

  /// <summary>Centros de custo processados (o <c>TotalSliced</c> do worker).</summary>
  public int CostCenters => Slices.Sum(s => s.CostCenters);
}

/// <summary>
/// Reproduz, em processo unico e em ordem deterministica, o fluxo da exportacao da Base de
/// Referencia do worker-product: fatias de 50 centros de custo (a primeira com o filtro cru, as
/// seguintes com o filtro restrito pela permissao, como no worker), contagem por fatia e paginas
/// de 100 linhas. Diferente do worker, so termina depois da ultima fatia, e as partes saem na
/// ordem fatia 1..N, pagina 1..M.
/// </summary>
public sealed class ReferenceBaseExporter(IReferenceBaseExportSource source)
{
  public const int CostCenterSliceSize = 50;
  public const int PageSize = 100;
  public const string SalaryMassFileLabel = "MassaSalarial";

  /// <summary>Executa a extracao. Lanca <see cref="InvalidOperationException"/> com a causa quando nao da para seguir.</summary>
  public ReferenceBaseExportResult Export(ReferenceBaseExportRequest request, DateTime timestamp)
  {
    var template = source.GetExportQueue(request.TemplateExportQueueId)
      ?? throw new InvalidOperationException($"ExportQueue {request.TemplateExportQueueId} nao encontrado.");
    var cycleId = template.BudgetCycleId
      ?? throw new InvalidOperationException("ExportQueue modelo sem BudgetCycleId.");
    var cycle = source.GetBudgetCycle(cycleId)
      ?? throw new InvalidOperationException($"BudgetCycle {cycleId} nao encontrado.");
    var permissionId = template.PermissionDataAccessId
      ?? throw new InvalidOperationException("ExportQueue modelo sem PermissionDataAccessId.");
    var permission = source.GetPermission(permissionId)
      ?? throw new InvalidOperationException($"PermissionDataAccess {permissionId} nao encontrada.");

    var budgetCycleIds = source.GetDashboardBudgetCycleIds(cycle);

    var start = request.Start ?? template.Filter.StartDate ?? new ExportYearMonth(cycle.StartDate.Year, cycle.StartDate.Month);
    var end = request.End ?? template.Filter.EndDate ?? new ExportYearMonth(cycle.EndDate.Year, cycle.EndDate.Month);
    var filter = CloneFilter(template.Filter, start, end);

    PackageInfo? package = null;
    if (request.ExportType == ReferenceBaseExportType.Package)
    {
      package = ResolvePackage(cycleId, request.PackageName);
      filter.PackageIds = [package.Id];
    }

    var ledgerAccountIds = ReferenceBaseFilterRules.LedgerAccountIds(request.ExportType, filter, package);
    var filteredCostCenterIds = ReferenceBaseFilterRules.FilteredCostCenterIds(permission, filter);
    var companyGroup = filter.CompanyGroupId is { } companyGroupId ? source.GetCompanyGroup(companyGroupId) : null;

    var restricted = ReferenceBaseFilterRules.RestrictedQuery(
      request.ExportType, permission, filter, ledgerAccountIds, budgetCycleIds, companyGroup, start, end);

    var months = ReferenceBaseCsvFormat.MonthRange(start, end);
    var lines = new List<string> { ReferenceBaseCsvFormat.Line(ReferenceBaseCsvFormat.Header(request.ExportType, months)) };
    var slices = new List<ReferenceBaseSliceReport>();

    var sliceQuery = ReferenceBaseFilterRules.FirstSliceQuery(
      request.ExportType, filter, budgetCycleIds, filteredCostCenterIds, ledgerAccountIds, start.ToKey(), end.ToKey());
    var sliceIndex = 1;

    while (true)
    {
      var costCenterIds = source.GetCostCenterIds(sliceQuery, sliceIndex, CostCenterSliceSize);
      if (costCenterIds.Count == 0)
        break;

      var processingQuery = restricted with { CostCenterIds = costCenterIds };
      var expected = source.CountRows(processingQuery);

      if (expected == 0 && costCenterIds.Count < CostCenterSliceSize)
        throw new InvalidOperationException(
          $"Fatia {sliceIndex}: nenhuma alocacao para {costCenterIds.Count} centros de custo (o worker marca a exportacao como Erro neste caso).");

      var rows = 0;
      var pages = (int)Math.Ceiling(expected / (double)PageSize);
      for (var page = 1; page <= pages; page++)
      {
        foreach (var row in source.GetPage(processingQuery, page, PageSize))
        {
          lines.Add(ReferenceBaseCsvFormat.Line(ReferenceBaseCsvFormat.Row(request.ExportType, row, months)));
          rows++;
        }
      }

      slices.Add(new ReferenceBaseSliceReport(sliceIndex, costCenterIds.Count, expected, rows));

      if (costCenterIds.Count < CostCenterSliceSize)
        break;

      sliceIndex++;
      sliceQuery = restricted with { CostCenterIds = filteredCostCenterIds };
    }

    var permissionName = permission.Name;
    var referenceBaseName = template.ReferenceBaseId is { } referenceBaseId
      ? source.GetReferenceBaseName(referenceBaseId)
      : null;
    var kindLabel = package?.Name ?? SalaryMassFileLabel;
    var fileName = ReferenceBaseCsvFormat.FileName(permissionName, referenceBaseName, kindLabel, timestamp);

    return new ReferenceBaseExportResult(lines, fileName, start, end, slices);
  }

  private PackageInfo ResolvePackage(Guid budgetCycleId, string? packageName)
  {
    if (string.IsNullOrWhiteSpace(packageName))
      throw new InvalidOperationException("Exportacao de pacote sem nome de pacote.");

    var packages = source.FindActivePackages(budgetCycleId, packageName);
    return packages.Count switch
    {
      1 => packages[0],
      0 => throw new InvalidOperationException($"Nenhum pacote ativo '{packageName}' no ciclo {budgetCycleId}."),
      _ => throw new InvalidOperationException($"{packages.Count} pacotes ativos '{packageName}' no ciclo {budgetCycleId}; informe qual usar."),
    };
  }

  private static ExportFilter CloneFilter(ExportFilter source, ExportYearMonth start, ExportYearMonth end)
    => new()
    {
      StartDate = start,
      EndDate = end,
      CompanyGroupId = source.CompanyGroupId,
      EmployerIds = [.. source.EmployerIds],
      EstablishmentIds = [.. source.EstablishmentIds],
      DepartmentIds = [.. source.DepartmentIds],
      CostCenterGroupIds = [.. source.CostCenterGroupIds],
      CostCenterIds = [.. source.CostCenterIds],
      AccountItemIds = [.. source.AccountItemIds],
      ValueClassIds = [.. source.ValueClassIds],
      PackageIds = [.. source.PackageIds],
      LedgerAccountIds = [.. source.LedgerAccountIds],
      BudgetAllocationSituation = [.. source.BudgetAllocationSituation],
      BudgetAllocationType = [.. source.BudgetAllocationType],
    };
}
