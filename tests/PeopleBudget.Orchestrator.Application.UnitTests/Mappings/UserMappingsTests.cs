using PeopleBudget.Orchestrator.Application.Authorization;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using Xunit;
using RoleAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Role.Role;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Mappings;

/// <summary>RIC-86: <c>ComputeIsGlobalAdmin</c> resolve por <c>Role.Code</c> estavel,
/// nunca por <c>Role.Name</c> (editavel) — renomear a role nao pode mudar o perfil.</summary>
public class UserMappingsTests
{
  private static Domain.Aggregates.User.User UserWithRole(RoleAggregate role)
  {
    var membership = UserProjectMembership.Create(
      new ProjectId(Guid.NewGuid()), "user@totvs.com.br", null, null, "User");
    membership.SetRoles(new[] { role.Id });
    return Domain.Aggregates.User.User.CreateWithMembership(membership);
  }

  private static IReadOnlyDictionary<Guid, RoleAggregate> MapOf(RoleAggregate role)
    => new Dictionary<Guid, RoleAggregate> { [role.Id.Value] = role };

  [Fact]
  public void Role_with_global_admin_code_makes_user_global_admin()
  {
    var role = RoleAggregate.Create("Administrador Global", null, null, null, Guid.NewGuid());
    Assert.Equal(ProfileResolver.GlobalAdministratorCode, role.Code);
    Assert.True(UserWithRole(role).ComputeIsGlobalAdmin(MapOf(role)));
  }

  /// <summary>O criterio central da RIC-86: o Name e editavel na tela Funcoes e o
  /// <c>Role.Update</c> preserva o Code — renomear NAO pode derrubar o perfil global.</summary>
  [Fact]
  public void Renaming_the_role_keeps_the_user_global_admin()
  {
    var role = RoleAggregate.Create("Administrador Global", null, null, null, Guid.NewGuid());
    role.Update("Super Admin Corporativo", null, null, null, Guid.NewGuid());
    Assert.Equal(ProfileResolver.GlobalAdministratorCode, role.Code);
    Assert.True(UserWithRole(role).ComputeIsGlobalAdmin(MapOf(role)));
  }

  [Fact]
  public void Project_administrator_is_not_global_admin()
  {
    var role = RoleAggregate.Create("Administrador", null, null, null, Guid.NewGuid());
    Assert.False(UserWithRole(role).ComputeIsGlobalAdmin(MapOf(role)));
  }

  /// <summary>Uma role qualquer renomeada para "Administrador Global" NAO vira o
  /// perfil global: o Code dela continua sendo o slug de criacao.</summary>
  [Fact]
  public void Role_renamed_to_global_admin_name_does_not_become_global_admin()
  {
    var role = RoleAggregate.Create("Analista", null, null, null, Guid.NewGuid());
    role.Update("Administrador Global", null, null, null, Guid.NewGuid());
    Assert.False(UserWithRole(role).ComputeIsGlobalAdmin(MapOf(role)));
  }
}
