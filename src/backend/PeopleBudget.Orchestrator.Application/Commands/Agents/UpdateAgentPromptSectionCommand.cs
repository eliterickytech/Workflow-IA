using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Application.Commands.Agents;

/// <summary>Grava UMA secao dos dados do agente (RIC-213). Salvar por secao, e
/// nao o bloco inteiro, evita que duas edicoes concorrentes na mesma tela se
/// sobrescrevam por completo.</summary>
public record UpdateAgentPromptSectionCommand(
  string Id,
  string SectionKey,
  string Content) : IRequest<AgentPromptSectionsDto>;
