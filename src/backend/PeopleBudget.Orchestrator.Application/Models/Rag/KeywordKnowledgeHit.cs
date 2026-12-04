using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;

namespace PeopleBudget.Orchestrator.Application.Models.Rag;

/// <summary>Um trecho recuperado por palavra-chave, pronto para citacao/contexto.</summary>
public record KeywordKnowledgeHit(
  string Title,
  string Source,
  string Snippet,
  string Lane,
  double Score);
