namespace PeopleBudget.Orchestrator.AgentFramework.Configuration;

/// <summary>
/// Tetos de concorrencia do runtime MAF (RIC-129). O runner in-process ja executa
/// os ramos de um fan-out em paralelo (Task.WhenAll no superstep); estes limites
/// controlam quantos processos de CLI podem rodar ao mesmo tempo, para nao
/// esgotar o host nem disputar a credencial da maquina (auth de CLI e por host,
/// RIC-117).
/// </summary>
public sealed class MafConcurrencyOptions
{
  public const string SectionName = "MafConcurrency";

  /// <summary>Teto GLOBAL de processos de CLI simultaneos no host, somando TODAS
  /// as execucoes. Piso 1.</summary>
  public int MaxConcurrentClisPerHost { get; set; } = 4;

  /// <summary>Teto de CLIs simultaneas DENTRO de uma unica execucao quando o
  /// workflow tem <c>ParallelFanOut = true</c>. Com a flag desligada o teto por
  /// execucao e sempre 1 (os ramos se revezam na CLI). Piso 1.</summary>
  public int MaxConcurrentBranchesPerExecution { get; set; } = 4;
}
