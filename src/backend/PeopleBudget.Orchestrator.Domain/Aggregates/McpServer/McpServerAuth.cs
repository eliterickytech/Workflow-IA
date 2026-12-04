using System.Text;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.McpServer;

/// <summary>Se o servidor MCP precisa de credencial do usuario.</summary>
public enum EMcpAuthMode
{
  /// <summary>Sem credencial (servidor publico ou que usa a do proprio orquestrador).</summary>
  None = 0,
  /// <summary>Token de cada usuario, cadastrado em Configuracao pessoal > MCPs.</summary>
  UserToken = 1,
}

/// <summary>Formato em que o token chega ao servidor.</summary>
public enum EMcpTokenEncoding
{
  /// <summary>O token como foi cadastrado.</summary>
  Raw = 0,
  /// <summary>Base64 de <c>":" + token</c>, o credencial de Basic auth que o
  /// <c>@azure-devops/mcp</c> espera em <c>PERSONAL_ACCESS_TOKEN</c>.</summary>
  BasicColonBase64 = 1,
}

/// <summary>
/// Como um servidor MCP recebe a credencial do usuario, declarado no catalogo e editado na tela de
/// MCP. A credencial em si nunca fica aqui: fica cifrada no cadastro de cada usuario e e resolvida
/// do banco na hora da chamada. Nada vem de variavel de ambiente da maquina.
///
/// <para>Existe porque a entrega era fixa no codigo e servia a um servidor so: o
/// <c>azure-devops</c> recebia <c>AZURE_DEVOPS_EXT_PAT</c>, que o pacote atual nem le, e subia no
/// login interativo, esperando um navegador que nunca abria. Cada servidor diz o nome da variavel ou
/// do cabecalho e o formato; servidor novo que pede token so precisa ser cadastrado.</para>
/// </summary>
public class McpServerAuth
{
  public EMcpAuthMode Mode { get; private set; }

  /// <summary>Variavel de ambiente que o processo (stdio) le. Ex.: <c>PERSONAL_ACCESS_TOKEN</c>.</summary>
  public string? EnvVar { get; private set; }

  /// <summary>Cabecalho HTTP (servidor remoto). Nulo = <c>Authorization</c>.</summary>
  public string? Header { get; private set; }

  /// <summary>Prefixo do valor no cabecalho. Nulo = <c>Bearer</c>; vazio = so o token.</summary>
  public string? Scheme { get; private set; }

  public EMcpTokenEncoding Encoding { get; private set; }

  /// <summary>Integracao cuja credencial ja cadastrada serve quando o usuario nao cadastrou token
  /// proprio para este MCP (ex.: <c>azure-devops</c> usa o PAT do repositorio). Nulo = sem fallback.</summary>
  public string? FallbackIntegration { get; private set; }

  /// <summary>Onde o usuario gera o token.</summary>
  public string? HelpUrl { get; private set; }

  private McpServerAuth() { }

  public static McpServerAuth None() => new() { Mode = EMcpAuthMode.None };

  public static McpServerAuth UserToken(
    string? envVar = null,
    string? header = null,
    string? scheme = null,
    EMcpTokenEncoding encoding = EMcpTokenEncoding.Raw,
    string? fallbackIntegration = null,
    string? helpUrl = null)
    => new()
    {
      Mode = EMcpAuthMode.UserToken,
      EnvVar = Clean(envVar),
      Header = Clean(header),
      Scheme = scheme?.Trim(),
      Encoding = encoding,
      FallbackIntegration = Clean(fallbackIntegration)?.ToLowerInvariant(),
      HelpUrl = Clean(helpUrl),
    };

  /// <summary>Token no formato que o servidor espera.</summary>
  public string Encode(string token) => Encoding switch
  {
    EMcpTokenEncoding.BasicColonBase64 => Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(":" + token)),
    _ => token,
  };

  /// <summary>Nome do cabecalho HTTP.</summary>
  public string HeaderName => Header ?? "Authorization";

  /// <summary>Valor do cabecalho HTTP com o prefixo declarado.</summary>
  public string HeaderValue(string token)
  {
    var scheme = Scheme ?? "Bearer";
    var encoded = Encode(token);
    return scheme.Length == 0 ? encoded : $"{scheme} {encoded}";
  }

  private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
