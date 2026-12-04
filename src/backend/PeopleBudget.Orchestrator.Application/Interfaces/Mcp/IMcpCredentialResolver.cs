using PeopleBudget.Orchestrator.Domain.Aggregates.McpServer;

namespace PeopleBudget.Orchestrator.Application.Interfaces.Mcp;

/// <summary>Credencial pronta para um servidor MCP.</summary>
/// <param name="Token">Token em claro, so em memoria, no ponto de uso.</param>
/// <param name="Source">De onde veio: <c>mcp</c> (cadastro do MCP) ou <c>integration:&lt;tipo&gt;</c> (fallback).</param>
/// <param name="ExpiresAt">Validade informada pelo usuario, quando houver.</param>
public sealed record McpCredential(string Token, string Source, DateTime? ExpiresAt);

/// <summary>Resultado da resolucao: a credencial, ou o motivo de nao haver uma.</summary>
public sealed record McpCredentialResolution(McpCredential? Credential, string? Problem)
{
  /// <summary>Servidor que nao pede credencial.</summary>
  public static McpCredentialResolution NotRequired { get; } = new(null, null);

  /// <summary>O servidor pede credencial e nao ha uma utilizavel: a chamada nao deve subir o servidor.</summary>
  public bool IsMissing => Credential is null && Problem is not null;
}

/// <summary>
/// Ponto unico que decide qual credencial um servidor MCP recebe. A fonte e sempre o banco: o token
/// que o usuario cadastrou para o MCP em Configuracao pessoal > MCPs ou, sem ele, a credencial da
/// integracao declarada como fallback no catalogo (ex.: o PAT do repositorio para o
/// <c>azure-devops</c>). Variavel de ambiente da maquina nunca entra.
/// </summary>
public interface IMcpCredentialResolver
{
  /// <param name="userId">Dono da credencial.</param>
  /// <param name="server">Servidor chamado.</param>
  /// <param name="projectId">Projeto ativo da chamada; nulo usa o projeto do servidor ou o primeiro vinculo.</param>
  Task<McpCredentialResolution> ResolveAsync(Guid userId, McpServer server, Guid? projectId = null, CancellationToken ct = default);
}
