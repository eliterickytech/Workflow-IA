using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.SeedWork;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;

/// <summary>
/// Checklist obrigatorio de uma execucao com ISSUE, exibido na linha do tempo. Colecao propria
/// (<c>execution_checklists</c>, <c>_id</c> = id da execucao) e nao um campo do documento da execucao:
/// o worker e o tracking regravam a execucao inteira, e uma marcacao feita pelo agente no meio disso
/// seria perdida.
///
/// <list type="number">
/// <item>FIXO: branch da ISSUE criada da base certa (hotfix: master/main; normal: develop/dev).</item>
/// <item>DINAMICO: um item por criterio de aceite da ISSUE; sem criterios, os passos que o agente
/// registra antes de implementar (enquanto nao registra, fica o marcador de espera, que nunca e
/// marcado).</item>
/// <item>FIXO: PR com o template do frontend ou do backend para a mesma base da branch.</item>
/// <item>FIXO: resumo na ISSUE com o link de cada PR.</item>
/// </list>
///
/// <para>Quem marca: o sistema marca os FIXOS quando ha evidencia (gate de entrega do harness, fim do
/// workflow no Portal); o agente marca qualquer item com evidencia curta. Ninguem desmarca: a
/// conclusao da atividade exige todos marcados.</para>
///
/// <para><see cref="Version"/> e a concorrencia otimista do documento: cada alteracao incrementa e o
/// repositorio so grava sobre a versao lida.</para>
/// </summary>
public partial class ExecutionChecklist : AggregateRoot<Guid>
{
  /// <summary>Id do item fixo da branch.</summary>
  public const string BranchItemId = "branch";
  /// <summary>Id do item fixo do PR.</summary>
  public const string PullRequestItemId = "pull-request";
  /// <summary>Id do item fixo do comentario na ISSUE.</summary>
  public const string TrackerCommentItemId = "tracker-comment";
  /// <summary>Id do marcador de espera dos passos do agente.</summary>
  public const string AwaitingStepsItemId = "steps-pending";

  /// <summary>Evidencia minima para marcar um item.</summary>
  public const int MinEvidenceChars = 3;
  /// <summary>Evidencia guardada, no maximo.</summary>
  public const int MaxEvidenceChars = 500;
  /// <summary>Titulo de item dinamico, no maximo.</summary>
  public const int MaxTitleChars = 300;
  /// <summary>Itens dinamicos, no maximo.</summary>
  public const int MaxDynamicItems = 40;

  private const int BranchOrder = 10;
  private const int DynamicOrder = 100;
  private const int PullRequestOrder = 900;
  private const int TrackerCommentOrder = 910;

  private List<ExecutionChecklistItem> _items = new();

  /// <summary>Atividade da execucao.</summary>
  public Guid? ActivityId { get; private set; }

  /// <summary>Chave da ISSUE.</summary>
  public string Issue { get; private set; } = string.Empty;

  /// <summary>Origem dos itens dinamicos.</summary>
  public EChecklistCriteriaSource CriteriaSource { get; private set; }

  /// <summary>Versao do documento (concorrencia otimista).</summary>
  public int Version { get; private set; }

  public DateTime CreatedAt { get; private set; }
  public DateTime UpdatedAt { get; private set; }

  /// <summary>Execucao dona do checklist (o proprio id).</summary>
  public Guid ExecutionId => Id;

  /// <summary>Itens na ordem de exibicao.</summary>
  public IReadOnlyList<ExecutionChecklistItem> Items => _items.OrderBy(i => i.Order).ToList();

  /// <summary>Itens ainda nao marcados.</summary>
  public IReadOnlyList<ExecutionChecklistItem> Pending => Items.Where(i => _agentPlans.Count > 0 && i.Kind == EChecklistItemKind.Criterion
    ? !IsCriterionComplete(i.Id) && IsCriterionInApprovedScope(i.Id) : !i.Checked).ToList();

  /// <summary>Todos os itens marcados.</summary>
  public bool IsComplete => _items.Count > 0 && (_agentPlans.Count == 0 ? _items.All(i => i.Checked) : _agentPlans.All(p => p.Registered) && Pending.Count == 0);

  private ExecutionChecklist() { }

