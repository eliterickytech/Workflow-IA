using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute.ExceptionExtensions;
using PeopleBudget.Orchestrator.API.Controllers.Integrations;
using PeopleBudget.Orchestrator.Application.Queries.SprintPanel;

namespace PeopleBudget.Orchestrator.IntegrationTests.Controllers;

public class SprintPanelControllerTests
{
  [Theory]
  [InlineData("admin")]
  [InlineData("developer")]
  public async Task ConsultasPreservamIdentidadeDoUsuarioInclusiveAdministrador(string role)
  {
    var mediator = Substitute.For<IMediator>();
    var userId = Guid.NewGuid().ToString();
    var controller = Create(mediator, userId, role);
    var projectId = Guid.NewGuid();

    await controller.Get(projectId.ToString(), null, null, null);
    await controller.Sprints(projectId.ToString());
    await controller.IssueHistory(projectId.ToString(), "ABC-1");

    await mediator.Received().Send(Arg.Is<GetSprintPanelQuery>(q => q.UserId == userId && q.ProjectId == projectId), Arg.Any<CancellationToken>());
    await mediator.Received().Send(Arg.Is<GetSprintOptionsQuery>(q => q.UserId == userId && q.ProjectId == projectId), Arg.Any<CancellationToken>());
    await mediator.Received().Send(Arg.Is<GetIssueHistoryQuery>(q => q.UserId == userId && q.ProjectId == projectId), Arg.Any<CancellationToken>());
  }

  [Theory]
  [InlineData(false)]
  [InlineData(true)]
  public async Task CredencialDoJiraNaoInvalidaSessaoDoPortal(bool expired)
  {
    var mediator = Substitute.For<IMediator>();
    var error = new TrackerCredentialException("Verifique o tracker.", expired);
    mediator.Send(Arg.Any<GetSprintPanelQuery>(), Arg.Any<CancellationToken>()).ThrowsAsync(error);
    mediator.Send(Arg.Any<GetSprintOptionsQuery>(), Arg.Any<CancellationToken>()).ThrowsAsync(error);
    mediator.Send(Arg.Any<GetIssueHistoryQuery>(), Arg.Any<CancellationToken>()).ThrowsAsync(error);
    var controller = Create(mediator, Guid.NewGuid().ToString(), "admin");
    var project = Guid.NewGuid().ToString();

    var panel = await controller.Get(project, null, null, null);
    var sprints = await controller.Sprints(project);
    var history = await controller.IssueHistory(project, "ABC-1");

    foreach (var result in new[] { panel.Result, sprints.Result, history.Result })
      Assert.Equal(StatusCodes.Status424FailedDependency, Assert.IsType<ObjectResult>(result).StatusCode);
  }

  [Theory]
  [InlineData(504)]
  [InlineData(502)]
  public async Task FalhaDeConexaoRetornaErroDoTracker(int status)
  {
    var mediator = Substitute.For<IMediator>();
    Exception error = status == 504 ? new TaskCanceledException() : new HttpRequestException();
    mediator.Send(Arg.Any<GetSprintPanelQuery>(), Arg.Any<CancellationToken>()).ThrowsAsync(error);
    mediator.Send(Arg.Any<GetSprintOptionsQuery>(), Arg.Any<CancellationToken>()).ThrowsAsync(error);
    mediator.Send(Arg.Any<GetIssueHistoryQuery>(), Arg.Any<CancellationToken>()).ThrowsAsync(error);
    var controller = Create(mediator, Guid.NewGuid().ToString(), "admin");
    var project = Guid.NewGuid().ToString();

    var panel = await controller.Get(project, null, null, null);
    var sprints = await controller.Sprints(project);
    var history = await controller.IssueHistory(project, "ABC-1");

    foreach (var result in new[] { panel.Result, sprints.Result, history.Result })
      Assert.Equal(status, Assert.IsType<ObjectResult>(result).StatusCode);
  }

  [Fact]
  public async Task CancelamentoDoUsuarioNaoViraTimeoutDoJira()
  {
    var mediator = Substitute.For<IMediator>();
    using var cts = new CancellationTokenSource();
    cts.Cancel();
    mediator.Send(Arg.Any<GetSprintPanelQuery>(), cts.Token).ThrowsAsync(new OperationCanceledException(cts.Token));
    var controller = Create(mediator, Guid.NewGuid().ToString(), "admin");

    await Assert.ThrowsAsync<OperationCanceledException>(() =>
      controller.Get(Guid.NewGuid().ToString(), null, null, null, ct: cts.Token));
  }

  private static SprintPanelController Create(IMediator mediator, string userId, string role)
    => new(mediator)
    {
      ControllerContext = new ControllerContext
      {
        HttpContext = new DefaultHttpContext
        {
          User = new ClaimsPrincipal(new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier, userId), new Claim(ClaimTypes.Role, role)
          ], "test"))
        }
      }
    };
}
