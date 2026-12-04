namespace PeopleBudget.Orchestrator.Application.DTOs;

/// <summary>Ambiente do banco do produto como a tela ve: a connection string nunca vem, so se
/// esta cadastrada e o host do cluster.</summary>
public record ProductDatabaseEnvironmentDto(
  string Environment,
  string? DisplayName,
  bool ConnectionConfigured,
  string? ConnectionHost,
  string ControlDatabase,
  bool IsActive,
  string McpServerName,
  DateTime UpdatedAt,
  string? ReviewTenant = null);

/// <summary>Cadastro ou alteracao de um ambiente. <see cref="ConnectionString"/> nulo ou vazio
/// mantem a credencial atual; obrigatorio so na criacao.</summary>
public record UpsertProductDatabaseRequest(
  string Environment,
  string? DisplayName,
  string? ConnectionString,
  string? ControlDatabase,
  bool IsActive = true,
  string? ReviewTenant = null);

/// <summary>Tenant do ambiente para a tela.</summary>
public record ProductDatabaseTenantDto(string ClientName, string? SmallName, string Database, bool IsActive);

/// <summary>Resultado do teste de conexao.</summary>
public record ProductDatabaseTestDto(bool Ok, string Message, int TenantCount);
