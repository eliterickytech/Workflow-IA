using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Interfaces.Mcp;
using PeopleBudget.Orchestrator.Application.Models.Mcp;
using PeopleBudget.Orchestrator.Application.Models.Scoping;
using PeopleBudget.Orchestrator.Application.Interfaces.Security;
using PeopleBudget.Orchestrator.Application.Models.Security;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.Specifications;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
// Alias de tipo p/ evitar colisao entre o tipo e o ultimo segmento do namespace.
using McpServerAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.McpServer.McpServer;
using PeopleBudget.Orchestrator.Application.Commands.McpCatalog;
using PeopleBudget.Orchestrator.Application.Queries.McpCatalog;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Mcp;

// Cobre o CRUD de servidores MCP do Portal (McpServerCommandHandlers + McpServerQueryHandlers).
public class McpHandlersTests
{
  private readonly IMcpServerRepository _repo = Substitute.For<IMcpServerRepository>();
  private readonly IToolRepository _toolRepo = Substitute.For<IToolRepository>();
  private readonly IMcpToolDiscovery _discovery = Substitute.For<IMcpToolDiscovery>();
  private readonly ISecretProtector _secrets = Substitute.For<ISecretProtector>();
  private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();

  public McpHandlersTests()
  {
    _secrets.Protect(Arg.Any<string>()).Returns(ci => "enc:" + ci.Arg<string>());
    _currentUser.GetProjectScopeAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>()).Returns(ProjectScope.All);
    _currentUser.IsGlobalAdmin.Returns(true);
    _discovery.DiscoverAsync(Arg.Any<string>(), Arg.Any<CancellationToken>(), Arg.Any<string?>())
      .Returns(Array.Empty<McpDiscoveredTool>());
  }

  private McpServerCommandHandlers NewCmd() => new(_repo, _toolRepo, _discovery, _secrets, _currentUser);
  private McpServerQueryHandlers NewQuery() => new(_repo, _currentUser);

  private static McpServerAggregate NewServer(string name = "fs")
    => McpServerAggregate.Create(name, "stdio", "npx", null, null, null);

  // ---- Create ----------------------------------------------------------------
  [Fact]
  public async Task Create_NewName_PersistsAndReturnsDto()
  {
    _repo.GetByNameAsync("filesystem", Arg.Any<CancellationToken>()).Returns((McpServerAggregate?)null);
    var handler = NewCmd();
    var req = new CreateMcpServerRequest("filesystem", "stdio", null, "npx", null, null);

    var dto = await handler.Handle(new CreateMcpServerCommand(req), CancellationToken.None);

    Assert.Equal("filesystem", dto.Name);
    Assert.Equal("stdio", dto.Transport);
    await _repo.Received(1).AddAsync(Arg.Any<McpServerAggregate>(), Arg.Any<CancellationToken>());
  }

  /// <summary>
  /// O cadastro do servidor nao aceita credencial (07/08). Antes ele guardava uma apiKey
  /// compartilhada, e quem nao tivesse a propria agia com a de outra pessoa perante o servico
  /// externo. Este teste existe para que o campo nao volte por descuido.
  /// </summary>
  [Fact]
  public async Task Create_NeverPersistsAnyCredential()
  {
    _repo.GetByNameAsync("fs", Arg.Any<CancellationToken>()).Returns((McpServerAggregate?)null);
    McpServerAggregate? persisted = null;
    await _repo.AddAsync(Arg.Do<McpServerAggregate>(s => persisted = s), Arg.Any<CancellationToken>());
    var req = new CreateMcpServerRequest("fs", "stdio", null, "npx");

    await NewCmd().Handle(new CreateMcpServerCommand(req), CancellationToken.None);

    Assert.NotNull(persisted);
    _secrets.DidNotReceive().Protect(Arg.Any<string>());
  }

  [Fact]
  public async Task Create_BlankName_Throws()
  {
    var handler = NewCmd();
    var req = new CreateMcpServerRequest("  ", "stdio");

    await Assert.ThrowsAsync<DomainException>(
      () => handler.Handle(new CreateMcpServerCommand(req), CancellationToken.None));
  }

  [Fact]
  public async Task Create_DuplicateName_Throws()
  {
    _repo.GetByNameAsync("fs", Arg.Any<CancellationToken>()).Returns(NewServer("fs"));
    var handler = NewCmd();
    var req = new CreateMcpServerRequest("fs", "stdio");

    await Assert.ThrowsAsync<DomainException>(
      () => handler.Handle(new CreateMcpServerCommand(req), CancellationToken.None));
  }

  [Fact]
  public async Task Create_WithoutCategory_DefaultsToShared()
  {
    _repo.GetByNameAsync("fs", Arg.Any<CancellationToken>()).Returns((McpServerAggregate?)null);
    var req = new CreateMcpServerRequest("fs", "stdio");

    var dto = await NewCmd().Handle(new CreateMcpServerCommand(req), CancellationToken.None);

    Assert.Equal(nameof(EMcpServerCategory.Shared), dto.Category);
  }

  [Fact]
  public async Task Create_WithCategory_ParsesCaseInsensitive()
  {
    _repo.GetByNameAsync("fs", Arg.Any<CancellationToken>()).Returns((McpServerAggregate?)null);
    var req = new CreateMcpServerRequest("fs", "stdio", Category: "projectspecialist");

    var dto = await NewCmd().Handle(new CreateMcpServerCommand(req), CancellationToken.None);

    Assert.Equal(nameof(EMcpServerCategory.ProjectSpecialist), dto.Category);
  }

  [Fact]
  public async Task Create_InvalidCategory_Throws()
  {
    _repo.GetByNameAsync("fs", Arg.Any<CancellationToken>()).Returns((McpServerAggregate?)null);
    var req = new CreateMcpServerRequest("fs", "stdio", Category: "banana");

    await Assert.ThrowsAsync<DomainException>(
      () => NewCmd().Handle(new CreateMcpServerCommand(req), CancellationToken.None));
  }

  [Fact]
  public async Task Update_NullCategory_PreservesCurrent()
  {
    var server = McpServerAggregate.Create(
      "fs", "stdio", "npx", category: EMcpServerCategory.ProjectSpecialist);
    _repo.GetByIdAsync(Arg.Any<McpServerId>(), Arg.Any<CancellationToken>()).Returns(server);
    var req = new UpdateMcpServerRequest("fs", "stdio");

    var dto = await NewCmd().Handle(
      new UpdateMcpServerCommand(server.Id.Value.ToString(), req), CancellationToken.None);

    Assert.Equal(nameof(EMcpServerCategory.ProjectSpecialist), dto.Category);
  }

  // ---- Update ----------------------------------------------------------------
  [Fact]
  public async Task Update_Existing_UpdatesAndReturnsDto()
  {
    var server = NewServer("old");
    _repo.GetByIdAsync(Arg.Any<McpServerId>(), Arg.Any<CancellationToken>()).Returns(server);
    var handler = NewCmd();
    var req = new UpdateMcpServerRequest("novo", "sse", "http://x", null, null, null, null);

    var dto = await handler.Handle(new UpdateMcpServerCommand(server.Id.Value.ToString(), req), CancellationToken.None);

    Assert.Equal("novo", dto.Name);
    Assert.Equal("sse", dto.Transport);
    await _repo.Received(1).UpdateAsync(server, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Update_BlankName_Throws()
  {
    _repo.GetByIdAsync(Arg.Any<McpServerId>(), Arg.Any<CancellationToken>()).Returns(NewServer());
    var handler = NewCmd();
    var req = new UpdateMcpServerRequest("  ", "stdio");

    await Assert.ThrowsAsync<DomainException>(
      () => handler.Handle(new UpdateMcpServerCommand(Guid.NewGuid().ToString(), req), CancellationToken.None));
  }

  [Fact]
  public async Task Update_NotFound_Throws()
  {
    _repo.GetByIdAsync(Arg.Any<McpServerId>(), Arg.Any<CancellationToken>()).Returns((McpServerAggregate?)null);
    var handler = NewCmd();
    var req = new UpdateMcpServerRequest("x", "stdio");

    await Assert.ThrowsAsync<DomainException>(
      () => handler.Handle(new UpdateMcpServerCommand(Guid.NewGuid().ToString(), req), CancellationToken.None));
  }

  // ---- Activate (RIC-62/D3: handshake + reconcile + sync catalogo) ------------
  [Fact]
  public async Task Activate_ReconcilesDiscoveredToolsAndSyncsCatalog()
  {
    var server = McpServerAggregate.Create("linear", "StreamableHttp", null, "http://mcp/x", isActive: false);
    server.AddTool("list_issues", "desc antiga");
    _repo.GetByIdAsync(Arg.Any<McpServerId>(), Arg.Any<CancellationToken>()).Returns(server);
    _discovery.DiscoverAsync("linear", Arg.Any<CancellationToken>(), Arg.Any<string?>())
      .Returns(new[]
      {
        new McpDiscoveredTool("list_issues", "desc nova"),
        new McpDiscoveredTool("get_issue", "Le uma issue")
      });
    // "list_issues" ja existe no catalogo standalone; "get_issue" nao.
    _toolRepo.GetByNameAsync("list_issues", Arg.Any<CancellationToken>())
      .Returns(Domain.Aggregates.Tool.Tool.Create("list_issues", Guid.NewGuid()));
    _toolRepo.GetByNameAsync("get_issue", Arg.Any<CancellationToken>())
      .Returns((Domain.Aggregates.Tool.Tool?)null);

    var actor = Guid.NewGuid();
    var dto = await NewCmd().Handle(
      new ActivateMcpServerCommand(Guid.NewGuid().ToString(), actor), CancellationToken.None);

    Assert.True(dto.IsActive);
    Assert.Equal(2, dto.Tools.Count);
    Assert.All(dto.Tools, t => Assert.True(t.IsEnabled));
    Assert.Equal("desc nova", dto.Tools.Single(t => t.Name == "list_issues").Description);
    await _repo.Received(1).UpdateAsync(server, Arg.Any<CancellationToken>());
    await _toolRepo.Received(1).AddAsync(
      Arg.Is<Domain.Aggregates.Tool.Tool>(t => t.Name == "get_issue" && t.CreatedBy == actor),
      Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Activate_WhenDiscoveryEmpty_StillActivatesWithSeedTools()
  {
    var server = McpServerAggregate.Create("figma", "StreamableHttp", null, "http://mcp/x", isActive: false);
    server.AddTool("get_design", null);
    _repo.GetByIdAsync(Arg.Any<McpServerId>(), Arg.Any<CancellationToken>()).Returns(server);

    var dto = await NewCmd().Handle(
      new ActivateMcpServerCommand(Guid.NewGuid().ToString(), Guid.NewGuid()), CancellationToken.None);

    Assert.True(dto.IsActive);
    Assert.Single(dto.Tools);
  }

  // ---- Deactivate ------------------------------------------------------------
  [Fact]
  public async Task Deactivate_Existing_SetsInactive()
  {
    var server = NewServer();
    _repo.GetByIdAsync(Arg.Any<McpServerId>(), Arg.Any<CancellationToken>()).Returns(server);
    var handler = NewCmd();

    var dto = await handler.Handle(new DeactivateMcpServerCommand(Guid.NewGuid().ToString()), CancellationToken.None);

    Assert.False(dto.IsActive);
    await _repo.Received(1).UpdateAsync(server, Arg.Any<CancellationToken>());
  }

  // ---- AddTool / RemoveTool --------------------------------------------------
  [Fact]
  public async Task AddTool_AddsToServer()
  {
    var server = NewServer();
    _repo.GetByIdAsync(Arg.Any<McpServerId>(), Arg.Any<CancellationToken>()).Returns(server);
    var handler = NewCmd();

    var dto = await handler.Handle(
      new AddMcpToolCommand(Guid.NewGuid().ToString(), new AddMcpToolRequest("read_file", "le arquivo")),
      CancellationToken.None);

    var tool = Assert.Single(dto.Tools);
    Assert.Equal("read_file", tool.Name);
    await _repo.Received(1).UpdateAsync(server, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task RemoveTool_RemovesFromServer()
  {
    var server = NewServer();
    server.AddTool("read_file", "desc");
    var toolId = server.Tools.First().Id.Value.ToString();
    _repo.GetByIdAsync(Arg.Any<McpServerId>(), Arg.Any<CancellationToken>()).Returns(server);
    var handler = NewCmd();

    var dto = await handler.Handle(
      new RemoveMcpToolCommand(Guid.NewGuid().ToString(), toolId), CancellationToken.None);

    Assert.Empty(dto.Tools);
    await _repo.Received(1).UpdateAsync(server, Arg.Any<CancellationToken>());
  }

  // ---- Queries ---------------------------------------------------------------
  [Fact]
  public async Task ListServers_ReturnsAllMapped()
  {
    _repo.ListAllAsync(Arg.Any<CancellationToken>())
      .Returns(new List<McpServerAggregate> { NewServer("a"), NewServer("b") });
    var handler = NewQuery();

    var res = await handler.Handle(new ListMcpServersQuery(), CancellationToken.None);

    Assert.Equal(2, res.Count);
  }

  [Fact]
  public async Task GetServerById_Found_ReturnsDto()
  {
    _repo.GetByIdAsync(Arg.Any<McpServerId>(), Arg.Any<CancellationToken>()).Returns(NewServer("solo"));
    var handler = NewQuery();

    var res = await handler.Handle(new GetMcpServerByIdQuery(Guid.NewGuid().ToString()), CancellationToken.None);

    Assert.Equal("solo", res.Name);
  }

  [Fact]
  public async Task GetServerById_NotFound_Throws()
  {
    _repo.GetByIdAsync(Arg.Any<McpServerId>(), Arg.Any<CancellationToken>()).Returns((McpServerAggregate?)null);
    var handler = NewQuery();

    await Assert.ThrowsAsync<DomainException>(
      () => handler.Handle(new GetMcpServerByIdQuery(Guid.NewGuid().ToString()), CancellationToken.None));
  }
}
