using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Models.Scoping;
using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.Worker;

/// <summary>
/// Identidade do worker. Nao ha usuario autenticado num processo de fundo, mas varios handlers
/// do MediatR dependem de <see cref="ICurrentUserService"/> e o container valida todos eles no
/// boot — sem esta implementacao o worker nem sobe.
///
/// Escopo de projeto <see cref="ProjectScope.All"/>: o worker conduz execucao de qualquer
/// projeto, e a autorizacao de QUEM podia disparar ja foi decidida na API, no momento do
/// enfileiramento. Repetir a decisao aqui, com uma identidade que nao existe, so criaria uma
/// segunda regra de autorizacao para manter em sincronia.
/// </summary>
public sealed class SystemCurrentUserService : ICurrentUserService
{
  public bool IsAuthenticated => false;

  public Guid? UserId => null;

  public string? Email => null;

  public Guid? ActiveProjectId => null;

  public bool IsProjectAdmin => false;

  /// <summary>
  /// Falso de proposito: o worker nao e um administrador global, e sim um processo sem usuario.
  /// Marcar como admin faria trilhas de auditoria atribuirem acoes a um administrador inexistente.
  /// </summary>
  public bool IsGlobalAdmin => false;

  /// <summary>Processo sem usuario nao tem perfil de RBAC. Desde a RIC-107
  /// <c>null</c> significa default-deny na MATRIZ DE AREAS, mas o worker nao passa
  /// pelo filtro de area da API — os overrides abaixo (escopo de projeto All e squad
  /// scope nulo) e que definem o alcance do processo, por design.</summary>
  public ERbacProfile? Profile => null;

  public Task<IReadOnlyCollection<Guid>> GetAccessibleProjectIdsAsync(CancellationToken ct = default)
    => Task.FromResult<IReadOnlyCollection<Guid>>(Array.Empty<Guid>());

  public Task<ProjectScope> GetProjectScopeAsync(Guid? requestedProjectId, CancellationToken ct = default)
    => Task.FromResult(ProjectScope.All);

  /// <summary>Sem corte por squad: o worker conduz execucoes de qualquer squad — a
  /// autorizacao de quem disparou ja foi decidida na API (mesma razao do escopo All).</summary>
  public Task<IReadOnlyCollection<Guid>?> GetSquadScopeAsync(CancellationToken ct = default)
    => Task.FromResult<IReadOnlyCollection<Guid>?>(null);

  /// <summary>Tambem sem corte (RIC-235). O escopo de visao existe para dar a um usuario
  /// a equipe dele como recorte padrao das telas; o worker nao tem tela nem usuario, e
  /// estreitar aqui esconderia execucao de dentro do proprio processo que a conduz.</summary>
  public Task<IReadOnlyCollection<Guid>?> GetSquadViewScopeAsync(CancellationToken ct = default)
    => Task.FromResult<IReadOnlyCollection<Guid>?>(null);
}
