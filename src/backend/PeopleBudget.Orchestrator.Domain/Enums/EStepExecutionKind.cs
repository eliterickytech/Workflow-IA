namespace PeopleBudget.Orchestrator.Domain.Enums;

/// <summary>
/// O que de fato aconteceu no step registrado. Distingue trabalho de agente de
/// passagem estrutural do grafo — sem isso, um no que apenas decidiu a rota fica
/// indistinguivel na timeline de um agente que trabalhou, que foi como uma
/// execucao inteira chegou ao gate final sem que uma linha de codigo fosse
/// escrita (RIC-227).
///
/// Documentos gravados antes desta distincao desserializam como
/// <see cref="AgentRun"/>: e o unico valor que existia na pratica, ja que os nos
/// estruturais tambem eram registrados como se tivessem executado.
/// </summary>
public enum EStepExecutionKind
{
  /// <summary>O agente do step foi carregado e executado; a saida e dele.</summary>
  AgentRun = 0,

  /// <summary>No de decisao: escolheu a rota sem carregar agente. Nao produz
  /// saida propria.</summary>
  RoutingDecision = 1,

  /// <summary>No de convergencia (fan-in): fundiu os ramos que chegaram sem
  /// carregar agente. A saida e a fusao das entradas, nao trabalho novo.</summary>
  Convergence = 2,

  /// <summary>Etapa que o fluxo NAO percorreu porque uma rota o levou por outro
  /// caminho (RIC-227). Registrada de proposito: sem ela, quem olha a timeline
  /// depois nao distingue "essa etapa foi pulada" de "essa etapa nunca existiu
  /// no fluxo".</summary>
  Skipped = 3
}
