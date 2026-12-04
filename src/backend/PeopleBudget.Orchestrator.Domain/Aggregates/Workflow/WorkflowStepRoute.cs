using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;

/// <summary>
/// Aresta de saida condicional de um step: le um campo estruturado emitido pelo
/// agente e decide o proximo step.
///
/// Substitui apenas o lado do SUCESSO. Falha tecnica (excecao, timeout) continua
/// pelo ramo proprio do step, porque erro de execucao e ortogonal a decisao de
/// negocio.
///
/// A avaliacao vive aqui, no dominio, para servir tanto o runtime quanto a
/// validacao de design-time da tela.
/// </summary>
/// <param name="Field">Campo consultado. Null apenas quando
/// <paramref name="IsDefault"/>.</param>
/// <param name="Operator">Comparacao aplicada.</param>
/// <param name="Value">Valor comparado. Nao usado por <c>Exists</c> e
/// <c>NotExists</c>.</param>
/// <param name="TargetStepId">Step para onde o fluxo segue quando a rota casa.</param>
/// <param name="IsDefault">Rota "else": so dispara quando nenhuma outra casou.
/// No maximo uma por step.</param>
/// <param name="Verdict">Quando preenchido, a rota casa por VEREDITO em vez de
/// por campo — e a rota que o verificador usa para seguir, ajustar ou escalar.
/// Uma rota de veredito ignora <paramref name="Field"/>.</param>
/// <param name="MaxIterations">Teto de travessias desta aresta na execucao. So
/// faz sentido numa rota de RETORNO (alvo de Order menor): ao estourar, o loop
/// escala para gate humano. 0 = sem teto informado: numa rota de veredito AJUSTAR vale
/// <see cref="DefaultAdjustMaxIterations"/> (ver <see cref="EffectiveMaxIterations"/>); nas
/// demais, so a guarda global <c>MaxGraphIterations</c>.</param>
public record WorkflowStepRoute(
  string? Field,
  EWorkflowRouteOperator Operator,
  string? Value,
  WorkflowStepId TargetStepId,
  bool IsDefault = false,
  EStepVerdict? Verdict = null,
  int MaxIterations = 0)
{
  /// <summary>
  /// Teto de uma rota AJUSTAR que nao informou o proprio (RIC-271). Mesmo valor que o
  /// construtor de workflows ja preenche ao criar a rota pela tela.
  ///
  /// <para>Existe porque zero significava "sem teto": o loop de qualidade ficava limitado so
  /// pela guarda global <c>MaxGraphIterations</c> (100 iteracoes de grafo por run), e cada
  /// iteracao e um step inteiro, com dezenas de voltas de CLI. Pior: essa guarda e recriada a
  /// cada retomada pos-gate, entao entre retomadas o loop nao tinha limite nenhum. A contagem
  /// por aresta vive no agregado e sobrevive a retomada, por isso o piso mora aqui.</para>
  /// </summary>
  public const int DefaultAdjustMaxIterations = 3;

  /// <summary>True quando a rota decide por veredito, e nao por campo.</summary>
  public bool IsVerdictRoute => Verdict is not null;

  /// <summary>
  /// Teto que vale de fato: o informado quando positivo; o piso
  /// <see cref="DefaultAdjustMaxIterations"/> numa rota AJUSTAR sem teto; zero (sem teto
  /// proprio) nas demais rotas, que nao formam loop de qualidade.
  /// </summary>
  public int EffectiveMaxIterations
    => MaxIterations > 0 ? MaxIterations
      : Verdict == EStepVerdict.Adjust ? DefaultAdjustMaxIterations
      : 0;

  /// <summary>
  /// Avalia a rota contra os campos emitidos e o veredito do step. A rota
  /// default sempre devolve false aqui: quem decide se ela dispara e o compilador
  /// do grafo, que so a aciona quando nenhuma rota nao-default casou. Rota de
  /// veredito casa quando o veredito bate; rota de campo casa pela regra de
  /// campo, ignorando o veredito.
  /// </summary>
  public bool Matches(IReadOnlyDictionary<string, IReadOnlyList<string>>? fields, EStepVerdict verdict = EStepVerdict.None)
  {
    if (IsDefault)
      return false;

    if (IsVerdictRoute)
      return verdict == Verdict;

    if (string.IsNullOrWhiteSpace(Field))
      return false;

    var values = Lookup(fields);

    return Operator switch
    {
      EWorkflowRouteOperator.Exists => values.Count > 0,
      EWorkflowRouteOperator.NotExists => values.Count == 0,
      EWorkflowRouteOperator.Contains => ContainsValue(values),
      EWorkflowRouteOperator.NotContains => !ContainsValue(values),
      EWorkflowRouteOperator.Equals => IsExactly(values),
      EWorkflowRouteOperator.NotEquals => !IsExactly(values),
      EWorkflowRouteOperator.GreaterThanOrEqual => CompareNumeric(values, comparison => comparison >= 0),
      EWorkflowRouteOperator.GreaterThan => CompareNumeric(values, comparison => comparison > 0),
      EWorkflowRouteOperator.LessThanOrEqual => CompareNumeric(values, comparison => comparison <= 0),
      EWorkflowRouteOperator.LessThan => CompareNumeric(values, comparison => comparison < 0),
      _ => false
    };
  }

  /// <summary>
  /// Compara numericamente o valor emitido com o da rota (RIC-227).
  ///
  /// Todo campo e lista de strings, entao a leitura numerica pode falhar de tres formas —
  /// campo ausente, valor nao numerico, rota sem valor de comparacao — e as tres significam
  /// a MESMA coisa aqui: a rota nao casa. Um agente que responde "alta" onde a rota espera
  /// um numero nao pode disparar um atalho por acidente.
  ///
  /// A leitura e por cultura invariante: o agente pode escrever "92" ou "92.5", e o ponto
  /// decimal nao pode depender da cultura da maquina que roda o worker.
  /// </summary>
  private bool CompareNumeric(IReadOnlyList<string> values, Func<int, bool> accepts)
  {
    if (!TryReadNumber(Value, out var threshold))
      return false;

    var emitted = values
      .Select(raw => TryReadNumber(raw, out var parsed) ? parsed : (decimal?)null)
      .FirstOrDefault(parsed => parsed.HasValue);

    return emitted.HasValue && accepts(emitted.Value.CompareTo(threshold));
  }

  private static bool TryReadNumber(string? raw, out decimal number)
  {
    number = 0m;

    if (string.IsNullOrWhiteSpace(raw))
      return false;

    var cleaned = raw.Trim().TrimEnd('%').Trim();

    return decimal.TryParse(
      cleaned,
      System.Globalization.NumberStyles.Float,
      System.Globalization.CultureInfo.InvariantCulture,
      out number);
  }

  /// <summary>O dicionario do envelope ja ignora caixa, mas a rota pode ser
  /// avaliada contra dicionarios montados fora dele.</summary>
  private IReadOnlyList<string> Lookup(IReadOnlyDictionary<string, IReadOnlyList<string>>? fields)
  {
    if (fields is null || Field is null)
      return Array.Empty<string>();

    if (fields.TryGetValue(Field, out var direct))
      return direct ?? Array.Empty<string>();

    foreach (var pair in fields)
    {
      if (string.Equals(pair.Key, Field, StringComparison.OrdinalIgnoreCase))
        return pair.Value ?? Array.Empty<string>();
    }

    return Array.Empty<string>();
  }

  private bool ContainsValue(IReadOnlyList<string> values)
    => Value is not null && values.Contains(Value, StringComparer.OrdinalIgnoreCase);

  private bool IsExactly(IReadOnlyList<string> values)
    => Value is not null
       && values.Count == 1
       && string.Equals(values[0], Value, StringComparison.OrdinalIgnoreCase);

  /// <summary>True quando o operador compara contra um valor e portanto exige
  /// <see cref="Value"/> preenchido. Rota de veredito nunca exige valor.</summary>
  public bool RequiresValue
    => !IsVerdictRoute
       && Operator is not (EWorkflowRouteOperator.Exists or EWorkflowRouteOperator.NotExists);
}
