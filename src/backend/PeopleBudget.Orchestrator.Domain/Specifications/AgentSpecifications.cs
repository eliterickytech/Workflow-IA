using System.Linq.Expressions;
using PeopleBudget.Orchestrator.Domain.Aggregates.Agent;

namespace PeopleBudget.Orchestrator.Domain.Specifications;

public class ActiveAgentSpecification : Specification<Agent>
{
  public override Expression<Func<Agent, bool>> ToExpression()
    => agent => agent.IsActive;
}
