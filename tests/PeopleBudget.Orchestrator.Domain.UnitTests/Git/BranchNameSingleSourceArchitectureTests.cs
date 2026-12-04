using System.Text.RegularExpressions;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Git;

/// <summary>
/// CT20 — trava de arquitetura do ponto unico do nome da branch (RIC-227, Frente 10).
///
/// A regra ja se espalhou por quatro lugares uma vez, e o custo apareceu tarde: o orquestrador
/// gerava <c>operacoes/DRHOPERACAO-617</c>, a skill no banco descrevia <c>{ISSUE}-dev</c> e o
/// guardrail recusava os dois. Este teste existe para que a quinta copia nao nasca em
/// silencio: quem precisar da regra chama <c>WorkingBranchName</c>.
/// </summary>
public class BranchNameSingleSourceArchitectureTests
{
  private static readonly string[] ProductionProjects =
  [
    "PeopleBudget.Orchestrator.Domain",
    "PeopleBudget.Orchestrator.Application",
    "PeopleBudget.Orchestrator.Infrastructure",
    "PeopleBudget.Orchestrator.AgentFramework",
    "PeopleBudget.Orchestrator.API",
    "PeopleBudget.Orchestrator.Hooks",
  ];

  /// <summary>Arquivos que legitimamente contem a regra: a propria fonte unica e o agregado
  /// que expoe <c>Issue</c> (o Domain nao pode depender de Contracts sem inverter a Clean
  /// Architecture — a concordancia entre os dois e coberta por teste de contrato).</summary>
  private static readonly string[] AllowedFiles =
  [
    "WorkingBranchName.cs",
    "WorkflowExecution.cs",
  ];

  [Fact]
  public void IssueExtraction_LivesInASinglePlace()
  {
    var offenders = ScanProduction(new Regex(@"Split\(""\s-\s""", RegexOptions.Compiled));

    Assert.True(
      offenders.Count == 0,
      "Extracao de chave da ISSUE fora do ponto unico em: " + string.Join(", ", offenders)
      + ". Use WorkingBranchName.IssueKeyOf.");
  }

  /// <summary>Nenhum lugar pode voltar a compor branch com prefixo de area/squad.</summary>
  [Fact]
  public void NoCodeComposesBranchWithAreaPrefix()
  {
    var offenders = ScanProduction(new Regex(@"\{sanitizedArea\}|""orchestrator/""", RegexOptions.Compiled));

    Assert.True(
      offenders.Count == 0,
      "Prefixo de area no nome da branch em: " + string.Join(", ", offenders)
      + ". A convencao e apenas {ISSUE}.");
  }

  private static List<string> ScanProduction(Regex pattern)
  {
    var root = LocateBackendRoot();
    var offenders = new List<string>();

    foreach (var project in ProductionProjects)
    {
      var projectPath = Path.Combine(root, project);
      if (!Directory.Exists(projectPath))
        continue;

      foreach (var file in Directory.EnumerateFiles(projectPath, "*.cs", SearchOption.AllDirectories))
      {
        if (file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
            || file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
          continue;

        var name = Path.GetFileName(file);
        if (AllowedFiles.Contains(name))
          continue;

        if (pattern.IsMatch(File.ReadAllText(file)))
          offenders.Add(Path.GetRelativePath(root, file));
      }
    }

    return offenders;
  }

  /// <summary>Sobe a partir do binario de teste ate achar <c>src/backend</c>. Evita depender
  /// do diretorio de trabalho, que muda entre IDE e linha de comando.</summary>
  private static string LocateBackendRoot()
  {
    var current = new DirectoryInfo(AppContext.BaseDirectory);

    while (current is not null)
    {
      var candidate = Path.Combine(current.FullName, "src", "backend");
      if (Directory.Exists(candidate))
        return candidate;

      current = current.Parent;
    }

    throw new DirectoryNotFoundException(
      "Nao encontrei src/backend a partir de " + AppContext.BaseDirectory);
  }
}
