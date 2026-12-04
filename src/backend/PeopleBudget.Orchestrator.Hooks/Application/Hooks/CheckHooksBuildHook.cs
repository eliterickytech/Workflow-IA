using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Domain;

namespace PeopleBudget.Orchestrator.Hooks.Application.Hooks;

/// <summary>
/// SessionStart — avisa quando o <c>ma-hooks.dll</c> em execucao e mais ANTIGO que
/// os fontes do projeto de hooks (RIC-180): sinal de que alguem entregou mudanca de
/// hook sem republicar o binario. Sem este aviso o desvio e silencioso e o sintoma
/// aparece longe da causa (o gate de workflow ficou 5 dias anunciando "catalogo
/// vazio" porque o binario publicado era anterior a RIC-110 e ainda lia uma secao
/// do config.json que a propria RIC-110 removeu).
/// </summary>
public sealed class CheckHooksBuildHook(IHooksBuild build, IMessageTemplates templates) : IHook
{
  /// <summary>Folga para nao alarmar por diferenca de relogio ou por um build que
  /// acabou de rodar enquanto a sessao subia.</summary>
  private static readonly TimeSpan Tolerance = TimeSpan.FromMinutes(5);

  public string Name => "check_hooks_build";

  public HookDecision Execute(HookPayload payload)
  {
    if (build.BinaryUtc is not { } binary || build.NewestSourceUtc is not { } source)
      return HookDecision.Allow();

    if (source <= binary + Tolerance)
      return HookDecision.Allow();

    return HookDecision.Context(TemplateText.Substitute(
      templates.Load(Name, "context-stale-binary"),
      ("BINARY_AT", binary.ToString("yyyy-MM-dd HH:mm")),
      ("SOURCE_AT", source.ToString("yyyy-MM-dd HH:mm"))),
      eventName: "SessionStart");
  }
}
