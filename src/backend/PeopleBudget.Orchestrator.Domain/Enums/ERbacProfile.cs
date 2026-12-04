namespace PeopleBudget.Orchestrator.Domain.Enums;

/// <summary>Perfis de RBAC reconhecidos (RIC-15/103/84/86). A identidade e casada por
/// <c>Role.Code</c> (slug estavel, dado do catalogo <c>roles</c>) — nunca por
/// <c>Role.Name</c> (editavel) nem por <c>_id</c> (gerado por ambiente no seed, M070).
/// O mapeamento Code &lt;-&gt; perfil vive em um unico lugar, o <c>ProfileResolver</c>
/// (Application.Authorization). Roles fora deste conjunto resolvem para <c>null</c>
/// (nao restrito) ate a RIC-107. Membros em ingles; os slugs em pt-BR sao DADO de
/// banco, nao identificador. <see cref="GlobalAdministrator"/> (RIC-86) e o perfil
/// cross-project: nunca restrito por area nem por projeto.</summary>
public enum ERbacProfile
{
  Administrator,
  Developer,
  Qa,
  ProductOwner,
  Manager,
  GlobalAdministrator,
}
