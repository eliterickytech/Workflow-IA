using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using PeopleBudget.Orchestrator.Infrastructure.CatalogSync;
using PeopleBudget.Orchestrator.Infrastructure.Cli;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Cli;

/// <summary>
/// MCP da CLI que o orquestrador dispara: o gateway da API, e so ele.
///
/// <para>Os argumentos sao os que cada CLI aceitou em 04/10/2026: <c>claude</c> 2.1,
/// <c>copilot</c> 1.0.91, <c>gemini</c> 0.55 e <c>codex</c> 0.57.</para>
/// </summary>
public class CliMcpGatewayLaunchTests
{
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

  private static CliMcpGatewayLaunch Launch(string? raiz, string? copilotConfig = null)
  {
    var root = Substitute.For<IRepoRootResolver>();
    root.Resolve().Returns(raiz);

    return new CliMcpGatewayLaunch(
      root,
      new ConfigurationBuilder().Build(),
      NullLogger<CliMcpGatewayLaunch>.Instance,
      copilotConfig ?? Path.Combine(Path.GetTempPath(), $"sem-config-{Guid.NewGuid():N}.json"));
  }

  [Fact]
  public void Claude_RecebeOGatewayEConfigEstrita()
  {
    var args = Launch(NovaRaiz()).ArgsFor("claude");

    Assert.Equal("--mcp-config", args[0]);
    Assert.Equal("--strict-mcp-config", args[2]);

    using var config = JsonDocument.Parse(File.ReadAllText(args[1]));
    Assert.Equal("peoplebudget", Assert.Single(config.RootElement.GetProperty("mcpServers").EnumerateObject()).Name);
  }

  /// <summary>O Copilot nao tem modo estrito: os embutidos saem por flag e os servidores
  /// pessoais saem um a um, pelo nome que esta na configuracao de quem roda a API.</summary>
  [Fact]
  public void Copilot_RecebeOGatewayEDesligaEmbutidosEPessoais()
  {
    var pessoal = Path.Combine(Directory.CreateTempSubdirectory().FullName, "mcp-config.json");
    File.WriteAllText(pessoal, """{ "mcpServers": { "meu-jira": {}, "peoplebudget": {}, "outro": {} } }""");

    var args = Launch(NovaRaiz(), pessoal).ArgsFor("copilot").ToList();

    Assert.Equal("--additional-mcp-config", args[0]);
    Assert.StartsWith("@", args[1], StringComparison.Ordinal);
    Assert.Contains("--disable-builtin-mcps", args);

    var desligados = args
      .Select((arg, index) => (arg, index))
      .Where(par => par.arg == "--disable-mcp-server")
      .Select(par => args[par.index + 1])
      .ToArray();
    Assert.Equal(["meu-jira", "outro"], desligados);
  }

  [Fact]
  public void Gemini_RecebeOGatewayPorSettingsDeSistemaEListaDePermitidos()
  {
    var launch = Launch(NovaRaiz());

    Assert.Equal(["--allowed-mcp-server-names", "peoplebudget"], launch.ArgsFor("gemini"));

    var settings = launch.EnvironmentFor("gemini")[CliMcpGatewayLaunch.GeminiSystemSettingsEnvVar];
    using var config = JsonDocument.Parse(File.ReadAllText(settings));
    Assert.Equal("peoplebudget", Assert.Single(config.RootElement.GetProperty("mcpServers").EnumerateObject()).Name);
  }

  /// <summary>No Codex a tabela inteira de servidores e substituida: o que estiver na
  /// configuracao pessoal deixa de valer para a execucao.</summary>
  [Fact]
  public void Codex_SubstituiATabelaDeServidoresPeloGateway()
  {
    var raiz = NovaRaiz();
    var args = Launch(raiz).ArgsFor("codex");

    Assert.Equal("-c", args[0]);
    Assert.StartsWith("mcp_servers={peoplebudget={command=\"dotnet\",args=[", args[1], StringComparison.Ordinal);
    Assert.Contains("\"mcp-proxy\",\"--url\",\"http://localhost:6678/mcp\"", args[1], StringComparison.Ordinal);
    Assert.Contains(raiz.Replace('\\', '/'), args[1], StringComparison.Ordinal);
  }

  /// <summary>
  /// Sem a ponte publicada a CLI sobe sem MCP nenhum - nunca com os servidores pessoais. A
  /// restricao nao depende de o gateway estar disponivel.
  /// </summary>
  [Fact]
  public void SemPontePublicada_ARestricaoContinua()
  {
    var launch = Launch(NovaRaiz(comPonte: false));

    Assert.Equal(["--strict-mcp-config"], launch.ArgsFor("claude"));
    Assert.Equal(["-c", "mcp_servers={}"], launch.ArgsFor("codex"));
    Assert.Equal(["--disable-builtin-mcps"], launch.ArgsFor("copilot"));
    Assert.Equal(["--allowed-mcp-server-names", "peoplebudget"], launch.ArgsFor("gemini"));
    Assert.Empty(launch.EnvironmentFor("gemini"));
  }

  [Theory]
  [InlineData("claude")]
  [InlineData("copilot")]
  [InlineData("gemini")]
  [InlineData("codex")]
  public void NenhumArgumento_CarregaCredencial(string cliTool)
  {
    var launch = Launch(NovaRaiz());
    var tudo = string.Join(" ", launch.ArgsFor(cliTool).Concat(launch.EnvironmentFor(cliTool).Values));

    Assert.DoesNotContain("Bearer", tudo, StringComparison.OrdinalIgnoreCase);
    Assert.DoesNotContain("Authorization", tudo, StringComparison.OrdinalIgnoreCase);
    Assert.DoesNotContain("token", tudo, StringComparison.OrdinalIgnoreCase);
  }

  [Fact]
  public void FerramentaDesconhecida_NaoRecebeArgumento()
    => Assert.Empty(Launch(NovaRaiz()).ArgsFor("desconhecida"));
}
