namespace PeopleBudget.Orchestrator.Domain.Enums;

/// <summary>Classificacao dos perfis de RBAC. Fonte unica da regra "perfil restrito"
/// (RIC-15/103/84), consumida tanto pela matriz de areas da API (<c>RbacMatrix</c>)
/// quanto pelo escopo de dados da Application (squad scope, RIC-181).</summary>
public static class ERbacProfileExtensions
{
  /// <summary>Perfis restritos: Developer e QA (RIC-15), Product Owner (RIC-103),
  /// Manager (RIC-84) e — desde a RIC-107 (default-DENY, decisao do operador
  /// 31/07/2026) — tambem o perfil DESCONHECIDO (<c>null</c>): role customizada sem
  /// perfil associado nao ganha mais acesso total; cai no piso minimo de areas
  /// (<c>RbacAreaPolicy.Floor</c>). Apenas Administrator e Global Administrator NAO
  /// sao restritos.</summary>
  public static bool IsRestricted(this ERbacProfile? profile)
    => profile is null or ERbacProfile.Developer or ERbacProfile.Qa
       or ERbacProfile.ProductOwner or ERbacProfile.Manager;
}
