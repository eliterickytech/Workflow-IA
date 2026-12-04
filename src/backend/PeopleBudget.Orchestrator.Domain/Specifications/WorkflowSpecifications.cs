using System.Linq.Expressions;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.Domain.Specifications;

public class ActiveWorkflowSpecification : Specification<Workflow>
{
  public override Expression<Func<Workflow, bool>> ToExpression()
    => wf => wf.IsActive;
}

public class AllWorkflowsSpecification : Specification<Workflow>
{
  public override Expression<Func<Workflow, bool>> ToExpression()
    => _ => true;
}

public class WorkflowByTypeAndContextSpecification : Specification<Workflow>
{
  private readonly EWorkflowType _type;
  private readonly EWorkflowContext _context;

  public WorkflowByTypeAndContextSpecification(EWorkflowType type, EWorkflowContext context)
  {
    _type = type;
    _context = context;
  }

  public override Expression<Func<Workflow, bool>> ToExpression()
    => wf => wf.Type == _type && wf.Context == _context && wf.IsActive;
}
