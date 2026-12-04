using PeopleBudget.Orchestrator.Domain.Aggregates.Activity;
using PeopleBudget.Orchestrator.Domain.Exceptions;

namespace PeopleBudget.Orchestrator.Application.Services;

/// <summary>Politica de acesso por squad (RIC-181): perfil restrito (Dev/QA/PO/Gestor)
/// so acessa atividade cuja squad esteja no seu escopo. Escopo <c>null</c> = usuario
/// nao restrito (sem corte). Atividade sem squad e invisivel ao perfil restrito, e
/// escopo vazio (usuario sem squad) nao enxerga atividade nenhuma — regra dura da
/// RIC-181.</summary>
public static class ActivitySquadAccessPolicy
{
  public static bool CanAccess(Activity activity, IReadOnlyCollection<Guid>? squadScope)
    => squadScope is null || (activity.SquadId is Guid squadId && squadScope.Contains(squadId));

  /// <summary>Nega mascarando como nao-encontrada (404 no controller): a existencia
  /// de atividade de outra squad nao deve ser revelada ao perfil restrito.</summary>
  public static void EnsureCanAccess(Activity activity, IReadOnlyCollection<Guid>? squadScope)
  {
    if (!CanAccess(activity, squadScope))
      throw new DomainException($"Activity '{activity.Id.Value}' nao encontrada.");
  }
}
