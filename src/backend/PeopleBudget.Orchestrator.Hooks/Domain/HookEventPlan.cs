using System.Text.RegularExpressions;

namespace PeopleBudget.Orchestrator.Hooks.Domain;

/// <summary>Um hook dentro do plano de um evento, com a ferramenta a que se aplica.</summary>
/// <param name="Hook">Nome do hook — a mesma chave do despacho e da telemetria.</param>
/// <param name="ToolPattern">
/// Regex de nome de ferramenta, ancorada. <c>null</c> significa "todo disparo do evento",
/// usado nos eventos que nao tem ferramenta associada (SessionStart, Stop).
/// </param>
public readonly record struct PlannedHook(string Hook, string? ToolPattern)
{
  /// <summary>O hook se aplica a esta ferramenta?</summary>
  /// <param name="toolName">Nome da ferramenta do payload; null nos eventos sem ferramenta.</param>
  public bool AppliesTo(string? toolName)
  {
    if (ToolPattern is null) return true;
    if (string.IsNullOrEmpty(toolName)) return false;
    return Regex.IsMatch(
      toolName, $"^(?:{ToolPattern})$", RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1));
  }
}

/// <summary>
/// Quais hooks rodam em cada evento — a lista que antes vivia espalhada nos quatro
/// arquivos de harness (RIC-261).
///
/// <para>Ela saiu de la por CUSTO. Cada entrada de config virava um processo: um
/// <c>PreToolUse</c> de <c>Bash</c> subia CINCO instancias do binario, cada uma relendo
/// o payload e reconstruindo tudo. Com .dll framework-dependent isso passaria de 1,9s por
/// tool call. Agora o harness chama uma vez por evento e o despacho acontece aqui dentro,
/// num processo so.</para>
///
/// <para>Ha um ganho que nao e de performance: o casamento por ferramenta virou regra de
/// dominio testavel. Enquanto morava no campo <c>matcher</c> de quatro JSONs distintos,
/// nada impedia que Codex e Gemini divergissem do Claude em silencio — e divergir aqui
/// significa guardrail que nao dispara, cujo sintoma e a ausencia de mensagem.</para>
///
/// <para>A ORDEM importa e e preservada: guards de bloqueio antes dos de conteudo, para
/// que a recusa por falta de atividade registrada apareca antes de uma reclamacao sobre
/// comentario inline no mesmo arquivo.</para>
/// </summary>
public static class HookEventPlan
{
  /// <summary>
  /// Ferramentas de ESCRITA, somando os nomes dos quatro harnesses: Claude usa
  /// <c>Edit|Write|MultiEdit</c>, Codex usa <c>apply_patch|write_file|update_file</c> e
  /// Gemini usa <c>write_file|replace</c>. O casamento e case-insensitive porque os
  /// harnesses divergem so na caixa (<c>Edit</c> x <c>edit</c>).
  /// </summary>
  private const string WriteTools =
    "Edit|Write|MultiEdit|apply_patch|write_file|update_file|replace";

  /// <summary>
  /// Ferramentas que podem ser de um servidor MCP. Claude Code e Codex usam
  /// <c>mcp__servidor__tool</c>, o Gemini <c>mcp_servidor_tool</c> e o Copilot
  /// <c>servidor-tool</c> - por isso o hifen: nenhuma ferramenta propria das quatro CLIs tem
  /// hifen no nome. Entram tambem as duas ferramentas de recurso MCP do Claude Code.
  /// </summary>
  private const string McpTools = "mcp_.*|.+-.+|ListMcpResourcesTool|ReadMcpResourceTool";

  /// <summary>Ferramentas de SHELL nos quatro harnesses.</summary>
  private const string ShellTools = "Bash|shell|local_shell|run_shell_command|exec_command|shell_command";

