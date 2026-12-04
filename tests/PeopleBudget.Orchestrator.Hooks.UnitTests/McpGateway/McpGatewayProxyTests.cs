using PeopleBudget.Orchestrator.Hooks.Infrastructure.McpGateway;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.McpGateway;

/// <summary>
/// Endereco do gateway que a ponte <c>ma-hooks mcp-proxy</c> usa.
///
/// <para>A entrada versionada (a do Gemini) nao carrega <c>--url</c>. Sem um ultimo passo que
/// siga a base da API dos hooks, ela apontaria para a maquina local em qualquer ambiente.</para>
/// </summary>
public class McpGatewayProxyTests
{
  private const string UrlVariable = "PEOPLEBUDGET_MCP_URL";

  [Fact]
  public void UrlExplicita_VenceTudo()
  {
    var url = McpGatewayProxy.ResolveUrl(
      ["--url", "https://orquestrador.interno/mcp"],
      () => "http://localhost:6678");

    Assert.Equal("https://orquestrador.interno/mcp", url);
  }

  [Fact]
  public void SemUrl_SegueABaseDaApiDosHooks()
  {
    var anterior = Environment.GetEnvironmentVariable(UrlVariable);
    Environment.SetEnvironmentVariable(UrlVariable, null);

    try
    {
      var url = McpGatewayProxy.ResolveUrl([], () => "https://orquestrador-hml.interno/");

      Assert.Equal("https://orquestrador-hml.interno/mcp", url);
    }
    finally
    {
      Environment.SetEnvironmentVariable(UrlVariable, anterior);
    }
  }

  [Fact]
  public void VariavelDeAmbiente_VenceABaseDaApi()
  {
    var anterior = Environment.GetEnvironmentVariable(UrlVariable);
    Environment.SetEnvironmentVariable(UrlVariable, "https://outro.interno/mcp");

    try
    {
      var url = McpGatewayProxy.ResolveUrl([], () => "http://localhost:6678");

      Assert.Equal("https://outro.interno/mcp", url);
    }
    finally
    {
      Environment.SetEnvironmentVariable(UrlVariable, anterior);
    }
  }
}
