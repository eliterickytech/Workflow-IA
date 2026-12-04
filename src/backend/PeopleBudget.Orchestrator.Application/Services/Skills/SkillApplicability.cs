using PeopleBudget.Orchestrator.Domain.Aggregates.Skill;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Services.Skills;

/// <summary>Projeto em que uma skill vai ser usada (RIC-281): id, slug (para o caminho em disco)
/// e perfil de capacidades (para o <c>Requires</c>).</summary>
public sealed record SkillScope(Guid ProjectId, string ProjectSlug, UserCapabilityProfile Profile);

/// <summary>
/// A regra UNICA de "esta skill cabe neste projeto?" (RIC-281): pertence ao projeto ou ao
/// catalogo compartilhado, esta ativa, e o <c>Requires</c> e satisfeito pelo perfil do projeto
/// (<c>tracker:jira</c> num projeto Jira, nunca num projeto Linear).
///
/// <para>Antes essa decisao era tomada em um lugar so (a copia para os harnesses) e ignorada
/// nos outros quatro; o proprio comentario do <c>CapabilityMatcher</c> prometia que sync e
/// runtime usariam a mesma regra. Agora usam esta.</para>
/// </summary>
public static class SkillApplicability
{
  public static bool IsVisibleTo(Skill skill, SkillScope scope)
    => IsVisibleTo(skill, scope.ProjectId, scope.Profile);

  public static bool IsVisibleTo(Skill skill, Guid projectId, UserCapabilityProfile profile)
    => skill.IsActive
       && skill.BelongsToOrShared(projectId)
       && CapabilityMatcher.IsApplicable(skill.Requires, profile);

  /// <summary>Skills do catalogo que o projeto enxerga, em ordem estavel pelo nome.</summary>
  public static IReadOnlyList<Skill> VisibleTo(IEnumerable<Skill> skills, SkillScope scope)
    => skills
      .Where(skill => IsVisibleTo(skill, scope))
      .OrderBy(skill => skill.Name, StringComparer.Ordinal)
      .ToList();
}
