using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces.Preflight;
using PeopleBudget.Orchestrator.Application.Models.Preflight;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Application.Queries.Preflight;

/// <summary>Fase 0 do preflight: estado da base runtime (.NET SDK, Node, WebView2).</summary>
public record GetBasePreflightQuery : IRequest<BasePreflightDto>;

public class GetBasePreflightQueryHandler : IRequestHandler<GetBasePreflightQuery, BasePreflightDto>
{
  private readonly IPreflightService _preflight;

  public GetBasePreflightQueryHandler(IPreflightService preflight)
  {
    _preflight = preflight;
  }

  public Task<BasePreflightDto> Handle(GetBasePreflightQuery query, CancellationToken ct)
    => _preflight.GetBaseStatusAsync(ct);
}

/// <summary>Fase 1 do preflight: prontidao dos providers do usuario logado, com o
/// veredito funcional (status ou smoke) e o gate `>= 1 funcional`.</summary>
public record GetUserPreflightQuery(Guid? ProjectId = null) : IRequest<UserPreflightDto>;

public class GetUserPreflightQueryHandler : IRequestHandler<GetUserPreflightQuery, UserPreflightDto>
{
  private readonly IPreflightService _preflight;

  public GetUserPreflightQueryHandler(IPreflightService preflight)
  {
    _preflight = preflight;
  }

  public Task<UserPreflightDto> Handle(GetUserPreflightQuery query, CancellationToken ct)
    => _preflight.GetUserReadinessAsync(query.ProjectId, ct);
}

/// <summary>Gate consolidado de configuracao pos-login (RIC-157): descoberta de caminhos
/// pendente e/ou trava por falta de LLM funcional.</summary>
public record GetPreflightGateQuery(Guid? ProjectId = null) : IRequest<PreflightGateDto>;

public class GetPreflightGateQueryHandler : IRequestHandler<GetPreflightGateQuery, PreflightGateDto>
{
  private readonly IPreflightService _preflight;

  public GetPreflightGateQueryHandler(IPreflightService preflight)
  {
    _preflight = preflight;
  }

  public Task<PreflightGateDto> Handle(GetPreflightGateQuery query, CancellationToken ct)
    => _preflight.GetGateAsync(query.ProjectId, ct);
}
