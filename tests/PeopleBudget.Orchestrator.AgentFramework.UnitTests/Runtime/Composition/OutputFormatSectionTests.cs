using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.TestCommon.Prompts;

namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Runtime.Composition;

/// <summary>
/// OUTPUT FORMAT: os templates de artefato (`templates/agents/result/*.md`)
/// chegam ao modelo como blocos `output-format:{id}`, renderizados junto do TASK
/// e fora de AGENT INSTRUCTIONS. Antes disso nenhuma secao os injetava e o
/// formato so chegava se o proprio modelo fosse ler o arquivo no disco.
/// </summary>
public class OutputFormatSectionTests
{
  private const string BusinessContext = "output-format:product-owner.business-context";
  private const string AcceptanceCriteria = "output-format:product-owner.acceptance-criteria";

  [Fact]
  public void BuildOutputFormatSection_SemBlocos_RetornaVazio()
  {
    var scenario = new PromptGoldenScenario();

    var section = PromptSections.BuildOutputFormatSection(scenario.Agent);

    Assert.Equal(string.Empty, section);
  }

  [Fact]
  public void BuildOutputFormatSection_RotulaCadaTemplatePeloId_NaOrdemDoBloco()
  {
    var scenario = new PromptGoldenScenario();
    scenario.Agent.AddInstruction(AcceptanceCriteria, "# Criterios de Aceite", 20);
    scenario.Agent.AddInstruction(BusinessContext, "# Contexto de Negocio", 10);

    var section = PromptSections.BuildOutputFormatSection(scenario.Agent);

    Assert.Equal(
      Lf("""
      === OUTPUT FORMAT ===
      [product-owner.business-context]
      # Contexto de Negocio

      [product-owner.acceptance-criteria]
      # Criterios de Aceite
      """),
      Lf(section));
  }

  /// <summary>
  /// Normaliza a quebra de linha antes de comparar. O raw string literal herda o
  /// line ending do ARQUIVO em disco, que varia com o autocrlf do checkout,
  /// enquanto a secao e montada com "\n" — sem isso o teste passa ou falha
  /// conforme a maquina, nao conforme o comportamento.
  /// </summary>
  private static string Lf(string value) => value.Replace("\r\n", "\n");

  [Fact]
  public void BuildAgentInstructionsSection_NaoRepeteOsBlocosDeFormato()
  {
    var scenario = new PromptGoldenScenario();
    scenario.Agent.AddInstruction(BusinessContext, "# Contexto de Negocio", 10);

    var instructions = PromptSections.BuildAgentInstructionsSection(scenario.Agent);

    Assert.DoesNotContain("Contexto de Negocio", instructions);
    Assert.DoesNotContain("output-format", instructions);
  }

  [Fact]
  public async Task Compose_ColocaOutputFormatEntreOPrevousStepOutputEOTask()
  {
    var scenario = new PromptGoldenScenario();
    scenario.Agent.AddInstruction(BusinessContext, "# Contexto de Negocio", 10);

    var composed = await MafAgentComposerGoldenTests.ComposeAsync(scenario);
    var joined = string.Join("\n\n", composed.Messages.Select(message => message.Text));

    var previous = joined.IndexOf("=== PREVIOUS STEP OUTPUT ===", StringComparison.Ordinal);
    var outputFormat = joined.IndexOf("=== OUTPUT FORMAT ===", StringComparison.Ordinal);
    var task = joined.IndexOf("=== TASK ===", StringComparison.Ordinal);

    Assert.True(outputFormat > previous, "OUTPUT FORMAT deve vir depois do PREVIOUS STEP OUTPUT.");
    Assert.True(task > outputFormat, "TASK deve ser a ultima secao, logo apos o OUTPUT FORMAT.");
  }

  [Theory]
  [InlineData("Product Owner do projeto {Project}", "Product Owner do projeto ProjA, ProjB")]
  [InlineData("a atividade {Activity}", "a atividade DRH-1000")]
  [InlineData("a issue {Activity} no {tracker}", "a issue DRH-1000 no tracker")]
  public void ResolvePlaceholders_TrocaOsPlaceholdersAutorados(string texto, string esperado)
  {
    var resolvido = PromptSections.ResolvePlaceholders(
      texto, "DRH-1000", new[] { "ProjA", "ProjB" });

    Assert.Equal(esperado, resolvido);
  }

  /// <summary>Os `{...}` dos templates de artefato sao marcadores de
  /// PREENCHIMENTO para o modelo — resolve-los apagaria o formato.</summary>
  [Fact]
  public void ResolvePlaceholders_NaoTocaNosMarcadoresDePreenchimentoDoTemplate()
  {
    var template = "# Contexto de Negocio - {chave-da-issue}\n| Issue | {chave} - {titulo} |";

    var resolvido = PromptSections.ResolvePlaceholders(
      template, "DRH-1000", new[] { "ProjA" });

    Assert.Equal(template, resolvido);
  }

  [Fact]
  public void Compose_NaoDeixaPlaceholderAutoradoVazarParaOModelo()
  {
    var scenario = new PromptGoldenScenario();
    scenario.Agent.AddInstruction("instructions", "Voce e o PO do projeto {Project}, atividade {Activity} no {tracker}.", 5);

    var composed = MafAgentComposerGoldenTests.ComposeAsync(scenario).GetAwaiter().GetResult();

    Assert.DoesNotContain("{Project}", composed.Instructions);
    Assert.DoesNotContain("{Activity}", composed.Instructions);
    Assert.DoesNotContain("{tracker}", composed.Instructions);
    Assert.Contains("Voce e o PO do projeto ProjA, ProjB, atividade DRH-1000 no tracker.", composed.Instructions);
  }

  /// <summary>
  /// O overlay multi-tenant (RIC-97) vale para o formato tambem: um projeto pode
  /// especializar o artefato sem tocar no template compartilhado, e o overlay de
  /// um projeto nunca vaza para a execucao de outro.
  /// </summary>
  [Fact]
  public void BuildOutputFormatSection_AposScopeToProject_MantemOOverlayDoProjetoEDescartaODosOutros()
  {
    var projeto = Guid.NewGuid();
    var outroProjeto = Guid.NewGuid();

    var scenario = new PromptGoldenScenario();
    scenario.Agent.AddInstruction(BusinessContext, "# Template compartilhado", 10);
    scenario.Agent.AddInstruction(BusinessContext, "# Overlay do projeto", 11, projeto);
    scenario.Agent.AddInstruction(BusinessContext, "# Overlay de outro projeto", 12, outroProjeto);

    scenario.Agent.ScopeToProject(projeto);
    var section = PromptSections.BuildOutputFormatSection(scenario.Agent);

    Assert.Contains("# Template compartilhado", section);
    Assert.Contains("# Overlay do projeto", section);
    Assert.DoesNotContain("# Overlay de outro projeto", section);
  }
}
