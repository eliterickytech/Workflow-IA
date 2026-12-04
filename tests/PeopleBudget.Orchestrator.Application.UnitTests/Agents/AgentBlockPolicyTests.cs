using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Exceptions;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Agents;

/// <summary>Matriz de autorizacao dos blocos overlay (RIC-97): global admin /
/// project admin / demais perfis x bloco shared / do projeto / de outro projeto.</summary>
public class AgentBlockPolicyTests
{
  private static ICurrentUserService User(bool globalAdmin, bool projectAdmin, Guid? activeProject)
  {
    var user = Substitute.For<ICurrentUserService>();
    user.IsGlobalAdmin.Returns(globalAdmin);
    user.IsProjectAdmin.Returns(projectAdmin);
    user.ActiveProjectId.Returns(activeProject);
    return user;
  }

  [Fact]
  public void ResolveTarget_GlobalAdmin_HonorsRequested_NullMeansShared()
  {
    var requested = Guid.NewGuid();
    var sut = User(globalAdmin: true, projectAdmin: false, activeProject: null);

    Assert.Equal(requested, AgentBlockPolicy.ResolveTargetProjectId(sut, requested));
    Assert.Null(AgentBlockPolicy.ResolveTargetProjectId(sut, null));
  }

  [Fact]
  public void ResolveTarget_ProjectAdmin_IgnoresRequested_StampsActiveProject()
  {
    var active = Guid.NewGuid();
    var sut = User(globalAdmin: false, projectAdmin: true, activeProject: active);

    Assert.Equal(active, AgentBlockPolicy.ResolveTargetProjectId(sut, Guid.NewGuid()));
    Assert.Equal(active, AgentBlockPolicy.ResolveTargetProjectId(sut, null));
  }

  [Fact]
  public void ResolveTarget_ProjectAdminWithoutActiveProject_Throws()
  {
    var sut = User(globalAdmin: false, projectAdmin: true, activeProject: null);

    Assert.Throws<SharedCatalogForbiddenException>(
      () => AgentBlockPolicy.ResolveTargetProjectId(sut, null));
  }

  [Fact]
  public void ResolveTarget_NonAdmin_Throws()
  {
    var sut = User(globalAdmin: false, projectAdmin: false, activeProject: Guid.NewGuid());

    Assert.Throws<SharedCatalogForbiddenException>(
      () => AgentBlockPolicy.ResolveTargetProjectId(sut, null));
  }

  [Fact]
  public void EnsureCanMutate_SharedBlock_OnlyGlobalAdmin()
  {
    var projectAdmin = User(globalAdmin: false, projectAdmin: true, activeProject: Guid.NewGuid());
    var globalAdmin = User(globalAdmin: true, projectAdmin: false, activeProject: null);

    Assert.Throws<SharedCatalogForbiddenException>(
      () => AgentBlockPolicy.EnsureCanMutate(projectAdmin, null));
    AgentBlockPolicy.EnsureCanMutate(globalAdmin, null);
  }

  [Fact]
  public void EnsureCanMutate_OwnProjectBlock_ProjectAdminAllowed()
  {
    var active = Guid.NewGuid();
    var sut = User(globalAdmin: false, projectAdmin: true, activeProject: active);

    AgentBlockPolicy.EnsureCanMutate(sut, active);
  }

  [Fact]
  public void EnsureCanMutate_ForeignProjectBlock_Throws()
  {
    var sut = User(globalAdmin: false, projectAdmin: true, activeProject: Guid.NewGuid());

    Assert.Throws<SharedCatalogForbiddenException>(
      () => AgentBlockPolicy.EnsureCanMutate(sut, Guid.NewGuid()));
  }

  [Fact]
  public void EnsureCanMutate_NonAdmin_AlwaysThrows()
  {
    var project = Guid.NewGuid();
    var sut = User(globalAdmin: false, projectAdmin: false, activeProject: project);

    Assert.Throws<SharedCatalogForbiddenException>(
      () => AgentBlockPolicy.EnsureCanMutate(sut, project));
  }
}
