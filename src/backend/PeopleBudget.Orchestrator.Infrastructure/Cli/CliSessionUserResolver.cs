using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
namespace PeopleBudget.Orchestrator.Infrastructure.Cli;

/// <summary>
/// Resolve o dono da sessao de CLI (RIC-136) nas duas hospedagens do orquestrador:
/// <list type="bullet">
///   <item><b>Worker</b> — escopo ambiente aberto pelo <c>ExecutionWorker</c> em volta da
///   execucao reivindicada. Nao ha requisicao HTTP nesse processo.</item>
///   <item><b>API</b> — claim do JWT da requisicao em curso.</item>
/// </list>
///
/// O escopo ambiente tem precedencia: quando o worker declarou explicitamente de quem e a
/// execucao, essa resposta e mais especifica que qualquer contexto de requisicao.
///
/// O acessor de HttpContext e opcional de proposito — no worker ele nem esta registrado.
/// </summary>
public sealed class CliSessionUserResolver(IHttpContextAccessor? httpContextAccessor = null)
  : ICliSessionUserResolver
{
  public Guid? Resolve()
  {
    if (CliSessionUserScope.CurrentUserId is { } ambient)
      return ambient;

    var principal = httpContextAccessor?.HttpContext?.User;
    var raw = principal?.FindFirstValue(ClaimTypes.NameIdentifier) ?? principal?.FindFirstValue("sub");
    return Guid.TryParse(raw, out var fromClaims) ? fromClaims : null;
  }
  public Guid? ResolveProjectId()
  {
    if (CliSessionUserScope.CurrentUserId is not null) return CliSessionUserScope.CurrentProjectId;
    var raw = httpContextAccessor?.HttpContext?.User.FindFirstValue("projectId");
    return Guid.TryParse(raw, out var projectId) ? projectId : null;
  }
}
