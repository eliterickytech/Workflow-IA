using System.Text.RegularExpressions;

namespace PeopleBudget.Orchestrator.Hooks.Domain.Tools;

/// <summary>
/// Regra pura da validacao de conclusao de Step antes do handoff (porta do
/// <c>step_completion.py</c>): existencia dos artefatos de documentacao,
/// conteudo minimo, mencao a ISSUE no cabecalho e, no fluxo sdd-simple, a
/// sincronia entre <c>tasks.md</c> e <c>progress.md</c>. Sem IO — recebe os
/// conteudos ja lidos e devolve findings prontos para impressao.
/// </summary>
public static class StepCompletionRule
{
  /// <summary>Tamanho minimo de conteudo real (apos trim) exigido de um artefato.</summary>
  public const int MinChars = 300;

  /// <summary>
  /// Agentes que produzem/entregam a implementacao: ao concluir o Step, toda
  /// tarefa declarada em <c>tasks.md</c> precisa de conclusao registrada em
  /// <c>progress.md</c> (fonte unica de andamento).
  /// </summary>
  public static readonly string[] ImplementationAgentPrefixes =
  [
    "expert_developer",
    "frontend_specialist",
    "product_owner_final",
  ];

  /// <summary>Metadados de um artefato declarado em <c>agent_outputs.&lt;agent&gt;.artifacts</c>.</summary>
  public sealed record ArtifactSpec(string Name, string Type, bool Required);

  /// <summary>Resultado de um item validado: nome, status (ok/warn/fail/skip) e mensagens.</summary>
  public sealed record Finding(string Name, string Status, IReadOnlyList<string> Messages);

  /// <summary>
  /// Valida um artefato. Pula tipos nao-documentacao, globs e opcionais ausentes;
  /// reprova ausencia obrigatoria e conteudo curto; alerta quando o cabecalho nao
  /// cita a ISSUE. <paramref name="content"/> nulo significa arquivo inexistente.
  /// </summary>
  public static Finding CheckArtifact(ArtifactSpec artifact, string filePath, string? content, string issue)
  {
    var messages = new List<string>();

    if (artifact.Type != "documentation")
    {
      messages.Add($"tipo '{artifact.Type}' nao validado aqui");
      return new Finding(artifact.Name, "skip", messages);
    }

    if (artifact.Name.Contains('*'))
    {
      messages.Add("glob pattern, validacao manual recomendada");
      return new Finding(artifact.Name, "skip", messages);
    }

    if (!artifact.Required && content is null)
    {
      messages.Add("artefato opcional ausente (OK)");
      return new Finding(artifact.Name, "skip", messages);
    }

    if (content is null)
    {
      messages.Add($"arquivo nao existe: {filePath}");
      return new Finding(artifact.Name, "fail", messages);
    }

    var stripped = content.Trim();
    if (stripped.Length < MinChars)
    {
      messages.Add($"conteudo muito curto ({stripped.Length} chars, esperado >= {MinChars})");
      return new Finding(artifact.Name, "fail", messages);
    }

    var status = "ok";
    var head = content.Length <= 500 ? content : content[..500];
    if (!head.Contains(issue, StringComparison.Ordinal))
    {
      status = "warn";
      messages.Add($"cabecalho nao menciona ISSUE {issue}");
    }

    if (status == "ok")
      messages.Add($"OK ({stripped.Length} chars)");

    return new Finding(artifact.Name, status, messages);
  }

  /// <summary>
  /// Confere <c>tasks.md</c> (DECLARACAO das tarefas, sem checkbox) contra o
  /// <c>progress.md</c> (FONTE UNICA de conclusao). Retorna null quando algum dos
  /// arquivos nao existe (fluxo nao-sdd). Checkbox em <c>tasks.md</c> e legado e
  /// gera WARN. Para agentes de entrega (<see cref="ImplementationAgentPrefixes"/>),
  /// tarefa declarada sem conclusao correspondente no progress reprova o handoff.
  /// </summary>
  public static Finding? CheckSddSync(string? tasksText, string? progressText, string agentId)
  {
    if (tasksText is null || progressText is null)
      return null;

    var messages = new List<string>();
    var status = "ok";

    var declared = Regex
      .Matches(tasksText, @"^\s*(?:#{1,6}\s*)?(?:-\s*)?(?:\[(?:x|\s)\]\s*)?(T\d+)\s*[-:]", RegexOptions.Multiline)
      .Select(m => m.Groups[1].Value.ToUpperInvariant())
      .Distinct(StringComparer.OrdinalIgnoreCase)
      .ToList();

    var legacyCheckboxes = Regex.Matches(tasksText, @"^\s*-\s*\[(?:x|\s)\]", RegexOptions.Multiline).Count;
    if (legacyCheckboxes > 0)
    {
      status = "warn";
      messages.Add($"tasks.md tem {legacyCheckboxes} checkbox(es) legados - o andamento vive SOMENTE em progress.md; "
        + "remova os [ ]/[x] de tasks.md (tasks declara, progress rastreia).");
    }

    var doneMarker = new Regex(@"(concluid[oa]|done|completed|finalizad[oa]|100\s*%)", RegexOptions.IgnoreCase);
    var taskRef = new Regex(@"\bT\d+\b");
    var doneIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    foreach (var line in progressText.Replace("\r\n", "\n").Split('\n'))
    {
      if (!doneMarker.IsMatch(line)) continue;
      foreach (Match m in taskRef.Matches(line))
        doneIds.Add(m.Value.ToUpperInvariant());
    }

    var doneDeclared = declared.Count(doneIds.Contains);
    messages.Add($"tasks.md declara {declared.Count} tarefa(s); progress.md reporta {doneDeclared} delas concluida(s)");

    var isImpl = ImplementationAgentPrefixes.Any(p => agentId.StartsWith(p, StringComparison.Ordinal));
    if (isImpl)
    {
      if (declared.Count == 0)
      {
        status = "fail";
        messages.Add($"agente de entrega '{agentId}' mas tasks.md nao declara nenhuma tarefa T## "
          + "- lista de tarefas ausente/invalida.");
      }
      else
      {
        var pending = declared.Where(id => !doneIds.Contains(id)).ToList();
        if (pending.Count > 0)
        {
          status = "fail";
          messages.Add($"{pending.Count} tarefa(s) declaradas em tasks.md sem conclusao registrada em progress.md "
            + $"para o agente de entrega '{agentId}': {string.Join(", ", pending)}. Registre o status concluido "
            + "(com evidencia) em progress.md antes de passar o bastao.");
        }
      }
    }

    return new Finding("tasks.md <-> progress.md sync", status, messages);
  }
}
