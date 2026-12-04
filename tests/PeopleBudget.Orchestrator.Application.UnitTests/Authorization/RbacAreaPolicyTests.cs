using PeopleBudget.Orchestrator.Application.Authorization;
using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Authorization;

/// <summary>
/// Cobre o contrato de areas servido ao frontend. A RIC-256 nasceu de um item de
/// menu adicionado sem cadastrar a area aqui: o submenu existia, o backend nunca
/// devolvia a area e o Sidebar filtrava tudo em silencio. Estes testes existem
/// para que a proxima area nova quebre a suite em vez de sumir da tela.
/// </summary>
public class RbacAreaPolicyTests
{
  [Fact]
  public void PainelJira_EstaNaAllowListDosPerfisRestritos()
  {
    Assert.Contains(RbacAreaPolicy.Areas.PainelJira, RbacAreaPolicy.RestrictedAllowed);
  }

  [Theory]
  [InlineData(ERbacProfile.Developer)]
  [InlineData(ERbacProfile.Qa)]
  public void PerfilRestrito_EnxergaOPainelJira(ERbacProfile profile)
  {
    Assert.True(RbacAreaPolicy.IsAreaAllowed(profile, RbacAreaPolicy.Areas.PainelJira));
  }

  [Fact]
  public void PerfilRestrito_RecebeOPainelJiraNasAreasEfetivas()
  {
    var areas = RbacAreaPolicy.AllowedAreasFor(ERbacProfile.Developer);

    Assert.NotNull(areas);
    Assert.Contains(RbacAreaPolicy.Areas.PainelJira, areas!);
  }

  [Fact]
  public void PerfilDesconhecido_NaoEnxergaOPainelJira()
  {
    Assert.False(RbacAreaPolicy.IsAreaAllowed(null, RbacAreaPolicy.Areas.PainelJira));
  }

  [Fact]
  public void PainelJira_NaoExigeAdminParaEscrita()
  {
    Assert.DoesNotContain(RbacAreaPolicy.Areas.PainelJira, RbacAreaPolicy.AdminWriteAreas);
  }

  /// <summary>Scripts de banco leem e gravam no banco do produto: so o Desenvolvedor, entre os
  /// perfis restritos, recebe a area (e o Administrador, que ve tudo).</summary>
  [Fact]
  public void DbScripts_SoODesenvolvedorEntreOsRestritos()
  {
    Assert.True(RbacAreaPolicy.IsAreaAllowed(ERbacProfile.Developer, RbacAreaPolicy.Areas.DbScripts));
    Assert.True(RbacAreaPolicy.IsAreaAllowed(ERbacProfile.Administrator, RbacAreaPolicy.Areas.DbScripts));
    Assert.False(RbacAreaPolicy.IsAreaAllowed(ERbacProfile.Qa, RbacAreaPolicy.Areas.DbScripts));
    Assert.False(RbacAreaPolicy.IsAreaAllowed(ERbacProfile.ProductOwner, RbacAreaPolicy.Areas.DbScripts));
    Assert.False(RbacAreaPolicy.IsAreaAllowed(ERbacProfile.Manager, RbacAreaPolicy.Areas.DbScripts));
    Assert.Contains(RbacAreaPolicy.Areas.DbScripts, RbacAreaPolicy.AllowedAreasFor(ERbacProfile.Developer)!);
    Assert.DoesNotContain(RbacAreaPolicy.Areas.DbScripts, RbacAreaPolicy.AllowedAreasFor(ERbacProfile.Qa)!);
    Assert.DoesNotContain(RbacAreaPolicy.Areas.DbScripts, RbacAreaPolicy.AdminWriteAreas);
  }

  [Theory]
  [InlineData(ERbacProfile.Developer, false, false, true)]
  [InlineData(ERbacProfile.Qa, false, false, false)]
  [InlineData(ERbacProfile.Manager, false, false, false)]
  [InlineData(null, true, false, true)]
  [InlineData(null, false, true, true)]
  public void DbScriptAccessPolicy_DesenvolvedorEAdministrador(ERbacProfile? profile, bool admin, bool global, bool expected)
    => Assert.Equal(expected, DbScriptAccessPolicy.Allows(profile, admin, global));

  /// <summary>Guarda contra o erro original: toda area da allow-list precisa ter
  /// codigo nao vazio e unico. Se alguem adicionar uma constante duplicada ou vazia,
  /// o menu correspondente some sem erro nenhum.</summary>
  [Fact]
  public void AreasDaAllowList_SaoUnicasENaoVazias()
  {
    Assert.All(RbacAreaPolicy.RestrictedAllowed, area => Assert.False(string.IsNullOrWhiteSpace(area)));
    Assert.Equal(RbacAreaPolicy.RestrictedAllowed.Count, RbacAreaPolicy.RestrictedAllowed.Distinct().Count());
  }
}
