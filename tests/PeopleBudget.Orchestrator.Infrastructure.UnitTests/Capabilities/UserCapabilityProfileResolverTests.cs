using Microsoft.Extensions.Logging.Abstractions;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Infrastructure.Capabilities;
using ProjectAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Project.Project;
using UserAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.User.User;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Capabilities;

/// <summary>RIC-201: o perfil sai do BANCO (tracker/repositorio de Configuracao
/// pessoal, slug do projeto e harnesses liberados). Falha na resolucao degrada
/// para perfil vazio (so universais), nunca derruba o chamador.</summary>
public class UserCapabilityProfileResolverTests
{
  private readonly IUserRepository _users = Substitute.For<IUserRepository>();
  private readonly IProjectRepository _projects = Substitute.For<IProjectRepository>();
  private readonly IUserLlmGrants _grants = Substitute.For<IUserLlmGrants>();

  private readonly Guid _userId = Guid.NewGuid();
  private readonly Guid _projectId = Guid.NewGuid();

  public UserCapabilityProfileResolverTests()
  {
    _grants.ForUserAsync(Arg.Any<Guid>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
      .Returns(new List<LlmGrant>());
    _projects.GetByIdAsync(Arg.Any<ProjectId>(), Arg.Any<CancellationToken>())
      .Returns((ProjectAggregate?)null);
    _users.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>())
      .Returns((UserAggregate?)null);
  }

  private UserCapabilityProfileResolver NewResolver()
    => new(_users, _projects, _grants, NullLogger<UserCapabilityProfileResolver>.Instance);

  private void WithHarnesses(params string[] tools)
    => _grants.ForUserAsync(Arg.Any<Guid>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
        .Returns(tools.Select(tool => new LlmGrant(AiProviderId.CreateNew(), "provider", tool)).ToList());

  [Fact]
  public async Task WithoutUserAndProject_ProfileHasOnlyHarnesses()
  {
    WithHarnesses("claude");

    var profile = await NewResolver().ResolveAsync(_userId, _projectId);

    Assert.True(profile.Has("harness:claude"));
    Assert.Empty(profile.ValuesOf("tracker"));
    Assert.Empty(profile.ValuesOf("repository"));
  }

  [Fact]
  public async Task WhenRepositoryThrows_DegradesToEmptyProfile()
  {
    _users.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>())
      .Returns<UserAggregate?>(_ => throw new InvalidOperationException("mongo fora do ar"));

    var profile = await NewResolver().ResolveAsync(_userId, _projectId);

    Assert.Empty(profile.Capabilities);
  }

  [Fact]
  public async Task HarnessesAreDeduplicatedAndPrefixed()
  {
    WithHarnesses("claude", "CLAUDE", "copilot");

    var profile = await NewResolver().ResolveAsync(_userId, _projectId);

    Assert.Equal(2, profile.ValuesOf("harness").Count);
    Assert.True(profile.Has("harness:claude"));
    Assert.True(profile.Has("harness:copilot"));
  }
}
