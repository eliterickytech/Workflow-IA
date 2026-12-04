using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using PeopleBudget.Orchestrator.Application.Interfaces.Integrations;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.Application.Services;

/// <summary>
/// <see cref="IDeliveryTrackerPublisher"/> sobre o leitor e o escritor de Jira do usuario
/// (<see cref="IJiraIssueReader"/> e <see cref="IJiraIssueWriter"/>), que resolvem host e PAT do dono
/// da execucao no banco: o worker nao tem usuario autenticado e nao le credencial de outro lugar.
///
/// <para>Os PRs vem do campo estruturado <c>prs</c> de cada etapa (ExpertDeveloper e
/// FrontendSpecialist), com <c>entrega_status</c> e <c>entrega_pendencia</c> no resumo. So entram
/// valores http(s): o campo e a URL real devolvida pelo DevopsEngineer.</para>
///
/// <para>Idempotencia: comentario existente que ja cite todos os PRs (inclusive o do proprio agente,
/// pela instrucao <c>ciclo-jira</c>) dispensa o comentario. Senao, o comentario anterior do workflow,
/// reconhecido por <see cref="Marker"/>, e editado no lugar; so sem ele um comentario novo e criado.</para>
/// </summary>
public sealed partial class DeliveryTrackerPublisher : IDeliveryTrackerPublisher
{
  /// <summary>Titulo que identifica o comentario de entrega do workflow na ISSUE.</summary>
  public const string Marker = "[workflow-ai] Entrega da";

  private const string PrsField = "prs";
  private const string StatusField = "entrega_status";
  private const string PendingField = "entrega_pendencia";
  private static readonly char[] PrSeparators = ['\n', '\r', ',', ' '];

  [GeneratedRegex(@"^[A-Za-z][A-Za-z0-9]+-\d+$")]
  private static partial Regex IssueKeyRegex();

  private readonly IJiraIssueReader _reader;
  private readonly IJiraIssueWriter _writer;

  public DeliveryTrackerPublisher(IJiraIssueReader reader, IJiraIssueWriter writer)
  {
    _reader = reader;
    _writer = writer;
  }

  public async Task<DeliveryTrackerPublication> PublishAsync(WorkflowExecution execution, CancellationToken ct = default)
  {
    ArgumentNullException.ThrowIfNull(execution);
    if (execution.Status is not (EExecutionStatus.Running or EExecutionStatus.Completed))
      return new(EDeliveryTrackerOutcome.Skipped, "Execucao nao concluida.");

    var issue = execution.Issue?.Trim();
    if (string.IsNullOrWhiteSpace(issue) || !IssueKeyRegex().IsMatch(issue))
      return new(EDeliveryTrackerOutcome.Skipped, "Atividade sem chave de ISSUE.");
    if (string.IsNullOrWhiteSpace(execution.OwnerUserId))
      return new(EDeliveryTrackerOutcome.Skipped, "Execucao sem dono: nao ha credencial de tracker para usar.");

    var deliveries = CollectDeliveries(execution.Steps);
    var urls = deliveries.SelectMany(d => d.PullRequests).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    if (urls.Count == 0)
      return new(EDeliveryTrackerOutcome.Skipped, "Nenhum PR emitido no campo prs.");

    var context = await _reader.GetIssueAsync(execution.OwnerUserId, issue, ct);
    if (context is null)
      return new(EDeliveryTrackerOutcome.Failed,
        $"Nao foi possivel ler a {issue} no Jira com a credencial do dono da execucao (tracker indisponivel ou nao configurado).",
        null, urls);

    var covering = context.Comments.FirstOrDefault(c => urls.All(url => Cites(c.Body, url)));
    if (covering is not null)
      return new(EDeliveryTrackerOutcome.AlreadyCommented, $"A {issue} ja tem comentario com os {urls.Count} PR(s).", covering.Id, urls);

    var body = BuildComment(issue, execution, deliveries, urls);
    var previous = context.Comments.LastOrDefault(c => c.Id is not null && c.Body.Contains($"{Marker} {issue}", StringComparison.Ordinal));
    if (previous is not null)
    {
      var updated = await _writer.UpdateCommentAsync(execution.OwnerUserId, issue, previous.Id!, body, ct);
      if (updated.Ok)
        return new(EDeliveryTrackerOutcome.Updated, $"Comentario de entrega {previous.Id} atualizado com {urls.Count} PR(s).", previous.Id, urls);
      if (updated.CommentId is not null)
        return new(EDeliveryTrackerOutcome.Failed, updated.Message ?? "O Jira recusou a edicao do comentario.", previous.Id, urls);
    }

    var created = await _writer.AddCommentAsync(execution.OwnerUserId, issue, body, ct);
    return created.Ok
      ? new(EDeliveryTrackerOutcome.Created, $"Comentario de entrega criado com {urls.Count} PR(s).", created.CommentId, urls)
      : new(EDeliveryTrackerOutcome.Failed, created.Message ?? "O Jira recusou o comentario.", null, urls);
  }

