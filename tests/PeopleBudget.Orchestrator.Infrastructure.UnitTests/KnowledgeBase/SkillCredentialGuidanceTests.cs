using System.Text.Json;
using System.Text.RegularExpressions;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.KnowledgeBase;

/// <summary>Guarda de CONTEUDO da knowledge base. As skills vivem no banco e sao injetadas nos
/// agentes, entao um texto que mande o usuario configurar variavel de ambiente para credencial
/// de tracker volta como recusa da LLM em producao — regressao que nenhum teste de codigo pegaria.
///
/// <para>A fonte versionada das skills e a carga inicial das migrations (<c>Seed/skills.json</c>
/// e os anexos em <c>Seed/skill-attachments</c>); em disco, <c>.ai/&lt;slug&gt;/skills</c> e
/// projecao do banco e so existe depois da Sincronizacao do Ambiente, por isso entra como fonte
/// adicional quando presente, nunca como unica.</para>
///
/// <para>A verificacao distingue INSTRUCAO de PROIBICAO: as proprias skills contem a frase
/// "nunca use SetEnvironmentVariable", que e exatamente o que se quer.</para></summary>
public class SkillCredentialGuidanceTests
{
  private static readonly Regex Negation =
    new(@"\b(nunca|nao|n[aã]o|jamais|descontinuad)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

  private sealed record SkillText(string Source, string[] Lines);

  private static IReadOnlyList<SkillText> SkillTexts()
  {
    var root = RepoRoot();
    var texts = new List<SkillText>();

    var seed = Path.Combine(root, "src", "backend", "PeopleBudget.Orchestrator.Migrations", "Seed", "skills.json");
    if (File.Exists(seed))
    {
      using var document = JsonDocument.Parse(File.ReadAllText(seed));
      foreach (var skill in document.RootElement.EnumerateArray())
      {
        if (!skill.TryGetProperty("content", out var content) || content.ValueKind != JsonValueKind.String)
          continue;

        var name = skill.TryGetProperty("name", out var n) ? n.GetString() : "(sem nome)";
        texts.Add(new SkillText($"skills.json:{name}", content.GetString()!.Split('\n')));
      }
    }

    foreach (var folder in new[]
    {
      Path.Combine(root, "src", "backend", "PeopleBudget.Orchestrator.Migrations", "Seed", "skill-attachments"),
    }.Concat(ProjectedSkillFolders(root)))
    {
      if (!Directory.Exists(folder))
        continue;

      foreach (var file in new DirectoryInfo(folder).GetFiles("*.md", SearchOption.AllDirectories))
        texts.Add(new SkillText(Path.GetRelativePath(root, file.FullName), File.ReadAllLines(file.FullName)));
    }

    return texts;
  }

  private static IEnumerable<string> ProjectedSkillFolders(string root)
  {
    var aiRoot = Path.Combine(root, ".ai");
    return Directory.Exists(aiRoot)
      ? Directory.GetDirectories(aiRoot).Select(area => Path.Combine(area, "skills"))
      : [];
  }

  private static string RepoRoot()
  {
    var current = new DirectoryInfo(AppContext.BaseDirectory);
    while (current is not null && !Directory.Exists(Path.Combine(current.FullName, ".ai")))
      current = current.Parent;

    return current?.FullName ?? AppContext.BaseDirectory;
  }

  [Fact]
  public void NoSkillInstructsManualEnvironmentVariableForCredentials()
  {
    var offenders = new List<string>();

    foreach (var skill in SkillTexts())
    {
      var lines = skill.Lines;
      for (var index = 0; index < lines.Length; index++)
      {
        var line = lines[index];
        if (!line.Contains("SetEnvironmentVariable", StringComparison.OrdinalIgnoreCase))
          continue;

        var context = string.Join(" ", lines.Skip(Math.Max(0, index - 2)).Take(4));
        if (!Negation.IsMatch(context))
          offenders.Add($"{skill.Source}:{index + 1}: {line.Trim()}");
      }
    }

    Assert.True(
      offenders.Count == 0,
      "Skill instruindo configuracao manual de variavel de ambiente para credencial:\n" +
        string.Join("\n", offenders));
  }

  /// <summary>Sem fonte de skills a guarda acima passaria em branco: garante que a carga
  /// inicial continua sendo encontrada.</summary>
  [Fact]
  public void SkillsSeedIsDiscoverable()
  {
    Assert.NotEmpty(SkillTexts());
  }
}
