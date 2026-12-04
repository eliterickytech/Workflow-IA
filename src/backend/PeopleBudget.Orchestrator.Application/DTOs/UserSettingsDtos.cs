namespace PeopleBudget.Orchestrator.Application.DTOs;


/// <summary>Caminho local de um subprojeto. Referencia o subprojeto por id
/// (subProjectId -> projects.subProjects[]._id); o displayName e resolvido no
/// cliente a partir da lista de subprojetos. `subProjectId` pode ser null em
/// itens legados nao-casados na migracao.</summary>
public record SubProjectPathDto(string? SubProjectId, string Path, bool IsActive, bool IsDefaultForAI = false);

/// <summary>Credenciais do tracker expostas ao cliente (sem o PAT em claro).</summary>
public record TrackerSettingsDto(
  string Provider,
  string User,
  string? Host,
  string? Organization,
  string? Project,
  bool PatConfigured,
  string? PatLast4);

/// <summary>Credenciais do repositorio expostas ao cliente (sem o PAT em claro).</summary>
public record RepositorySettingsDto(
  string Provider,
  string User,
  string? Host,
  string? Organization,
  bool PatConfigured,
  string? PatLast4);

/// <summary>Estado de configuracao de um provider LLM para o usuario (sem o token
/// em claro): expoe apenas se esta configurado.</summary>
public record LlmProviderSettingDto(string LlmProviderId, bool Configured, string? PreferredChannel = null);

/// <summary>Credencial MCP do usuario para um servidor (sem o token em claro):
/// configurado + 4 ultimos caracteres para mascaramento (RIC-62/D2).</summary>
public record McpServerSettingDto(string McpServerId, bool Configured, string? TokenLast4, DateTime? ExpiresAt = null);

/// <summary>
/// Linha de Configuracao pessoal &gt; MCPs: um servidor MCP ATIVO no projeto que pede token do
/// usuario, com a situacao da credencial dele. O token nunca sai; so os 4 ultimos caracteres.
/// </summary>
/// <param name="Status"><c>configured</c>, <c>expiring</c> (vence em ate 7 dias), <c>expired</c>,
/// <c>fallback</c> (sem token proprio, usa a credencial da integracao declarada) ou <c>missing</c>.</param>
public record McpCredentialDto(
  string McpServerId,
  string Name,
  string Status,
  bool Configured,
  string? TokenLast4,
  DateTime? ExpiresAt,
  string? HelpUrl,
  string? FallbackIntegration,
  bool FallbackConfigured);

/// <summary>Teste do token de um MCP: <see cref="ApiToken"/> vazio testa o ja cadastrado.</summary>
public record TestMcpCredentialRequest(string? ApiToken = null);

/// <summary>Retorno de GET /api/users/me/settings. <see cref="DefaultLlmProviderId"/>
/// e o provider "ligado" (default single-select da pessoa); null = nenhum ligado.</summary>
public record UserSettingsDto(
  IReadOnlyList<SubProjectPathDto> SubProjectPaths,
  TrackerSettingsDto? Tracker,
  RepositorySettingsDto? Repository,
  IReadOnlyList<LlmProviderSettingDto> LlmProviders,
  IReadOnlyList<McpServerSettingDto> McpServers,
  string? DefaultLlmProviderId = null);


public record SubProjectPathInput(string? SubProjectId, string Path, bool IsActive = true, bool IsDefaultForAI = false);

/// <summary>Entrada do tracker. <see cref="Pat"/> em claro; null/vazio = MANTER
/// o PAT ja configurado (nao altera). Obrigatorio na primeira configuracao ou
/// ao trocar de provider.</summary>
public record TrackerSettingsInput(
  string Provider,
  string User,
  string? Host = null,
  string? Organization = null,
  string? Project = null,
  string? Pat = null);

/// <summary>Entrada do repositorio. <see cref="Pat"/> em claro; null/vazio =
/// MANTER o PAT ja configurado.</summary>
public record RepositorySettingsInput(
  string Provider,
  string User,
  string? Host = null,
  string? Organization = null,
  string? Pat = null);

/// <summary>Corpo do PUT. Cada secao null = nao altera aquela secao. Para
/// subProjectPaths, uma lista (mesmo vazia) SUBSTITUI a lista atual; null mantem.</summary>
/// <summary>Entrada de um provider LLM. <see cref="ApiToken"/> em claro; null/vazio
/// = MANTER o token ja configurado (nao altera). <see cref="Remove"/> = true remove
/// o provider deste usuario. <see cref="Ensure"/> = true garante que o provider entre
/// no perfil mesmo SEM token (ref CLI-only) — usado quando a config e so via CLI.
/// Providers nao enviados ficam como estao (merge por provider).</summary>
public record LlmProviderSettingInput(
  string LlmProviderId, string? ApiToken = null, bool Remove = false, bool Ensure = false,
  string? PreferredChannel = null);

/// <summary>Entrada de credencial MCP do usuario. <see cref="ApiToken"/> em claro;
/// null/vazio = MANTER o token ja configurado. <see cref="Remove"/> = true remove a
/// credencial. Servidores nao enviados ficam como estao (merge por servidor).
/// <see cref="SetExpiresAt"/> = true grava <see cref="ExpiresAt"/> (nulo limpa) mesmo sem token novo.</summary>
public record McpServerSettingInput(
  string McpServerId,
  string? ApiToken = null,
  bool Remove = false,
  DateTime? ExpiresAt = null,
  bool SetExpiresAt = false);

public record UpdateUserSettingsRequest(
  IReadOnlyList<SubProjectPathInput>? SubProjectPaths = null,
  TrackerSettingsInput? Tracker = null,
  RepositorySettingsInput? Repository = null,
  IReadOnlyList<LlmProviderSettingInput>? LlmProviders = null,
  IReadOnlyList<McpServerSettingInput>? McpServers = null);


/// <summary>Testa a conexao com o tracker/repositorio sem persistir. Se
/// <see cref="Pat"/> vier vazio, usa o PAT ja configurado (decifrado no backend).</summary>
public record TestConnectionRequest(
  string Kind,
  string Provider,
  string User,
  string? Host = null,
  string? Organization = null,
  string? Project = null,
  string? Pat = null);

public record TestConnectionResult(bool Ok, string Message);