  /// <summary>Entrega declarada por uma etapa.</summary>
  /// <param name="Agent">Agente da etapa.</param>
  /// <param name="Status">entrega_status.</param>
  /// <param name="Pending">entrega_pendencia.</param>
  /// <param name="PullRequests">URLs do campo prs.</param>
  public sealed record StepDelivery(string Agent, string? Status, string? Pending, IReadOnlyList<string> PullRequests);

  /// <summary>Entregas das etapas que emitiram <c>prs</c> ou <c>entrega_status</c>, a ultima de cada agente.</summary>
  /// <param name="steps">Etapas da execucao.</param>
  public static IReadOnlyList<StepDelivery> CollectDeliveries(IEnumerable<ExecutionStepResult> steps)
  {
    var byAgent = new Dictionary<string, StepDelivery>(StringComparer.OrdinalIgnoreCase);
    foreach (var step in steps.OrderBy(s => s.CompletedAt))
    {
      if (step.Fields is not { } fields) continue;
      var prs = Field(fields, PrsField)
        .SelectMany(v => v.Split(PrSeparators,StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        .Where(v => v.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || v.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        .Select(v => v.TrimEnd('/', '.', ';', ')'))
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .ToList();
      var status = Field(fields, StatusField).FirstOrDefault();
      if (prs.Count == 0 && status is null) continue;
      byAgent[step.AgentName] = new StepDelivery(step.AgentName, status, Field(fields, PendingField).FirstOrDefault(), prs);
    }
    return byAgent.Values.ToList();
  }

  /// <summary>Texto do comentario (Jira wiki markup): resumo, entrega por agente e um PR por linha.</summary>
  /// <param name="issue">Chave da ISSUE.</param>
  /// <param name="execution">Execucao concluida.</param>
  /// <param name="deliveries">Entregas por agente.</param>
  /// <param name="urls">PRs.</param>
  public static string BuildComment(
    string issue, WorkflowExecution execution, IReadOnlyList<StepDelivery> deliveries, IReadOnlyList<string> urls)
  {
    var at = (execution.CompletedAt ?? DateTime.UtcNow).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
    var sb = new StringBuilder();
    sb.AppendLine($"h3. {Marker} {issue}");
    sb.AppendLine($"Resumo: o workflow conduzido pelo Portal registrou os PRs abaixo para a execucao {execution.Id} em {at} UTC. "
      + $"Situacao no momento do registro: {execution.Status}. A conclusao depende dos vereditos de qualidade e da conferencia do checklist obrigatorio; este comentario nao substitui esses gates.");
    sb.AppendLine("*Entrega por etapa:*");
    foreach (var delivery in deliveries)
    {
      var pending = string.IsNullOrWhiteSpace(delivery.Pending) ? string.Empty : $"; pendencia: {delivery.Pending}";
      sb.AppendLine($"* {delivery.Agent}: entrega {delivery.Status ?? "sem status"}, {delivery.PullRequests.Count} PR(s){pending}");
    }
    sb.AppendLine("*Pull Requests:*");
    foreach (var url in urls) sb.AppendLine($"* {url}");
    sb.Append($"Evidencias: relatorios das etapas, build e testes registrados na execucao {execution.Id} do Portal.");
    return sb.ToString();
  }

  /// <summary>O texto cita o PR pela URL (sem a barra final).</summary>
  private static bool Cites(string body, string url) => body.Contains(url.TrimEnd('/'), StringComparison.OrdinalIgnoreCase);

  private static IEnumerable<string> Field(IReadOnlyDictionary<string, IReadOnlyList<string>> fields, string name)
    => fields.FirstOrDefault(pair => string.Equals(pair.Key, name, StringComparison.OrdinalIgnoreCase)).Value
       ?.Where(v => !string.IsNullOrWhiteSpace(v)).Select(v => v.Trim()) ?? [];
}
