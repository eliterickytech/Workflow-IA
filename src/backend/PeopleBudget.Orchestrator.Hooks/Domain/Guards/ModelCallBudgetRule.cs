using System.Globalization;

namespace PeopleBudget.Orchestrator.Hooks.Domain.Guards;

/// <summary>
/// Teto de chamadas de modelo por prompt, conferido ANTES da chamada (RIC-271, item 2.3).
///
/// <para>O teto de voltas do orquestrador (<c>Cli:MaxTurnsPerStep</c>) le o stream da CLI e
/// encerra o processo quando o limite passa: ele contabiliza depois. O Gemini e o unico harness
/// com evento entre o agente e o modelo (<c>BeforeModel</c>), entao so nele da para recusar a
/// chamada que estouraria o teto sem paga-la. Vale tambem para sessao aberta a mao, fora do
/// orquestrador, onde nao ha teto nenhum.</para>
///
/// <para>O padrao e o mesmo do <c>Cli:MaxTurnsPerStep</c> (60), tirado do banco em 23/09/2026:
/// voltas por step com p50 14 e maximo 50. O orquestrador manda um prompt por step, entao
/// "por prompt" aqui e "por step" la.</para>
///
/// PURA: contagem e limite -> HookDecision.
/// </summary>
public static class ModelCallBudgetRule
{
  /// <summary>Teto quando a variavel de ambiente nao define outro.</summary>
  public const int DefaultLimit = 60;

  /// <summary>Variavel de ambiente que troca o teto.</summary>
  public const string LimitVariable = "PEOPLEBUDGET_MAX_MODEL_CALLS_PER_PROMPT";

  /// <summary>Teto efetivo: o da variavel, se for inteiro positivo; senao o padrao.</summary>
  /// <param name="raw">Valor cru da variavel de ambiente.</param>
  public static int ResolveLimit(string? raw)
    => int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var limit) && limit > 0
      ? limit
      : DefaultLimit;

  /// <summary>Bloqueia a chamada que passaria do teto; a chamada de numero igual ao teto passa.</summary>
  /// <param name="callNumber">Numero desta chamada dentro do prompt, comecando em 1.</param>
  /// <param name="limit">Teto de chamadas por prompt.</param>
  /// <param name="blockTemplate">Mensagem de bloqueio, com {{CALLS}} e {{LIMIT}}.</param>
  public static HookDecision Evaluate(int callNumber, int limit, string blockTemplate)
    => callNumber > limit
      ? HookDecision.Block(TemplateText.Substitute(
          blockTemplate,
          ("CALLS", callNumber.ToString(CultureInfo.InvariantCulture)),
          ("LIMIT", limit.ToString(CultureInfo.InvariantCulture))))
      : HookDecision.Allow();
}
