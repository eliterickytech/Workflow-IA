using PeopleBudget.Orchestrator.Application.Models.Preflight;
namespace PeopleBudget.Orchestrator.Application.Interfaces.Preflight;

/// <summary>
/// Diretorios de ferramentas instaladas per-user (Node portatil, .NET SDK local,
/// prefixo npm do usuario) e composicao do PATH aumentado. Fonte unica usada pelo
/// <c>ShellCommandRunner</c> (para o npm enxergar o node recem-instalado na mesma
/// sessao) e pelo <c>CliSessionManager.BuildEnvironment</c> (execucao dos agentes).
/// </summary>
public interface IUserToolPaths
{
  /// <summary>Diretorios de ferramentas do usuario que existem no disco.</summary>
  IReadOnlyList<string> ExistingToolDirectories();

  /// <summary>PATH aumentado: coloca os diretorios de ferramentas do usuario
  /// (existentes) na frente de <paramref name="currentPath"/>, sem duplicar.</summary>
  string ComposePath(string? currentPath);

  /// <summary>Persiste os diretorios de ferramentas existentes no PATH do USUARIO
  /// (HKCU, sem admin), de forma idempotente. Chamado apos cada instalacao.</summary>
  void EnsurePersistedOnUserPath();
}
