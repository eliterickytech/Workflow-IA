using McpServerAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.McpServer.McpServer;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates.McpServer;

public class McpServerTests
{
  private static McpServerAggregate NewServer()
    => McpServerAggregate.Create("Filesystem", "stdio", "node");

  [Fact]
  public void Create_SetsPropertiesTrimsNameAndDefaults()
  {
    var args = new List<string> { "--flag" };
    var env = new Dictionary<string, string> { ["KEY"] = "VALUE" };

    var sut = McpServerAggregate.Create("  Filesystem  ", "  sse  ", "  node  ", "  http://x  ", args, env);

    Assert.Equal("Filesystem", sut.Name);
    Assert.Equal("sse", sut.Transport);
    Assert.Equal("node", sut.Command);
    Assert.Equal("http://x", sut.ServerUrl);
    Assert.Same(args, sut.Args);
    Assert.Same(env, sut.Environment);
    Assert.True(sut.IsActive);
    Assert.Empty(sut.Tools);
    Assert.NotEqual(Guid.Empty, sut.Id.Value);
  }

  [Theory]
  [InlineData("")]
  [InlineData("   ")]
  public void Create_BlankTransport_DefaultsToStdio(string transport)
  {
    var sut = McpServerAggregate.Create("Srv", transport, "node");

    Assert.Equal("stdio", sut.Transport);
  }

  [Fact]
  public void Create_BlankOptionalFields_BecomeNull()
  {
    var sut = McpServerAggregate.Create("Srv", "stdio", command: "   ", serverUrl: "");

    Assert.Null(sut.Command);
    Assert.Null(sut.ServerUrl);
  }

  [Fact]
  public void Create_NullCollections_BecomeEmpty()
  {
    var sut = McpServerAggregate.Create("Srv", "stdio", "node", args: null, environment: null);

    Assert.Empty(sut.Args);
    Assert.Empty(sut.Environment);
  }

  [Fact]
  public void Update_ReplacesEditableFields()
  {
    var sut = NewServer();
    var args = new List<string> { "--x" };
    var env = new Dictionary<string, string> { ["A"] = "B" };

    sut.Update("  Renamed  ", "  http  ", "  http://srv  ", "  py  ", args, env);

    Assert.Equal("Renamed", sut.Name);
    Assert.Equal("http", sut.Transport);
    Assert.Equal("http://srv", sut.ServerUrl);
    Assert.Equal("py", sut.Command);
    Assert.Same(args, sut.Args);
    Assert.Same(env, sut.Environment);
  }

  [Fact]
  public void Create_DefaultCategory_IsShared()
  {
    Assert.Equal(EMcpServerCategory.Shared, NewServer().Category);
  }

  [Fact]
  public void Create_WithCategory_SetsIt()
  {
    var sut = McpServerAggregate.Create("Srv", "stdio", "node", category: EMcpServerCategory.ProjectSpecialist);

    Assert.Equal(EMcpServerCategory.ProjectSpecialist, sut.Category);
  }

  [Fact]
  public void Update_NullCategory_PreservesCurrent()
  {
    var sut = McpServerAggregate.Create("Srv", "stdio", "node", category: EMcpServerCategory.ProjectSpecialist);

    sut.Update("Srv", "stdio", null, "node", null, null);

    Assert.Equal(EMcpServerCategory.ProjectSpecialist, sut.Category);
  }

  [Fact]
  public void Update_WithCategory_ReplacesIt()
  {
    var sut = NewServer();

    sut.Update("Srv", "stdio", null, "node", null, null, EMcpServerCategory.ProjectSpecialist);

    Assert.Equal(EMcpServerCategory.ProjectSpecialist, sut.Category);
  }

  [Fact]
  public void Update_BlankTransport_DefaultsToStdio()
  {
    var sut = McpServerAggregate.Create("Srv", "sse", "node");

    sut.Update("Srv", "  ", null, "node", null, null, null);

    Assert.Equal("stdio", sut.Transport);
  }

  /// <summary>
  /// O agregado nao guarda credencial (07/08): a chave de acesso ao MCP e do USUARIO
  /// (users.projects[].mcpServers[].apiToken). Este teste existe para que o campo nao
  /// reapareca — enquanto ele existiu, quem nao tinha credencial propria agia com a de outra
  /// pessoa perante o servico externo.
  /// </summary>
  [Fact]
  public void Aggregate_ExposesNoCredentialSurface()
  {
    var surface = typeof(McpServerAggregate).GetProperties().Select(property => property.Name).ToList();

    Assert.DoesNotContain("ApiKey", surface);
    Assert.DoesNotContain(
      typeof(McpServerAggregate).GetMethods().Select(method => method.Name), name => name == "ClearApiKey");
  }

  [Fact]
  public void Update_NullCollections_BecomeEmpty()
  {
    var sut = McpServerAggregate.Create("Srv", "stdio", "node", args: new List<string> { "x" });

    sut.Update("Srv", "stdio", null, "node", null, null);

    Assert.Empty(sut.Args);
    Assert.Empty(sut.Environment);
  }

  [Fact]
  public void Deactivate_SetsInactive()
  {
    var sut = NewServer();

    sut.Deactivate();

    Assert.False(sut.IsActive);
  }

