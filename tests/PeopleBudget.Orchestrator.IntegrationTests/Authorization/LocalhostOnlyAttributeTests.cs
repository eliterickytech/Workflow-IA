using System.Net;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using PeopleBudget.Orchestrator.Web.Authorization;
using Xunit;

namespace PeopleBudget.Orchestrator.IntegrationTests.Authorization;

/// <summary>RIC-188: guard de rede dos tool servers internos — so loopback (ou
/// conexao in-process, RemoteIp null) passa; qualquer IP remoto leva 403.</summary>
public class LocalhostOnlyAttributeTests
{
  private static AuthorizationFilterContext NewContext(IPAddress? remote, IPAddress? local = null)
  {
    var http = new DefaultHttpContext();
    http.Connection.RemoteIpAddress = remote;
    http.Connection.LocalIpAddress = local;
    var actionContext = new ActionContext(http, new RouteData(), new ActionDescriptor());
    return new AuthorizationFilterContext(actionContext, new List<IFilterMetadata>());
  }

  private static int? StatusOf(AuthorizationFilterContext ctx)
    => (ctx.Result as ObjectResult)?.StatusCode;

  [Fact]
  public void Loopback_ipv4_and_ipv6_pass()
  {
    var v4 = NewContext(IPAddress.Loopback);
    new LocalhostOnlyAttribute().OnAuthorization(v4);
    Assert.Null(v4.Result);

    var v6 = NewContext(IPAddress.IPv6Loopback);
    new LocalhostOnlyAttribute().OnAuthorization(v6);
    Assert.Null(v6.Result);
  }

  /// <summary>Conexao in-process (TestServer/host interno) nao tem IP remoto.</summary>
  [Fact]
  public void InProcess_null_remote_passes()
  {
    var ctx = NewContext(remote: null);
    new LocalhostOnlyAttribute().OnAuthorization(ctx);
    Assert.Null(ctx.Result);
  }

  [Fact]
  public void Remote_address_is_denied()
  {
    var ctx = NewContext(IPAddress.Parse("10.20.30.40"));
    new LocalhostOnlyAttribute().OnAuthorization(ctx);
    Assert.Equal(StatusCodes.Status403Forbidden, StatusOf(ctx));
  }

  /// <summary>Chamada da propria maquina pela interface de rede (remote == local)
  /// tambem conta como local.</summary>
  [Fact]
  public void Same_host_non_loopback_passes()
  {
    var ip = IPAddress.Parse("192.168.0.10");
    var ctx = NewContext(ip, ip);
    new LocalhostOnlyAttribute().OnAuthorization(ctx);
    Assert.Null(ctx.Result);
  }
}
