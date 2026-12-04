using PeopleBudget.Orchestrator.Application.Interfaces.Integrations;
using PeopleBudget.Orchestrator.Application.Models.Integrations;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Queries.Jira;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Jira;

// Cobre a query de issue do Jira: passthrough para o IJiraIssueService com a key.
public class JiraHandlersTests
{
  [Fact]
  public async Task GetIssue_DelegatesToServiceWithKey()
  {
    var service = Substitute.For<IJiraIssueService>();
    var issue = new JiraIssueDto("DRH-1", "Titulo", "desc", "Sprint 1", "In Progress", 5m);
    service.GetIssueAsync("DRH-1", Arg.Any<CancellationToken>()).Returns(issue);
    var handler = new GetJiraIssueQueryHandler(service);

    var res = await handler.Handle(new GetJiraIssueQuery("DRH-1"), CancellationToken.None);

    Assert.Same(issue, res);
    await service.Received(1).GetIssueAsync("DRH-1", Arg.Any<CancellationToken>());
  }
}
