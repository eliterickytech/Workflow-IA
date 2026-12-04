using Microsoft.AspNetCore.Http;
using PeopleBudget.Orchestrator.Web.Authorization;
using PeopleBudget.Orchestrator.Domain.Enums;
using Xunit;

namespace PeopleBudget.Orchestrator.IntegrationTests.Authorization;

/// <summary>RIC-15/RIC-103/RIC-84: decisao permitido/negado por perfil/area (matriz
/// estatica) + whitelist fina de leitura. Teste puro (nao usa o WebApplicationFactory).</summary>
public class RbacMatrixTests
{
  private static readonly string[] AllowedAreas =
  {
    RbacMatrix.Areas.SettingsPersonal, RbacMatrix.Areas.Activities, RbacMatrix.Areas.SpecAssistant,
    RbacMatrix.Areas.KnowledgeQa, RbacMatrix.Areas.Dashboard, RbacMatrix.Areas.Squads,
  };

  private static readonly string[] RestrictedAreas =
  {
    RbacMatrix.Areas.Orchestration, RbacMatrix.Areas.Projects, RbacMatrix.Areas.Integrations,
    RbacMatrix.Areas.SettingsSystem, RbacMatrix.Areas.UsersManagement, RbacMatrix.Areas.Audit,
    RbacMatrix.Areas.KnowledgeAdmin,
  };

  [Theory]
  [InlineData(ERbacProfile.Developer)]
  [InlineData(ERbacProfile.Qa)]
  [InlineData(ERbacProfile.ProductOwner)]
  [InlineData(ERbacProfile.Manager)]
  public void Restricted_can_access_allowed_areas(ERbacProfile profile)
  {
    foreach (var area in AllowedAreas)
      Assert.True(RbacMatrix.IsAllowed(profile, area), area);
  }

  [Theory]
  [InlineData(ERbacProfile.Developer)]
  [InlineData(ERbacProfile.Qa)]
  [InlineData(ERbacProfile.ProductOwner)]
  [InlineData(ERbacProfile.Manager)]
  public void Restricted_is_denied_on_restricted_areas(ERbacProfile profile)
  {
    foreach (var area in RestrictedAreas)
      Assert.False(RbacMatrix.IsAllowed(profile, area), area);
  }

  /// <summary>Regressao da RIC-103: antes de o Product Owner ser reconhecido, ele caia
  /// em <c>null</c> e enxergava justamente estas areas. As tres sao citadas na issue.</summary>
  [Fact]
  public void Product_owner_is_denied_on_admin_only_areas()
  {
    Assert.False(RbacMatrix.IsAllowed(ERbacProfile.ProductOwner, RbacMatrix.Areas.Audit));
    Assert.False(RbacMatrix.IsAllowed(ERbacProfile.ProductOwner, RbacMatrix.Areas.UsersManagement));
    Assert.False(RbacMatrix.IsAllowed(ERbacProfile.ProductOwner, RbacMatrix.Areas.SettingsSystem));
  }

  /// <summary>O caso de uso que motivou a allow-list do PO: escrever a especificacao.</summary>
  [Fact]
  public void Product_owner_can_access_spec_assistant()
    => Assert.True(RbacMatrix.IsAllowed(ERbacProfile.ProductOwner, RbacMatrix.Areas.SpecAssistant));

  /// <summary>Regressao da RIC-84: antes de o Gestor (Manager) ser reconhecido, ele
  /// caia em <c>null</c> (default-allow) e enxergava todas as areas administrativas.</summary>
  [Fact]
  public void Manager_is_denied_on_admin_only_areas()
  {
    Assert.False(RbacMatrix.IsAllowed(ERbacProfile.Manager, RbacMatrix.Areas.Audit));
    Assert.False(RbacMatrix.IsAllowed(ERbacProfile.Manager, RbacMatrix.Areas.UsersManagement));
    Assert.False(RbacMatrix.IsAllowed(ERbacProfile.Manager, RbacMatrix.Areas.SettingsSystem));
  }

  [Theory]
  [InlineData(ERbacProfile.Administrator)]
  [InlineData(ERbacProfile.GlobalAdministrator)]
  public void Non_restricted_profiles_are_allowed_everywhere(ERbacProfile? profile)
  {
    foreach (var area in RestrictedAreas)
      Assert.True(RbacMatrix.IsAllowed(profile, area), area);
  }

  /// <summary>RIC-107 (default-DENY, decisao do operador 31/07/2026): perfil
  /// desconhecido (role customizada sem perfil associado na tela Funcoes) deixa de
  /// ter acesso total e fica so com o piso minimo — Painel e Configuracao Pessoal.
  /// Antes, <c>null</c> passava em todas as areas (default-allow da RIC-15).</summary>
  [Fact]
  public void Unknown_profile_is_denied_everywhere_except_the_floor()
  {
    Assert.True(RbacMatrix.IsRestricted(null));
    Assert.True(RbacMatrix.IsAllowed(null, RbacMatrix.Areas.Dashboard));
    Assert.True(RbacMatrix.IsAllowed(null, RbacMatrix.Areas.SettingsPersonal));

    foreach (var area in AllowedAreas.Concat(RestrictedAreas)
      .Where(a => a is not (RbacMatrix.Areas.Dashboard or RbacMatrix.Areas.SettingsPersonal)))
      Assert.False(RbacMatrix.IsAllowed(null, area), area);
  }