  /// <summary>Monta o checklist da execucao.</summary>
  /// <param name="executionId">Execucao.</param>
  /// <param name="activityId">Atividade.</param>
  /// <param name="issue">Chave da ISSUE.</param>
  /// <param name="criteria">Criterios de aceite lidos da ISSUE; null quando a ISSUE nao pode ser lida.</param>
  /// <param name="now">Instante (UTC).</param>
  public static ExecutionChecklist Create(
    Guid executionId, Guid? activityId, string issue, IReadOnlyList<string>? criteria, DateTime now)
  {
    if (executionId == Guid.Empty) throw new ArgumentException("ExecutionId obrigatorio.", nameof(executionId));
    if (string.IsNullOrWhiteSpace(issue)) throw new ArgumentException("ISSUE obrigatoria.", nameof(issue));

    var checklist = new ExecutionChecklist
    {
      Id = executionId,
      ActivityId = activityId,
      Issue = issue.Trim().ToUpperInvariant(),
      CriteriaSource = EChecklistCriteriaSource.Unresolved,
      CreatedAt = now,
      UpdatedAt = now,
      Version = 1,
    };
    checklist._items.Add(ExecutionChecklistItem.Fixed(BranchItemId, EChecklistItemKind.Branch,
      "Criar a branch da ISSUE a partir da base certa (hotfix: master/main; normal: develop/dev)", BranchOrder));
    checklist._items.Add(ExecutionChecklistItem.Fixed(PullRequestItemId, EChecklistItemKind.PullRequest,
      "Abrir o PR com o template do frontend ou do backend para a mesma base de onde a branch saiu", PullRequestOrder));
    checklist._items.Add(ExecutionChecklistItem.Fixed(TrackerCommentItemId, EChecklistItemKind.TrackerComment,
      "Escrever o resumo na ISSUE com o link do PR", TrackerCommentOrder));
    checklist.AddAwaitingSteps();
    if (criteria is not null) checklist.ApplyCriteria(criteria);
    return checklist;
  }

  /// <summary>
  /// Completa os itens dinamicos com os criterios lidos depois (a ISSUE nao pode ser lida na
  /// montagem). So vale enquanto a origem nao esta resolvida, ou seja, antes de o agente registrar
  /// passos.
  /// </summary>
  /// <returns>True quando o checklist mudou.</returns>
  public bool AttachCriteria(IReadOnlyList<string> criteria, DateTime now)
  {
    ArgumentNullException.ThrowIfNull(criteria);
    if (CriteriaSource != EChecklistCriteriaSource.Unresolved) return false;
    ApplyCriteria(criteria);
    Touch(now);
    return true;
  }

  /// <summary>
  /// Registra as tarefas junto aos criterios de aceite existentes. Passos ja
  /// marcados ficam; os nao marcados sao trocados pela lista nova.
  /// </summary>
  public void SetSteps(IEnumerable<string> steps, DateTime now)
  {
    if (_agentPlans.Count > 0) throw new DomainException("Registre tarefas por agente com stepOrder, stepRunId e criteria; nao substitua as tarefas globais.");
    ArgumentNullException.ThrowIfNull(steps);
    var kept = _items.Where(i => i.Kind == EChecklistItemKind.Step && i.Checked).ToList();
    var titles = new HashSet<string>(kept.Select(i => i.Title), StringComparer.OrdinalIgnoreCase);
    var fresh = steps.Select(CleanTitle).Where(t => t.Length > 0 && titles.Add(t)).ToList();
    if (kept.Count + fresh.Count == 0)
      throw new DomainException("Informe ao menos um passo de desenvolvimento.");
    if (kept.Count + fresh.Count > MaxDynamicItems)
      throw new DomainException($"No maximo {MaxDynamicItems} passos.");

    _items.RemoveAll(i => i.Kind is EChecklistItemKind.AwaitingSteps
      || (i.Kind == EChecklistItemKind.Step && !i.Checked));
    var next = kept.Select(i => int.TryParse(i.Id.AsSpan(5), out var n) ? n : 0).DefaultIfEmpty(0).Max() + 1;
    var order = kept.Select(i => i.Order).DefaultIfEmpty(DynamicOrder + MaxDynamicItems - 1).Max() + 1;
    foreach (var title in fresh)
      _items.Add(ExecutionChecklistItem.Dynamic($"step-{next++}", EChecklistItemKind.Step, title, order++));

    if (CriteriaSource != EChecklistCriteriaSource.Issue)
      CriteriaSource = EChecklistCriteriaSource.AgentSteps;
    Touch(now);
  }

  /// <summary>Marca o item com evidencia. Item ja marcado nao muda (idempotente).</summary>
  /// <param name="itemId">Id do item.</param>
  /// <param name="evidence">Evidencia curta (link do PR, commit, teste, arquivo).</param>
  /// <param name="checkedBy">Quem marcou: <c>agent</c>, <c>system</c> ou o e-mail do usuario.</param>
  /// <param name="now">Instante (UTC).</param>
  public ExecutionChecklistItem Check(string itemId, string evidence, string checkedBy, DateTime now)
  {
    if (_agentPlans.Count > 0 && (itemId.StartsWith("ac-", StringComparison.OrdinalIgnoreCase) || itemId.StartsWith("step-", StringComparison.OrdinalIgnoreCase)))
      throw new DomainException("Marque o CA ou a tarefa no plano do proprio agente com stepOrder e stepRunId.");
    var item = _items.FirstOrDefault(i => string.Equals(i.Id, (itemId ?? string.Empty).Trim(), StringComparison.OrdinalIgnoreCase))
      ?? throw new DomainException(
        $"Item '{itemId}' nao existe no checklist da {Issue}. Itens: {string.Join(", ", _items.OrderBy(i => i.Order).Select(i => i.Id))}.");
    if (item.Kind == EChecklistItemKind.AwaitingSteps)
      throw new DomainException(
        "Este item e so o marcador de espera: registre os passos de desenvolvimento com checklist_set_steps e marque cada passo.");
    if (item.Checked) return item;

    if (item.Kind == EChecklistItemKind.Criterion && AcceptanceApprovalRequired)
    {
      if (CurrentAcceptanceScope()?.ApprovedAt is null)
        throw new DomainException("Aguarde a aprovacao humana do plan.md apos o item 2 antes de executar e marcar os CAs.");
      if (!IsCriterionInApprovedScope(item.Id))
        throw new DomainException("Este CA esta pendente fora do escopo aprovado pelo humano. Nao amplie a aprovacao automaticamente.");
    }

    var text = (evidence ?? string.Empty).Trim();
    if (text.Length < MinEvidenceChars)
      throw new DomainException($"Informe a evidencia do item '{item.Id}' (link do PR, commit, teste ou arquivo).");

    item.MarkChecked(Truncate(text, MaxEvidenceChars), string.IsNullOrWhiteSpace(checkedBy) ? "agent" : checkedBy.Trim(), now);
    Touch(now);
    return item;
  }

