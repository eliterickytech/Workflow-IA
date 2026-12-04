using System.Text;
using System.Text.RegularExpressions;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Interfaces.Execution;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;

namespace PeopleBudget.Orchestrator.Infrastructure.Workspace;

/// <summary>Atualiza somente o bloco gerenciado; o plano tecnico do agente e preservado.</summary>
public sealed class ExecutionChecklistPlanWriter : IExecutionChecklistPlanWriter
{
  public const string Start = "<!-- orchestrator-checklist:start -->";
  public const string End = "<!-- orchestrator-checklist:end -->";

  public async Task WriteAsync(ExecutionWorkspaceInfo workspace, ExecutionChecklistDto checklist, CancellationToken ct)
  {
    if (string.IsNullOrWhiteSpace(workspace.DeliverablesPath) || checklist.Stages is not { Count: > 0 }) return;
    var root = Path.GetFullPath(workspace.DeliverablesPath);
    foreach (var stage in checklist.Stages.Where(s => s.PlanPath is not null))
    {
      var planPath = Path.GetFullPath(Path.Combine(root, stage.PlanPath!));
      if (!planPath.StartsWith(root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        throw new IOException("Caminho do plano fora da pasta da atividade.");
      await WriteDocumentAsync(Path.GetDirectoryName(planPath)!, checklist with
      { Stages = [stage], Items = stage.DevelopmentItems ?? [], AcceptanceScope = stage.AcceptanceScope }, ct);
    }
    await WriteDocumentAsync(root, checklist, ct);
  }

  private static async Task WriteDocumentAsync(string root, ExecutionChecklistDto checklist, CancellationToken ct)
  {
    var path = Path.Combine(root, "plan.md");
    Directory.CreateDirectory(root);
    await using var guard = await AcquireAsync(Path.Combine(root, ".plan-checklist.lock"), ct);
    var text = File.Exists(path) ? await File.ReadAllTextAsync(path, ct) : "# Plano da atividade\n";
    var marker = Regex.Match(text, @"<!-- checklist-snapshot:([a-fA-F0-9-]+):(\d+) -->");
    if (marker.Success && Guid.TryParse(marker.Groups[1].Value, out var existingId)
      && existingId == checklist.ExecutionId && int.Parse(marker.Groups[2].Value) > checklist.SnapshotVersion) return;
    var block = Render(checklist);
    var begin = text.IndexOf(Start, StringComparison.Ordinal);
    if (begin >= 0)
    {
      var end = text.IndexOf(End, begin, StringComparison.Ordinal);
      if (end < 0) throw new IOException("Bloco de checklist incompleto em plan.md; conteudo preservado.");
      text = text[..begin] + block + text[(end + End.Length)..];
    }
    else text = text.TrimEnd() + "\n\n" + block + "\n";
    var temporary = Path.Combine(root, $".plan-checklist-{Guid.NewGuid():N}.tmp");
    try
    {
      await File.WriteAllTextAsync(temporary, text, new UTF8Encoding(false), ct);
      File.Move(temporary, path, overwrite: true);
    }
    finally { if (File.Exists(temporary)) File.Delete(temporary); }
  }

  private static string Render(ExecutionChecklistDto checklist)
  {
    var result = new StringBuilder().AppendLine(Start)
      .AppendLine($"<!-- checklist-snapshot:{checklist.ExecutionId}:{checklist.SnapshotVersion} -->")
      .AppendLine("## Checklist da execucao").AppendLine()
      .AppendLine($"Execucao: `{checklist.ExecutionId}`. Fonte: checklist persistido no Portal.").AppendLine();
    var stages = checklist.Stages!;
    if (checklist.StagePolicyVersion < 2 && checklist.AcceptanceScope is { ApprovedAt: not null } scope)
      result.AppendLine($"Escopo aprovado pelo humano {scope.ApprovedBy} em {scope.ApprovedAt:O}; gate {scope.GateId}.")
        .AppendLine($"CAs aprovados para desenvolvimento e diff: {string.Join(", ", scope.ApprovedCriterionIds!)}.")
        .AppendLine("CAs nao incluidos continuam pendentes fora do escopo desta aprovacao.").AppendLine();
    else if (checklist.StagePolicyVersion < 2 && checklist.AcceptanceScope is not null)
      result.AppendLine("Aguardando aprovacao humana do plan.md apos o item 2. Nao avancar ao item 3.").AppendLine();
    for (var index = 0; index < stages.Count; index++)
    {
      var stage = stages[index];
      result.AppendLine($"### Etapa {index + 1} de {stages.Count} - {stage.AgentName}")
        .AppendLine($"Tentativa: `{stage.StepRunId?.ToString() ?? "nao iniciada"}`.").AppendLine();
      if (stage.PlanPath is not null)
      {
        result.AppendLine($"Plano: `{stage.PlanPath}`. Repositorio: {Line(stage.RepositoryName ?? "aguardando runtime")}.").AppendLine();
        if (!stage.PlanRegistered) result.AppendLine("Aguardando os CAs e tarefas deste agente; nao assumir os criterios de outro repositorio.").AppendLine();
        if (stage.AcceptanceScope is { ApprovedAt: not null } ownScope)
          result.AppendLine($"Escopo aprovado pelo humano {ownScope.ApprovedBy}: {string.Join(", ", ownScope.ApprovedCriterionIds!)}. Gate: {ownScope.GateId}.").AppendLine();
        else if (stage.AcceptanceScope is not null) result.AppendLine("Aguardando aprovacao humana deste plano apos o item 2.").AppendLine();
      }
      foreach (var item in stage.Items)
      {
        var outcome = item.Checked ? "Sucesso" : item.Status == "Failed" ? "Erro" : "Pendente";
        result.AppendLine($"- [{(item.Checked ? "x" : " ")}] **{item.Id}** - {Line(item.Title)} - {outcome}");
        if (!string.IsNullOrWhiteSpace(item.Evidence)) result.AppendLine($"  - Evidencia: {Line(item.Evidence)}");
        if (item.Id == "acceptance-plan")
          foreach (var criterion in (stage.DevelopmentItems ?? checklist.Items).Where(i => i.Kind == "Criterion"))
          {
            result.AppendLine($"  - [{(criterion.Checked ? "x" : " ")}] {criterion.Id}: {Line(criterion.Title)}{(criterion.InApprovedScope ? "" : " - Fora do escopo aprovado pelo humano")}");
            foreach (var task in stage.DevelopmentItems?.Where(t => t.Kind == "Task" && t.CriterionId == criterion.Id) ?? [])
            {
              result.AppendLine($"    - [{(task.Checked ? "x" : " ")}] {task.Id}: {Line(task.Title)}");
              if (!string.IsNullOrWhiteSpace(task.Evidence)) result.AppendLine($"      - Evidencia: {Line(task.Evidence)}");
            }
            if (!string.IsNullOrWhiteSpace(criterion.Evidence)) result.AppendLine($"    - Evidencia do CA: {Line(criterion.Evidence)}");
          }
      }
      result.AppendLine();
    }
    return result.Append(End).ToString();
  }

  private static string Line(string text) => string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

  private static async Task<FileStream> AcquireAsync(string path, CancellationToken ct)
  {
    for (var attempt = 0; ; attempt++)
    {
      ct.ThrowIfCancellationRequested();
      try { return new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
      catch (IOException) when (attempt < 30) { await Task.Delay(100, ct); }
    }
  }
}
