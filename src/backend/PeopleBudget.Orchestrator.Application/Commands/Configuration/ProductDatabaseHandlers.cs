using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Interfaces.Data;
using PeopleBudget.Orchestrator.Application.Interfaces.Mcp;
using PeopleBudget.Orchestrator.Application.Interfaces.Security;
using PeopleBudget.Orchestrator.Application.Models.Data;
using PeopleBudget.Orchestrator.Domain.Aggregates.Configuration;
using PeopleBudget.Orchestrator.Domain.Aggregates.McpServer;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Application.Commands.Configuration;

public record GetProductDatabasesQuery(Guid ProjectId) : IRequest<IReadOnlyList<ProductDatabaseEnvironmentDto>>;

public record UpsertProductDatabaseCommand(UpsertProductDatabaseRequest Request, Guid ActorUserId, Guid ProjectId)
  : IRequest<ProductDatabaseEnvironmentDto>;

public record DeleteProductDatabaseCommand(string Environment, Guid ActorUserId, Guid ProjectId) : IRequest;

public record TestProductDatabaseCommand(string Environment, Guid ProjectId) : IRequest<ProductDatabaseTestDto>;

public record GetProductDatabaseTenantsQuery(string Environment, Guid ProjectId, bool Refresh)
  : IRequest<IReadOnlyList<ProductDatabaseTenantDto>>;

