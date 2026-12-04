using MediatR;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Queries.AppConfig;

/// <summary>Nome do projeto ativo do usuario, para o cabecalho (RIC-93). Retorna
/// null quando nao ha projeto informado ou quando o projeto nao existe mais.</summary>
public record GetActiveProjectNameQuery(Guid? ProjectId) : IRequest<string?>;

public sealed class GetActiveProjectNameQueryHandler : IRequestHandler<GetActiveProjectNameQuery, string?>
{
  private readonly IProjectRepository _projects;

  public GetActiveProjectNameQueryHandler(IProjectRepository projects) => _projects = projects;

  public async Task<string?> Handle(GetActiveProjectNameQuery request, CancellationToken cancellationToken)
  {
    if (request.ProjectId is not { } id)
      return null;

    var project = await _projects.GetByIdAsync(new ProjectId(id), cancellationToken);
    return project?.Name;
  }
}
