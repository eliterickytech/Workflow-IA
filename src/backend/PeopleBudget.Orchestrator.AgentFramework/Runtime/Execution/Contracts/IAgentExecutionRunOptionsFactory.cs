using Microsoft.Agents.AI;
using PeopleBudget.Orchestrator.Domain.Interfaces.Services;

namespace PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Contracts;

public interface IAgentExecutionRunOptionsFactory
{
  ChatClientAgentRunOptions Create(AgentExecutionRequest request);
}
