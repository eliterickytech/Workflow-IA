using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;

namespace PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Models;

/// <summary>
/// Andamento de UM turno dentro de uma etapa de mesa redonda (RIC-227, Frente 2).
///
/// Uma etapa GroupChat e N+1 invocacoes de CLI em sequencia — uma por participante mais a
/// consolidacao — e ate aqui a etapa inteira aparecia como um unico bloco: mais de uma hora
/// sem nenhum sinal de avanco na tela. Reportar o turno permite mostrar "2 de 4 - An.
/// Requisitos" enquanto a etapa corre.
/// </summary>
/// <param name="Index">Posicao do turno, comecando em 1.</param>
/// <param name="Total">Quantos turnos a etapa tera, contando a consolidacao.</param>
/// <param name="AgentName">Quem fala neste turno.</param>
/// <param name="Output">Saida do turno; nula quando o turno esta apenas comecando.</param>
/// <param name="TokensUsed">Estimativa de tokens do turno.</param>
/// <param name="CostUsd">Custo do turno; zero quando a ferramenta nao informa.</param>
/// <param name="CostReported">Verdadeiro quando a ferramenta informou o custo do turno.</param>
/// <param name="Usage">Fonte, quebra e marca de estimativa do turno.</param>
public sealed record GroupChatTurnProgress(
  int Index,
  int Total,
  string AgentName,
  string? Output = null,
  int TokensUsed = 0,
  decimal CostUsd = 0m,
  bool CostReported = false,
  StepRunUsageDetail? Usage = null);
