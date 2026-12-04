using System.Reflection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.DependencyInjection;
using PeopleBudget.Orchestrator.Infrastructure.Mcp.Native;
using PeopleBudget.Orchestrator.Application.Interfaces.Mcp;
using PeopleBudget.Orchestrator.Application.Models.Mcp;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.Specifications;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
// Aliases para os tipos cujos namespaces homonimos causariam CS0118.
using SkillAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Skill.Skill;
using SkillParameterVo = PeopleBudget.Orchestrator.Domain.Aggregates.Skill.SkillParameter;
using McpServerAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.McpServer.McpServer;
using PeopleBudget.Orchestrator.Infrastructure.Mcp.Client;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Mcp;

// Cobre a orquestracao do MCPClient: selecao de skill, politicas de acesso
// (write/servers permitidos), defaults de parametro, resolucao de autenticacao,
// mapeamento do resultado e o caminho de servidor direto. O transporte (stdio) e
// forcado a "servidor nao encontrado" para nao spawnar processo.
public class MCPClientTests
{
  private readonly ISkillRepository _skillRepo = Substitute.For<ISkillRepository>();
  private readonly IMcpServerRepository _serverRepo = Substitute.For<IMcpServerRepository>();
  private readonly IUserRepository _userRepo = Substitute.For<IUserRepository>();

  private readonly IMcpCredentialResolver _credentials = NotRequiredResolver();

  private static IMcpCredentialResolver NotRequiredResolver()
  {
    var resolver = Substitute.For<IMcpCredentialResolver>();
    resolver.ResolveAsync(Arg.Any<Guid>(), Arg.Any<McpServerAggregate>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
      .Returns(McpCredentialResolution.NotRequired);
    return resolver;
  }

  private MCPClient NewClient(
    Application.Interfaces.Security.ISecretProtector? secretProtector = null)
  {
    var protector = secretProtector ?? Substitute.For<Application.Interfaces.Security.ISecretProtector>();
    var transport = new InProcessMcpTransportClient(new ServiceCollection().AddSingleton<INativeMcpToolHost>(new NativeOrchestratorMcpToolHost([])).BuildServiceProvider());
    var factory = new MCPClientFactory(
      _serverRepo, transport, protector, Substitute.For<ILogger<MCPClientFactory>>());
    return new MCPClient(
      _skillRepo, _serverRepo, _userRepo, factory, _credentials, Substitute.For<ILogger<MCPClient>>());
  }

  private void SetupSkills(params SkillAggregate[] skills)
    => _skillRepo.FindAsync(Arg.Any<ISpecification<SkillAggregate>>(), Arg.Any<CancellationToken>())
        .Returns(skills.ToList());

  private static SkillAggregate NewSkill(string name, string? server, string? tool)
  {
    var skill = SkillAggregate.Create(name, "desc", ESkillCategory.Knowledge, Guid.NewGuid());
    if (server is not null || tool is not null)
      skill.ConfigureMCP(server!, tool!);
    return skill;
  }


  // ==== InvokeToolAsync: caminho da skill ====

  [Fact]
  public async Task InvokeToolAsync_WhenSkillConfigured_MapsResultWithAccessAndAuth()
  {
    SetupSkills(NewSkill("GetThing", "filesystem", "get_thing"));
    _serverRepo.GetByNameAsync("filesystem", Arg.Any<CancellationToken>()).Returns((McpServerAggregate?)null);

    var result = await NewClient().InvokeToolAsync("GetThing", new Dictionary<string, object>());

    Assert.False(result.Success);                 // servidor nao encontrado no factory
    Assert.Equal("read", result.AccessMode);      // resolvido de get_thing
    Assert.Equal("filesystem", result.ServerName);
    Assert.Equal("none", result.AuthenticationSource); // sem UserId no contexto
  }

  [Fact]
  public async Task InvokeToolAsync_WhenSkillNotFullyConfigured_ReturnsConfigError()
  {
    // Skill "matcha" pelo nome mas o MCPToolName esta vazio.
    SetupSkills(NewSkill("HalfSkill", "filesystem", ""));

    var result = await NewClient().InvokeToolAsync("HalfSkill", new Dictionary<string, object>());

    Assert.False(result.Success);
    Assert.Contains("not fully configured", result.Error, StringComparison.OrdinalIgnoreCase);
  }

  [Fact]
  public async Task InvokeToolAsync_WhenWriteToolWithoutAllowWrite_IsDenied()
  {
    SetupSkills(NewSkill("CreateThing", "srv", "create_it"));

    var result = await NewClient().InvokeToolAsync(
      "CreateThing", new Dictionary<string, object>(), context: new MCPInvocationContext(AllowWrite: false));

    Assert.False(result.Success);
    Assert.Equal("write", result.AccessMode);
    Assert.Contains("requires write access", result.Error, StringComparison.OrdinalIgnoreCase);
  }

  [Fact]
  public async Task InvokeToolAsync_WhenServerNotInAllowList_IsDenied()
  {
    SetupSkills(NewSkill("GetIt", "srv", "get_it"));

    var result = await NewClient().InvokeToolAsync(
      "GetIt", new Dictionary<string, object>(),
      context: new MCPInvocationContext(AllowedServers: new[] { "other" }));

    Assert.False(result.Success);
    Assert.Contains("is not allowed", result.Error, StringComparison.OrdinalIgnoreCase);
  }

  [Fact]
  public async Task InvokeToolAsync_ResolvesAuthenticationFromUser()
  {
    SetupSkills(NewSkill("GetThing", "filesystem", "get_thing"));
    _serverRepo.GetByNameAsync("filesystem", Arg.Any<CancellationToken>()).Returns((McpServerAggregate?)null);
    var user = PeopleBudget.Orchestrator.Domain.Aggregates.User.User.CreateLocal("dev@totvs.com.br", "Dev", "hash");
    _userRepo.GetByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);

    var result = await NewClient().InvokeToolAsync(
      "GetThing", new Dictionary<string, object>(),
      context: new MCPInvocationContext(UserId: user.Id));

    Assert.Equal("user:dev@totvs.com.br", result.AuthenticationSource);
  }

