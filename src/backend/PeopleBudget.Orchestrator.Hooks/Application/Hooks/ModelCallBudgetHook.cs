using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Domain;
using PeopleBudget.Orchestrator.Hooks.Domain.Guards;

namespace PeopleBudget.Orchestrator.Hooks.Application.Hooks;

/// <summary>
/// BeforeModel (Gemini) conta e barra chamadas de modelo acima do teto; UserPromptSubmit zera a
/// contagem (RIC-271, item 2.3). A regra fica em <see cref="ModelCallBudgetRule"/>.
///
/// <para>Nos harnesses sem <c>BeforeModel</c> o hook so recebe o <c>UserPromptSubmit</c> e zera
/// um contador que ninguem incrementa: inofensivo, e evita um plano de eventos por harness.</para>
/// </summary>
/// <param name="counter">Contagem por sessao, fora do processo.</param>
/// <param name="templates">Mensagem de bloqueio.</param>
/// <param name="readEnvironment">Leitura de ambiente; os testes a substituem.</param>
public sealed class ModelCallBudgetHook(
  IModelCallCounter counter,
  IMessageTemplates templates,
  Func<string, string?>? readEnvironment = null) : IHook
{
  private readonly Func<string, string?> _readEnvironment = readEnvironment ?? Environment.GetEnvironmentVariable;

  public string Name => "model_call_budget";

  public HookDecision Execute(HookPayload payload)
  {
    if (string.IsNullOrWhiteSpace(payload.SessionId)) return HookDecision.Allow();

    if (string.Equals(HookEventPlan.Canonical(payload.HookEventName ?? string.Empty), "UserPromptSubmit", StringComparison.OrdinalIgnoreCase))
    {
      counter.Reset(payload.SessionId);
      return HookDecision.Allow();
    }

    var callNumber = counter.Increment(payload.SessionId);
    if (callNumber == 0) return HookDecision.Allow();

    return ModelCallBudgetRule.Evaluate(
      callNumber,
      ModelCallBudgetRule.ResolveLimit(_readEnvironment(ModelCallBudgetRule.LimitVariable)),
      templates.Load(Name, "block"));
  }
}