  /// <summary>
  /// Nomes de evento equivalentes entre harnesses. O Gemini chama
  /// <c>BeforeTool</c>/<c>AfterTool</c> o que os demais chamam
  /// <c>PreToolUse</c>/<c>PostToolUse</c>.
  ///
  /// <para>RIC-272: os eventos de ciclo de vida tambem. Gemini dispara <c>BeforeAgent</c> quando
  /// o usuario manda o prompt e <c>AfterAgent</c> quando o agente termina o turno; o Copilot usa
  /// <c>userPromptSubmitted</c> e <c>agentStop</c>. Sem o apelido, o gate de workflow e os guards
  /// de fechamento nao rodavam nesses harnesses — a documentacao antiga dizia que eles "so tem
  /// gancho no nivel de tool", e a das proprias CLIs diz o contrario.</para>
  /// </summary>
  private static readonly Dictionary<string, string> EventAliases =
    new(StringComparer.OrdinalIgnoreCase)
    {
      ["BeforeTool"] = "PreToolUse",
      ["AfterTool"] = "PostToolUse",
      ["BeforeAgent"] = "UserPromptSubmit",
      ["AfterAgent"] = "Stop",
      ["userPromptSubmitted"] = "UserPromptSubmit",
      ["agentStop"] = "Stop",
    };

  private static readonly Dictionary<string, PlannedHook[]> Plans =
    new(StringComparer.OrdinalIgnoreCase)
    {
      ["UserPromptSubmit"] =
      [
        new("workflow_trigger_gate", null),
        new("model_call_budget", null),
      ],
      ["SessionStart"] =
      [
        new("session_context", null),
        new("check_workspace", null),
        new("check_hooks_build", null),
        new("execution_state_sync", null),
        new("stack_doc_mirror", null),
      ],
      ["SessionEnd"] =
      [
        new("usage_tracker", null),
      ],
      ["PreToolUse"] =
      [
        new("mcp_gateway_only", McpTools),
        new("workflow_trigger_gate", $"{WriteTools}|{ShellTools}"),
        new("file_scope_guard", $"{WriteTools}|{ShellTools}"),
        new("no_inline_comments", WriteTools),
        new("skill_mirror_guard", WriteTools),
        new("branch_name_guard", ShellTools),
        new("commit_no_verify_enforcer", ShellTools),
        new("mongo_review_guard", ShellTools),
        new("push_guard", ShellTools),
        new("usage_tracker", ShellTools),
      ],
      ["PostToolUse"] =
      [
        new("ascii_markdown_guard", WriteTools),
        new("no_inline_issue_id", WriteTools),
        new("secret_scan", WriteTools),
        new("agent_definition_validator", WriteTools),
        new("prettier_pollution_detector", ShellTools),
      ],
      ["BeforeModel"] =
      [
        new("model_call_budget", null),
      ],
      ["SubagentStop"] =
      [
        new("verify_with_git_diff", null),
        new("usage_tracker", null),
      ],
      ["Stop"] =
      [
        new("memory_update_reminder", null),
        new("issue_closure_validator", null),
        new("delivery_coverage_gate", null),
        new("gate_decision_reminder", null),
        new("usage_tracker", null),
      ],
    };

  /// <summary>Nomes de evento aceitos como subcomando.</summary>
  public static IReadOnlyCollection<string> EventNames => Plans.Keys;

  /// <summary>O subcomando e um evento (e nao um hook individual ou uma tool)?</summary>
  /// <param name="subcommand">Subcomando recebido na linha de comando.</param>
  public static bool IsEvent(string subcommand) => Plans.ContainsKey(Canonical(subcommand));

  /// <summary>Nome canonico do evento, resolvendo o apelido do harness.</summary>
  /// <param name="eventName">Nome como o harness chamou.</param>
  public static string Canonical(string eventName)
    => EventAliases.TryGetValue(eventName, out var canonical) ? canonical : eventName;

  /// <summary>
  /// Hooks que devem rodar para o evento, ja filtrados pela ferramenta e na ordem
  /// declarada. Evento desconhecido devolve vazio — nunca lanca: um harness novo que
  /// invente um evento nao pode derrubar a sessao.
  /// </summary>
  /// <param name="eventName">Nome do evento.</param>
  /// <param name="toolName">Ferramenta do payload, quando houver.</param>
  public static IReadOnlyList<string> HooksFor(string eventName, string? toolName)
  {
    if (!Plans.TryGetValue(Canonical(eventName), out var planned)) return [];

    var names = new List<string>(planned.Length);
    foreach (var hook in planned)
    {
      if (hook.AppliesTo(toolName)) names.Add(hook.Hook);
    }
    return names;
  }

  /// <summary>Todos os hooks citados pelo plano, sem filtro — usado por teste de inventario.</summary>
  public static IReadOnlyCollection<string> AllPlannedHooks()
    => Plans.Values.SelectMany(p => p).Select(p => p.Hook).Distinct(StringComparer.Ordinal).ToArray();
}
