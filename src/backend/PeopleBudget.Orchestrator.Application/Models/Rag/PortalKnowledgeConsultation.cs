namespace PeopleBudget.Orchestrator.Application.Models.Rag;

/// <summary>Contexto da consulta automatica, distinto de uma sessao de desenvolvimento.</summary>
public static class PortalKnowledgeConsultation
{
  public const string Instructions = "Voce responde uma consulta interna do Portal, somente leitura, e nao inicia uma sessao de desenvolvimento. O bootstrap de desenvolvimento do AGENTS.md nao se aplica a esta consulta: nao pergunte pelo harness, nao solicite ISSUE e nao ligue ou desligue o harness. Preserve os guardrails de protecao. Responda diretamente a pergunta do usuario usando apenas o contexto fornecido.";
}
