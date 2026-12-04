using Microsoft.Extensions.Logging.Abstractions;
using PeopleBudget.Orchestrator.Domain.Aggregates.Project;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Infrastructure.Workspace;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Workspace;

public class StepWorkspaceResolverTests : IDisposable
{
  private readonly ISubProjectRepository _subProjects = Substitute.For<ISubProjectRepository>();
  private readonly IUserRepository _users = Substitute.For<IUserRepository>();
  private readonly string _root = Path.Combine(Path.GetTempPath(), "step-workspace-tests", Guid.NewGuid().ToString("N"));
  private readonly User _user = User.CreateGoogle("id", "test@example.com", "Test");
  private readonly SubProject _worker = SubProject.Create("Worker-Products", null, "d", null, "worker-product", Guid.NewGuid());
  private readonly SubProject _management = SubProject.Create("Management", null, "d", null, "management", Guid.NewGuid());
  public StepWorkspaceResolverTests()
  {
    Directory.CreateDirectory(Path.Combine(_root, "worker"));
    Directory.CreateDirectory(Path.Combine(_root, "management"));
    var membership = _user.Projects.Single();
    _worker.AttachProject(membership.ProjectId);
    _management.AttachProject(membership.ProjectId);
    membership.SetSubProjectPaths([SubProjectPath.Create(_worker.Id, Path.Combine(_root, "worker")), SubProjectPath.Create(_management.Id, Path.Combine(_root, "management"))]);
    _subProjects.GetAllAsync(Arg.Any<CancellationToken>()).Returns(new List<SubProject> { _worker, _management });
    _users.GetByIdAsync(_user.Id, Arg.Any<CancellationToken>()).Returns(_user);
  }
  private StepWorkspaceResolver Sut() => new(_subProjects, _users, NullLogger<StepWorkspaceResolver>.Instance);
  private ExecutionWorkspaceInfo Workspace() => new(_root, Path.Combine(_root, "management"), Path.Combine(_root, "management"), "DRHOPERACAO-919", _root, _root);

  [Fact]
  public async Task MissingActivityTargetNeverUsesTheAgentManagementDefault()
  {
    var error = await Assert.ThrowsAsync<DomainException>(() => Sut().ResolveForStepAsync(
      Workspace(), "Management", _user.Id.Value, projectReferences: []));
    Assert.Contains("Selecione o subprojeto", error.Message);
    await _users.DidNotReceiveWithAnyArgs().GetByIdAsync(default!, default);
  }

  [Fact]
  public async Task GenericImplementerCannotStartWithoutAnActivityTarget()
  {
    await Assert.ThrowsAsync<DomainException>(() => Sut().ResolveForStepAsync(
      Workspace(), null, _user.Id.Value, projectReferences: [], requiresRepository: true));
  }

  [Fact]
  public async Task ExistingSelectedSubprojectIsResolvedAgainFromTheOwnersCurrentSettings()
  {
    var workspace = Workspace() with { SubProjectId = _worker.Id.Value };
    var resolved = await Sut().ResolveForStepAsync(workspace, "Management", _user.Id.Value,
      projectReferences: [], projectId: _user.Projects.Single().ProjectId.Value, requiresRepository: true);
    Assert.Equal(Path.Combine(_root,"worker"), resolved!.RepositoryPath);
  }

  [Fact]
  public async Task AnalysisWithoutRepositoryCanKeepItsArtifactWorkspace()
  {
    var workspace = Workspace();
    Assert.Same(workspace, await Sut().ResolveForStepAsync(workspace, null, _user.Id.Value));
  }

  [Fact]
  public async Task EachResolutionReadsTheOwnersCurrentPathInsteadOfRememberingThePreviousDirectory()
  {
    var resolver = Sut();
    await resolver.ResolveForStepAsync(Workspace(), "Management", _user.Id.Value, projectReferences: ["Worker-Products"]);
    var replacement = Directory.CreateDirectory(Path.Combine(_root, "worker-new")).FullName;
    _user.Projects.Single().SetSubProjectPaths([SubProjectPath.Create(_worker.Id, replacement)]);
    var actual = await resolver.ResolveForStepAsync(Workspace(), "Management", _user.Id.Value, projectReferences: ["Worker-Products"]);
    Assert.Equal(replacement, actual!.RepositoryPath);
    await _users.Received(2).GetByIdAsync(_user.Id, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task ActivityTargetWinsOverAgentManagementDefault()
  {
    var workspace = await Sut().ResolveForStepAsync(Workspace(), "Management", _user.Id.Value,
      projectReferences: ["Worker-Products"], projectId: _user.Projects.Single().ProjectId.Value);
    Assert.Equal(Path.Combine(_root, "worker"), workspace!.RepositoryPath);
    Assert.Equal(workspace.RepositoryPath, workspace.SourceRepositoryPath);
    Assert.Equal(_worker.Id.Value, workspace.SubProjectId);
    Assert.Equal("Worker-Products", workspace.SubProjectName);
  }
  [Fact]
  public async Task MissingPortalPathNeverFallsBackToManagement()
  {
    _user.Projects.Single().SetSubProjectPaths([]);
    var error = await Assert.ThrowsAsync<DomainException>(() => Sut().ResolveForStepAsync(Workspace(), "Management", _user.Id.Value, projectReferences: ["Worker-Products"]));
    Assert.Contains("Portal", error.Message);
  }
  [Fact]
  public async Task MissingDirectoryIdentifiesHostInsteadOfRedirecting()
  {
    Directory.Delete(Path.Combine(_root, "worker"));
    var error = await Assert.ThrowsAsync<DomainException>(() => Sut().ResolveForStepAsync(Workspace(), null, _user.Id.Value, projectReferences: ["Worker-Products"]));
    Assert.Contains(Environment.MachineName, error.Message);
    Assert.Contains("Nao sera usado outro repositorio", error.Message);
  }
  [Fact]
  public async Task AmbiguousMultiRepositoryBranchRequiresExplicitTarget()
  {
    await Assert.ThrowsAsync<DomainException>(() => Sut().ResolveForStepAsync(Workspace(), null, _user.Id.Value, projectReferences: ["Worker-Products", "Management"]));
  }
  [Fact]
  public async Task ReviewCanInspectTheSelectedRepositoriesWithoutRedirectingAnImplementer()
  {
    var workspace = Workspace();
    var actual = await Sut().ResolveForStepAsync(workspace, null, _user.Id.Value,
      projectReferences: ["Worker-Products", "Management"], allowMultipleRepositories: true);
    Assert.Equal(workspace.SourceRepositoryPath, actual!.RepositoryPath);
  }
  [Fact]
  public async Task CancellationIsPropagatedInsteadOfStartingInAnotherRepository()
  {
    _subProjects.GetAllAsync(Arg.Any<CancellationToken>()).Returns(Task.FromException<IReadOnlyList<SubProject>>(new OperationCanceledException()));
    await Assert.ThrowsAsync<OperationCanceledException>(() => Sut().ResolveForStepAsync(Workspace(), null, _user.Id.Value, projectReferences: ["Worker-Products"]));
  }
  public void Dispose() => Directory.Delete(_root, true);
}
