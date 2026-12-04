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

/// <summary>
/// RIC-281: o tracker e o repositorio sao do PROJETO. O perfil do projeto vem do cadastro dele;
/// o perfil do usuario reusa o do projeto e so cai na configuracao pessoal quando o projeto
/// nao declarou.
/// </summary>
public class ProjectCapabilityProfileResolverTests
{
  private readonly IProjectRepository _projects = Substitute.For<IProjectRepository>();
  private readonly IUserRepository _users = Substitute.For<IUserRepository>();
  private readonly IUserLlmGrants _grants = Substitute.For<IUserLlmGrants>();
  private readonly ProjectAggregate _project;

  public ProjectCapabilityProfileResolverTests()
  {
    _project = ProjectAggregate.Create("WorkflowAI", "workflowai", "d", Guid.NewGuid());
    _projects.GetByIdAsync(Arg.Any<ProjectId>(), Arg.Any<CancellationToken>()).Returns(_project);
    _grants.ForUserAsync(Arg.Any<Guid>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>()).Returns(new List<LlmGrant>());
    _users.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns((UserAggregate?)null);
  }

  private ProjectCapabilityProfileResolver ProjectResolver()
    => new(_projects, NullLogger<ProjectCapabilityProfileResolver>.Instance);

  private UserCapabilityProfileResolver UserResolver()
    => new(_users, _projects, _grants, NullLogger<UserCapabilityProfileResolver>.Instance);

  [Fact]
  public async Task ProjetoComTrackerERepositorio_PerfilTrazOsTres()
  {
    _project.SetCapabilities(ETrackerProvider.Linear, ERepositoryProvider.AzureDevOps, Guid.NewGuid());

    var profile = await ProjectResolver().ResolveAsync(_project.Id.Value);

    Assert.True(profile.Has("project:workflowai"));
    Assert.True(profile.Has("tracker:linear"));
    Assert.True(profile.Has("repository:azuredevops"));
  }

  [Fact]
  public async Task ProjetoSemDeclaracao_PerfilSoTemOSlug()
  {
    var profile = await ProjectResolver().ResolveAsync(_project.Id.Value);

    Assert.True(profile.Has("project:workflowai"));
    Assert.Empty(profile.ValuesOf("tracker"));
  }

  [Fact]
  public async Task ProjetoInexistente_PerfilVazio()
  {
    _projects.GetByIdAsync(Arg.Any<ProjectId>(), Arg.Any<CancellationToken>()).Returns((ProjectAggregate?)null);

    var profile = await ProjectResolver().ResolveAsync(Guid.NewGuid());

    Assert.Empty(profile.ValuesOf("project"));
  }

  /// <summary>O projeto declara Jira; o membro configurou Linear na conta pessoal. Vale o projeto.</summary>
  [Fact]
  public async Task PerfilDoUsuario_TrackerDoProjetoVenceOPessoal()
  {
    _project.SetCapabilities(ETrackerProvider.Jira, null, Guid.NewGuid());
    var membership = UserProjectMembership.Create(_project.Id, "u@x.com", "hash", null, "U");
    membership.UpdateSettings(MembershipSettings.Create(
      TrackerCredentials.Create(ETrackerProvider.Linear, "u", "https://linear.app", null, null, "pat-cifrado", "1234"),
      null));
    var user = UserAggregate.CreateWithMembership(membership);
    _users.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);

    var profile = await UserResolver().ResolveAsync(user.Id.Value, _project.Id.Value);

    Assert.True(profile.Has("tracker:jira"));
    Assert.False(profile.Has("tracker:linear"));
  }

  /// <summary>Projeto sem declaracao: a configuracao pessoal continua valendo (compatibilidade).</summary>
  [Fact]
  public async Task PerfilDoUsuario_SemDeclaracaoDoProjeto_CaiNaConfiguracaoPessoal()
  {
    var membership = UserProjectMembership.Create(_project.Id, "u@x.com", "hash", null, "U");
    membership.UpdateSettings(MembershipSettings.Create(
      TrackerCredentials.Create(ETrackerProvider.Linear, "u", "https://linear.app", null, null, "pat-cifrado", "1234"),
      null));
    var user = UserAggregate.CreateWithMembership(membership);
    _users.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);

    var profile = await UserResolver().ResolveAsync(user.Id.Value, _project.Id.Value);

    Assert.True(profile.Has("tracker:linear"));
  }
}
