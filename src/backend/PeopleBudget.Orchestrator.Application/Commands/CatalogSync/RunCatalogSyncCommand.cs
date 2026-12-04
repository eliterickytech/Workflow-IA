using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces.CatalogSync;
using PeopleBudget.Orchestrator.Application.Models.CatalogSync;
using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.Application.Commands.CatalogSync;

/// <summary>Executa o sincronizador (RIC-63/RIC-176) no escopo do usuario+projeto:
/// dry-run, apply ou prune, opcionalmente restrito a uma direcao. Somente Admin
/// (validado no controller); serializado por lock single-flight por escopo.</summary>
public record RunCatalogSyncCommand(
  ECatalogSyncMode Mode,
  Guid Actor,
  CatalogSyncScope Scope,
  ESyncDirection? Direction = null)
  : IRequest<CatalogSyncRunResult>;

public class RunCatalogSyncCommandHandler
  : IRequestHandler<RunCatalogSyncCommand, CatalogSyncRunResult>
{
  private readonly ICatalogSyncService _service;

  public RunCatalogSyncCommandHandler(ICatalogSyncService service) => _service = service;

  public Task<CatalogSyncRunResult> Handle(RunCatalogSyncCommand cmd, CancellationToken ct)
    => _service.RunAsync(cmd.Mode, cmd.Actor, cmd.Scope, cmd.Direction, activity: null, ct);
}
