namespace PeopleBudget.Orchestrator.Domain.Enums;

/// <summary>
/// Comparacao aplicada por uma rota do grafo sobre um campo estruturado emitido
/// pelo agente.
///
/// Todo valor de campo e lista de strings, inclusive quando o contrato declara
/// valor unico. Por isso <see cref="Equals"/> e <see cref="Contains"/> nao sao
/// sinonimos: contencao pergunta se o valor esta entre os emitidos, igualdade
/// pergunta se ele e o UNICO emitido.
/// </summary>
public enum EWorkflowRouteOperator
{
  /// <summary>A lista e exatamente o valor comparado. Permite expressar
  /// "o escopo e SO backend".</summary>
  Equals = 0,

  /// <summary>Negacao de <see cref="Equals"/>.</summary>
  NotEquals = 1,

  /// <summary>A lista contem o valor comparado. Caso canonico:
  /// <c>scope contem backend</c>.</summary>
  Contains = 2,

  /// <summary>Negacao de <see cref="Contains"/>.</summary>
  NotContains = 3,

  /// <summary>O campo foi emitido com ao menos um valor. Nao usa valor de
  /// comparacao.</summary>
  Exists = 4,

  /// <summary>O campo nao foi emitido, ou veio vazio. Nao usa valor de
  /// comparacao.</summary>
  NotExists = 5,

  /// <summary>O valor emitido, lido como numero, e maior ou igual ao da rota.
  /// Caso canonico (RIC-227): <c>aderencia_refinamento >= 90</c> — o corte que
  /// decide se o fluxo pula uma etapa vive no CADASTRO do workflow, visivel e
  /// ajustavel, e nao escondido no texto de um prompt.</summary>
  GreaterThanOrEqual = 6,

  /// <summary>Maior estritamente, na leitura numerica.</summary>
  GreaterThan = 7,

  /// <summary>Menor ou igual, na leitura numerica.</summary>
  LessThanOrEqual = 8,

  /// <summary>Menor estritamente, na leitura numerica. Fecha o par do atalho:
  /// abaixo do corte, o fluxo segue pelo caminho completo.</summary>
  LessThan = 9
}
