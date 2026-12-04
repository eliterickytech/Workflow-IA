namespace PeopleBudget.Orchestrator.Domain.Enums;

/// <summary>Natureza de um item do catalogo de pre-requisitos do preflight do
/// desktop. Persistido como string no Mongo (nome do enum).</summary>
public enum EPrerequisiteKind
{
  /// <summary>Base runtime agnostica de usuario (ex.: .NET SDK, Node, WebView2),
  /// verificada e instalada na Fase 0 (pre-login).</summary>
  Runtime = 1,

  /// <summary>CLI de um provider LLM (claude/codex/copilot/gemini), verificada e
  /// instalada na Fase 1 (pos-login), conforme o provider default/cadastrado.</summary>
  Cli = 2
}
