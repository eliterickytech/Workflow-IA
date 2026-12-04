using PeopleBudget.Orchestrator.Domain.Catalogs;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;

namespace PeopleBudget.Orchestrator.Application.Models.Cli;

/// <summary>Como o executavel da CLI foi encontrado — util no log e na tela.</summary>
public enum ECliExecutableSource
{
  /// <summary>Caminho absoluto configurado em <c>Cli:Executables</c>.</summary>
  Configured = 1,

  /// <summary>Encontrado no PATH da maquina. E o caso normal.</summary>
  Path = 2,

  /// <summary>Caminho cadastrado PARA O USUARIO desta sessao: para as CLIs de LLM vem de
  /// <c>users.projects[].llmProviders[].resolvedPath</c>; para as ferramentas de ambiente,
  /// de <c>users.resolvedToolPaths</c>. Tem a maior precedencia.</summary>
  User = 3,
}

/// <summary>Executavel resolvido de uma CLI.</summary>
public sealed record CliExecutable(string Tool, string FullPath, ECliExecutableSource Source);
