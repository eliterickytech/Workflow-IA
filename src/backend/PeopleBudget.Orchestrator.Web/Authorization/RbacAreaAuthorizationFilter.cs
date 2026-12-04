using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Web.Extensions;
using PeopleBudget.Orchestrator.Application.Authorization;

namespace PeopleBudget.Orchestrator.Web.Authorization;

/// <summary>Filtro global de RBAC por area (RIC-15). Le a claim <c>profile</c> do
/// usuario e o codigo de area do endpoint (<see cref="RbacAreaAttribute"/>); se o
/// perfil for restrito e a area nao estiver na allow-list, responde 403. Desde a
/// RIC-185 tambem aplica o gate central de ESCRITA: nas areas administrativas
/// (<see cref="RbacMatrix.RequiresAdminForWrite"/>), requisicao nao-GET exige a
/// claim <c>role=admin</c> — fecha as mutacoes que ficavam abertas a qualquer perfil
/// nao restrito. Desde a RIC-107 o default e DENY (perfil desconhecido so acessa o
/// piso minimo); as claims <c>role=admin</c>/<c>globalAdmin</c> dao bypass total do
/// filtro — elas so sao emitidas no login para Administrador/Global (e pelo
/// TestAuthHandler dos testes de integracao), entao o bypass espelha a matriz.
/// Endpoints sem area anotada passam direto.
///
/// <para><b>DESLIGADO por padrao desde 10/08/2026</b> — ver <see cref="EnforceConfigKey"/>.
/// Enquanto a chave for <c>false</c>, nada aqui roda e o controle de acesso vive no frontend,
/// pela visibilidade de menu. A afirmacao original de que "o enforcement real vive aqui e o
/// frontend so esconde a UI" **deixou de valer**: hoje o frontend e a unica camada.</para>
/// </summary>
public sealed class RbacAreaAuthorizationFilter : IAuthorizationFilter
{
  /// <summary>
  /// Chave de configuracao que liga o gate por area. **Desligado por padrao** (RIC-234).
  ///
  /// <para>Decisao do usuario em 10/08/2026: por ora o controle de acesso e feito no
  /// FRONTEND, mostrando apenas os menus que o perfil permite; a API responde a qualquer
  /// perfil autenticado.</para>
  ///
  /// <para>O que motivou: o `ma-hooks` recebia <b>403</b> ao emitir telemetria em
  /// <c>POST /api/hook-events</c>. O controller esta mapeado para a area <c>Audit</c>, que
  /// exige admin para escrita — protecao pensada para impedir que alguem adultere a trilha,
  /// mas que barrava o proprio PRODUTOR dela. E a falha era silenciosa: a execucao seguia e o
  /// rastro dos guardrails se perdia sem ninguem perceber.</para>
  ///
  /// <para><b>O que isto significa:</b> menu escondido no frontend deixa de ser barreira de
  /// acesso e passa a ser so organizacao de tela — quem tiver um token valido alcanca qualquer
  /// endpoint. E aceitavel enquanto o produto e interno e os perfis sao de confianca; deixa de
  /// ser no dia em que houver usuario externo. Religar e trocar esta chave para
  /// <c>true</c>, sem tocar em codigo.</para>
  /// </summary>
  public const string EnforceConfigKey = "Rbac:EnforceAreaAuthorization";

  private readonly bool _enforce;

  public RbacAreaAuthorizationFilter(IConfiguration configuration)
    => _enforce = configuration.GetValue(EnforceConfigKey, defaultValue: false);

  public void OnAuthorization(AuthorizationFilterContext context)
  {
    if (!_enforce) return;

    var area = context.ActionDescriptor.EndpointMetadata.OfType<RbacAreaAttribute>().LastOrDefault()?.Area
               ?? RbacAreaMap.ForController((context.ActionDescriptor as ControllerActionDescriptor)?.ControllerName);
    if (string.IsNullOrEmpty(area)) return;

    var user = context.HttpContext.User;
    if (user?.Identity?.IsAuthenticated != true) return;

    if (user.IsAdmin() || user.IsGlobalAdmin()) return;

    var profileClaim = user.FindFirstValue(ProfileResolver.ProfileClaimType);
    var profile = ProfileResolver.FromCode(profileClaim);

    var request = context.HttpContext.Request;
    var areaAllowed = RbacMatrix.IsAllowed(profile, area)
      || RbacMatrix.IsReadLookupAllowed(request.Method, request.Path.Value);
    if (!areaAllowed)
    {
      Deny(context, "forbidden_area", area, profileClaim);
      return;
    }

    if (!HttpMethods.IsGet(request.Method)
        && RbacMatrix.RequiresAdminForWrite(area)
        && !user.IsAdmin()
        && !user.IsGlobalAdmin())
    {
      Deny(context, "forbidden_write", area, profileClaim);
    }
  }

  private static void Deny(AuthorizationFilterContext context, string error, string area, string? profileClaim)
  {
    context.HttpContext.RequestServices.GetService<ILoggerFactory>()?.CreateLogger("Rbac")
      .LogWarning("RBAC 403 ({Error}): perfil {Profile} em {Area} ({Method} {Path})",
        error, profileClaim ?? "(none)", area,
        context.HttpContext.Request.Method, context.HttpContext.Request.Path.Value);

    context.Result = new ObjectResult(new { error, area })
    {
      StatusCode = StatusCodes.Status403Forbidden,
    };
  }
}
