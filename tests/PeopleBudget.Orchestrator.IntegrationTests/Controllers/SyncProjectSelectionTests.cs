using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using PeopleBudget.Orchestrator.API.Controllers.Sync;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Models.Scoping;
using PeopleBudget.Orchestrator.Application.Queries.CatalogSync;
using PeopleBudget.Orchestrator.Domain.Exceptions;

namespace PeopleBudget.Orchestrator.IntegrationTests.Controllers;

public sealed class SyncProjectSelectionTests
{
  [Fact]
  public async Task GlobalCatalogStatusAndApplyUseTheSameSingleProject()
  {
    var current = Substitute.For<ICurrentUserService>();
    current.IsGlobalAdmin.Returns(true);
    var selected = Guid.NewGuid();
    current.GetProjectScopeAsync(selected, Arg.Any<CancellationToken>()).Returns(ProjectScope.Of([selected]));
    var mediator = Substitute.For<IMediator>();
    var controller = new CatalogSyncController(mediator, current) { ControllerContext = new() { HttpContext = new DefaultHttpContext() } };
    controller.HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString())]));
    await controller.Status(default, selected);
    await controller.Run(new("apply", selected), default);
    await mediator.Received(1).Send(Arg.Is<GetCatalogSyncStatusQuery>(q => q.Scope.ProjectId == selected && q.Scope.AccessibleProjectIds!.SequenceEqual(new[] { selected })), Arg.Any<CancellationToken>());
    await mediator.Received(1).Send(Arg.Is<PeopleBudget.Orchestrator.Application.Commands.CatalogSync.RunCatalogSyncCommand>(q => q.Scope.ProjectId == selected && q.Scope.AccessibleProjectIds!.SequenceEqual(new[] { selected })), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task ProjectAdminCannotForgeAnotherProjectForEnvironmentOrCatalog()
  {
    var current = Substitute.For<ICurrentUserService>();
    current.UserId.Returns(Guid.NewGuid()); current.ActiveProjectId.Returns(Guid.NewGuid());
    current.IsProjectAdmin.Returns(true);
    var mediator = Substitute.For<IMediator>();
    var environment = new EnvironmentSyncController(mediator, current);
    var catalog = new CatalogSyncController(mediator, current);
    var foreign = Guid.NewGuid();
    await Assert.ThrowsAsync<SharedCatalogForbiddenException>(() => environment.Run(default, foreign));
    await Assert.ThrowsAsync<SharedCatalogForbiddenException>(() => catalog.Run(new("apply", foreign), default));
    Assert.Empty(mediator.ReceivedCalls());
  }
}
