using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Interfaces.Auth;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Application.Services.Mcp;
using PeopleBudget.Orchestrator.Infrastructure.CatalogSync;
using PeopleBudget.Orchestrator.Infrastructure.Cli;
using PeopleBudget.Orchestrator.Shared.Auth;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Cli;

/// <summary>
/// A sessao SCRIPT do modo Base de dados.
///
/// <para>A regra que estes testes protegem: tools de banco e trava andam JUNTAS. Dar as tools
/// sem restringir o shell daria ao modelo o contexto para escrever o <c>update</c> e o meio de
/// executa-lo.</para>
///
/// <para>O MCP entra do mesmo jeito que no harness: a config aponta para a ponte
/// <c>ma-hooks mcp-proxy</c> e o token vai no ambiente do processo. O arquivo de config nao
/// carrega credencial.</para>
/// </summary>
public class CliScriptSessionLaunchTests
{
  private const string TokenFalso = "jwt-de-teste";

  /// <summary>Raiz de repositorio temporaria, com ou sem a ponte publicada.</summary>
  /// <param name="comPonte">Cria o arquivo da ponte quando true.</param>
  /// <returns>Caminho da raiz.</returns>
  private static string NovaRaiz(bool comPonte = true)
  {
    var raiz = Directory.CreateTempSubdirectory().FullName;
    if (!comPonte)
      return raiz;

    var ponte = Path.Combine(raiz, HarnessMcpConfigRenderer.ProxyRelativePath);
    Directory.CreateDirectory(Path.GetDirectoryName(ponte)!);
    File.WriteAllText(ponte, string.Empty);
    return raiz;
  }

  /// <summary>Monta o launch com um provedor que emite (ou nao) token para um dono.</summary>
  /// <param name="ownerId">Dono da sessao; null simula contexto sem usuario.</param>
  /// <param name="baseUrl">Base da API, quando o teste quiser fixar.</param>
  /// <param name="repoRoot">Raiz do repositorio; null simula raiz nao resolvida.</param>
  /// <returns>Instancia pronta.</returns>
  private static CliScriptSessionLaunch Build(Guid? ownerId = null, string? baseUrl = null, string? repoRoot = null)
  {
    var currentUser = Substitute.For<ICurrentUserService>();
    currentUser.UserId.Returns(ownerId);
    currentUser.Email.Returns("dono@totvs.com.br");
    currentUser.ActiveProjectId.Returns((Guid?)null);

    var sessionUser = Substitute.For<ICliSessionUserResolver>();
    sessionUser.Resolve().Returns((Guid?)null);

    var tokens = Substitute.For<IJwtTokenService>();
    tokens.GenerateToken(default!, default!, default!, default!, default, default, default)
      .ReturnsForAnyArgs(TokenFalso);

    var root = Substitute.For<IRepoRootResolver>();
    root.Resolve().Returns(repoRoot);

    var services = new ServiceCollection();
    services.AddSingleton(currentUser);
    services.AddSingleton(sessionUser);
    services.AddSingleton(tokens);
    services.AddSingleton(root);

    var configuration = new ConfigurationBuilder()
      .AddInMemoryCollection(baseUrl is null
        ? []
        : new Dictionary<string, string?> { ["Cli:ApiBaseUrl"] = baseUrl })
      .Build();

    return new CliScriptSessionLaunch(
      services.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(),
      configuration);
  }

  private static string ConfigDe(CliScriptSession session)
    => File.ReadAllText(session.Args[session.Args.ToList().IndexOf("--mcp-config") + 1]);

  /// <summary>
  /// Ferramenta que nao sabe restringir NAO recebe as tools. E o ponto do desenho: sem trava,
  /// a sessao roda sem banco - nunca banco sem trava.
  /// </summary>
  [Theory]
  [InlineData("codex")]
  [InlineData("gemini")]
  [InlineData("copilot")]
  [InlineData("desconhecida")]
  public void FerramentaSemTrava_NaoRecebeTools(string cliTool)
  {
    var launch = Build(Guid.NewGuid(), repoRoot: NovaRaiz());

    Assert.Null(launch.LaunchFor(cliTool));
    Assert.False(launch.Supports(cliTool));
  }

  /// <summary>
  /// Sem dono resolvido nao ha para quem emitir token, e a sessao degrada - mesmo criterio de
  /// quando a ferramenta nao restringe.
  /// </summary>
  [Fact]
  public void SemDonoDeSessao_DegradaSemTools()
  {
    var launch = Build(ownerId: null, repoRoot: NovaRaiz());

    Assert.Null(launch.LaunchFor("claude"));
    Assert.False(launch.Supports("claude"));
  }

  /// <summary>
  /// Sem a ponte publicada a config apontaria para um arquivo que nao existe, e a CLI subiria
  /// sem nenhuma tool. A sessao degrada de forma explicita em vez disso.
  /// </summary>
  [Fact]
  public void SemPontePublicada_DegradaSemTools()
  {
    var launch = Build(Guid.NewGuid(), repoRoot: NovaRaiz(comPonte: false));

    Assert.Null(launch.LaunchFor("claude"));
    Assert.False(launch.Supports("claude"));
  }

  [Fact]
  public void SemRaizDoRepositorio_DegradaSemTools()
    => Assert.Null(Build(Guid.NewGuid(), repoRoot: null).LaunchFor("claude"));

