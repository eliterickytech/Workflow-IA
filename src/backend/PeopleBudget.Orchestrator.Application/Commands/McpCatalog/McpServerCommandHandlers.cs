using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Interfaces.Mcp;
using PeopleBudget.Orchestrator.Application.Models.Mcp;
using PeopleBudget.Orchestrator.Application.Interfaces.Security;
using PeopleBudget.Orchestrator.Application.Models.Security;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Aggregates.McpServer;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Commands.McpCatalog;

public class McpServerCommandHandlers :
  IRequestHandler<CreateMcpServerCommand, McpServerDto>,
  IRequestHandler<UpdateMcpServerCommand, McpServerDto>,
  IRequestHandler<ActivateMcpServerCommand, McpServerDto>,
  IRequestHandler<DeactivateMcpServerCommand, McpServerDto>,
  IRequestHandler<AddMcpToolCommand, McpServerDto>,
  IRequestHandler<RemoveMcpToolCommand, McpServerDto>,
  IRequestHandler<SetMcpToolEnabledCommand, McpServerDto>
{
  private readonly IMcpServerRepository _repository;
  private readonly IToolRepository _toolRepository;
  private readonly IMcpToolDiscovery _toolDiscovery;
  private readonly ISecretProtector _secretProtector;
  private readonly ICurrentUserService _currentUser;
  private readonly Interfaces.Bootstrap.IBootstrapDocumentService? _bootstrap;
  private readonly IMcpCredentialResolver? _credentials;
  private readonly INativeMcpToolHost? _nativeHost;

  public McpServerCommandHandlers(
    IMcpServerRepository repository,
    IToolRepository toolRepository,
    IMcpToolDiscovery toolDiscovery,
    ISecretProtector secretProtector,
    ICurrentUserService currentUser,
    Interfaces.Bootstrap.IBootstrapDocumentService? bootstrap = null,
    IMcpCredentialResolver? credentials = null,
    INativeMcpToolHost? nativeHost = null)
  {
    _repository = repository;
    _toolRepository = toolRepository;
    _toolDiscovery = toolDiscovery;
    _secretProtector = secretProtector;
    _currentUser = currentUser;
    _bootstrap = bootstrap;
    _credentials = credentials;
    _nativeHost = nativeHost;
  }

  /// <summary>O AGENTS.md lista os servidores MCP do projeto (RIC-280): toda mutacao do catalogo
  /// re-renderiza os projetos afetados. Nada e escrito em disco aqui.</summary>
  private async Task RefreshBootstrapAsync(McpServer server, CancellationToken ct)
  {
    if (_bootstrap is not null)
      await _bootstrap.RefreshAffectedAsync(server.ProjectId, _currentUser.UserId ?? Guid.Empty, ct);
  }

  public async Task<McpServerDto> Handle(CreateMcpServerCommand cmd, CancellationToken ct)
  {
    var r = cmd.Request;
    ValidateNative(r.Transport, r.ServerUrl, r.Command, r.Args);
    if (string.IsNullOrWhiteSpace(r.Name))
      throw new DomainException("Nome do servidor e obrigatorio.");

    var existing = await _repository.GetByNameAsync(r.Name, ct);
    if (existing is not null)
      throw new DomainException($"Ja existe um servidor MCP com o nome '{r.Name}'.");

    var targetProjectId = AgentBlockPolicy.ResolveTargetProjectId(_currentUser, requestedProjectId: null);
    var server = McpServer.Create(
      r.Name, r.Transport, r.Command, r.ServerUrl, r.Args, r.Environment,
      category: ParseCategory(r.Category) ?? EMcpServerCategory.Shared);
    if (targetProjectId is not null)
      server.AssignProject(targetProjectId, _currentUser.UserId ?? Guid.Empty);
    if (r.Requires is not null)
      server.ReplaceRequires(r.Requires);
    if (r.Auth is not null)
      server.SetAuth(r.Auth.ToDomain());
    ReconcileNative(server);
    await _repository.AddAsync(server, ct);
    await SyncToolCatalogAsync(server, _currentUser.UserId ?? Guid.Empty, ct);
    await RefreshBootstrapAsync(server, ct);
    return server.ToDto();
  }

  public async Task<McpServerDto> Handle(UpdateMcpServerCommand cmd, CancellationToken ct)
  {
    var server = await Load(cmd.Id, ct);
    var r = cmd.Request;
    ValidateNative(r.Transport, r.ServerUrl, r.Command, r.Args);
    if (string.IsNullOrWhiteSpace(r.Name))
      throw new DomainException("Nome do servidor e obrigatorio.");

    server.Update(
      r.Name, r.Transport, r.ServerUrl, r.Command, r.Args, r.Environment,
      ParseCategory(r.Category));
    if (r.Requires is not null)
      server.ReplaceRequires(r.Requires);
    if (r.Auth is not null)
      server.SetAuth(r.Auth.ToDomain());
    ReconcileNative(server);
    await _repository.UpdateAsync(server, ct);
    await RefreshBootstrapAsync(server, ct);
    return server.ToDto();
  }

  private void ReconcileNative(McpServer server)
  {
    if (_nativeHost?.Owns(server.Command) != true) return;
    foreach (var tool in _nativeHost.Tools.Where(t => NativeMcpConnector.BelongsTo(t, server.Command)
      && Models.Data.ProductDatabaseTools.BelongsTo(t.Name, server.Environment)))
      server.UpsertDiscoveredTool(tool.Name, tool.Description);
  }

  private void ValidateNative(string transport, string? url, string? command, IReadOnlyCollection<string>? args)
  {
    if (_nativeHost is null) return;
    if (!string.Equals(transport, "StreamableHttp", StringComparison.OrdinalIgnoreCase) || url != "/mcp"
        || args is { Count: > 0 } || !_nativeHost.Owns(command)
        || (command != INativeMcpToolHost.NativeMarker && (NativeMcpConnector.Key(command) is not { Length: > 0 } key
          || command != NativeMcpConnector.Command(key) || !_nativeHost.Tools.Any(t => t.ConnectorKey == key))))
      throw new DomainException("Selecione uma implementacao C# do MAF. Servidores MCP usam somente o endpoint HTTP /mcp da API; comandos externos e endpoints MCP de terceiros nao sao aceitos.");
  }

  /// <summary>Chave compartilhada do servidor em repouso sempre cifrada
  /// (DataProtection, padrao RIC-17); o dominio nunca ve o valor em claro.</summary>
  private string? Protect(string? apiKey)
    => string.IsNullOrWhiteSpace(apiKey) ? apiKey : _secretProtector.Protect(apiKey.Trim());

  /// <summary>Categoria opcional vinda da API como string do enum. Null/vazio =
  /// nao informada (create usa Shared; update preserva a atual).</summary>
  private static EMcpServerCategory? ParseCategory(string? raw)
  {
    if (string.IsNullOrWhiteSpace(raw))
      return null;

    return Enum.TryParse<EMcpServerCategory>(raw.Trim(), ignoreCase: true, out var parsed)
      ? parsed
      : throw new DomainException(
          $"Categoria '{raw}' invalida. Valores aceitos: {string.Join(", ", Enum.GetNames<EMcpServerCategory>())}.");
  }

  /// <summary>Ativacao pelo Portal (RIC-62/D3): handshake `tools/list` ANTES de
  /// ativar reconcilia o cadastro (novas entram habilitadas, descricoes atualizam,
  /// nada e removido) e sincroniza o catalogo `tools` (padrao M107). Falha de
  /// discovery nao bloqueia — o server ativa com as tools do seed.
  /// Servidor que pede token do usuario faz o handshake com o token de quem ativa, lido do banco;
  /// sem token, o handshake e pulado (subir sem ele deixava o azure-devops no login interativo).</summary>
  public async Task<McpServerDto> Handle(ActivateMcpServerCommand cmd, CancellationToken ct)
  {
    var server = await Load(cmd.Id, ct);
    ValidateNative(server.Transport, server.ServerUrl, server.Command, server.Args);

    var discovered = await DiscoverAsync(server, ct);
    foreach (var tool in discovered)
      server.UpsertDiscoveredTool(tool.Name, tool.Description);

    server.Activate();
    await _repository.UpdateAsync(server, ct);
    await RefreshBootstrapAsync(server, ct);
    await SyncToolCatalogAsync(server, cmd.ActivatedBy, ct);

    return server.ToDto();
  }

  private async Task<IReadOnlyList<McpDiscoveredTool>> DiscoverAsync(McpServer server, CancellationToken ct)
  {
    if (_nativeHost?.Owns(server.Command) == true) return await _toolDiscovery.DiscoverAsync(server.Name, ct);
    if (!server.RequiresUserToken)
      return await _toolDiscovery.DiscoverAsync(server.Name, ct);

    if (_credentials is null || _currentUser.UserId is not { } userId)
      return Array.Empty<McpDiscoveredTool>();

    var resolution = await _credentials.ResolveAsync(userId, server, _currentUser.ActiveProjectId, ct);
    return resolution.Credential is { } credential
      ? await _toolDiscovery.DiscoverAsync(server.Name, ct, credential.Token)
      : Array.Empty<McpDiscoveredTool>();
  }

  public async Task<McpServerDto> Handle(DeactivateMcpServerCommand cmd, CancellationToken ct)
  {
    var server = await Load(cmd.Id, ct);
    server.Deactivate();
    await _repository.UpdateAsync(server, ct);
    await RefreshBootstrapAsync(server, ct);
    return server.ToDto();
  }

  public async Task<McpServerDto> Handle(AddMcpToolCommand cmd, CancellationToken ct)
  {
    var server = await Load(cmd.ServerId, ct);
    server.AddTool(cmd.Request.Name, cmd.Request.Description, cmd.Request.IsEnabled);
    await _repository.UpdateAsync(server, ct);
    await RefreshBootstrapAsync(server, ct);
    return server.ToDto();
  }

  public async Task<McpServerDto> Handle(SetMcpToolEnabledCommand cmd, CancellationToken ct)
  {
    var server = await Load(cmd.ServerId, ct);
    server.SetToolEnabled(McpToolId.FromString(cmd.ToolId), cmd.IsEnabled);
    await _repository.UpdateAsync(server, ct);
    await RefreshBootstrapAsync(server, ct);
    return server.ToDto();
  }

  public async Task<McpServerDto> Handle(RemoveMcpToolCommand cmd, CancellationToken ct)
  {
    var server = await Load(cmd.ServerId, ct);
    server.RemoveTool(McpToolId.FromString(cmd.ToolId));
    await _repository.UpdateAsync(server, ct);
    await RefreshBootstrapAsync(server, ct);
    return server.ToDto();
  }

  /// <summary>Carrega o servidor e aplica o gate de escrita por escopo (RIC-191):
  /// todos os handlers deste arquivo sao mutacoes, entao o gate vive aqui.</summary>
  private async Task<McpServer> Load(string id, CancellationToken ct)
  {
    var server = await _repository.GetByIdAsync(McpServerId.FromString(id), ct)
      ?? throw new DomainException($"Servidor MCP '{id}' nao encontrado.");
    CatalogWritePolicy.EnsureCanEdit(_currentUser, server.ProjectId);
    return server;
  }

  /// <summary>Garante no catalogo standalone `tools` (M106/M107) uma entrada por
  /// tool do servidor — e o catalogo que a tela de agentes usa para atribuicao.</summary>
  private async Task SyncToolCatalogAsync(McpServer server, Guid actorId, CancellationToken ct)
  {
    foreach (var tool in server.Tools)
    {
      var existing = await _toolRepository.GetByNameAsync(tool.Name, ct);
      if (existing is null)
        await _toolRepository.AddAsync(
          Domain.Aggregates.Tool.Tool.Create(tool.Name, actorId, content: tool.Description), ct);
    }
  }
}
