namespace PeopleBudget.Orchestrator.Hooks.Application;

/// <summary>
/// Payload do evento de hook ja tipado e NEUTRO de provider — a Infrastructure
/// parseia o JSON do stdin de qualquer CLI (Claude Code, Codex, Gemini e
/// Copilot) para este DTO.
/// </summary>
public sealed record HookPayload(
  string? ToolName = null,
  string? Command = null,
  string? SessionId = null,
  string? Cwd = null,
  /// <summary>Evento real (PreToolUse, Stop, SessionStart, BeforeTool...).</summary>
  string? HookEventName = null,
  /// <summary>tool_input.file_path (hooks de Edit/Write).</summary>
  string? FilePath = null,
  /// <summary>Texto que o agente escreveu NESTE turno (HOOKS-3): Edit ->
  /// new_string; Write -> content; MultiEdit -> concat dos new_string.</summary>
  string? EditedText = null,
  /// <summary>Prompt do usuario (UserPromptSubmit).</summary>
  string? Prompt = null,
  /// <summary>tool_input/toolArgs cru (JSON) para gates que precisam do payload
  /// completo da tool (ex.: bridge de approval), nao apenas dos campos tipados.</summary>
  string? ToolInputJson = null,
  /// <summary>Servidor MCP da tool, quando o harness o informa no payload (Gemini:
  /// mcp_context.server_name).</summary>
  string? McpServerName = null,
  /// <summary>Payload em camelCase, o formato do Copilot CLI. Decide o formato da resposta de
  /// contexto: o Copilot le <c>additionalContext</c> no topo do JSON, os outros tres dentro de
  /// <c>hookSpecificOutput</c>.</summary>
  bool IsCamelCase = false,
  /// <summary>transcript_path: JSONL da sessao principal (Claude Code). Nulo no Copilot.</summary>
  string? TranscriptPath = null,
  /// <summary>agent_transcript_path: JSONL proprio do subagente (SubagentStop do Claude Code).</summary>
  string? AgentTranscriptPath = null,
  /// <summary>agent_id do subagente (SubagentStop do Claude Code).</summary>
  string? AgentId = null,
  /// <summary>agent_type do subagente, ex.: Explore, general-purpose (SubagentStop do Claude Code).</summary>
  string? AgentType = null);
