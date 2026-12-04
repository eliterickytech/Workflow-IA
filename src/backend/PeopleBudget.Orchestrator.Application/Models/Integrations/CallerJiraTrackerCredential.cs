using PeopleBudget.Orchestrator.Application.Interfaces.Integrations;
namespace PeopleBudget.Orchestrator.Application.Models.Integrations;

/// <summary>Credencial de Jira ja resolvida do cadastro pessoal (host + PAT em
/// claro, so em memoria).</summary>
public sealed record CallerJiraTrackerCredential(string Host, string Token);
