using System.Text;

namespace PeopleBudget.Orchestrator.Hooks.Domain;

/// <summary>
/// Combina as decisoes dos hooks de um evento numa unica resposta ao harness (RIC-261).
///
/// <para>Existe porque o harness passou a receber UMA resposta por evento, e nao uma por
/// hook. Antes, cada processo respondia por si e o proprio harness fazia essa combinacao;
/// trazer a regra para ca a torna explicita e testavel — e ela tem sutilezas que, erradas,
/// desligam guardrail em silencio.</para>
/// </summary>
public static class HookDecisionMerge
{
  /// <summary>
  /// Funde as decisoes preservando a ordem em que os hooks rodaram.
  ///
  /// <para>BLOQUEIO VENCE TUDO. Basta um hook recusar para a acao ser recusada, e as
  /// razoes de TODOS os que recusaram aparecem — nao so a do primeiro. Quem escreveu um
  /// arquivo fora de escopo E com comentario inline precisa saber das duas coisas, ou
  /// corrige uma, tenta de novo e leva a outra na cara.</para>
  ///
  /// <para>Num bloqueio, o contexto e descartado de proposito: a acao nao vai acontecer,
  /// entao injetar contexto sobre ela so gastaria janela do agente. Os avisos, esses,
  /// seguem junto — sao sobre o mesmo conteudo recusado.</para>
  ///
  /// <para>Sem bloqueio, avisos e contextos se acumulam: os avisos vao para o stderr e os
  /// contextos viram um bloco unico. Aqui nao ha atalho: um hook silencioso nao pode
  /// encobrir o aviso de outro.</para>
  /// </summary>
  /// <param name="decisions">Decisoes na ordem de execucao.</param>
  public static HookDecision Merge(IReadOnlyList<HookDecision> decisions)
  {
    if (decisions.Count == 0) return HookDecision.Allow();
    if (decisions.Count == 1) return decisions[0];

    var blocks = Messages(decisions, EHookAction.Block);
    var warns = Messages(decisions, EHookAction.Warn);

    if (blocks.Count > 0)
      return HookDecision.Block(Join([.. blocks, .. warns]));

    var contexts = Messages(decisions, EHookAction.Context);
    if (contexts.Count > 0)
    {
      var eventName = decisions
        .FirstOrDefault(d => d.Action == EHookAction.Context && d.EventName is not null)
        .EventName;

      return warns.Count > 0
        ? HookDecision.Context(Join([.. contexts, .. warns]), eventName)
        : HookDecision.Context(Join(contexts), eventName);
    }

    return warns.Count > 0 ? HookDecision.Warn(Join(warns)) : HookDecision.Allow();
  }

  /// <summary>Mensagens nao vazias das decisoes de um tipo, na ordem de execucao.</summary>
  /// <param name="decisions">Decisoes na ordem de execucao.</param>
  /// <param name="action">Tipo de decisao a colher.</param>
  private static List<string> Messages(IReadOnlyList<HookDecision> decisions, EHookAction action)
  {
    var messages = new List<string>();
    foreach (var decision in decisions)
    {
      if (decision.Action == action && !string.IsNullOrWhiteSpace(decision.Message))
        messages.Add(decision.Message.TrimEnd());
    }
    return messages;
  }

  /// <summary>Junta as mensagens com uma linha em branco entre elas.</summary>
  /// <param name="messages">Mensagens ja filtradas.</param>
  private static string Join(IReadOnlyList<string> messages)
  {
    if (messages.Count == 1) return messages[0];

    var sb = new StringBuilder();
    foreach (var message in messages)
    {
      if (sb.Length > 0) sb.Append("\n\n");
      sb.Append(message);
    }
    return sb.ToString();
  }
}
