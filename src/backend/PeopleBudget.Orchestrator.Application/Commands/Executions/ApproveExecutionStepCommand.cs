using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Application.Commands.Executions;

/// <summary>
/// Decisao do operador sobre o gate de uma execucao.
///
/// <paramref name="StepOrder"/> e o step que o operador ESTAVA VENDO ao decidir, e
/// serve de guarda contra aprovacao obsoleta: entre a tela renderizar e o clique
/// chegar, o worker pode ter avancado, e sem essa checagem a aprovacao cairia as
/// cegas no step seguinte. Null significa "decidir sem conferir" — o contrato antigo,
/// preservado para nao quebrar chamadas existentes.
///
/// E <c>int</c> porque ordem de step e inteira e consecutiva em todo o sistema.
/// </summary>
public record ApproveExecutionStepCommand(
  string ExecutionId,
  int? StepOrder,
  bool Approved,
  string? Feedback) : IRequest<ExecutionDto>;

