using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Application.Commands.LlmProviders;

/// <summary>
/// Re-sonda a CLI de UM provider e regrava o snapshot em
/// <c>users.projects[].llmProviders[]</c>. Disparado pelo slider apos instalar,
/// autenticar ou testar a conexao — o unico ponto que atualiza o status depois da
/// 1a carga. Retorna a linha atualizada, ou null se o provider nao existe.
/// </summary>
public record ReprobeLlmProviderCliCommand(Guid ProviderId, Guid? ProjectId = null)
  : IRequest<LlmProviderCliStatusDto?>;

public class ReprobeLlmProviderCliCommandHandler
  : IRequestHandler<ReprobeLlmProviderCliCommand, LlmProviderCliStatusDto?>
{
  private readonly ILlmProviderCliStatusService _status;

  public ReprobeLlmProviderCliCommandHandler(ILlmProviderCliStatusService status)
  {
    _status = status;
  }

  public Task<LlmProviderCliStatusDto?> Handle(ReprobeLlmProviderCliCommand command, CancellationToken ct)
    => _status.ReprobeAsync(command.ProviderId, command.ProjectId, forceSmoke: true, ct);
}
