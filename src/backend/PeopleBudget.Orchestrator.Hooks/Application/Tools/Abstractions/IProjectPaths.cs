namespace PeopleBudget.Orchestrator.Hooks.Application.Tools.Abstractions;

/// <summary>Raiz do repositorio resolvida (CLAUDE_PROJECT_DIR ou marcador .ai/).</summary>
public interface IProjectPaths
{
  string Root { get; }

  /// <summary>Slug do projeto ativo (RIC-95): prefixa <c>data/{slug}/**</c>.</summary>
  string Slug { get; }
}
