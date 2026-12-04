using System.Reflection;
using System.Text.RegularExpressions;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests;

/// <summary>
/// Os MODELOS do bootstrap vivem em <c>Migrations/Seed/</c>: <c>AGENTS.template.md</c>, generico,
/// e <c>PROJECT.template.md</c>, com o catalogo do projeto. Versionados em git e embutidos na
/// migration como carga do banco. O <c>AGENTS.md</c> da raiz e o <c>.ai/&lt;slug&gt;/PROJECT.md</c>
/// sao projecao (gravada pela Sincronizacao do Ambiente) e nao estao no git. Garantias: cabecalho
/// de versao, autor e data; AGENTS.md sem nada de projeto; secao 0 com os passos de inicio
/// (harness, token, versao dos arquivos) e sem pergunta de projeto ou modo; marcadores do
/// catalogo no PROJECT.md; texto sem historico nem ISSUE; wrappers so apontam.
/// </summary>
public class BootstrapTemplateTests
{
  /// <summary>Marcadores que trazem o projeto para o texto: o lugar deles e o PROJECT.md.</summary>
  private static readonly string[] ProjectPlaceholders =
    ["{{PROJECT_SLUG}}", "{{PROJECT}}", "{{WORKFLOWS}}", "{{AGENTS}}", "{{MCP_SERVERS}}"];

  private static readonly string[] CatalogPlaceholders =
    ["{{PROJECT}}", "{{WORKFLOWS}}", "{{AGENTS}}", "{{MCP_SERVERS}}", "{{VERSION}}"];

  /// <summary>
  /// O AGENTS.md da raiz e um so para todos os projetos do hub: com marcador de projeto, ele seria
  /// a cara do ultimo projeto sincronizado e estaria errado para todos os outros.
  /// </summary>
  [Fact]
  public void ModeloDoAgentsMd_EGenerico_SemMarcadorDeProjeto()
  {
    var template = Template();

    Assert.Contains("{{VERSION}}", template);
    foreach (var placeholder in ProjectPlaceholders)
      Assert.DoesNotContain(placeholder, template);
    Assert.DoesNotContain("PeopleBudget", template.Replace("PeopleBudget.Orchestrator", string.Empty));
    Assert.Contains(".ai/<projeto>/PROJECT.md", template);
  }

  [Fact]
  public void ModeloDoProjectMd_TemOsMarcadoresDoCatalogo()
  {
    var template = ProjectTemplate();

    foreach (var placeholder in CatalogPlaceholders)
      Assert.Contains(placeholder, template);
  }

  [Theory]
  [InlineData(TemplatePath)]
  [InlineData(ProjectTemplatePath)]
  public void Cabecalho_TrazVersaoAutorEData_NasPrimeirasLinhas(string path)
  {
    var head = string.Join("\n", File.ReadAllText(PathOf(path)).Split('\n').Take(8));

    Assert.Contains("**Versao:** {{VERSION}}", head);
    Assert.Contains("**Autor:** {{AUTHOR}}", head);
    Assert.Contains("**Data:** {{DATE}}", head);
  }

  /// <summary>Markdown em ASCII: o modelo passa pelo mesmo guardrail que qualquer outro .md.</summary>
  [Theory]
  [InlineData(TemplatePath)]
  [InlineData(ProjectTemplatePath)]
  public void Modelo_EstaEmAscii(string path)
  {
    var diacriticos = Regex.Matches(File.ReadAllText(PathOf(path)), @"[À-ɏḀ-ỿ]");

    Assert.True(diacriticos.Count == 0,
      "diacriticos no modelo: " + string.Join(" ", diacriticos.Select(m => m.Value).Distinct().Take(10)));
  }

  /// <summary>Os arquivos sao lidos em toda sessao: historico e referencia a ISSUE so gastam tokens.</summary>
  [Theory]
  [InlineData(TemplatePath)]
  [InlineData(ProjectTemplatePath)]
  public void Modelo_NaoCitaIssuesNemHistorico(string path)
  {
    var template = File.ReadAllText(PathOf(path));

    Assert.DoesNotMatch(new Regex(@"\bRIC-\d+\b"), template);
    Assert.DoesNotContain("_shared/skills", template);
    Assert.DoesNotContain("Ate a RIC", template);
  }

  [Fact]
  public void SecaoZero_TemOsPassosDeInicio_ENaoPerguntaProjetoNemModo()
  {
    var section = SectionZero();

    Assert.Contains("CONTEXTO DA SESSAO", section);
    Assert.Contains("contexto indisponivel", section);
    Assert.Contains("Token do harness", section);
    Assert.Contains("start-workflow-ai.exe", section);
    Assert.Contains("ma-hooks.dll session_context", section);
    Assert.Contains("Sincronizacao do Ambiente", section);
    Assert.Contains("AskUserQuestion", section);
    Assert.DoesNotMatch(new Regex(@"^\s*\[ \]", RegexOptions.Multiline), section);
    Assert.DoesNotContain("| Workflow | Projeto de produto |", Template());
  }