  /// <summary>RIC-85 (decisao do operador, 29/07/2026): o Administrador do projeto e
  /// FULL-ACCESS por area — sem matriz fina propria. O corte dele e por ESCOPO DE
  /// PROJETO (ProjectScope, RIC-87), nao por area. Este teste fixa a decisao: se
  /// alguem incluir Administrator em IsRestricted ou cortar uma area, ele quebra.</summary>
  [Fact]
  public void Administrator_full_access_by_area_is_by_design()
  {
    Assert.False(RbacMatrix.IsRestricted(ERbacProfile.Administrator));
    foreach (var area in AllowedAreas.Concat(RestrictedAreas))
      Assert.True(RbacMatrix.IsAllowed(ERbacProfile.Administrator, area), area);
  }

  [Theory]
  [InlineData("/api/subprojects")]
  [InlineData("/api/subprojects?projectId=abc")]
  [InlineData("/api/technologies")]
  [InlineData("/api/llm-providers")]
  [InlineData("/api/mcp/servers")]
  [InlineData("/api/workflows")]
  [InlineData("/api/agents")]
  [InlineData("/api/admin/estimation-rule")]
  [InlineData("/api/jira/issue/DRH-1")]
  public void ReadLookup_allows_whitelisted_gets(string path)
    => Assert.True(RbacMatrix.IsReadLookupAllowed(HttpMethods.Get, path));

  /// <summary>
  /// RIC-227: <c>/api/agents</c> saiu da lista de negados e entrou na whitelist de leitura.
  /// O hook <c>step_completion</c> le o contrato de saida do agente por ali para validar a
  /// conclusao de cada etapa; ficando de fora, ele levava 403 e a validacao ficava DESLIGADA
  /// na pratica — sem que ninguem percebesse, porque a mensagem culpava a API.
  /// Escrita continua barrada: so o GET foi liberado.
  /// </summary>
  [Theory]
  [InlineData("POST")]
  [InlineData("PUT")]
  [InlineData("DELETE")]
  public void ReadLookup_denies_writes_on_agents(string method)
    => Assert.False(RbacMatrix.IsReadLookupAllowed(method, "/api/agents"));

  /// <summary><c>/api/projects</c> fica fora da whitelist de leitura de proposito: as 5
  /// telas permitidas usam <c>users/me/projects</c>, nao a listagem administrativa.</summary>
  [Theory]
  [InlineData("/api/projects")]
  [InlineData("/api/roles")]
  [InlineData("/api/squads")]
  [InlineData("/api/users")]
  [InlineData("/api/audit")]
  public void ReadLookup_denies_non_whitelisted_gets(string path)
    => Assert.False(RbacMatrix.IsReadLookupAllowed(HttpMethods.Get, path));

  [Theory]
  [InlineData("POST")]
  [InlineData("PUT")]
  [InlineData("DELETE")]
  public void ReadLookup_denies_non_get_even_on_whitelisted_path(string method)
    => Assert.False(RbacMatrix.IsReadLookupAllowed(method, "/api/subprojects"));

  /// <summary>RIC-185: escrita exige admin nas areas administrativas; os fluxos de
  /// trabalho (atividades, self-service, refinamento, pergunte-a-IA, painel) ficam
  /// fora do gate.</summary>
  [Fact]
  public void RequiresAdminForWrite_covers_admin_areas_and_spares_work_areas()
  {
    Assert.True(RbacMatrix.RequiresAdminForWrite(RbacMatrix.Areas.Orchestration));
    Assert.True(RbacMatrix.RequiresAdminForWrite(RbacMatrix.Areas.UsersManagement));
    Assert.True(RbacMatrix.RequiresAdminForWrite(RbacMatrix.Areas.Projects));
    Assert.True(RbacMatrix.RequiresAdminForWrite(RbacMatrix.Areas.KnowledgeAdmin));
    Assert.True(RbacMatrix.RequiresAdminForWrite(RbacMatrix.Areas.Audit));
    Assert.True(RbacMatrix.RequiresAdminForWrite(RbacMatrix.Areas.Integrations));
    Assert.True(RbacMatrix.RequiresAdminForWrite(RbacMatrix.Areas.SettingsSystem));
    Assert.True(RbacMatrix.RequiresAdminForWrite(RbacMatrix.Areas.Squads));

    Assert.False(RbacMatrix.RequiresAdminForWrite(RbacMatrix.Areas.Activities));
    Assert.False(RbacMatrix.RequiresAdminForWrite(RbacMatrix.Areas.SettingsPersonal));
    Assert.False(RbacMatrix.RequiresAdminForWrite(RbacMatrix.Areas.SpecAssistant));
    Assert.False(RbacMatrix.RequiresAdminForWrite(RbacMatrix.Areas.KnowledgeQa));
    Assert.False(RbacMatrix.RequiresAdminForWrite(RbacMatrix.Areas.Dashboard));
  }

  /// <summary>Desde a RIC-84 o Manager (Gestor) e restrito (antes caia em
  /// <c>null</c>); desde a RIC-107 o <c>null</c> (perfil nao reconhecido) TAMBEM e
  /// restrito — o default-allow da RIC-15 virou default-deny com piso minimo.</summary>
  [Fact]
  public void IsRestricted_is_false_only_for_administrator_and_global()
  {
    Assert.True(RbacMatrix.IsRestricted(ERbacProfile.Developer));
    Assert.True(RbacMatrix.IsRestricted(ERbacProfile.Qa));
    Assert.True(RbacMatrix.IsRestricted(ERbacProfile.ProductOwner));
    Assert.True(RbacMatrix.IsRestricted(ERbacProfile.Manager));
    Assert.True(RbacMatrix.IsRestricted(null));
    Assert.False(RbacMatrix.IsRestricted(ERbacProfile.Administrator));
    Assert.False(RbacMatrix.IsRestricted(ERbacProfile.GlobalAdministrator));
  }
}
