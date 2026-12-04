namespace PeopleBudget.Orchestrator.Application.DTOs;

/// <summary>Servidor MCP (colecao mcp_servers). NAO carrega credencial: a chave de acesso e
/// do USUARIO e vive em <c>users.projects[].mcpServers[].apiToken</c> (cifrada). O cadastro do
/// servidor descreve COMO alcanca-lo, nunca COM QUAL identidade. Category (RIC-189) viaja como
/// string do enum EMcpServerCategory (Shared | ProjectSpecialist).</summary>
public record McpServerDto(
  string Id,
  string Name,
  string Transport,
  string? ServerUrl,
  string? Command,
  List<string> Args,
  Dictionary<string, string> Environment,
  bool IsActive,
  string Category,
  List<McpServerToolDto> Tools)
{
  /// <summary>Projeto dono (RIC-87). Null = catalogo compartilhado.</summary>
  public Guid? ProjectId { get; init; }

  /// <summary>Escrita permitida ao usuario da sessao (RIC-191, CatalogWritePolicy).
  /// Carimbado pelas queries; o frontend liga/desliga Editar/Salvar por ele.</summary>
  public bool CanEdit { get; init; } = true;

  /// <summary>Requisitos de aplicabilidade (RIC-201): expressoes
  /// <c>namespace:valor</c>. Vazio = servidor universal.</summary>
  public List<string> Requires { get; init; } = new();

  /// <summary>Como o servidor recebe o token do usuario. Null = nao pede token.</summary>
  public McpServerAuthDto? Auth { get; init; }
}

/// <summary>
/// Entrega da credencial do usuario ao servidor MCP. O token nao fica aqui: cada usuario cadastra o
/// seu em Configuracao pessoal &gt; MCPs e ele e lido do banco na hora da chamada.
/// </summary>
/// <param name="Mode"><c>none</c> ou <c>userToken</c>.</param>
/// <param name="EnvVar">Variavel que o processo stdio le (ex.: <c>PERSONAL_ACCESS_TOKEN</c>).</param>
/// <param name="Header">Cabecalho HTTP; nulo = <c>Authorization</c>.</param>
/// <param name="Scheme">Prefixo do cabecalho; nulo = <c>Bearer</c>, vazio = so o token.</param>
/// <param name="Encoding"><c>raw</c> ou <c>basicColonBase64</c>.</param>
/// <param name="FallbackIntegration">Integracao cuja credencial serve sem token proprio (ex.: <c>azure-devops</c>).</param>
/// <param name="HelpUrl">Onde o usuario gera o token.</param>
public record McpServerAuthDto(
  string Mode,
  string? EnvVar = null,
  string? Header = null,
  string? Scheme = null,
  string? Encoding = null,
  string? FallbackIntegration = null,
  string? HelpUrl = null);

public record McpServerToolDto(
  string Id,
  string Name,
  string Description,
  bool IsEnabled);

public record CreateMcpServerRequest(
  string Name,
  string Transport,
  string? ServerUrl = null,
  string? Command = null,
  List<string>? Args = null,
  Dictionary<string, string>? Environment = null,
  string? Category = null)
{
  /// <summary>Requisitos de aplicabilidade (RIC-201). Null preserva os atuais no
  /// update; lista vazia torna o servidor universal.</summary>
  public List<string>? Requires { get; init; }

  /// <summary>Entrega do token do usuario. Null preserva a atual no update; modo <c>none</c> remove.</summary>
  public McpServerAuthDto? Auth { get; init; }
}

public record UpdateMcpServerRequest(
  string Name,
  string Transport,
  string? ServerUrl = null,
  string? Command = null,
  List<string>? Args = null,
  Dictionary<string, string>? Environment = null,
  string? Category = null)
{
  /// <summary>Requisitos de aplicabilidade (RIC-201). Null preserva os atuais no
  /// update; lista vazia torna o servidor universal.</summary>
  public List<string>? Requires { get; init; }

  /// <summary>Entrega do token do usuario. Null preserva a atual no update; modo <c>none</c> remove.</summary>
  public McpServerAuthDto? Auth { get; init; }
}

public record AddMcpToolRequest(
  string Name,
  string? Description = null,
  bool IsEnabled = true);

public record SetMcpToolEnabledRequest(bool IsEnabled);
