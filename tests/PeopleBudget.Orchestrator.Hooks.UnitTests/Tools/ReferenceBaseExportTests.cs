using PeopleBudget.Orchestrator.Hooks.Application.Tools;
using PeopleBudget.Orchestrator.Hooks.Application.Tools.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Domain.Tools.ReferenceBaseExport;
using PeopleBudget.Orchestrator.Hooks.Infrastructure.ReferenceBaseExport;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.Tools;

/// <summary>
/// Extracao da Base de Referencia: layout do CSV igual ao do worker-product, regras de filtro
/// da permissao e o fluxo de fatias de centro de custo que so termina na ultima fatia.
/// </summary>
public class ReferenceBaseExportTests
{
  [Theory]
  [InlineData("0", "0,00")]
  [InlineData("8775.705", "8.775,71")]
  [InlineData("1234567.891", "1.234.567,89")]
  [InlineData("-1234.5", "-1.234,50")]
  [InlineData("0.005", "0,01")]
  public void FormatCurrency_UsaN2PtBr(string value, string expected)
    => Assert.Equal(expected, ReferenceBaseCsvFormat.FormatCurrency(decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture)));

  [Fact]
  public void FormatDate_UsaFormatoPtBrSobreValorUtc()
  {
    Assert.Equal("19/12/2022 03:00:00", ReferenceBaseCsvFormat.FormatDate(new DateTime(2022, 12, 19, 3, 0, 0, DateTimeKind.Utc)));
    Assert.Equal(string.Empty, ReferenceBaseCsvFormat.FormatDate(null));
  }

  [Fact]
  public void Header_MassaSalarial_TemDescricaoMesesETotal()
  {
    var months = ReferenceBaseCsvFormat.MonthRange(new ExportYearMonth(2026, 11), new ExportYearMonth(2027, 1));
    var header = ReferenceBaseCsvFormat.Header(ReferenceBaseExportType.SalaryMass, months);

    Assert.Equal("Código centro de custo", header[12]);
    Assert.Equal("Descrição", header[18]);
    Assert.Equal(["11/2026", "12/2026", "01/2027", "Total do período - BR"], header.Skip(19));
  }

  [Fact]
  public void Header_Pacote_TemContaContabilSemDescricao()
  {
    var months = ReferenceBaseCsvFormat.MonthRange(new ExportYearMonth(2026, 8), new ExportYearMonth(2026, 8));
    var header = ReferenceBaseCsvFormat.Header(ReferenceBaseExportType.Package, months);

    Assert.Equal("Código do centro de custo", header[12]);
    Assert.Equal(["Código da conta contábil", "Conta contábil", "08/2026", "Total do período - BR"], header.Skip(18));
    Assert.DoesNotContain("Descrição", header);
  }

  [Fact]
  public void Row_MassaSalarial_UsaPrimeiroValorDoMesESomaArredondada()
  {
    var months = ReferenceBaseCsvFormat.MonthRange(new ExportYearMonth(2026, 7), new ExportYearMonth(2026, 9));
    var row = new ReferenceBaseExportRow
    {
      Type = 1,
      Situation = 1,
      Name = "FULANA",
      Values =
      [
        new ExportMonthValue(2026, 7, 1000.005m),
        new ExportMonthValue(2026, 7, 9999m),
        new ExportMonthValue(2026, 9, 2000m),
      ],
    };

    var cells = ReferenceBaseCsvFormat.Row(ReferenceBaseExportType.SalaryMass, row, months);

    Assert.Equal("Admitido", cells[5]);
    Assert.Equal("Massa salarial", cells[18]);
    Assert.Equal(["1.000,01", "0,00", "2.000,00", "3.000,01"], cells.Skip(19));
  }

  [Theory]
  [InlineData(ReferenceBaseExportType.SalaryMass, 1, "Vaga", "Vaga")]
  [InlineData(ReferenceBaseExportType.Package, 1, "Vaga", "Admitido")]
  [InlineData(ReferenceBaseExportType.Package, 2, "Qualquer", "Vaga")]
  public void Situacao_SegueRegraDoWorkerPorTipo(ReferenceBaseExportType exportType, int allocationType, string name, string expected)
  {
    var row = new ReferenceBaseExportRow { Type = allocationType, Situation = 1, Name = name };
    Assert.Equal(expected, ReferenceBaseCsvFormat.SituationLabel(exportType, row));
  }

  [Fact]
  public void Line_NaoUsaAspasENuloViraVazio()
    => Assert.Equal("a;;b;c", ReferenceBaseCsvFormat.Line(["a", null, "b", "c"]));

  [Fact]
  public void RestrictedQuery_EmpresaComAllowAllUsaGrupoEDemaisEixosUsamItems()
  {
    var employer = Guid.NewGuid();
    var establishment = Guid.NewGuid();
    var permission = FullAccess();
    var filter = new ExportFilter { DepartmentIds = [Guid.NewGuid()] };
    var group = new CompanyGroupInfo(Guid.NewGuid(), [employer], [establishment]);

    var query = ReferenceBaseFilterRules.RestrictedQuery(
      ReferenceBaseExportType.SalaryMass, permission, filter, [], [Guid.NewGuid()], group,
      new ExportYearMonth(2026, 8), new ExportYearMonth(2026, 8));

    Assert.Equal([employer], query.EmployerIds);
    Assert.Equal([establishment], query.EstablishmentIds);
    Assert.Empty(query.DepartmentIds);
    Assert.Equal(202608, query.StartDate);
  }

  [Fact]
  public void LedgerAccountIds_PacoteUsaContasDoPacote()
  {
    var ledger = Guid.NewGuid();
    var package = new PackageInfo(Guid.NewGuid(), "Gente", [ledger]);

    Assert.Equal([ledger], ReferenceBaseFilterRules.LedgerAccountIds(ReferenceBaseExportType.Package, new ExportFilter(), package));
    Assert.Empty(ReferenceBaseFilterRules.LedgerAccountIds(ReferenceBaseExportType.SalaryMass, new ExportFilter(), package));
  }

  [Fact]
  public void Exporter_PercorreTodasAsFatiasEPaginas()
  {
    var source = new FakeSource(costCenters: 120, rowsPerSlice: 250);
    var exporter = new ReferenceBaseExporter(source);

    var result = exporter.Export(
      new ReferenceBaseExportRequest(source.TemplateId, ReferenceBaseExportType.SalaryMass, null, null, null),
      new DateTime(2026, 9, 29, 17, 35, 49, DateTimeKind.Utc));

    Assert.Equal([50, 50, 20], result.Slices.Select(s => s.CostCenters));
    Assert.Equal(750, result.ExpectedRows);
    Assert.Equal(750, result.DataRows);
    Assert.Equal(751, result.Lines.Count);
    Assert.Equal("Global_Orçamento 2027 V.0_MassaSalarial_29092026_173549.csv", result.FileName);
  }

  [Fact]
  public void Exporter_PacoteSemPacoteAtivoFalha()
  {
    var source = new FakeSource(costCenters: 10, rowsPerSlice: 1);
    var exporter = new ReferenceBaseExporter(source);

    var ex = Assert.Throws<InvalidOperationException>(() => exporter.Export(
      new ReferenceBaseExportRequest(source.TemplateId, ReferenceBaseExportType.Package, "Inexistente", null, null),
      DateTime.UtcNow));
    Assert.Contains("Inexistente", ex.Message);
  }

  [Theory]
  [InlineData("mongodb+srv://ricardo@host/admin?retryWrites=true&3t.uriVersion=3&authSource=admin", "p@ss",
    "mongodb+srv://ricardo:p%40ss@host/admin?retryWrites=true&authSource=admin")]
  [InlineData("mongodb://u:x@host/?3t.connection.name=a", "ignorada", "mongodb://u:x@host/")]
  public void Normalize_RemoveParametros3tEInsereSenha(string raw, string password, string expected)
    => Assert.Equal(expected, ProductMongoConnection.Normalize(raw, password));

  [Fact]
  public void TryParseId_AceitaBase64DoBinarioLegado()
  {
    var id = Guid.NewGuid();
    Assert.True(ReferenceBaseExportTool.TryParseId(Convert.ToBase64String(id.ToByteArray()), out var parsed));
    Assert.Equal(id, parsed);
    Assert.False(ReferenceBaseExportTool.TryParseId("nao-e-id", out _));
  }

  private static PermissionScope FullAccess()
    => new()
    {
      Name = "Global",
      CompanyGroups = new DataAccessScope { AllowAll = true },
      Employers = new DataAccessScope { AllowAll = true },
      Establishments = new DataAccessScope { AllowAll = true },
      Departments = new DataAccessScope { AllowAll = true },
      CostCenterGroups = new DataAccessScope { AllowAll = true },
      CostCenters = new DataAccessScope { AllowAll = true },
      AccountingItems = new DataAccessScope { AllowAll = true },
      ValueClass = new DataAccessScope { AllowAll = true },
    };

  private sealed class FakeSource(int costCenters, int rowsPerSlice) : IReferenceBaseExportSource
  {
    private readonly Guid _cycleId = Guid.NewGuid();
    private readonly Guid _permissionId = Guid.NewGuid();
    private readonly Guid _referenceBaseId = Guid.NewGuid();
    private readonly List<Guid> _costCenters = Enumerable.Range(0, costCenters).Select(_ => Guid.NewGuid()).ToList();

    public Guid TemplateId { get; } = Guid.NewGuid();

    public ExportQueueTemplate? GetExportQueue(Guid id)
      => id == TemplateId
        ? new ExportQueueTemplate(id, _cycleId, _permissionId, _referenceBaseId, "j", "Orçamento 2027 V.0",
          new ExportFilter { StartDate = new ExportYearMonth(2026, 8), EndDate = new ExportYearMonth(2026, 8), CompanyGroupId = Guid.NewGuid() })
        : null;

    public BudgetCycleInfo? GetBudgetCycle(Guid id) => new(id, 5, new DateTime(2026, 1, 1), new DateTime(2026, 12, 1));

    public IReadOnlyList<Guid> GetDashboardBudgetCycleIds(BudgetCycleInfo cycle) => [cycle.Id];

    public PermissionScope? GetPermission(Guid id) => FullAccess();

    public CompanyGroupInfo? GetCompanyGroup(Guid id) => new(id, [Guid.NewGuid()], [Guid.NewGuid()]);

    public IReadOnlyList<PackageInfo> FindActivePackages(Guid budgetCycleId, string name) => [];

    public string? GetReferenceBaseName(Guid id) => "Orçamento 2027 V.0";

    public IReadOnlyList<Guid> GetCostCenterIds(AllocationQuery query, int pageIndex, int pageSize)
      => _costCenters.Skip(pageSize * (pageIndex - 1)).Take(pageSize).ToList();

    public long CountRows(AllocationQuery query) => rowsPerSlice;

    public IReadOnlyList<ReferenceBaseExportRow> GetPage(AllocationQuery query, int pageIndex, int pageSize)
      => Enumerable.Range(0, Math.Max(0, Math.Min(pageSize, rowsPerSlice - (pageSize * (pageIndex - 1)))))
        .Select(_ => new ReferenceBaseExportRow { Type = 1, Situation = 1, Values = [new ExportMonthValue(2026, 8, 1m)] })
        .ToList();
  }
}
