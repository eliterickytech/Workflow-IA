namespace PeopleBudget.Orchestrator.Web.Authorization;

/// <summary>Marca um controller (ou action) com o codigo de area de RBAC (RIC-15).
/// O <see cref="RbacAreaAuthorizationFilter"/> le a area do endpoint e aplica a
/// <see cref="RbacMatrix"/>. Anotacao no nivel da ACTION prevalece sobre a da classe
/// (ex.: <c>UsersController</c> tem area pessoal no "me" e area de gestao nas acoes admin).</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
public sealed class RbacAreaAttribute(string area) : Attribute
{
  public string Area { get; } = area;
}
