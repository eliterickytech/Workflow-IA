using PeopleBudget.Orchestrator.Application.Models.Rag;
namespace PeopleBudget.Orchestrator.Application.Interfaces.Rag;

/// <summary>
/// Gera uma resposta em linguagem natural a partir de uma pergunta + contexto
/// recuperado da base de conhecimento. Implementacao padrao usa o CLI do provider
/// (claude --print, estrategia CLI-only / sem API key). Instrucao: responder SO
/// com base no contexto e citar as fontes; se o contexto for insuficiente, dizer
/// que nao encontrou (nao alucinar).
/// </summary>
public interface IRagAnswerGenerator
{
  /// <summary><paramref name="style"/> = modo/estilo da resposta (direct, details,
  /// guide) — seleciona os templates .ai/_shared/templates/ask-ai/{prompt,result}/{style}.md.</summary>
  Task<string> GenerateAsync(
    string question,
    IReadOnlyList<KeywordKnowledgeHit> context,
    string style,
    CancellationToken ct = default);
}
