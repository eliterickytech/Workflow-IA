using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Models.Scoping;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Exceptions;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Scoping;

public sealed class SynchronizationProjectScopeTests
{
  [Theory]
  [InlineData(false)]
  [InlineData(true)]
  public async Task NonGlobalCannotSelectAnotherProjectEvenWhenProjectAdministrator(bool projectAdmin)
  {
    var current = Substitute.For<ICurrentUserService>();
    current.IsProjectAdmin.Returns(projectAdmin);
    var active = Guid.NewGuid();
    current.ActiveProjectId.Returns(active);
    current.GetProjectScopeAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>()).Returns(ProjectScope.All);
    await Assert.ThrowsAsync<SharedCatalogForbiddenException>(() => SynchronizationProjectScope.ResolveAsync(current, Guid.NewGuid(), default));
    Assert.Equal(active, await SynchronizationProjectScope.ResolveAsync(current, null, default));
  }

  [Fact]
  public async Task MissingMembershipCannotBeBypassedByAnActiveProjectClaim()
  {
    var current = Substitute.For<ICurrentUserService>();
    current.ActiveProjectId.Returns(Guid.NewGuid());
    current.GetProjectScopeAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>()).Returns(ProjectScope.None);
    await Assert.ThrowsAsync<SharedCatalogForbiddenException>(() => SynchronizationProjectScope.ResolveAsync(current, null, default));
  }

  [Fact]
  public async Task GlobalMaySelectOneProjectWithoutChangingTheSessionProject()
  {
    var current = Substitute.For<ICurrentUserService>();
    var active = Guid.NewGuid();
    var chosen = Guid.NewGuid();
    current.ActiveProjectId.Returns(active);
    current.IsGlobalAdmin.Returns(true);
    current.GetProjectScopeAsync(chosen, Arg.Any<CancellationToken>()).Returns(ProjectScope.Of([chosen]));
    Assert.Equal(chosen, await SynchronizationProjectScope.ResolveAsync(current, chosen, default));
    Assert.Equal(active, current.ActiveProjectId);
  }
}
