using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces.Integrations;
using PeopleBudget.Orchestrator.Application.Models.Integrations;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Application.Queries.Jira;

public record GetJiraIssueQuery(string Key) : IRequest<JiraIssueDto>;

public class GetJiraIssueQueryHandler : IRequestHandler<GetJiraIssueQuery, JiraIssueDto>
{
  private readonly IJiraIssueService _jira;

  public GetJiraIssueQueryHandler(IJiraIssueService jira) => _jira = jira;

  public Task<JiraIssueDto> Handle(GetJiraIssueQuery query, CancellationToken ct)
    => _jira.GetIssueAsync(query.Key, ct);
}
