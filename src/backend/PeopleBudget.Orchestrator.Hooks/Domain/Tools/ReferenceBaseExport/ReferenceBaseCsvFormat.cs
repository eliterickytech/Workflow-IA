using System.Globalization;
using System.Text;

namespace PeopleBudget.Orchestrator.Hooks.Domain.Tools.ReferenceBaseExport;

/// <summary>
/// Layout do CSV da exportacao da Base de Referencia, identico ao que o worker-product grava:
/// separador <c>;</c> sem aspas nem escape, nulo como vazio, numeros <c>N2</c> pt-BR, datas no
/// formato pt-BR padrao do <c>DateTime.ToString()</c> sobre o valor UTC do banco, meses
/// <c>MM/yyyy</c> e coluna final "Total do periodo - BR".
/// O processo das tools roda com globalizacao invariante, entao o formato pt-BR e montado aqui
/// em vez de vir de <c>CultureInfo("pt-BR")</c>.
/// </summary>
public static class ReferenceBaseCsvFormat
{
  public const string Separator = ";";
  public const string LineEnding = "\r\n";
  public const string SalaryMassDescription = "Massa salarial";
  public const string VacancyLabel = "Vaga";
  public const int JobAllocationType = 2;

  private static readonly string[] SalaryMassBaseColumns =
  [
    "Nº da posição",
    "Matrícula",
    "Nome",
    "Nível de carreira",
    "Função",
    "Situação",
    "Início",
    "Fim",
    "Empresa",
    "Nº Inscrição do estabelecimento",
    "Estabelecimento",
    "Área",
    "Código centro de custo",
    "Descrição do centro de custo",
    "Código do item",
    "Descrição do Item",
    "Código da classe",
    "Descrição da Classe",
    "Descrição",
  ];

  private static readonly string[] PackageBaseColumns =
  [
    "Nº da posição",
    "Matrícula",
    "Nome",
    "Nível de carreira",
    "Função",
    "Situação",
    "Início",
    "Fim",
    "Empresa",
    "Nº Inscrição do estabelecimento",
    "Estabelecimento",
    "Área",
    "Código do centro de custo",
    "Descrição do centro de custo",
    "Código do item",
    "Descrição do Item",
    "Código da classe",
    "Descrição da Classe",
    "Código da conta contábil",
    "Conta contábil",
  ];

  private static readonly Dictionary<int, string> SituationLabels = new()
  {
    [1] = "Admitido",
    [2] = "Demitido",
    [3] = "Transferido",
    [4] = "Ausência",
  };

  /// <summary>Meses de <paramref name="start"/> a <paramref name="end"/>, inclusive.</summary>
  public static IReadOnlyList<ExportYearMonth> MonthRange(ExportYearMonth start, ExportYearMonth end)
  {
    var count = ((end.Year - start.Year) * 12) + end.Month - start.Month + 1;
    var months = new List<ExportYearMonth>(Math.Max(count, 0));
    var cursor = new DateTime(start.Year, start.Month, 1, 0, 0, 0, DateTimeKind.Unspecified);
    for (var i = 0; i < count; i++)
    {
      var month = cursor.AddMonths(i);
      months.Add(new ExportYearMonth(month.Year, month.Month));
    }
    return months;
  }

  /// <summary>Linha de cabecalho do CSV.</summary>
  public static IReadOnlyList<string> Header(ReferenceBaseExportType exportType, IReadOnlyList<ExportYearMonth> months)
  {
    var columns = new List<string>(exportType == ReferenceBaseExportType.SalaryMass ? SalaryMassBaseColumns : PackageBaseColumns);
    columns.AddRange(months.Select(m => $"{m.Month:D2}/{m.Year}"));
    columns.Add("Total do período - BR");
    return columns;
  }

  /// <summary>
  /// Uma linha de dados. Valor mensal = primeiro valor da linha naquele ano/mes (ou zero);
  /// total = soma dos valores mensais ja arredondados para duas casas.
  /// </summary>
  public static IReadOnlyList<string?> Row(ReferenceBaseExportType exportType, ReferenceBaseExportRow row, IReadOnlyList<ExportYearMonth> months)
  {
    var cells = new List<string?>
    {
      row.PositionNumber,
      row.Registration,
      row.Name,
      row.CarrierLevel,
      row.Function,
      SituationLabel(exportType, row),
      FormatDate(row.AdmissionDate),
      FormatDate(row.DismissalDate),
      row.Employer,
      row.EstablishmentIdentification,
      row.Establishment,
      row.Department,
      row.CostCenterCode,
      row.CostCenter,
      row.AccountingItemCode,
      row.AccountingItem,
      row.ValueClassCode,
      row.ValueClass,
    };

    if (exportType == ReferenceBaseExportType.SalaryMass)
    {
      cells.Add(SalaryMassDescription);
    }
    else
    {
      cells.Add(row.LedgerAccountCode);
      cells.Add(row.LedgerAccount);
    }

    var total = 0m;
    foreach (var month in months)
    {
      var match = row.Values.FirstOrDefault(v => v.Year == month.Year && v.Month == month.Month);
      var rounded = RoundCurrency(match?.Value ?? 0m);
      total += rounded;
      cells.Add(FormatCurrency(rounded));
    }
    cells.Add(FormatCurrency(total));
    return cells;
  }

  /// <summary>Texto da situacao: "Vaga" para vaga; senao o rotulo pt-BR da situacao.</summary>
  public static string SituationLabel(ReferenceBaseExportType exportType, ReferenceBaseExportRow row)
  {
    var isVacancy = row.Type == JobAllocationType
      || (exportType == ReferenceBaseExportType.SalaryMass && row.Name == VacancyLabel);
    if (isVacancy)
      return VacancyLabel;
    return SituationLabels.TryGetValue(row.Situation, out var label)
      ? label
      : row.Situation.ToString(CultureInfo.InvariantCulture);
  }

  /// <summary>Numero no formato <c>N2</c> pt-BR: milhar com ponto, decimal com virgula.</summary>
  public static string FormatCurrency(decimal value)
  {
    var invariant = RoundCurrency(value).ToString("N2", CultureInfo.InvariantCulture);
    var builder = new StringBuilder(invariant.Length);
    foreach (var ch in invariant)
    {
      builder.Append(ch switch
      {
        ',' => '.',
        '.' => ',',
        _ => ch,
      });
    }
    return builder.ToString();
  }

  /// <summary>Data no formato pt-BR padrao (<c>dd/MM/yyyy HH:mm:ss</c>); nula vira vazio.</summary>
  public static string FormatDate(DateTime? value)
    => value?.ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture) ?? string.Empty;

  /// <summary>Junta as celulas com o separador, sem aspas nem escape.</summary>
  public static string Line(IEnumerable<string?> cells)
    => string.Join(Separator, cells.Select(c => c ?? string.Empty));

  /// <summary>
  /// Nome do arquivo no padrao do worker:
  /// <c>{permissao}_{base de referencia}_{MassaSalarial|pacote}_{ddMMyyyy}_{HHmmss}.csv</c>.
  /// </summary>
  public static string FileName(string? permissionName, string? referenceBaseName, string kindLabel, DateTime timestamp)
    => $"{permissionName}_{referenceBaseName}_{kindLabel}_{timestamp.ToString("ddMMyyyy", CultureInfo.InvariantCulture)}_{timestamp.ToString("HHmmss", CultureInfo.InvariantCulture)}.csv";

  private static decimal RoundCurrency(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
}