  /// <summary>
  /// A pergunta do harness e o passo 0 e vem antes do token: com "Nao" nao ha token, ISSUE nem
  /// workflow a pedir. Os comandos levam o id da sessao porque e por ele que os hooks leem a
  /// resposta, nas quatro CLIs.
  /// </summary>
  [Fact]
  public void SecaoZero_PerguntaOHarnessAntesDeTudo()
  {
    var section = SectionZero();

    var question = section.IndexOf("Deseja utilizar o harness?", StringComparison.Ordinal);
    Assert.True(question >= 0, "A secao 0 perdeu a pergunta do harness.");
    Assert.True(question < section.IndexOf("**Token do harness.**", StringComparison.Ordinal),
      "A pergunta do harness precisa vir antes do passo do token.");
    Assert.Contains("ma-hooks.dll harness on --session", section);
    Assert.Contains("ma-hooks.dll harness off --session", section);
    Assert.Contains("PRIMEIRA PERGUNTA DA SESSAO", section);
    Assert.Contains("HARNESS DESLIGADO NESTA SESSAO", section);
  }

  /// <summary>
  /// O "Sim" sobe o ambiente ANTES do <c>harness on</c>: o <c>on</c> le o contexto da API, e
  /// invertidos ele leria a API antiga, ou nenhuma. Sem o executavel, publica e depois roda.
  /// </summary>
  [Fact]
  public void SecaoZero_SimSobeOAmbienteAntesDoHarnessOn()
  {
    var section = SectionZero();

    var start = section.IndexOf("start-workflow-ai/bin/publish/start-workflow-ai.exe", StringComparison.Ordinal);
    var on = section.IndexOf("ma-hooks.dll harness on --session", StringComparison.Ordinal);

    Assert.True(start >= 0, "O Sim perdeu o start-workflow-ai.exe.");
    Assert.True(start < on, "O start-workflow-ai.exe precisa vir antes do harness on.");
    Assert.Contains("dotnet publish src/scripts-utils/start-workflow-ai -c Release", section);
  }

  [Theory]
  [InlineData("CLAUDE.md")]
  [InlineData("GEMINI.md")]
  public void Wrapper_ApontaParaOAgentsMdSemNomearProduto(string file)
  {
    var text = File.ReadAllText(PathOf(file));

    Assert.Contains("AGENTS.md", text);
    Assert.Contains("secao 0", text);
    Assert.DoesNotContain("AppMeuRH", text);
    Assert.DoesNotMatch(new Regex(@"\bRIC-\d+\b"), text);
  }

  [Fact]
  public void CopilotInstructions_ApontamParaOAgentsMdDoCentralizador()
  {
    var path = PathOf("src/backend/PeopleBudget.Orchestrator.Migrations/Seed/HarnessProfile/default.json");
    using var catalog = System.Text.Json.JsonDocument.Parse(File.ReadAllText(path));
    var text = catalog.RootElement.GetProperty("files").GetProperty(".github/copilot-instructions.md").GetString();
    Assert.Contains("AGENTS.md", text);
    Assert.Contains("~/.peoplebudget/harness/profile.json", text);
  }

  [Fact]
  public void ArquivosDeBootstrapExistem()
  {
    foreach (var file in new[] { TemplatePath, ProjectTemplatePath, "CLAUDE.md", "GEMINI.md" })
      Assert.True(File.Exists(PathOf(file)), $"{file} nao existe");
  }

  private const string TemplatePath = "src/backend/PeopleBudget.Orchestrator.Migrations/Seed/AGENTS.template.md";
  private const string ProjectTemplatePath = "src/backend/PeopleBudget.Orchestrator.Migrations/Seed/PROJECT.template.md";

  private static string Template() => File.ReadAllText(PathOf(TemplatePath));

  private static string ProjectTemplate() => File.ReadAllText(PathOf(ProjectTemplatePath));

  private static string SectionZero()
  {
    var template = Template();
    var start = template.IndexOf("## 0. ", StringComparison.Ordinal);
    var end = template.IndexOf("## 1. ", StringComparison.Ordinal);

    Assert.True(start >= 0 && end > start, "O modelo do AGENTS.md perdeu a secao 0 ou a secao 1.");
    return template[start..end];
  }

  private static string PathOf(string relative)
    => Path.Combine(RepositoryRoot(), relative.Replace('/', Path.DirectorySeparatorChar));

  private static string RepositoryRoot()
  {
    var directory = new DirectoryInfo(
      Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)!);

    while (directory is not null)
    {
      if (File.Exists(Path.Combine(directory.FullName, "CLAUDE.md"))
        && Directory.Exists(Path.Combine(directory.FullName, ".ai")))
        return directory.FullName;

      directory = directory.Parent;
    }

    throw new InvalidOperationException("Raiz do repositorio nao encontrada.");
  }
}
