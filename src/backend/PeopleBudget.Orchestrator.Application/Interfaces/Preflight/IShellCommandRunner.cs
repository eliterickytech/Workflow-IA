using PeopleBudget.Orchestrator.Application.Models.Preflight;
namespace PeopleBudget.Orchestrator.Application.Interfaces.Preflight;

/// <summary>Executa comandos de shell do preflight (deteccao/instalacao) no host.
/// Abstraido para manter os servicos de preflight testaveis sem tocar em processos
/// reais.</summary>
public interface IShellCommandRunner
{
  Task<ShellCommandResult> RunAsync(string command, TimeSpan timeout, CancellationToken ct = default);
}
