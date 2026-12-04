using System.Linq.Expressions;
using PeopleBudget.Orchestrator.Domain.Aggregates.Memory;

namespace PeopleBudget.Orchestrator.Domain.Specifications;

/// <summary>Todas as memorias. Usada pelo sincronizador (RIC-80).</summary>
public class AllMemoriesSpecification : Specification<Memory>
{
  public override Expression<Func<Memory, bool>> ToExpression() => _ => true;
}
