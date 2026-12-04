using PeopleBudget.Orchestrator.Application.Authorization;
using PeopleBudget.Orchestrator.Domain.Aggregates.Role;
using PeopleBudget.Orchestrator.Domain.Enums;
using Xunit;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Authorization;

/// <summary>RIC-15/RIC-103/RIC-84: mapeamento Role.Code -> ERbacProfile e resolucao do
/// perfil canonico. Os literais de code sao DADO do catalogo roles (slugs pt-BR).</summary>
public class ProfileResolverTests
{
  [Theory]
  [InlineData("administrador", ERbacProfile.Administrator)]
  [InlineData("Administrador", ERbacProfile.Administrator)]
  [InlineData("  DESENVOLVEDOR  ", ERbacProfile.Developer)]
  [InlineData("qa", ERbacProfile.Qa)]
  [InlineData("product-owner", ERbacProfile.ProductOwner)]
  [InlineData("  PRODUCT-OWNER  ", ERbacProfile.ProductOwner)]
  [InlineData("gestor", ERbacProfile.Manager)]
  [InlineData("  GESTOR  ", ERbacProfile.Manager)]
  [InlineData("administrador-global", ERbacProfile.GlobalAdministrator)]
  [InlineData("  ADMINISTRADOR-GLOBAL  ", ERbacProfile.GlobalAdministrator)]
  public void FromCode_maps_known_codes(string code, ERbacProfile expected)
    => Assert.Equal(expected, ProfileResolver.FromCode(code));

  /// <summary>Variacoes que NAO sao o code do Product Owner: o slug canonico e
  /// <c>product-owner</c>, derivado de <c>Role.Slugify("Product Owner")</c>.</summary>
  [Theory]
  [InlineData("po")]
  [InlineData("product owner")]
  [InlineData("productowner")]
  [InlineData("supervisor")]
  [InlineData("")]
  [InlineData(null)]
  public void FromCode_returns_null_for_unknown(string? code)
    => Assert.Null(ProfileResolver.FromCode(code));

  /// <summary>Uma role criada pela tela Funcoes com o nome canonico do perfil precisa
  /// cair no perfil de RBAC correspondente: <c>Role.Create</c> deriva o Code via
  /// <c>Slugify</c> (Role.cs), e e esse Code que o <see cref="ProfileResolver"/> casa.
  /// Se o Slugify mudar, o perfil deixaria de ser reconhecido em silencio e o usuario
  /// cairia em nao restrito (acesso a tudo) — este teste falha em vez de deixar passar.
  ///
  /// NAO cobre "QA": a role semeada chama-se <c>Q.A</c> no catalogo e o code <c>qa</c>
  /// foi fixado pela M122 (<c>.Set("code", "qa")</c>), nao derivado do nome —
  /// <c>Slugify("Q.A")</c> daria <c>q-a</c>. Isso e coerente com o design: o Code e
  /// identidade estavel e <c>Role.Update</c> nao o recalcula quando o nome, editavel,
  /// muda. Para roles ja existentes o code vale o que esta no banco.</summary>
  [Theory]
  [InlineData("Administrador", ProfileResolver.AdministratorCode)]
  [InlineData("Desenvolvedor", ProfileResolver.DeveloperCode)]
  [InlineData("Product Owner", ProfileResolver.ProductOwnerCode)]
  [InlineData("Gestor", ProfileResolver.ManagerCode)]
  [InlineData("Administrador Global", ProfileResolver.GlobalAdministratorCode)]
  public void Role_created_with_canonical_name_maps_to_a_recognized_profile(string roleName, string expectedCode)
  {
    var created = Role.Create(roleName, null, null, null, Guid.NewGuid());
    Assert.Equal(expectedCode, created.Code);
    Assert.NotNull(ProfileResolver.FromCode(created.Code));
  }

  [Fact]
  public void ToCode_returns_canonical_slug()
  {
    Assert.Equal("administrador", ProfileResolver.ToCode(ERbacProfile.Administrator));
    Assert.Equal("desenvolvedor", ProfileResolver.ToCode(ERbacProfile.Developer));
    Assert.Equal("qa", ProfileResolver.ToCode(ERbacProfile.Qa));
    Assert.Equal("product-owner", ProfileResolver.ToCode(ERbacProfile.ProductOwner));
    Assert.Equal("gestor", ProfileResolver.ToCode(ERbacProfile.Manager));
    Assert.Equal("administrador-global", ProfileResolver.ToCode(ERbacProfile.GlobalAdministrator));
  }

  [Fact]
  public void Resolve_prioritizes_administrator_over_restricted()
    => Assert.Equal(ERbacProfile.Administrator,
       ProfileResolver.Resolve(new[] { "qa", "administrador", "desenvolvedor", "product-owner", "gestor" }));

  /// <summary>Global Administrator (RIC-86) e o topo da prioridade: nunca e sombreado,
  /// nem pelo Administrador de projeto.</summary>
  [Fact]
  public void Resolve_prioritizes_global_administrator_over_all()
    => Assert.Equal(ERbacProfile.GlobalAdministrator,
       ProfileResolver.Resolve(new[] { "administrador", "administrador-global", "desenvolvedor" }));

  [Fact]
  public void Resolve_returns_restricted_profile_when_no_admin()
  {
    Assert.Equal(ERbacProfile.Developer, ProfileResolver.Resolve(new[] { "desenvolvedor" }));
    Assert.Equal(ERbacProfile.Qa, ProfileResolver.Resolve(new[] { "qa" }));
    Assert.Equal(ERbacProfile.ProductOwner, ProfileResolver.Resolve(new[] { "product-owner" }));
    Assert.Equal(ERbacProfile.Manager, ProfileResolver.Resolve(new[] { "gestor" }));
  }

  /// <summary>Product Owner e Manager vem depois dos perfis tecnicos: quem acumula
  /// resolve para o tecnico. Hoje nao muda o acesso (mesma allow-list), so o valor da
  /// claim <c>profile</c>.</summary>
  [Theory]
  [InlineData("desenvolvedor", ERbacProfile.Developer)]
  [InlineData("qa", ERbacProfile.Qa)]
  public void Resolve_ranks_product_owner_below_technical_profiles(string other, ERbacProfile expected)
    => Assert.Equal(expected, ProfileResolver.Resolve(new[] { "product-owner", other }));

  /// <summary>Manager (Gestor) e o ultimo da prioridade (RIC-84): quem acumula Gestor +
  /// qualquer outro perfil reconhecido resolve para o outro.</summary>
  [Theory]
  [InlineData("desenvolvedor", ERbacProfile.Developer)]
  [InlineData("qa", ERbacProfile.Qa)]
  [InlineData("product-owner", ERbacProfile.ProductOwner)]
  public void Resolve_ranks_manager_below_other_restricted_profiles(string other, ERbacProfile expected)
    => Assert.Equal(expected, ProfileResolver.Resolve(new[] { "gestor", other }));

  [Fact]
  public void Resolve_returns_null_when_no_recognized_role()
    => Assert.Null(ProfileResolver.Resolve(new[] { "supervisor", null }));
}
