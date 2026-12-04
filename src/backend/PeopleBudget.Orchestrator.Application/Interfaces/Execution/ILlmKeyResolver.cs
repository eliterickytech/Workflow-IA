using PeopleBudget.Orchestrator.Domain.Aggregates.Agent;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Application.Models.Execution;

namespace PeopleBudget.Orchestrator.Application.Interfaces.Execution;

public interface ILlmKeyResolver
{
  Task<ResolvedLlmConfig> ResolveAsync(
    Agent agent,
    User? user,
    AiProviderId? providerOverrideId = null,
    CancellationToken ct = default);
}
