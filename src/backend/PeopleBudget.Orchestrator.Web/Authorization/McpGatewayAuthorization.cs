using Microsoft.AspNetCore.Authorization;

namespace PeopleBudget.Orchestrator.Web.Authorization;

/// <summary>
/// Politica do gateway MCP (<c>/mcp</c>): exige o JWT do login, do mesmo jeito que o resto da
/// API o recebe, MESMO com o bypass de desenvolvimento ligado (RIC-275, item 5.3).
///
/// <para>O <c>RequireAuthorization()</c> sem esquema usava o esquema padrao, e com
/// <c>DevAuth:Enabled</c> o padrao e o bypass: toda chamada entrava como administrador global,
/// sem token. "MCP so pela nossa API" virava "pela nossa API, que nao pede credencial" - e o
/// gateway executa ferramentas de terceiros com a credencial de quem chama. Fixar o esquema
/// JwtBearer fecha o gateway sem mexer no bypass das telas do Portal.</para>
///
/// <para>Quem chama: a CLI disparada pelo orquestrador recebe o token no <c>--mcp-config</c>
/// temporario (<c>CliScriptSessionLaunch</c>); o harness aberto a mao passa pelo
/// <c>ma-hooks mcp-proxy</c>, que le o token da sessao do usuario logado no Portal.</para>
/// </summary>
public static class McpGatewayAuthorization
{
  /// <summary>Nome da politica aplicada ao endpoint do gateway.</summary>
  public const string PolicyName = "McpGateway";

  /// <summary>Nome do esquema JwtBearer (<c>JwtBearerDefaults.AuthenticationScheme</c>). Literal porque
  /// este projeto nao referencia o pacote do JwtBearer; o teste de integracao garante que casa.</summary>
  public const string JwtScheme = "Bearer";

  /// <summary>Registra a politica: esquema JwtBearer fixo e usuario autenticado.</summary>
  /// <param name="options">Opcoes de autorizacao do host.</param>
  public static void AddPolicy(AuthorizationOptions options)
    => options.AddPolicy(PolicyName, policy => policy
      .AddAuthenticationSchemes(JwtScheme)
      .RequireAuthenticatedUser());
}
