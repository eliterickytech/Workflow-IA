using PeopleBudget.Orchestrator.Application.Interfaces.Preflight;
namespace PeopleBudget.Orchestrator.Application.Models.Preflight;

/// <summary>Resultado da execucao de um comando de shell no host.</summary>
public sealed record ShellCommandResult(int ExitCode, string StdOut, string StdErr)
{
  /// <summary>Saida combinada (stdout + stderr), aparada.</summary>
  public string Combined => $"{StdOut}\n{StdErr}".Trim();

  /// <summary>True quando o processo saiu com codigo 0.</summary>
  public bool Succeeded => ExitCode == 0;
}
