using System.Text.RegularExpressions;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.KnowledgeBase;

public class TechnicalRefinementTemplateTests
{
  [Fact]
  public void DocumentoUnico_MantemContratoMinimoSemDadosDeProjeto()
  {
    var result = Read("technical-result");
    var markers = Regex.Matches(result, @"<!-- arquivo: (\S+) -->").Select(m => m.Groups[1].Value);
    Assert.Equal(new[] { "tecnico.md" }, markers);
    foreach (var section in new[] { "## Objetivo e escopo", "## Onde alterar", "## Tarefas", "## Testes", "Aceite:", "[PENDENTE:" })
      Assert.Contains(section, result);
    foreach (var specific in new[] { "library", "management", "simulacao", "empresa", "ciclo", "alpha", "progress.md" })
      Assert.DoesNotContain(specific, result + Read("technical-prompt"), StringComparison.OrdinalIgnoreCase);
  }

  [Fact]
  public void InstrucaoGenerica_TemOrcamentoEPermiteRespostaSemReescreverDocumento()
  {
    var prompt = Read("technical-prompt");
    Assert.True((prompt + Read("technical-result")).Length < 2200);
    Assert.Contains("4.000 caracteres", prompt);
    Assert.Contains("vazio se nada mudou", prompt);
    foreach (var tag in new[] { "MENSAGEM", "ARTEFATO", "CERTEZA", "PRONTO" })
      Assert.Contains($"[{tag}]", prompt);
    Assert.DoesNotContain("{{OUTPUT_FORMAT}}", Read("technical-result"));
  }

  private static string Read(string name)
  {
    var root = new DirectoryInfo(AppContext.BaseDirectory);
    while (root is not null && !Directory.Exists(Path.Combine(root.FullName, "src", "backend"))) root = root.Parent;
    Assert.NotNull(root);
    return File.ReadAllText(Path.Combine(root.FullName, "src/backend/PeopleBudget.Orchestrator.Migrations/Seed/template-content", name + ".txt"));
  }
}