  [Fact]
  public void Activate_SetsActive()
  {
    var sut = NewServer();
    sut.Deactivate();

    sut.Activate();

    Assert.True(sut.IsActive);
  }

  [Fact]
  public void AddTool_AddsTrimmedToolAndReturnsIt()
  {
    var sut = NewServer();

    var tool = sut.AddTool("  read_file  ", "  le arquivo  ");

    Assert.Single(sut.Tools);
    Assert.Equal("read_file", tool.Name);
    Assert.Equal("le arquivo", tool.Description);
    Assert.Equal(sut.Id, tool.McpServerId);
    Assert.NotEqual(Guid.Empty, tool.Id.Value);
    Assert.Contains(tool, sut.Tools);
  }

  [Fact]
  public void AddTool_NullDescription_BecomesEmptyString()
  {
    var sut = NewServer();

    var tool = sut.AddTool("read_file", null);

    Assert.Equal(string.Empty, tool.Description);
  }

  [Theory]
  [InlineData("")]
  [InlineData("   ")]
  [InlineData(null)]
  public void AddTool_BlankName_Throws(string? name)
  {
    var sut = NewServer();

    Assert.Throws<DomainException>(() => sut.AddTool(name!, "desc"));
  }

  [Fact]
  public void AddTool_DuplicateNameCaseInsensitive_Throws()
  {
    var sut = NewServer();
    sut.AddTool("read_file", null);

    Assert.Throws<DomainException>(() => sut.AddTool("  READ_FILE  ", null));
  }

  [Fact]
  public void RemoveTool_RemovesExisting()
  {
    var sut = NewServer();
    var tool = sut.AddTool("read_file", null);

    sut.RemoveTool(tool.Id);

    Assert.Empty(sut.Tools);
  }

  [Fact]
  public void RemoveTool_WhenMissing_IsNoOp()
  {
    var sut = NewServer();
    sut.AddTool("read_file", null);

    sut.RemoveTool(McpToolId.CreateNew());

    Assert.Single(sut.Tools);
  }

  [Fact]
  public void Create_CanStartInactive_ForCatalogSeed()
  {
    var sut = McpServerAggregate.Create("linear", "StreamableHttp", command: null, isActive: false);

    Assert.False(sut.IsActive);
  }

  [Fact]
  public void AddTool_DefaultsToEnabled()
  {
    var sut = NewServer();

    var tool = sut.AddTool("read_file", null);

    Assert.True(tool.IsEnabled);
  }

  [Fact]
  public void AddTool_CanStartDisabled()
  {
    var sut = NewServer();

    var tool = sut.AddTool("read_file", null, isEnabled: false);

    Assert.False(tool.IsEnabled);
  }

  [Fact]
  public void SetToolEnabled_TogglesTool()
  {
    var sut = NewServer();
    var tool = sut.AddTool("read_file", null);

    sut.SetToolEnabled(tool.Id, false);
    Assert.False(tool.IsEnabled);

    sut.SetToolEnabled(tool.Id, true);
    Assert.True(tool.IsEnabled);
  }

  [Fact]
  public void SetToolEnabled_WhenMissing_Throws()
  {
    var sut = NewServer();

    Assert.Throws<DomainException>(() => sut.SetToolEnabled(McpToolId.CreateNew(), true));
  }

  [Fact]
  public void UpsertDiscoveredTool_NewTool_IsAddedEnabled()
  {
    var sut = NewServer();

    var tool = sut.UpsertDiscoveredTool("  get_issue  ", "Le uma issue");

    Assert.Single(sut.Tools);
    Assert.Equal("get_issue", tool.Name);
    Assert.True(tool.IsEnabled);
  }

  [Fact]
  public void UpsertDiscoveredTool_ExistingTool_UpdatesDescriptionAndPreservesEnabledChoice()
  {
    var sut = NewServer();
    var tool = sut.AddTool("get_issue", "desc antiga");
    sut.SetToolEnabled(tool.Id, false);

    var upserted = sut.UpsertDiscoveredTool("GET_ISSUE", "desc nova");

    Assert.Same(tool, upserted);
    Assert.Single(sut.Tools);
    Assert.Equal("desc nova", tool.Description);
    Assert.False(tool.IsEnabled);
  }

  [Fact]
  public void UpsertDiscoveredTool_BlankDescription_KeepsExistingDescription()
  {
    var sut = NewServer();
    sut.AddTool("get_issue", "desc atual");

    var upserted = sut.UpsertDiscoveredTool("get_issue", "   ");

    Assert.Equal("desc atual", upserted.Description);
  }

  [Fact]
  public void IsToolDisabled_TrueOnlyForRegisteredDisabledTool()
  {
    var sut = NewServer();
    var tool = sut.AddTool("read_file", null);

    Assert.False(sut.IsToolDisabled("read_file"));
    Assert.False(sut.IsToolDisabled("desconhecida"));

    sut.SetToolEnabled(tool.Id, false);

    Assert.True(sut.IsToolDisabled("read_file"));
    Assert.True(sut.IsToolDisabled("  READ_FILE  ".Trim().ToLowerInvariant()));
  }
}