  /// <summary>Marcacao do sistema num item FIXO, com a evidencia que o sistema verificou.</summary>
  /// <returns>True quando o item foi marcado agora.</returns>
  public bool MarkSystem(EChecklistItemKind kind, string evidence, DateTime now)
  {
    if (kind is not (EChecklistItemKind.Branch or EChecklistItemKind.PullRequest or EChecklistItemKind.TrackerComment))
      throw new DomainException("O sistema so marca os itens fixos (branch, PR e comentario na ISSUE).");
    var item = _items.FirstOrDefault(i => i.Kind == kind);
    if (item is null || item.Checked || string.IsNullOrWhiteSpace(evidence)) return false;

    item.MarkChecked(Truncate(evidence.Trim(), MaxEvidenceChars), "system", now);
    Touch(now);
    return true;
  }

  private void ApplyCriteria(IReadOnlyList<string> criteria)
  {
    var titles = criteria.Select(CleanTitle).Where(t => t.Length > 0)
      .Distinct(StringComparer.OrdinalIgnoreCase).Take(MaxDynamicItems).ToList();
    if (titles.Count == 0)
    {
      CriteriaSource = EChecklistCriteriaSource.AgentSteps;
      return;
    }

    _items.RemoveAll(i => i.Kind == EChecklistItemKind.AwaitingSteps);
    for (var index = 0; index < titles.Count; index++)
      _items.Add(ExecutionChecklistItem.Dynamic($"ac-{index + 1}", EChecklistItemKind.Criterion, titles[index], DynamicOrder + index));
    CriteriaSource = EChecklistCriteriaSource.Issue;
  }

  private void AddAwaitingSteps()
    => _items.Add(ExecutionChecklistItem.Dynamic(AwaitingStepsItemId, EChecklistItemKind.AwaitingSteps,
      "Aguardando os passos de desenvolvimento do agente (ISSUE sem criterios de aceite)", DynamicOrder));

  private void Touch(DateTime now)
  {
    UpdatedAt = now;
    Version++;
  }

  private static string CleanTitle(string? title)
    => Truncate(string.Join(' ', (title ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)), MaxTitleChars);

  private static string Truncate(string text, int max) => text.Length <= max ? text : text[..(max - 3)] + "...";
}

/// <summary>Item do checklist da execucao.</summary>
public class ExecutionChecklistItem
{
  /// <summary>Id estavel: <c>branch</c>, <c>ac-N</c>, <c>step-N</c>, <c>pull-request</c>, <c>tracker-comment</c>.</summary>
  public string Id { get; private set; } = string.Empty;
  public EChecklistItemKind Kind { get; private set; }
  public string Title { get; private set; } = string.Empty;
  public int Order { get; private set; }
  /// <summary>Item fixo (toda execucao) ou dinamico (criterio da ISSUE ou passo do agente).</summary>
  public bool IsFixed { get; private set; }
  public bool Checked { get; private set; }
  public DateTime? CheckedAt { get; private set; }
  /// <summary><c>agent</c>, <c>system</c> ou o e-mail de quem marcou.</summary>
  public string? CheckedBy { get; private set; }
  public string? Evidence { get; private set; }

  private ExecutionChecklistItem() { }

  internal static ExecutionChecklistItem Fixed(string id, EChecklistItemKind kind, string title, int order)
    => new() { Id = id, Kind = kind, Title = title, Order = order, IsFixed = true };

  internal static ExecutionChecklistItem Dynamic(string id, EChecklistItemKind kind, string title, int order)
    => new() { Id = id, Kind = kind, Title = title, Order = order, IsFixed = false };

  internal void MarkChecked(string evidence, string checkedBy, DateTime now)
  {
    Checked = true;
    CheckedAt = now;
    CheckedBy = checkedBy;
    Evidence = evidence;
  }
}
