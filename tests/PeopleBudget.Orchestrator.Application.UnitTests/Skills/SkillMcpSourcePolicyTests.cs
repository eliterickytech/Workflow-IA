using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Exceptions;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Skills;

/// <summary>
/// Skill nao pode resolver servidor MCP pelo arquivo de configuracao da IDE.
///
/// <para>Tres skills faziam isso — <c>code-review-quality-gate</c>,
/// <c>devops-azure-gitflow</c> e <c>jira-connector</c> — e as tres estavam quebradas do mesmo
/// jeito: o <c>.vscode/mcp.json</c> do repositorio declara apenas <c>drawio</c>,
/// <c>markitdown</c> e <c>microsoft-learn</c>, enquanto elas procuravam <c>sonarqube</c>,
/// <c>azure-devops</c> e <c>jira</c>. A instrucao parecia correta na leitura e nunca resolveu
/// nada.</para>
///
/// <para>Corrigir o texto das tres nao impede a quarta. Por isso a regra vive no caminho de
/// gravacao (Create e Update), que e a porta unica: a familia de skills e DbToFile, entao
/// editar o arquivo em disco ja e barrado por outro guard.</para>
/// </summary>
public class SkillMcpSourcePolicyTests
{
  [Theory]
  [InlineData("Ler `.vscode/mcp.json` no repositorio orquestrador.")]
  [InlineData("Conectar via MCP no Azure DevOps usando .vscode/mcp.json")]
  [InlineData(@"abrir .vscode\mcp.json e pegar o token")]
  [InlineData("VER .VSCODE/MCP.JSON")]
  public void RecusaSkillQueApontaParaOArquivoDaIde(string conteudo)
  {
    var erro = Assert.Throws<DomainException>(
      () => SkillMcpSourcePolicy.EnsureResolvesMcpFromCatalog(conteudo));

    Assert.Contains("catalogo do orquestrador", erro.Message);
    Assert.Contains("/api/mcp/servers", erro.Message);
  }

  [Theory]
  [InlineData("Resolver o MCP `sonarqube` pelo catalogo (`GET /api/mcp/servers`).")]
  [InlineData("O catalogo projeta `.ai/_shared/mcp/azure-devops.mcp.json` em disco.")]
  [InlineData("Ver `linear.mcp.json` e `mongodb.mcp.json` no catalogo compartilhado.")]
  [InlineData("")]
  [InlineData(null)]
  public void AceitaSkillQueUsaOCatalogo(string? conteudo)
  {
    var excecao = Record.Exception(
      () => SkillMcpSourcePolicy.EnsureResolvesMcpFromCatalog(conteudo));

    Assert.Null(excecao);
  }

  /// <summary>
  /// Os arquivos <c>&lt;nome&gt;.mcp.json</c> de <c>.ai/_shared/mcp/</c> SAO o catalogo
  /// projetado em disco. Uma regra que casasse "mcp.json" solto bloquearia a documentacao do
  /// proprio catalogo — o alvo e so o arquivo local da IDE.
  /// </summary>
  [Fact]
  public void NaoConfundeOCatalogoEmDiscoComOArquivoDaIde()
  {
    const string conteudo =
      "Servidores em `.ai/_shared/mcp/`: `figma.mcp.json`, `playwright.mcp.json`. "
      + "Resolver sempre por `GET /api/mcp/servers`.";

    Assert.Null(Record.Exception(
      () => SkillMcpSourcePolicy.EnsureResolvesMcpFromCatalog(conteudo)));
  }
}
