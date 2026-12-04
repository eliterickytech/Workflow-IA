namespace PeopleBudget.Orchestrator.Application.DTOs;

/// <summary>Uma secao da FORMA do prompt vista pela tela de edicao (RIC-213):
/// a estrutura vem da forma (<c>Key</c>, <c>Order</c>, <c>IsSlot</c>,
/// <c>Template</c>) e o conteudo vem do dado do agente (<c>Content</c>).</summary>
public record AgentPromptSectionDto(
  string Key,
  int Order,
  bool IsSlot,
  /// <summary>Texto fixo da secao (quando nao e slot) ou a dica de preenchimento
  /// exibida como hint/placeholder no Portal (quando e slot).</summary>
  string Template,
  /// <summary>Dado do agente para a secao. Vazio quando o agente ainda nao
  /// preencheu o slot; sempre vazio em secao fixa, que nao aceita dado por
  /// agente.</summary>
  string Content);

/// <summary>Edicao por secao da instrucao de um agente (RIC-213).
/// <c>UsesForm=false</c> distingue "agente ainda nao migrado para a forma" de
/// "agente com a forma adotada mas sem conteudo": no primeiro caso a lista de
/// secoes vem vazia e a tela nao oferece edicao por secao.</summary>
public record AgentPromptSectionsDto(
  string AgentId,
  bool UsesForm,
  string? FormId,
  string? FormName,
  string? FormVersion,
  List<AgentPromptSectionDto> Sections);

/// <summary>Preview do texto final montado por <c>PromptFormRenderer</c>, exibido
/// ao lado da edicao por secao.</summary>
public record AgentRenderedPromptDto(
  string AgentId,
  bool UsesForm,
  string? FormName,
  string? FormVersion,
  string RenderedPrompt);

/// <summary>Corpo do PUT que grava UMA secao. A chave da secao vai na rota.</summary>
public record UpdateAgentPromptSectionRequest(string Content);
