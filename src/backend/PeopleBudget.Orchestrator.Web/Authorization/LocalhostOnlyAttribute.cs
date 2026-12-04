using System.Net;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace PeopleBudget.Orchestrator.Web.Authorization;

/// <summary>Guard de rede para superficies internas <c>[AllowAnonymous]</c>
/// (RIC-188): os tool servers (<c>api/toolservers/*</c>) existem para serem
/// chamados por processos LOCAIS (ma-hooks, clientes MCP apontando para
/// http://localhost:6678). Sem autenticacao de usuario, o minimo e recusar
/// qualquer chamada que nao venha de loopback. Conexao sem IP remoto (in-process,
/// como o TestServer dos testes de integracao) e tratada como local.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class LocalhostOnlyAttribute : Attribute, IAuthorizationFilter
{
  public void OnAuthorization(AuthorizationFilterContext context)
  {
    var remote = context.HttpContext.Connection.RemoteIpAddress;
    if (IsLocal(remote, context.HttpContext.Connection.LocalIpAddress)) return;

    context.Result = new ObjectResult(new { error = "localhost_only" })
    {
      StatusCode = StatusCodes.Status403Forbidden,
    };
  }

  private static bool IsLocal(IPAddress? remote, IPAddress? local)
    => remote is null
       || IPAddress.IsLoopback(remote)
       || (local is not null && remote.Equals(local));
}
