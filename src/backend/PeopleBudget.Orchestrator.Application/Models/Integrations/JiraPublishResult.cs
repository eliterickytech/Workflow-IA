using PeopleBudget.Orchestrator.Application.Interfaces.Integrations;
namespace PeopleBudget.Orchestrator.Application.Models.Integrations;

public sealed record JiraPublishResult(bool Ok, string? Message, string? IssueUrl);

public sealed record JiraCommentResult(bool Ok, string? Message, string? CommentId);
