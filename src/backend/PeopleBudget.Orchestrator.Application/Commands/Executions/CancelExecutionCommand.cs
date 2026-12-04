using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Application.Commands.Executions;

/// <summary>
/// Pedido de PARADA de uma execucao em andamento (RIC-227, Frente 6).
///
/// <para>Ate aqui nao havia como parar: o unico caminho era editar o banco na mao, e o worker
/// sobrescrevia o status ao encerrar — "Cancelada" virava "Falhou" segundos depois. Sem isso,
/// uma execucao que ja se sabe errada custa o tempo inteiro dela.</para>
///
/// <para>O cancelamento e COOPERATIVO: marca a decisao e quem executa percebe no proprio ciclo
/// de posse e para. Matar o processo por fora deixaria CLI orfa gastando token e escrevendo em
/// disco, invisivel para o Portal.</para>
/// </summary>
/// <param name="Reason">Motivo legivel — aparece na tela e fica no historico.</param>
public record CancelExecutionCommand(
  Guid ExecutionId,
  string Reason,
  string? ActorUserId = null,
  string? ActorEmail = null) : IRequest<ExecutionDto>;
