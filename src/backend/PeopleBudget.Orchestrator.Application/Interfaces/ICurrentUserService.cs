using PeopleBudget.Orchestrator.Application.Models.Scoping;
using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.Application.Interfaces;

/// <summary>
/// Contexto do usuario autenticado, centralizado. Substitui os helpers
/// <c>GetProjectId()</c>/<c>TryGetProjectId()</c> reimplementados por controller.
/// Fonte: claims do JWT (identidade + projeto ativo + perfil) e memberships do
/// usuario (projetos acessiveis). Registrado como Scoped (por request).
/// </summary>
public interface ICurrentUserService
{
  bool IsAuthenticated { get; }

  Guid? UserId { get; }

  string? Email { get; }

  /// <summary>Projeto ativo da sessao (claim <c>projectId</c> do JWT).</summary>
  Guid? ActiveProjectId { get; }

  /// <summary>Administrador do projeto ativo (claim <c>role == admin</c>).</summary>
  bool IsProjectAdmin { get; }

  /// <summary>Administrador Global (claim <c>globalAdmin</c>): ignora o escopo por
  /// projeto e enxerga todos.</summary>
  bool IsGlobalAdmin { get; }

  /// <summary>Perfil de RBAC canonico da sessao (claim <c>profile</c>); <c>null</c>
  /// quando a role nao e reconhecida (perfil nao restrito ate a RIC-107).</summary>
  ERbacProfile? Profile { get; }

  /// <summary>Escopo de dados por squad (RIC-181). <c>null</c> = sem corte (perfil
  /// nao restrito); colecao = perfil restrito enxerga apenas dados dessas squads —
  /// vazia significa que o usuario nao esta em squad nenhuma e, pela regra dura da
  /// RIC-181, nao enxerga dado nenhum.</summary>
  Task<IReadOnlyCollection<Guid>?> GetSquadScopeAsync(CancellationToken ct = default);

  /// <summary>
  /// Escopo de VISAO por squad (RIC-235): a equipe e o recorte padrao das telas, nao
  /// apenas um cadeado de perfil restrito. Diferente de <see cref="GetSquadScopeAsync"/>,
  /// que responde "o que este usuario tem DIREITO de ver", este responde "o que ele ve
  /// por PADRAO".
  ///
  /// <para>Resolucao: perfil restrito devolve o proprio escopo de seguranca (identico ao
  /// de hoje, inclusive a colecao vazia que nao enxerga nada); Administrador Global
  /// devolve <c>null</c> para nunca ficar cego; os demais devolvem as squads do usuario
  /// e, quando ele nao esta em squad alguma, <c>null</c> — caindo no escopo de projeto,
  /// que e o comportamento anterior a esta issue.</para>
  ///
  /// <para>Invariante: o escopo de visao nunca e mais amplo que o de seguranca. Para o
  /// perfil restrito os dois sao o mesmo conjunto, por construcao — alargar a visao de
  /// alguem jamais pode alargar o direito de alguem.</para>
  /// </summary>
  Task<IReadOnlyCollection<Guid>?> GetSquadViewScopeAsync(CancellationToken ct = default);

  /// <summary>Projetos aos quais o usuario tem acesso (via memberships). O
  /// Administrador Global pode nao ter memberships — o escopo dele e resolvido
  /// como "todos" em <see cref="GetProjectScopeAsync"/>.</summary>
  Task<IReadOnlyCollection<Guid>> GetAccessibleProjectIdsAsync(CancellationToken ct = default);

  /// <summary>Escopo efetivo para uma listagem, dado um projeto opcional de
  /// narrowing (query param). Nunca amplia alem do acessivel.</summary>
  Task<ProjectScope> GetProjectScopeAsync(Guid? requestedProjectId, CancellationToken ct = default);
}
