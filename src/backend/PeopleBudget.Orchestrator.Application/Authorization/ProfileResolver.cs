using PeopleBudget.Orchestrator.Domain.Enums;
using RoleAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Role.Role;

namespace PeopleBudget.Orchestrator.Application.Authorization;

/// <summary>Fonte unica de mapeamento entre <c>Role.Code</c> (slug estavel) e
/// <see cref="ERbacProfile"/>. Os literais abaixo sao DADO do catalogo <c>roles</c>
/// (slugs em pt-BR fixados pelo seed/backfill M070/M122/M123), nao identificadores —
/// por isso nao ha binding por <c>_id</c>: o seed gera Guid novo por ambiente
/// (M070, <c>SetOnInsert("_id", Guid.NewGuid())</c>), entao o id nao e deterministico.
/// O valor da claim <c>profile</c> do JWT e o Code canonico devolvido por
/// <see cref="ToCode"/>.</summary>
public static class ProfileResolver
{
  /// <summary>Nome da claim do JWT que carrega o perfil (Code) para autorizacao por area.</summary>
  public const string ProfileClaimType = "profile";

  /// <summary>Codigos estaveis (slug) das roles reconhecidas pelo RBAC. Devem casar
  /// com <c>Role.Slugify(Name)</c> e com o seed/backfill da migration.</summary>
  public const string AdministratorCode = "administrador";
  public const string DeveloperCode = "desenvolvedor";
  public const string QaCode = "qa";
  public const string ProductOwnerCode = "product-owner";
  public const string ManagerCode = "gestor";
  public const string GlobalAdministratorCode = "administrador-global";

  /// <summary><c>Role.Code</c> -> <see cref="ERbacProfile"/>. Code desconhecido ou
  /// vazio devolve <c>null</c> (perfil nao restrito).</summary>
  public static ERbacProfile? FromCode(string? code) => code?.Trim().ToLowerInvariant() switch
  {
    AdministratorCode => ERbacProfile.Administrator,
    DeveloperCode => ERbacProfile.Developer,
    QaCode => ERbacProfile.Qa,
    ProductOwnerCode => ERbacProfile.ProductOwner,
    ManagerCode => ERbacProfile.Manager,
    GlobalAdministratorCode => ERbacProfile.GlobalAdministrator,
    _ => null,
  };

  /// <summary>Code canonico de um perfil (valor gravado na claim <c>profile</c>).</summary>
  public static string ToCode(ERbacProfile profile) => profile switch
  {
    ERbacProfile.Administrator => AdministratorCode,
    ERbacProfile.Developer => DeveloperCode,
    ERbacProfile.Qa => QaCode,
    ERbacProfile.ProductOwner => ProductOwnerCode,
    ERbacProfile.Manager => ManagerCode,
    ERbacProfile.GlobalAdministrator => GlobalAdministratorCode,
    _ => string.Empty,
  };

  /// <summary>Perfil efetivo de UMA role (RIC-107): o campo <see cref="RoleAggregate.Profile"/>
  /// associado pelo admin na tela Funcoes vence; sem ele, cai no mapeamento por
  /// <c>Code</c> (com o fallback <c>Slugify(Name)</c> para role sem code gravado —
  /// mesma regra do login/backfill). Devolve <c>null</c> para role customizada sem
  /// perfil associado (default-deny: piso minimo).</summary>
  public static ERbacProfile? ProfileOf(RoleAggregate role)
    => role.Profile ?? FromCode(
      string.IsNullOrWhiteSpace(role.Code) ? RoleAggregate.Slugify(role.Name) : role.Code);

  /// <summary>Resolve o perfil canonico do usuario a partir dos Codes das roles dele.
  /// Preferir <see cref="Resolve(IEnumerable{ERbacProfile?})"/> alimentado por
  /// <see cref="ProfileOf"/> quando os aggregates estao disponiveis (RIC-107): codes
  /// nao carregam o perfil associado de roles customizadas.</summary>
  public static ERbacProfile? Resolve(IEnumerable<string?> roleCodes)
    => Resolve(roleCodes.Select(FromCode));

  /// <summary>Resolve o perfil canonico entre os perfis das roles do usuario, com
  /// prioridade Global Administrator &gt; Administrator &gt; Developer &gt; QA &gt;
  /// Product Owner &gt; Manager. Devolve <c>null</c> quando nenhuma role tem perfil —
  /// desde a RIC-107 isso significa default-DENY (piso minimo), nao acesso total.
  /// Global Administrator vem primeiro (RIC-86): e o perfil de maior alcance e nunca
  /// pode ser sombreado. Entre os restritos a ordem hoje nao muda o acesso
  /// (compartilham a mesma allow-list), so o valor da claim; os perfis nao tecnicos
  /// vem por ultimo (Manager depois de Product Owner, RIC-84) para nao sombrear o
  /// perfil tecnico de quem acumula.</summary>
  public static ERbacProfile? Resolve(IEnumerable<ERbacProfile?> roleProfiles)
  {
    var profiles = roleProfiles
      .Where(p => p is not null)
      .Select(p => p!.Value)
      .ToHashSet();

    if (profiles.Contains(ERbacProfile.GlobalAdministrator)) return ERbacProfile.GlobalAdministrator;
    if (profiles.Contains(ERbacProfile.Administrator)) return ERbacProfile.Administrator;
    if (profiles.Contains(ERbacProfile.Developer)) return ERbacProfile.Developer;
    if (profiles.Contains(ERbacProfile.Qa)) return ERbacProfile.Qa;
    if (profiles.Contains(ERbacProfile.ProductOwner)) return ERbacProfile.ProductOwner;
    if (profiles.Contains(ERbacProfile.Manager)) return ERbacProfile.Manager;
    return null;
  }
}
