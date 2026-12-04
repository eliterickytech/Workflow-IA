using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.SeedWork;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;

public record ExecutionStepResult(
  Guid StepId,
  AgentId AgentId,
  string AgentName,
  int StepOrder,
  int TokensUsed,
  decimal CostUsd,
  string Output,
  DateTime CompletedAt)
{
  /// <summary>Veredito qualitativo produzido por um verificador. Documentos
  /// gravados antes do envelope de transicao desserializam como
  /// <see cref="EStepVerdict.None"/>, que equivale ao comportamento anterior.</summary>
  public EStepVerdict Verdict { get; init; } = EStepVerdict.None;

  /// <summary>Campos estruturados emitidos pelo step, base do roteamento por
  /// condicao. O valor e sempre lista, inclusive para escalar (lista de um
  /// elemento), para que igualdade e continencia sejam avaliadas pelo mesmo
  /// caminho. Null quando o step nao declara contrato de saida.</summary>
  public IReadOnlyDictionary<string, IReadOnlyList<string>>? Fields { get; init; }

  /// <summary>
  /// Voltas do loop agentico que o step deu (RIC-232) — quantas vezes a CLI leu, pensou e agiu
  /// antes de entregar.
  ///
  /// <para>E o que liga tokens e tempo. A DRHOPERACAO-53 gastou 10,2 milhoes de tokens para
  /// produzir 12,5 mil caracteres, e o prompt montado explica 44 mil: o resto e historico
  /// reenviado a cada volta, com custo crescendo pelo QUADRADO deste numero.</para>
  ///
  /// <para>Nulo e "nao medido": execucao anterior a esta medida, ou CLI que nao reporta.
  /// Zero nunca e gravado — seria uma medida impossivel para um step que produziu saida.</para>
  /// </summary>
  public int? Turns { get; init; }

  /// <summary>Parte do tempo do step gasta falando com o modelo, separada do tempo de
  /// ferramenta local. Sem essa separacao nao da para saber se um step lento e modelo pensando
  /// ou comando rodando — problemas diferentes, solucoes diferentes.</summary>
  public long? ApiDurationMs { get; init; }

  /// <summary>Motivo pelo qual o fluxo chegou a este step vindo de uma aresta
  /// de retorno ou de falha. Alimenta a reexecucao: sem isso o step recebe a
  /// mesma entrada e produz a mesma saida.</summary>
  public string? Feedback { get; init; }

  /// <summary>O que aconteceu neste step: trabalho de agente ou passagem
  /// estrutural do grafo. Documentos antigos desserializam como
  /// <see cref="EStepExecutionKind.AgentRun"/>.</summary>
  public EStepExecutionKind Kind { get; init; } = EStepExecutionKind.AgentRun;

  /// <summary>Verdadeiro quando nenhum agente foi executado neste step. Base do
  /// criterio de saude do fluxo: execucao cujo passo de implementacao nunca
  /// carregou agente nao pode ser tratada como entrega.</summary>
  public bool RanAgent => Kind == EStepExecutionKind.AgentRun;
}

/// <summary>
/// Quantas vezes uma aresta do grafo foi percorrida nesta execucao. Mutavel e
/// nao-readonly por exigencia do driver do Mongo. A contagem e por aresta
/// (par origem/destino) e nao global: duas arestas de retorno distintas contam
/// separado, e a contagem sobrevive a pausa por aprovacao e a retomada, ja que
/// vive no aggregate e nao no escopo em memoria do run.
/// </summary>
