namespace PeopleBudget.Orchestrator.Hooks.Domain.Coverage;

/// <summary>Item do checklist obrigatorio da execucao como a API devolve.</summary>
/// <param name="Id">Id estavel (<c>branch</c>, <c>ac-N</c>, <c>step-N</c>, <c>steps-pending</c>,
/// <c>pull-request</c>, <c>tracker-comment</c>).</param>
/// <param name="Kind">Branch, Criterion, Step, AwaitingSteps, PullRequest ou TrackerComment.</param>
/// <param name="IsFixed">Item fixo (toda execucao) ou dinamico.</param>
/// <param name="Title">Texto do item.</param>
/// <param name="Checked">Marcado.</param>
public sealed record ChecklistItemView(string Id, string Kind, bool IsFixed, string Title, bool Checked);

/// <summary>Evidencia que o gate verificou de um item fixo.</summary>
/// <param name="Kind"><see cref="ChecklistRule.Branch"/>, <see cref="ChecklistRule.PullRequest"/> ou
/// <see cref="ChecklistRule.TrackerComment"/>.</param>
/// <param name="Text">Evidencia legivel.</param>
public sealed record ChecklistEvidence(string Kind, string Text);

/// <summary>
/// Etapa do checklist obrigatorio no gate de entrega: os itens FIXOS que o gate ja verificou (branch e
/// base, PR, comentario na ISSUE) sao marcados pelo sistema; o que continuar pendente (criterios de
/// aceite, passos do agente, fixos sem evidencia) bloqueia a conclusao.
/// </summary>
public static class ChecklistRule
{
  /// <summary>Item fixo da branch.</summary>
  public const string Branch = "branch";
  /// <summary>Item fixo do PR.</summary>
  public const string PullRequest = "pull-request";
  /// <summary>Item fixo do comentario na ISSUE.</summary>
  public const string TrackerComment = "tracker-comment";

  /// <summary>Tipo da API para o nome usado na marcacao do sistema; null para item dinamico.</summary>
  public static string? SystemKind(ChecklistItemView item) => item.Kind switch
  {
    "Branch" => Branch,
    "PullRequest" => PullRequest,
    "TrackerComment" => TrackerComment,
    _ => null,
  };

  /// <summary>Evidencias a registrar: so as de itens fixos ainda nao marcados (uma por tipo).</summary>
  public static IReadOnlyList<ChecklistEvidence> ToMark(
    IReadOnlyList<ChecklistItemView> items, IEnumerable<ChecklistEvidence> evidence)
  {
    var open = items.Where(i => !i.Checked).Select(SystemKind).OfType<string>().ToHashSet(StringComparer.Ordinal);
    return evidence.Where(e => open.Contains(e.Kind) && !string.IsNullOrWhiteSpace(e.Text))
      .GroupBy(e => e.Kind, StringComparer.Ordinal).Select(g => g.First()).ToList();
  }

  /// <summary>Itens que continuam pendentes depois das marcacoes aceitas pela API.</summary>
  /// <param name="items">Itens lidos.</param>
  /// <param name="markedKinds">Tipos fixos marcados agora pelo gate.</param>
  public static IReadOnlyList<ChecklistItemView> Pending(
    IReadOnlyList<ChecklistItemView> items, IEnumerable<string> markedKinds)
  {
    var marked = markedKinds.ToHashSet(StringComparer.Ordinal);
    return items.Where(i => !i.Checked && !(SystemKind(i) is { } kind && marked.Contains(kind))).ToList();
  }

  /// <summary>Linha de um item pendente na mensagem do gate.</summary>
  public static string Line(ChecklistItemView item)
    => $"- [{item.Id}] {item.Title}{(item.IsFixed ? " (fixo)" : string.Empty)}";
}
