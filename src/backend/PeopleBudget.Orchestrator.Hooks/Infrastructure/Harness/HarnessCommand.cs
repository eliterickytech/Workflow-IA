using PeopleBudget.Orchestrator.Hooks.Application;
using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Domain.Harness;

namespace PeopleBudget.Orchestrator.Hooks.Infrastructure.Harness;

/// <summary>
/// Comando <c>ma-hooks harness on|off|status --session &lt;id&gt;</c>: grava a resposta da pergunta
/// "Deseja utilizar o harness?".
///
/// <para>A resposta precisa virar comando porque quem decide se um hook roda e o <c>ma-hooks</c>,
/// chamado pela CLI a cada evento, e nao o modelo. Um comando de terminal qualquer CLI roda do
/// mesmo jeito: Claude Code, Copilot, Codex e Gemini passam a seguir a mesma regra.</para>
///
/// <para>O <c>on</c> nao sobe o ambiente. O "Sim" sao dois comandos, nesta ordem: o
/// <c>start-workflow-ai.exe</c> (derruba, republica o <c>ma-hooks</c> e sobe tudo do codigo atual)
/// e depois este <c>on</c>, que grava a resposta e reimprime o contexto lido da API nova. Separados,
/// o modelo enxerga a saida da subida e roda cada um com o tempo limite certo, e o <c>on</c> ja roda
/// com o <c>ma-hooks</c> recem-publicado. Se a subida foi pulada e a API esta fora, o contexto
/// reimpresso diz isso, e o AGENTS.md manda rodar a subida.</para>
/// </summary>
public static class HarnessCommand
{
  /// <summary>Executa o comando.</summary>
  /// <param name="args">Argumentos depois de <c>harness</c>.</param>
  /// <param name="store">Respostas por sessao.</param>
  /// <param name="sessionContext">Fabrica do hook de contexto, reimpresso depois do <c>on</c>.</param>
  public static int Run(IReadOnlyList<string> args, IHarnessModeStore store, Func<IHook> sessionContext)
  {
    var action = args.Count > 0 ? args[0].Trim().ToLowerInvariant() : string.Empty;
    var session = Option(args, "--session");

    if (action is "on" or "off" or "status" && string.IsNullOrWhiteSpace(session))
    {
      Console.Error.WriteLine("uso: ma-hooks harness on|off|status --session <id da sessao>");
      Console.Error.WriteLine("ID original da sessao ausente. Nao use uma sessao default; confira o hook de inicio e abra uma nova conversa.");
      return 1;
    }

    switch (action)
    {
      case "status":
        Console.WriteLine($"Harness da sessao {HarnessSessionKey.Of(session)}: {Describe(store.Get(session))}.");
        return 0;

      case "off":
        store.Set(session, EHarnessMode.Off);
        Console.WriteLine($"Harness DESLIGADO na sessao {HarnessSessionKey.Of(session)}.");
        Console.WriteLine("Nesta sessao nao ha ISSUE, workflow, tracking nem MCP: nao peca ISSUE nem workflow.");
        Console.WriteLine("Continuam valendo os guardrails de protecao: segredo em arquivo, push em branch");
        Console.WriteLine("compartilhada, commit sem hook, comentario inline e MCP fora do gateway.");
        return 0;

      case "on":
        store.Set(session, EHarnessMode.On);
        Console.WriteLine($"Harness LIGADO na sessao {HarnessSessionKey.Of(session)}.");

        var context = sessionContext().Execute(new HookPayload(SessionId: session, HookEventName: "SessionStart"));
        if (!string.IsNullOrWhiteSpace(context.Message))
        {
          Console.WriteLine();
          Console.WriteLine(context.Message);
        }
        Console.WriteLine();
        Console.WriteLine("MCP: harness ligado nao confirma tools disponiveis nesta conversa.");
        Console.WriteLine("A ponte peoplebudget atualiza o catalogo automaticamente. Antes de declarar a integracao pronta,");
        Console.WriteLine("confirme que as tools foram expostas e execute uma chamada de leitura da ISSUE pela tool Jira.");
        Console.WriteLine("Sem tools, confira a saida de peoplebudget em MCP: List Servers no VS Code: ela distingue");
        Console.WriteLine("API indisponivel, HTTP 401/403 e catalogo disponivel. Nao conclua que e falha do Copilot sem evidencia.");
        return 0;

      default:
        Console.Error.WriteLine("uso: ma-hooks harness on|off|status --session <id da sessao>");
        return 1;
    }
  }

  /// <summary>Descricao do modo para a pessoa.</summary>
  /// <param name="mode">Modo gravado.</param>
  public static string Describe(EHarnessMode mode) => mode switch
  {
    EHarnessMode.On => "ligado",
    EHarnessMode.Off => "desligado (so guardrails de protecao)",
    _ => "sem resposta ainda (vale como ligado)",
  };

  private static string? Option(IReadOnlyList<string> args, string name)
  {
    for (var i = 0; i < args.Count - 1; i++)
    {
      if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(args[i + 1]))
        return args[i + 1].Trim();
    }
    return null;
  }
}