  /// <summary>
  /// A config declara a ponte para o gateway, por stdio, e nada mais. E a mesma entrada que o
  /// harness recebe.
  /// </summary>
  [Fact]
  public void ConfigMcp_DeclaraApenasAPonteParaOGateway()
  {
    var raiz = NovaRaiz();
    var json = CliScriptSessionLaunch.BuildMcpConfigJson(raiz, "http://localhost:6678/mcp");

    using var document = JsonDocument.Parse(json);
    var server = Assert.Single(document.RootElement.GetProperty("mcpServers").EnumerateObject());

    Assert.Equal(McpGatewayService.HarnessEntryName, server.Name);
    Assert.Equal("stdio", server.Value.GetProperty("type").GetString());
    Assert.Equal("dotnet", server.Value.GetProperty("command").GetString());

    var args = server.Value.GetProperty("args").EnumerateArray().Select(a => a.GetString()!).ToArray();
    Assert.EndsWith(HarnessMcpConfigRenderer.ProxyRelativePath, args[0], StringComparison.Ordinal);
    Assert.Equal(["mcp-proxy", "--url", "http://localhost:6678/mcp"], args[1..]);
  }

  /// <summary>
  /// O token NAO vai para o arquivo de config. Antes ia no cabecalho <c>Authorization</c>, e
  /// ficava legivel na pasta temporaria para qualquer processo da maquina.
  /// </summary>
  [Fact]
  public void ConfigMcp_NaoCarregaCredencial()
  {
    var session = Build(Guid.NewGuid(), repoRoot: NovaRaiz()).LaunchFor("claude");

    Assert.NotNull(session);
    var json = ConfigDe(session!);

    Assert.DoesNotContain(TokenFalso, json, StringComparison.Ordinal);
    Assert.DoesNotContain("Authorization", json, StringComparison.OrdinalIgnoreCase);
    Assert.DoesNotContain("Bearer", json, StringComparison.OrdinalIgnoreCase);
  }

  /// <summary>
  /// O token vai no AMBIENTE do processo, na mesma variavel que o Portal injeta ao disparar o
  /// harness - e de onde a ponte le.
  /// </summary>
  [Fact]
  public void Token_VaiNoAmbienteDoProcesso()
  {
    var session = Build(Guid.NewGuid(), repoRoot: NovaRaiz()).LaunchFor("claude");

    Assert.NotNull(session);
    Assert.Equal(TokenFalso, session!.Environment[UserSessionFile.TokenKey]);
    Assert.DoesNotContain(session.Args, arg => arg.Contains(TokenFalso, StringComparison.Ordinal));
  }

  /// <summary>
  /// Com dono e ferramenta que restringe, os args carregam a config E a trava - nunca uma sem
  /// a outra. A config e estrita: a sessao nao herda os MCPs do harness do usuario.
  /// </summary>
  [Fact]
  public void Claude_TrazConfigETravaJuntas()
  {
    var session = Build(Guid.NewGuid(), repoRoot: NovaRaiz()).LaunchFor("claude");

    Assert.NotNull(session);
    Assert.Contains("--mcp-config", session!.Args);
    Assert.Contains("--strict-mcp-config", session.Args);
    Assert.Contains("--allowedTools", session.Args);
  }

  /// <summary>
  /// A base da API sai da configuracao. O default de localhost serve o desenvolvimento, mas
  /// no cenario hospedado a API nao esta na maquina do agente.
  /// </summary>
  [Fact]
  public void UrlDoGateway_RespeitaAConfiguracao()
  {
    var session = Build(Guid.NewGuid(), baseUrl: "https://orquestrador.interno/", repoRoot: NovaRaiz())
      .LaunchFor("claude");

    Assert.NotNull(session);
    Assert.Contains("https://orquestrador.interno/mcp", ConfigDe(session!), StringComparison.Ordinal);
  }

  /// <summary>
  /// O filtro de tools permitidas tem que casar com o nome que a CLI enxerga, e ele tem TRES
  /// partes: a entrada da config, o servidor que o gateway usa de prefixo e a tool.
  ///
  /// <para>O filtro ja ficou sem o prefixo do servidor: o nome da entrada batia, a suite ficou
  /// verde, e a CLI negava toda chamada de banco - a conversa seguia com uma resposta pior, sem
  /// erro nenhum. Medido em 04/10/2026 com a CLI real: sem o prefixo a chamada e negada; com
  /// ele, executa.</para>
  /// </summary>
  [Fact]
  public void FiltroDeTools_CasaComONomeQueOGatewayAnuncia()
  {
    var json = CliScriptSessionLaunch.BuildMcpConfigJson(NovaRaiz(), "http://localhost:6678/mcp");
    using var document = JsonDocument.Parse(json);
    var entrada = Assert.Single(document.RootElement.GetProperty("mcpServers").EnumerateObject()).Name;

    var anunciada = $"{CliToolRestrictionArgs.OrchestratorServerName}{McpGatewayService.ToolNameSeparator}product_db_find";
    var comoACliEnxerga = $"mcp__{entrada}__{anunciada}";

    var padrao = CliToolRestrictionArgs.ProductDatabaseToolPattern;

    Assert.EndsWith("*", padrao, StringComparison.Ordinal);
    Assert.StartsWith(padrao[..^1], comoACliEnxerga, StringComparison.Ordinal);
    Assert.Contains(padrao, CliToolRestrictionArgs.For("claude")![1], StringComparison.Ordinal);
  }
}
