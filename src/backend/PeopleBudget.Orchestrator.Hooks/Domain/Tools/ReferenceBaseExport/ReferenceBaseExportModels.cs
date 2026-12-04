namespace PeopleBudget.Orchestrator.Hooks.Domain.Tools.ReferenceBaseExport;

/// <summary>
/// Tipo de exportacao da Base de Referencia, com o mesmo valor inteiro do
/// <c>EExportType</c> gravado no <c>ExportQueue</c> do produto.
/// </summary>
public enum ReferenceBaseExportType
{
  SalaryMass = 1,
  Package = 2,
}

/// <summary>Ano e mes de um filtro de exportacao (espelho do <c>YearMonth</c> do produto).</summary>
public readonly record struct ExportYearMonth(int Year, int Month)
{
  /// <summary>Inteiro <c>yyyyMM</c> usado no campo <c>YearMonth</c> da <c>BudgetAllocation</c>.</summary>
  public int ToKey() => (Year * 100) + Month;

  /// <summary>Le <c>yyyy-MM</c>; devolve null quando o texto nao segue o formato.</summary>
  public static ExportYearMonth? Parse(string? text)
  {
    if (string.IsNullOrWhiteSpace(text))
      return null;
    var parts = text.Trim().Split('-');
    if (parts.Length != 2
        || !int.TryParse(parts[0], out var year)
        || !int.TryParse(parts[1], out var month)
        || month is < 1 or > 12)
      return null;
    return new ExportYearMonth(year, month);
  }
}

/// <summary>
/// Filtro gravado no <c>ExportQueue.Filter</c> do produto (espelho do <c>FilterExport</c>).
/// Listas nunca sao nulas: ausencia no documento vira lista vazia.
/// </summary>
public sealed class ExportFilter
{
  public ExportYearMonth? StartDate { get; set; }
  public ExportYearMonth? EndDate { get; set; }
  public Guid? CompanyGroupId { get; set; }
  public List<Guid> EmployerIds { get; set; } = [];
  public List<Guid> EstablishmentIds { get; set; } = [];
  public List<Guid> DepartmentIds { get; set; } = [];
  public List<Guid> CostCenterGroupIds { get; set; } = [];
  public List<Guid> CostCenterIds { get; set; } = [];
  public List<Guid> AccountItemIds { get; set; } = [];
  public List<Guid> ValueClassIds { get; set; } = [];
  public List<Guid> PackageIds { get; set; } = [];
  public List<Guid> LedgerAccountIds { get; set; } = [];
  public List<int> BudgetAllocationSituation { get; set; } = [];
  public List<int> BudgetAllocationType { get; set; } = [];
}

/// <summary>Dados do <c>ExportQueue</c> usado como modelo da extracao.</summary>
public sealed record ExportQueueTemplate(
  Guid Id,
  Guid? BudgetCycleId,
  Guid? PermissionDataAccessId,
  Guid? ReferenceBaseId,
  string? UserName,
  string? Name,
  ExportFilter Filter);

/// <summary>Campos do <c>BudgetCycle</c> que a exportacao consulta.</summary>
public sealed record BudgetCycleInfo(Guid Id, int Type, DateTime StartDate, DateTime EndDate);

/// <summary>Um eixo da permissao de dados: <c>{ AllowAll, Items }</c>.</summary>
public sealed class DataAccessScope
{
  public bool AllowAll { get; set; }
  public List<Guid> Items { get; set; } = [];
}

/// <summary>
/// Permissao de dados (<c>PermissionDataAccess</c>) ja com os ajustes de grupo de empresa e de
/// grupo de centro de custo que o worker aplica ao carrega-la. Eixo nulo = ausente no documento.
/// </summary>
public sealed class PermissionScope
{
  public string? Name { get; set; }
  public DataAccessScope? CompanyGroups { get; set; }
  public DataAccessScope? Employers { get; set; }
  public DataAccessScope? Establishments { get; set; }
  public DataAccessScope? Departments { get; set; }
  public DataAccessScope? CostCenterGroups { get; set; }
  public DataAccessScope? CostCenters { get; set; }
  public DataAccessScope? AccountingItems { get; set; }
  public DataAccessScope? ValueClass { get; set; }
}

/// <summary>Empresas e estabelecimentos de um <c>CompanyGroup</c>.</summary>
public sealed record CompanyGroupInfo(Guid Id, List<Guid> Employers, List<Guid> Establishments);

/// <summary>Pacote (<c>Package</c>) com as contas contabeis que o compoem.</summary>
public sealed record PackageInfo(Guid Id, string Name, List<Guid> LedgerAccountIds);

/// <summary>
/// Filtro de consulta a <c>BudgetAllocation</c> (espelho do <c>BudgetAllocationFilterDTO</c>),
/// sem paginacao: pagina e tamanho viajam como argumentos das consultas.
/// </summary>
public sealed record AllocationQuery
{
  public ReferenceBaseExportType ExportType { get; init; }
  public int StartDate { get; init; }
  public int EndDate { get; init; }
  public IReadOnlyList<Guid> BudgetCycleIds { get; init; } = [];
  public IReadOnlyList<Guid> EmployerIds { get; init; } = [];
  public IReadOnlyList<Guid> EstablishmentIds { get; init; } = [];
  public IReadOnlyList<Guid> DepartmentIds { get; init; } = [];
  public IReadOnlyList<Guid> CostCenterGroupIds { get; init; } = [];
  public IReadOnlyList<Guid> CostCenterIds { get; init; } = [];
  public IReadOnlyList<Guid> AccountItemIds { get; init; } = [];
  public IReadOnlyList<Guid> ValueClassIds { get; init; } = [];
  public IReadOnlyList<Guid> LedgerAccountIds { get; init; } = [];
  public IReadOnlyList<int> BudgetAllocationSituation { get; init; } = [];
  public IReadOnlyList<int> BudgetAllocationType { get; init; } = [];
}

/// <summary>Valor de um mes de uma linha exportada, na ordem em que a consulta o devolve.</summary>
public sealed record ExportMonthValue(int Year, int Month, decimal Value);

/// <summary>
/// Uma linha da exportacao, com os campos projetados pela consulta do worker
/// (<c>BudgetAllocationSalaryMassDTO</c> / <c>BudgetAllocationPackagesDTO</c>).
/// </summary>
public sealed class ReferenceBaseExportRow
{
  public int Type { get; set; }
  public int Situation { get; set; }
  public string? PositionNumber { get; set; }
  public string? Registration { get; set; }
  public string? Name { get; set; }
  public string? CarrierLevel { get; set; }
  public string? Function { get; set; }
  public DateTime? AdmissionDate { get; set; }
  public DateTime? DismissalDate { get; set; }
  public string? Employer { get; set; }
  public string? EstablishmentIdentification { get; set; }
  public string? Establishment { get; set; }
  public string? Department { get; set; }
  public string? CostCenterCode { get; set; }
  public string? CostCenter { get; set; }
  public string? AccountingItemCode { get; set; }
  public string? AccountingItem { get; set; }
  public string? ValueClassCode { get; set; }
  public string? ValueClass { get; set; }
  public string? LedgerAccountCode { get; set; }
  public string? LedgerAccount { get; set; }
  public List<ExportMonthValue> Values { get; set; } = [];
}
