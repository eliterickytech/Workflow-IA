namespace PeopleBudget.Orchestrator.Hooks.Application.Tools.Abstractions;

/// <summary>Resultado da execucao de um processo externo (git, dotnet, ...).</summary>
public sealed record ProcResult(int ExitCode, string StdOut, string StdErr)
{
  public bool Ok => ExitCode == 0;
}

/// <summary>
/// Execucao de processos externos (git, dotnet) e gestao de porta local —
/// usada por <c>validate_branches</c> (git) e <c>ensure_tracking_api</c>
/// (health + subir/matar a API). Isola o <c>subprocess</c> cross-platform dos
/// .py. Nunca lanca: falha de spawn vira <see cref="ProcResult"/> com
/// <c>ExitCode = -1</c>.
/// </summary>
public interface IProcessRunner
{
  /// <summary>Roda um processo ate concluir (ou timeout) e captura stdout/stderr.</summary>
  ProcResult Run(string fileName, string arguments, string? workingDir = null, int timeoutSeconds = 60);

  /// <summary>Sobe um processo desanexado (nao aguarda), para a API local.</summary>
  bool StartDetached(string fileName, string arguments, string? workingDir = null);

  /// <summary>PIDs escutando a porta TCP informada (vazio se nenhum).</summary>
  IReadOnlyList<int> ListenersOnPort(int port);

  /// <summary>Encerra o processo pelo PID (best-effort).</summary>
  bool Kill(int pid);
}
