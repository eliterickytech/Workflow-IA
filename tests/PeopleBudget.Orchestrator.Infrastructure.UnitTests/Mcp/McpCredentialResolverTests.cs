using Microsoft.Extensions.Logging.Abstractions;
using PeopleBudget.Orchestrator.Application.Interfaces.Integrations;
using PeopleBudget.Orchestrator.Application.Interfaces.Security;
using PeopleBudget.Orchestrator.Domain.Aggregates.McpServer;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Infrastructure.Mcp.Client;
using PeopleBudget.Orchestrator.Shared.Integrations;
using McpServerAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.McpServer.McpServer;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Mcp;

/// <summary>
/// A credencial de um MCP vem sempre do banco: o token que o usuario cadastrou para o MCP ou, sem
/// ele, a integracao declarada como fallback. Sem nenhum dos dois, o motivo volta e o servidor nao sobe.
/// </summary>
public class McpCredentialResolverTests
{
  private readonly IUserRepository _users = Substitute.For<IUserRepository>();
  private readonly ISecretProtector _secrets = Substitute.For<ISecretProtector>();
  private readonly IIntegrationCredentialProvider _integrations = Substitute.For<IIntegrationCredentialProvider>();
  private readonly ProjectId _project = ProjectId.CreateNew();

  public McpCredentialResolverTests()
  {
    _secrets.Unprotect(Arg.Any<string>()).Returns(call => call.Arg<string>().Replace("cifrado:", string.Empty));
  }

  private McpCredentialResolver Resolver() => new(_users, _secrets, _integrations, NullLogger<McpCredentialResolver>.Instance);

  private static McpServerAggregate AzureDevOps()
  {
    var server = McpServerAggregate.Create("azure-devops", "stdio", "npx -y @azure-devops/mcp totvstfs --authentication pat");
    server.SetAuth(McpServerAuth.UserToken(
      envVar: "PERSONAL_ACCESS_TOKEN", encoding: EMcpTokenEncoding.BasicColonBase64,
      fallbackIntegration: "azure-devops", helpUrl: "https://dev.azure.com/totvstfs/_usersSettings/tokens"));
    return server;
  }

  private User UserWith(params UserMcpServerRef[] refs)
  {
    var membership = UserProjectMembership.Create(_project, "dev@totvs.com.br", null, null, "Dev");
    membership.SetMcpServers(refs);
    var user = User.CreateWithMembership(membership);
    _users.GetByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);
    return user;
  }

  [Fact]
  public async Task ServidorSemToken_NaoPedeCredencial()
  {
    var server = McpServerAggregate.Create("drawio", "stdio", "npx -y @drawio/mcp");

    var resolution = await Resolver().ResolveAsync(Guid.NewGuid(), server);

    Assert.Null(resolution.Credential);
    Assert.False(resolution.IsMissing);
  }

  [Fact]
  public async Task TokenDoMcp_VemDoBanco()
  {
    var server = AzureDevOps();
    var user = UserWith(UserMcpServerRef.Create(server.Id, "cifrado:pat-do-mcp", "-mcp"));

    var resolution = await Resolver().ResolveAsync(user.Id.Value, server);

    Assert.Equal("pat-do-mcp", resolution.Credential!.Token);
    Assert.Equal("mcp", resolution.Credential.Source);
  }

  [Fact]
  public async Task SemTokenDoMcp_UsaAIntegracaoDeclarada()
  {
    var server = AzureDevOps();
    var user = UserWith();
    _integrations.GetAsync("azure-devops", user.Id.Value, _project.Value, Arg.Any<string?>(), Arg.Any<CancellationToken>())
      .Returns(new IntegrationCredentialValues("azure-devops", "https://dev.azure.com/totvstfs", "pat-do-repositorio"));

    var resolution = await Resolver().ResolveAsync(user.Id.Value, server);

    Assert.Equal("pat-do-repositorio", resolution.Credential!.Token);
    Assert.Equal("integration:azure-devops", resolution.Credential.Source);
  }

  [Fact]
  public async Task SemNenhumaCredencial_DevolveOMotivoComOndeGerar()
  {
    var server = AzureDevOps();
    var user = UserWith();

    var resolution = await Resolver().ResolveAsync(user.Id.Value, server);

    Assert.True(resolution.IsMissing);
    Assert.Contains("Configuracao pessoal > MCPs", resolution.Problem);
    Assert.Contains("dev.azure.com/totvstfs/_usersSettings/tokens", resolution.Problem);
  }

  [Fact]
  public async Task TokenVencido_NaoEUsado()
  {
    var server = AzureDevOps();
    var user = UserWith(UserMcpServerRef.Create(server.Id, "cifrado:pat", "-pat", DateTime.Today.AddDays(-1)));

    var resolution = await Resolver().ResolveAsync(user.Id.Value, server);

    Assert.True(resolution.IsMissing);
    Assert.Contains("venceu", resolution.Problem);
  }
}
