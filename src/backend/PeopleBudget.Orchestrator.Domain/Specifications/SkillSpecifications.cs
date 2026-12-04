using System.Linq.Expressions;
using PeopleBudget.Orchestrator.Domain.Aggregates.Skill;
using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.Domain.Specifications;

public class ActiveSkillSpecification : Specification<Skill>
{
  public override Expression<Func<Skill, bool>> ToExpression()
    => skill => skill.IsActive;
}

/// <summary>Todas as skills (ativas e inativas). Usada pelo sincronizador (RIC-63).</summary>
public class AllSkillsSpecification : Specification<Skill>
{
  public override Expression<Func<Skill, bool>> ToExpression()
    => _ => true;
}

/// <summary>Skills ativas que um projeto enxerga (RIC-281): as proprias e as compartilhadas.
/// O segundo filtro, <c>Requires</c> contra o perfil do projeto, nao cabe em expressao Mongo e
/// fica em <c>SkillApplicability</c>.</summary>
public class SkillVisibleToProjectSpecification : Specification<Skill>
{
  private readonly Guid _projectId;

  public SkillVisibleToProjectSpecification(Guid projectId) => _projectId = projectId;

  public override Expression<Func<Skill, bool>> ToExpression()
    => skill => skill.IsActive && (skill.ProjectId == null || skill.ProjectId == _projectId);
}

public class SkillByCategorySpecification : Specification<Skill>
{
  private readonly ESkillCategory _category;

  public SkillByCategorySpecification(ESkillCategory category) => _category = category;

  public override Expression<Func<Skill, bool>> ToExpression()
    => skill => skill.Category == _category && skill.IsActive;
}