  /// <summary>Servidor que pede token e o usuario nao tem: a chamada volta com o motivo e o
  /// servidor nao sobe (sem PAT o azure-devops ficava esperando login no navegador).</summary>
  [Fact]
  public async Task InvokeToolAsync_ServidorPedeTokenEUsuarioNaoTem_DevolveMotivo()
  {
    SetupSkills(NewSkill("GetItem", "azure-devops", "wit_get_work_item"));
    var server = McpServerAggregate.Create("azure-devops", "stdio", "npx -y @azure-devops/mcp totvstfs --authentication pat");
    server.SetAuth(Domain.Aggregates.McpServer.McpServerAuth.UserToken(envVar: "PERSONAL_ACCESS_TOKEN"));
    _serverRepo.GetByNameAsync("azure-devops", Arg.Any<CancellationToken>()).Returns(server);
    var user = PeopleBudget.Orchestrator.Domain.Aggregates.User.User.CreateLocal("dev@totvs.com.br", "Dev", "hash");
    _userRepo.GetByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);
    _credentials.ResolveAsync(user.Id.Value, server, Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
      .Returns(new McpCredentialResolution(null, "O MCP 'azure-devops' precisa do seu token"));

    var result = await NewClient().InvokeToolAsync(
      "GetItem", new Dictionary<string, object>(),
      context: new MCPInvocationContext(UserId: user.Id));

    Assert.False(result.Success);
    Assert.Contains("precisa do seu token", result.Error);
  }

  [Fact]
  public async Task InvokeToolAsync_SelectSkill_HonorsAllowedTools()
  {
    // Duas skills batem pelo MCPToolName; AllowedTools filtra para SkillB.
    SetupSkills(
      NewSkill("SkillA", "serverA", "shared_tool"),
      NewSkill("SkillB", "serverB", "shared_tool"));
    _serverRepo.GetByNameAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns((McpServerAggregate?)null);

    var result = await NewClient().InvokeToolAsync(
      "shared_tool", new Dictionary<string, object>(),
      context: new MCPInvocationContext(AllowedTools: new[] { "SkillB" }, AllowWrite: true));

    Assert.Equal("serverB", result.ServerName);
  }

  // ==== InvokeToolAsync: caminho de servidor direto ====

  [Fact]
  public async Task InvokeToolAsync_WhenNoSkillButDirectServerTool_RoutesToDirectServer()
  {
    SetupSkills(); // nenhuma skill
    var server = McpServerAggregate.Create("directsrv", "stdio", "cmd");
    server.AddTool("direct_tool", "desc");
    _serverRepo.GetAllAsync(Arg.Any<CancellationToken>())
      .Returns(new List<McpServerAggregate> { server });
    _serverRepo.GetByNameAsync("directsrv", Arg.Any<CancellationToken>()).Returns((McpServerAggregate?)null);

    var result = await NewClient().InvokeToolAsync("direct_tool", new Dictionary<string, object>());

    Assert.False(result.Success);           // factory nao acha o servidor -> nao spawna
    Assert.Equal("direct_tool", result.ToolName);
  }

  [Fact]
  public async Task InvokeToolAsync_WhenToolNotFoundAnywhere_ReturnsNotFound()
  {
    SetupSkills();
    _serverRepo.GetAllAsync(Arg.Any<CancellationToken>())
      .Returns(new List<McpServerAggregate>());

    var result = await NewClient().InvokeToolAsync("ghost_tool", new Dictionary<string, object>());

    Assert.False(result.Success);
    Assert.Contains("was not found", result.Error, StringComparison.OrdinalIgnoreCase);
    Assert.Equal("ghost_tool", result.ToolName);
  }

  // ==== ApplyParameterDefaults (privado, puro) ====

  [Fact]
  public void ApplyParameterDefaults_InjectsMissingDefaultsAndPreservesExisting()
  {
    var given = new Dictionary<string, object> { ["PATH"] = "explicito" };
    var skillParams = new List<SkillParameterVo>
    {
      new("path", "string", true, "default-path"),  // ja existe (case-insensitive) -> preserva
      new("depth", "int", false, "3"),              // ausente + default -> injeta
      new("noDefault", "string", false, null)       // sem default -> ignora
    };

    var prepared = ApplyParameterDefaults(given, skillParams);

    Assert.Equal("explicito", prepared["PATH"]);    // nao sobrescreve
    Assert.Equal("3", prepared["depth"]);           // injetado
    Assert.False(prepared.ContainsKey("noDefault"));
  }

  private static Dictionary<string, object> ApplyParameterDefaults(
    Dictionary<string, object> parameters, IReadOnlyCollection<SkillParameterVo> skillParameters)
    => (Dictionary<string, object>)typeof(MCPClient)
        .GetMethod("ApplyParameterDefaults", BindingFlags.NonPublic | BindingFlags.Static)!
        .Invoke(null, new object[] { parameters, skillParameters })!;

}
