using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Interfaces.Integrations;
using PeopleBudget.Orchestrator.Application.Queries.DevOps;
using PeopleBudget.Orchestrator.Domain.Aggregates.Configuration;
using PeopleBudget.Orchestrator.Domain.Aggregates.Project;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Shared.Integrations;

namespace PeopleBudget.Orchestrator.Application.UnitTests.DevOps;

/// <summary>PRs por branch de origem para o gate de entrega do harness: credencial do usuario
/// autenticado, lida pelo resolvedor unico, e status que distingue "sem PR" de "nao consultou".</summary>
public class GetPullRequestsBySourceBranchQueryHandlerTests
{
  private readonly ISubProjectRepository _subProjects = Substitute.For<ISubProjectRepository>();
  private readonly IProjectSettingsRepository _projectSettings = Substitute.For<IProjectSettingsRepository>();
  private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();
  private readonly IIntegrationCredentialProvider _credentials = Substitute.For<IIntegrationCredentialProvider>();
  private readonly IPullRequestLookup _lookup = Substitute.For<IPullRequestLookup>();
  private readonly Guid _projectId = Guid.NewGuid();
  private readonly Guid _userId = Guid.NewGuid();

  public GetPullRequestsBySourceBranchQueryHandlerTests()
  {
    var sub = SubProject.Create("Management", "Management", "desc", null, "hr-peoplebudget-management", Guid.NewGuid());
    sub.AttachProject(new ProjectId(_projectId));
    _subProjects.GetAllAsync(Arg.Any<CancellationToken>()).Returns(new[] { sub });
    _projectSettings.GetByProjectAsync(_projectId, Arg.Any<CancellationToken>()).Returns(new ProjectSettings
    {
      ProjectId = _projectId,
      DevOps = new DevOpsSettings { Organization = "https://dev.azure.com/totvstfs", Project = "HR-PeopleBudget" },
    });
    _currentUser.UserId.Returns(_userId);
  }

  private GetPullRequestsBySourceBranchQueryHandler Handler()
    => new(_subProjects, _projectSettings, _currentUser, _credentials, _lookup);

  [Fact]
  public async Task ConsultaComOPatDoUsuarioEDevolveOsPrs()
  {
    _credentials.GetAsync(IntegrationEnvironment.AzureDevOps, _userId, _projectId, IntegrationRoles.Repository, Arg.Any<CancellationToken>())
      .Returns(new IntegrationCredentialValues(IntegrationEnvironment.AzureDevOps, "https://dev.azure.com/totvstfs", "pat-do-usuario"));
    _lookup.FindBySourceBranchAsync(Arg.Any<PullRequestLookupRequest>(), Arg.Any<CancellationToken>())
      .Returns(new PullRequestLookupResult([new PullRequestSummary(7, "active", "DRHOPERACAO-941", "master", null)]));

    var result = await Handler().Handle(
      new GetPullRequestsBySourceBranchQuery("hr-peoplebudget-management", "refs/heads/DRHOPERACAO-941"), CancellationToken.None);

    Assert.Equal(PullRequestLookupStatus.Ok, result.Status);
    Assert.Equal("master", Assert.Single(result.PullRequests).TargetBranch);
    await _lookup.Received(1).FindBySourceBranchAsync(
      Arg.Is<PullRequestLookupRequest>(r => r.Pat == "pat-do-usuario" && r.SourceBranch == "DRHOPERACAO-941"
        && r.Project == "HR-PeopleBudget" && r.Repository == "hr-peoplebudget-management"),
      Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task SemPat_NaoConsultaEDizOMotivo()
  {
    var result = await Handler().Handle(
      new GetPullRequestsBySourceBranchQuery("hr-peoplebudget-management", "DRHOPERACAO-941"), CancellationToken.None);

    Assert.Equal(PullRequestLookupStatus.NoCredential, result.Status);
    await _lookup.DidNotReceiveWithAnyArgs().FindBySourceBranchAsync(default!, default);
  }

  [Fact]
  public async Task FalhaDoProvedor_ViraProviderError()
  {
    _credentials.GetAsync(default!, default, default, default, default).ReturnsForAnyArgs(
      new IntegrationCredentialValues(IntegrationEnvironment.AzureDevOps, "https://dev.azure.com/totvstfs", "pat"));
    _lookup.FindBySourceBranchAsync(Arg.Any<PullRequestLookupRequest>(), Arg.Any<CancellationToken>())
      .Returns(new PullRequestLookupResult([], "Azure DevOps respondeu 503."));

    var result = await Handler().Handle(
      new GetPullRequestsBySourceBranchQuery("hr-peoplebudget-management", "DRHOPERACAO-941"), CancellationToken.None);

    Assert.Equal(PullRequestLookupStatus.ProviderError, result.Status);
  }

  [Fact]
  public async Task RepositorioDesconhecido()
  {
    var result = await Handler().Handle(
      new GetPullRequestsBySourceBranchQuery("outro-repo", "DRHOPERACAO-941"), CancellationToken.None);

    Assert.Equal(PullRequestLookupStatus.UnknownRepository, result.Status);
  }
}
