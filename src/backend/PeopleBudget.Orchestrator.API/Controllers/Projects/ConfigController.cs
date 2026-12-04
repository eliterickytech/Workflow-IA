using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Hosting;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Queries.AppConfig;

namespace PeopleBudget.Orchestrator.API.Controllers.Projects;

/// <summary>Config leve para o cabecalho (RIC-93): o ambiente atual em que o backend
/// roda (do appsettings / ASPNETCORE_ENVIRONMENT) e o nome do projeto ativo do usuario
/// (resolvido do claim `projectId` do JWT). Acessivel a qualquer usuario autenticado.</summary>
[Authorize]
[ApiController]
[Route("api/[controller]")]
public class ConfigController : ControllerBase
{
  private readonly IHostEnvironment _environment;
  private readonly IMediator _mediator;

  public ConfigController(IHostEnvironment environment, IMediator mediator)
  {
    _environment = environment;
    _mediator = mediator;
  }

  /// <summary>GET /api/config — ambiente + projeto ativo do usuario logado.</summary>
  [HttpGet]
  public async Task<ActionResult<AppConfigDto>> Get(CancellationToken ct)
  {
    Guid? projectId = Guid.TryParse(User.FindFirstValue("projectId"), out var pid) ? pid : null;
    var projectName = await _mediator.Send(new GetActiveProjectNameQuery(projectId), ct);
    return Ok(new AppConfigDto(_environment.EnvironmentName, projectName));
  }
}
