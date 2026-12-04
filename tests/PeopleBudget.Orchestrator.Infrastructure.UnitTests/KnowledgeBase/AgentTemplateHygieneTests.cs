using System.Text.RegularExpressions;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.KnowledgeBase;

/// <summary>RIC-211: guarda de higiene dos templates de agente. O conteudo daqui
/// e sincronizado para o banco e injetado nos agentes — um metadado de
/// manutencao, um caminho fisico ou um nome de modelo que volte para ca vira
/// token pago em toda execucao e, no caso do modelo, quebra o multi-LLM.
///
/// A pasta guarda FORMA (skeletons e formatos de artefato). Instancia renderizada
/// por agente NAO pertence aqui: isso e dado, vive em `agents.instructions[]`.</summary>
public class AgentTemplateHygieneTests
{
  private static readonly string[] MaintenanceMarkers =
  {
    "ESPELHO de runtime",
    "NAO editar na mao",
    "proximo sync sobrescreve",
  };

  private static readonly Regex PhysicalPath = new(
    @"(?<![\w{])(\.ai/|\.claude/|\.vscode/|src/backend/|src/frontend/|docs/|data/(?!\{slug\}/))",
    RegexOptions.Compiled);

  private static readonly Regex ModelName = new(
    @"\b(gpt-?[0-9]|claude-[0-9]|opus|sonnet|haiku|gemini-[0-9]|model:\s*\S)",
    RegexOptions.IgnoreCase | RegexOptions.Compiled);

  private static string TemplatesRoot()
  {
    var current = new DirectoryInfo(AppContext.BaseDirectory);
    while (current is not null && !Directory.Exists(Path.Combine(current.FullName, ".ai")))
      current = current.Parent;

    return Path.Combine(current?.FullName ?? AppContext.BaseDirectory, ".ai", "_shared", "templates", "agents");
  }

  private static IReadOnlyList<FileInfo> TemplateFiles()
  {
    var root = TemplatesRoot();
    return Directory.Exists(root)
      ? new DirectoryInfo(root).GetFiles("*.md", SearchOption.AllDirectories)
      : Array.Empty<FileInfo>();
  }

  [Fact]
  public void TemplatesFolderIsDiscoverable()
  {
    Assert.NotEmpty(TemplateFiles());
  }

  [Fact]
  public void NoMaintenanceMetadataInTemplates()
  {
    var offenders = TemplateFiles()
      .Where(f => MaintenanceMarkers.Any(m => File.ReadAllText(f.FullName).Contains(m, StringComparison.OrdinalIgnoreCase)))
      .Select(f => f.Name)
      .ToList();

    Assert.True(offenders.Count == 0,
      "Template com metadado de manutencao (vira token pago em toda execucao):\n" + string.Join("\n", offenders));
  }

  [Fact]
  public void NoModelOrProviderBindingInTemplates()
  {
    var offenders = new List<string>();
    foreach (var file in TemplateFiles())
    {
      var match = ModelName.Match(File.ReadAllText(file.FullName));
      if (match.Success)
        offenders.Add($"{file.Name}: '{match.Value}'");
    }

    Assert.True(offenders.Count == 0,
      "Template com binding de LLM no texto (quebra multi-LLM; binding vive nos campos do agente):\n" +
        string.Join("\n", offenders));
  }

  [Fact]
  public void NoPhysicalPathsInTemplates()
  {
    var offenders = new List<string>();
    foreach (var file in TemplateFiles())
    {
      var match = PhysicalPath.Match(File.ReadAllText(file.FullName));
      if (match.Success)
        offenders.Add($"{file.Name}: '{match.Value}'");
    }

    Assert.True(offenders.Count == 0,
      "Template com caminho fisico (incoerente com o modelo dinamico):\n" + string.Join("\n", offenders));
  }

  /// <summary>A pasta guarda FORMA. Instancia renderizada por agente e dado e
  /// pertence a `agents.instructions[]` — foi o que a RIC-211 removeu.</summary>
  [Fact]
  public void PromptAndGuardrailsFoldersHoldOnlySkeletons()
  {
    var root = TemplatesRoot();

    foreach (var folder in new[] { "prompt", "guardrails" })
    {
      var dir = Path.Combine(root, folder);
      if (!Directory.Exists(dir))
        continue;

      var notSkeleton = new DirectoryInfo(dir).GetFiles("*.md")
        .Where(f => !f.Name.StartsWith('_'))
        .Select(f => $"{folder}/{f.Name}")
        .ToList();

      Assert.True(notSkeleton.Count == 0,
        "Instancia renderizada em pasta de forma (deveria viver em agents.instructions[]):\n" +
          string.Join("\n", notSkeleton));
    }
  }
}