/// <summary>
/// Cadastro dos bancos do produto por ambiente (admin do projeto).
///
/// <para>Salvar um ambiente garante o servidor MCP dele no catalogo do projeto
/// (<c>mongodb-&lt;ambiente&gt;</c>), com o marcador de tool nativa e as tools de leitura: e
/// esse cadastro que o gateway anuncia. Desativar ou apagar o ambiente desativa o servidor.</para>
/// </summary>
public class ProductDatabaseHandlers :
  IRequestHandler<GetProductDatabasesQuery, IReadOnlyList<ProductDatabaseEnvironmentDto>>,
  IRequestHandler<UpsertProductDatabaseCommand, ProductDatabaseEnvironmentDto>,
  IRequestHandler<DeleteProductDatabaseCommand>,
  IRequestHandler<TestProductDatabaseCommand, ProductDatabaseTestDto>,
  IRequestHandler<GetProductDatabaseTenantsQuery, IReadOnlyList<ProductDatabaseTenantDto>>
{
  private readonly IProjectSettingsRepository _settings;
  private readonly IMcpServerRepository _servers;
  private readonly ISecretProtector _secrets;
  private readonly IProductDatabaseEnvironments _environments;

  public ProductDatabaseHandlers(
    IProjectSettingsRepository settings,
    IMcpServerRepository servers,
    ISecretProtector secrets,
    IProductDatabaseEnvironments environments)
  {
    _settings = settings;
    _servers = servers;
    _secrets = secrets;
    _environments = environments;
  }

  public async Task<IReadOnlyList<ProductDatabaseEnvironmentDto>> Handle(GetProductDatabasesQuery q, CancellationToken ct)
    => (await LoadAsync(q.ProjectId, ct)).OrderBy(e => e.Environment, StringComparer.Ordinal).Select(ToDto).ToList();

  public async Task<ProductDatabaseEnvironmentDto> Handle(UpsertProductDatabaseCommand cmd, CancellationToken ct)
  {
    var key = ProductDatabaseEnvironment.NormalizeKey(cmd.Request.Environment);
    var environments = await LoadAsync(cmd.ProjectId, ct);
    var current = environments.FirstOrDefault(e => e.Environment == key);

    if (current is null)
    {
      if (string.IsNullOrWhiteSpace(cmd.Request.ConnectionString))
        throw new DomainException($"Informe a connection string do ambiente '{key}'.");
      current = new ProductDatabaseEnvironment { Environment = key };
      environments.Add(current);
    }

    if (!string.IsNullOrWhiteSpace(cmd.Request.ConnectionString))
    {
      var connection = cmd.Request.ConnectionString.Trim();
      if (!connection.StartsWith("mongodb://", StringComparison.OrdinalIgnoreCase)
          && !connection.StartsWith("mongodb+srv://", StringComparison.OrdinalIgnoreCase))
        throw new DomainException("A connection string deve comecar com mongodb:// ou mongodb+srv://.");
      current.ConnectionStringEncrypted = _secrets.Protect(connection);
      current.ConnectionHost = ProductDatabaseEnvironment.HostOf(connection);
    }

    current.DisplayName = string.IsNullOrWhiteSpace(cmd.Request.DisplayName) ? null : cmd.Request.DisplayName.Trim();
    current.ControlDatabase = string.IsNullOrWhiteSpace(cmd.Request.ControlDatabase)
      ? ProductDatabaseEnvironment.DefaultControlDatabase
      : cmd.Request.ControlDatabase.Trim();
    current.IsActive = cmd.Request.IsActive;
    if (cmd.Request.ReviewTenant is not null) current.ReviewTenant = cmd.Request.ReviewTenant.Trim();
    current.UpdatedAt = DateTime.UtcNow;
    current.UpdatedBy = cmd.ActorUserId;

    await _settings.UpsertProductDatabasesAsync(cmd.ProjectId, environments, ct);
    await EnsureServerAsync(cmd.ProjectId, current, cmd.ActorUserId, ct);
    return ToDto(current);
  }

  public async Task Handle(DeleteProductDatabaseCommand cmd, CancellationToken ct)
  {
    var key = ProductDatabaseEnvironment.NormalizeKey(cmd.Environment);
    var environments = await LoadAsync(cmd.ProjectId, ct);
    if (environments.RemoveAll(e => e.Environment == key) == 0)
      throw new DomainException($"Ambiente '{key}' nao cadastrado.");

    await _settings.UpsertProductDatabasesAsync(cmd.ProjectId, environments, ct);

    if (await FindServerAsync(cmd.ProjectId, ProductDatabaseEnvironment.ServerNameFor(key), ct) is { } server
        && server.IsActive)
    {
      server.Deactivate();
      server.MarkUpdated(cmd.ActorUserId);
      await _servers.UpdateAsync(server, ct);
    }
  }

  public async Task<ProductDatabaseTestDto> Handle(TestProductDatabaseCommand cmd, CancellationToken ct)
  {
    var result = await _environments.TestAsync(cmd.ProjectId, ProductDatabaseEnvironment.NormalizeKey(cmd.Environment), ct);
    return new ProductDatabaseTestDto(result.Ok, result.Message, result.TenantCount);
  }

  public async Task<IReadOnlyList<ProductDatabaseTenantDto>> Handle(GetProductDatabaseTenantsQuery q, CancellationToken ct)
    => (await _environments.ListTenantsAsync(q.ProjectId, ProductDatabaseEnvironment.NormalizeKey(q.Environment), q.Refresh, ct))
      .Select(t => new ProductDatabaseTenantDto(t.ClientName, t.SmallName, t.Database, t.IsActive))
      .ToList();

  private async Task<List<ProductDatabaseEnvironment>> LoadAsync(Guid projectId, CancellationToken ct)
    => (await _settings.GetByProjectAsync(projectId, ct))?.ProductDatabases?.ToList() ?? new();

  /// <summary>Cria ou alinha o servidor MCP do ambiente: dono = projeto, marcador nativo, a chave do
  /// ambiente no cadastro e todas as tools de leitura; ativo junto com o ambiente.</summary>
  private async Task EnsureServerAsync(Guid projectId, ProductDatabaseEnvironment environment, Guid actor, CancellationToken ct)
  {
    var name = environment.McpServerName;
    var variables = new Dictionary<string, string> { [ProductDatabaseTools.EnvironmentVariable] = environment.Environment };
    var server = await FindServerAsync(projectId, name, ct);
    var isNew = server is null;

    if (server is null)
    {
      server = McpServer.Create(
        name, "stdio", INativeMcpToolHost.NativeMarker, environment: variables,
        isActive: environment.IsActive, createdBy: actor, category: EMcpServerCategory.ProjectSpecialist);
      server.AssignProject(projectId, actor);
    }
    else
    {
      server.Update(name, "stdio", null, INativeMcpToolHost.NativeMarker, null, variables, EMcpServerCategory.ProjectSpecialist);
      if (environment.IsActive) server.Activate(); else server.Deactivate();
    }

    foreach (var (tool, description) in ProductDatabaseTools.PerEnvironment)
      if (server.Tools.All(t => !string.Equals(t.Name, tool, StringComparison.OrdinalIgnoreCase)))
        server.AddTool(tool, description);

    server.MarkUpdated(actor);
    if (isNew)
      await _servers.AddAsync(server, ct);
    else
      await _servers.UpdateAsync(server, ct);
  }

  private async Task<McpServer?> FindServerAsync(Guid projectId, string name, CancellationToken ct)
    => (await _servers.GetAllAsync(ct)).FirstOrDefault(s =>
      s.ProjectId == projectId && string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase));

  private static ProductDatabaseEnvironmentDto ToDto(ProductDatabaseEnvironment e) => new(
    e.Environment,
    e.DisplayName,
    !string.IsNullOrEmpty(e.ConnectionStringEncrypted),
    e.ConnectionHost,
    e.ControlDatabase,
    e.IsActive,
    e.McpServerName,
    e.UpdatedAt, e.ReviewTenant);
}
