using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PeopleBudget.Orchestrator.Web.Authorization;
using PeopleBudget.Orchestrator.Web.Extensions;
using PeopleBudget.Orchestrator.Application.Authorization;
using Xunit;

namespace PeopleBudget.Orchestrator.IntegrationTests.Authorization;

/// <summary>RIC-185: gate central de escrita no filtro de area — em area
/// administrativa, requisicao nao-GET exige a claim <c>role=admin</c>; leitura segue
/// a matriz; atividades e self-service ficam fora do gate. Teste puro do filtro
/// (DefaultHttpContext, sem WebApplicationFactory).</summary>
public class RbacAreaAuthorizationFilterTests
{
  private static AuthorizationFilterContext NewContext(
    string controller,
    string method,
    string? profileCode = null,
    bool isAdmin = false,
    string path = "/api/test",
    string? actionArea = null)
  {
    var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()) };
    if (profileCode is not null) claims.Add(new Claim(ProfileResolver.ProfileClaimType, profileCode));
    if (isAdmin) claims.Add(new Claim(ClaimTypes.Role, ClaimsPrincipalExtensions.AdminRoleCode));

    var http = new DefaultHttpContext
    {
      User = new ClaimsPrincipal(new ClaimsIdentity(claims, "test")),
      RequestServices = new ServiceCollection().BuildServiceProvider(),
    };
    http.Request.Method = method;
    http.Request.Path = path;

    var metadata = new List<object>();
    if (actionArea is not null) metadata.Add(new RbacAreaAttribute(actionArea));
    var descriptor = new ControllerActionDescriptor
    {
      ControllerName = controller,
      EndpointMetadata = metadata,
    };

    var actionContext = new ActionContext(http, new RouteData(), descriptor);
    return new AuthorizationFilterContext(actionContext, new List<IFilterMetadata>());
  }

  /// <summary>
  /// Constroi o filtro com o gate LIGADO. A RIC-234 desligou a autorizacao por area por
  /// padrao (<c>Rbac:EnforceAreaAuthorization</c> = false) e passou o controle ao frontend;
  /// sem ligar a chave aqui, todo teste desta classe passaria trivialmente, medindo o
  /// desligamento em vez da regra que se propoe a cobrir.
  /// </summary>
  private static RbacAreaAuthorizationFilter EnforcingFilter()
    => new(new ConfigurationBuilder()
      .AddInMemoryCollection(new Dictionary<string, string?>
      {
        [RbacAreaAuthorizationFilter.EnforceConfigKey] = "true",
      })
      .Build());

  private static void Run(AuthorizationFilterContext ctx) => EnforcingFilter().OnAuthorization(ctx);

  [Fact]
  public void Gate_desligado_por_padrao_nao_bloqueia_escrita_administrativa()
  {
    var ctx = NewContext("Agents", "POST", profileCode: "dev");

    new RbacAreaAuthorizationFilter(new ConfigurationBuilder().Build()).OnAuthorization(ctx);

    Assert.Null(ctx.Result);
  }

  private static string? DenialOf(AuthorizationFilterContext ctx)
    => ctx.Result is ObjectResult { StatusCode: StatusCodes.Status403Forbidden } r ? r.Value!.ToString() : null;

  [Fact]
  public void Admin_can_write_in_admin_area()
  {
    var ctx = NewContext("Projects", "POST", ProfileResolver.AdministratorCode, isAdmin: true);
    Run(ctx);
    Assert.Null(ctx.Result);
  }

  /// <summary>RIC-107 (default-DENY): perfil desconhecido (role customizada sem
  /// perfil associado) leva 403 de AREA em area administrativa — inclusive em GET,
  /// antes mesmo do gate de escrita. Era o buraco do default-allow da RIC-15.</summary>
  [Theory]
  [InlineData("GET")]
  [InlineData("POST")]
  public void Unknown_profile_is_denied_in_admin_area_even_on_read(string method)
  {
    var ctx = NewContext("Projects", method, profileCode: null, isAdmin: false);
    Run(ctx);
    Assert.Contains("forbidden_area", DenialOf(ctx));
  }

  /// <summary>O piso minimo do default-deny (RIC-107): perfil desconhecido mantem
  /// o self-service da Configuracao Pessoal (e o Painel) para conseguir operar.</summary>
  [Fact]
  public void Unknown_profile_keeps_the_floor()
  {
    var ctx = NewContext(
      "Users", "PUT", profileCode: null, isAdmin: false,
      actionArea: RbacMatrix.Areas.SettingsPersonal);
    Run(ctx);
    Assert.Null(ctx.Result);
  }

  /// <summary>As claims <c>role=admin</c>/<c>globalAdmin</c> dao bypass do filtro
  /// (so sao emitidas para Administrador/Global no login e pelo TestAuthHandler).</summary>
  [Fact]
  public void Admin_claim_bypasses_area_gate_even_without_profile_claim()
  {
    var ctx = NewContext("Projects", "POST", profileCode: null, isAdmin: true);
    Run(ctx);
    Assert.Null(ctx.Result);
  }

  /// <summary>Defense-in-depth do gate de escrita (RIC-185): token com perfil
  /// Administrador mas SEM a claim <c>role=admin</c> le a area administrativa, porem
  /// nao muta nela.</summary>
  [Fact]
  public void Administrator_profile_without_admin_claim_reads_but_cannot_write()
  {
    var read = NewContext("Projects", "GET", ProfileResolver.AdministratorCode, isAdmin: false);
    Run(read);
    Assert.Null(read.Result);

    var write = NewContext("Projects", "POST", ProfileResolver.AdministratorCode, isAdmin: false);
    Run(write);
    Assert.Contains("forbidden_write", DenialOf(write));
  }

  [Theory]
  [InlineData("Agents")]
  [InlineData("Workflows")]
  [InlineData("Skills")]
  [InlineData("Tools")]
  [InlineData("PromptTemplates")]
  [InlineData("SubProjects")]
  [InlineData("McpServers")]
  [InlineData("Knowledge")]
  public void Non_admin_administrator_profile_cannot_write_in_any_admin_controller(string controller)
  {
    var ctx = NewContext(controller, "POST", ProfileResolver.AdministratorCode, isAdmin: false);
    Run(ctx);
    Assert.Contains("forbidden_write", DenialOf(ctx));
  }

  /// <summary>Atividades ficam FORA do gate de escrita: o fluxo de trabalho do perfil
  /// restrito (criar/executar na propria squad, RIC-181) continua passando.</summary>
  [Fact]
  public void Restricted_still_writes_in_activities_area()
  {
    var ctx = NewContext("Activities", "POST", ProfileResolver.DeveloperCode, isAdmin: false);
    Run(ctx);
    Assert.Null(ctx.Result);
  }

  [Fact]
  public void Restricted_denied_by_area_before_write_gate()
  {
    var ctx = NewContext("Projects", "GET", ProfileResolver.DeveloperCode, isAdmin: false, path: "/api/projects");
    Run(ctx);
    Assert.Contains("forbidden_area", DenialOf(ctx));
  }

  /// <summary>Squads (RIC-184) e leitura liberada ao restrito, mas escrita segue
  /// admin-only pelo gate central.</summary>
  [Fact]
  public void Restricted_reads_squads_but_cannot_write()
  {
    var read = NewContext("Squads", "GET", ProfileResolver.ManagerCode, isAdmin: false);
    Run(read);
    Assert.Null(read.Result);

    var write = NewContext("Squads", "POST", ProfileResolver.ManagerCode, isAdmin: false);
    Run(write);
    Assert.Contains("forbidden_write", DenialOf(write));
  }

  /// <summary>Self-service: actions anotadas com settings_personal (ex.: PUT
  /// users/me/settings) continuam graváveis por qualquer perfil autenticado.</summary>
  [Fact]
  public void Personal_settings_write_stays_open_via_action_attribute()
  {
    var ctx = NewContext(
      "Users", "PUT", ProfileResolver.DeveloperCode, isAdmin: false,
      actionArea: RbacMatrix.Areas.SettingsPersonal);
    Run(ctx);
    Assert.Null(ctx.Result);
  }
}
