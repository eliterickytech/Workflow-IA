using System.Text;
using System.Text.Json.Nodes;
using PeopleBudget.Orchestrator.Hooks.Application;
using PeopleBudget.Orchestrator.Hooks.Domain;

namespace PeopleBudget.Orchestrator.Hooks.Infrastructure.Protocol;

/// <summary>
/// Adaptador do protocolo de hooks — MULTI-PROVIDER (Claude Code, Codex CLI,
/// Gemini CLI e GitHub Copilot CLI).
///
/// Entrada (stdin JSON), variacoes aceitas:
///   - Claude Code / Codex / Gemini: tool_name + tool_input + session_id + hook_event_name
///   - Copilot CLI (camelCase):      toolName  + toolArgs  + sessionId
///
/// Saida:
///   - exit 0  = segue o fluxo;
///   - exit 2  = bloqueia a tool call, com o motivo no stderr;
///   - contexto para o proximo turno = JSON UNICO no stdout. Claude Code, Codex e
///     Gemini leem {"hookSpecificOutput":{"hookEventName":...,"additionalContext":...}};
///     o Copilot CLI so le {"additionalContext":...} no topo. Nao da para mandar os
///     dois a todos: o Codex recusa campo desconhecido no topo (a saida inteira falha).
///     Por isso o formato segue o do payload: camelCase e Copilot. Nunca escrever
///     texto plano no stdout — o Gemini exige stdout JSON-only.
///
/// Toda leitura e tolerante a falha — hook nunca quebra por payload invalido.
/// </summary>
public static class HookProtocol
{
  public const int ExitAllow = 0;
  public const int ExitBlock = 2;

  public static HookPayload ReadPayload()
  {
    try { return ParsePayload(Console.In.ReadToEnd()); }
    catch (Exception) { return new HookPayload(); }
  }

  /// <summary>Normalizacao pura, incluindo o payload snake_case observado no Kiro V3.</summary>
  public static HookPayload ParsePayload(string raw)
  {
    try
    {
      if (string.IsNullOrWhiteSpace(raw)) return new HookPayload();
      if (JsonNode.Parse(raw) is not JsonObject json) return new HookPayload();

      var toolInput = (json["tool_input"] ?? json["toolArgs"]) as JsonObject;
      var toolName = (Str(json["tool_name"]) ?? Str(json["toolName"])) switch
      {
        "execute_pwsh" or "execute_bash" => "Bash",
        "fs_write" or "fs_append" or "delete_file" => "Write",
        "str_replace" => "Edit",
        var original => original
      };

      return new HookPayload(
        ToolName: toolName,
        Command: Str(toolInput?["command"]),
        SessionId: Str(json["session_id"]) ?? Str(json["sessionId"]),
        Cwd: Str(json["cwd"]),
        HookEventName: Str(json["hook_event_name"]) ?? Str(json["hookEventName"]),
        FilePath: Str(toolInput?["file_path"]) ?? Str(toolInput?["filePath"]) ?? Str(toolInput?["path"]),
        EditedText: EditedText(toolName, toolInput),
        Prompt: Str(json["prompt"]) ?? Str(json["user_prompt"]),
        ToolInputJson: toolInput?.ToJsonString(),
        McpServerName: Str((json["mcp_context"] as JsonObject)?["server_name"])
          ?? Str((json["mcpContext"] as JsonObject)?["serverName"]),
        IsCamelCase: IsCamelCase(json),
        TranscriptPath: Str(json["transcript_path"]),
        AgentTranscriptPath: Str(json["agent_transcript_path"]),
        AgentId: Str(json["agent_id"]),
        AgentType: Str(json["agent_type"]));
    }
    catch (Exception)
    {
      return new HookPayload();
    }
  }

  /// <summary>Texto escrito NESTE turno (HOOKS-3, campo edited_text do payload):
  /// MultiEdit -> concat dos new_string; Write/content -> arquivo inteiro
  /// (criacao/sobrescrita); Edit -> new_string (so o trecho novo). Fallback de
  /// patch unificado (<c>patch</c>/<c>input</c>) para CLIs cuja ferramenta de
  /// escrita entrega o diff inteiro em vez do par antigo/novo — sem ele os
  /// scanners de conteudo ficariam registrados e mudos naquele harness.</summary>
  private static string? EditedText(string? toolName, JsonObject? toolInput)
  {
    if (toolInput is null) return null;

    var isMultiEdit = toolName == "MultiEdit"
      || (toolInput.ContainsKey("edits") && !toolInput.ContainsKey("content"));
    if (isMultiEdit && toolInput["edits"] is JsonArray edits)
    {
      var sb = new StringBuilder();
      foreach (var e in edits)
      {
        var ns = Str((e as JsonObject)?["new_string"]);
        if (ns is not null)
        {
          if (sb.Length > 0) sb.Append('\n');
          sb.Append(ns);
        }
      }
      return sb.ToString();
    }

    if (toolName == "Write" || toolInput.ContainsKey("content"))
      return Str(toolInput["content"]) ?? Str(toolInput["text"]);

    return Str(toolInput["new_str"]) ?? Str(toolInput["new_string"])
      ?? Str(toolInput["patch"])
      ?? Str(toolInput["input"]);
  }

  /// <summary>
  /// Decisao do dominio -> contrato do harness.
  ///
  /// <para>O <c>hookEventName</c> do contexto devolve o nome que o PROPRIO harness mandou no
  /// payload (RIC-272). O hook conhece o evento pelo nome canonico (<c>UserPromptSubmit</c>),
  /// mas o Gemini o chama de <c>BeforeAgent</c>; responder com o nome canonico seria responder a
  /// um evento que ele nao disparou.</para>
  /// </summary>
  public static int Emit(HookDecision decision, HookPayload payload)
  {
    switch (decision.Action)
    {
      case EHookAction.Block when IsTurnEnd(payload):
        Console.Out.WriteLine(TurnEndBlock(decision.Message ?? string.Empty).ToJsonString());
        return ExitAllow;

      case EHookAction.Block:
        Console.Error.WriteLine(decision.Message);
        return ExitBlock;

      case EHookAction.Warn:
        Console.Error.WriteLine(decision.Message);
        return ExitAllow;

      case EHookAction.Context:
        var output = payload.IsCamelCase
          ? new JsonObject { ["additionalContext"] = decision.Message }
          : new JsonObject
          {
            ["hookSpecificOutput"] = new JsonObject
            {
              ["hookEventName"] = payload.HookEventName ?? decision.EventName ?? "Stop",
              ["additionalContext"] = decision.Message,
            },
          };
        Console.Out.WriteLine(output.ToJsonString());
        return ExitAllow;

      default:
        return ExitAllow;
    }
  }

  /// <summary>
  /// O evento e o fim do turno do agente (Stop no Claude Code e no Codex, agentStop no Copilot,
  /// AfterAgent no Gemini)?
  /// </summary>
  public static bool IsTurnEnd(HookPayload payload)
    => payload.HookEventName is { } name
      && string.Equals(HookEventPlan.Canonical(name), "Stop", StringComparison.OrdinalIgnoreCase);

  /// <summary>
  /// Bloqueio do fim do turno no formato que as QUATRO CLIs leem: <c>{"decision":"block",
  /// "reason":...}</c> no stdout com exit 0. A CLI abre outro turno com o <c>reason</c> como
  /// prompt e o agente continua sozinho.
  ///
  /// <para>Exit 2 com stderr, o bloqueio dos outros eventos, nao serve aqui: o Copilot trata exit
  /// 2 no agentStop como simples aviso (a doc dele so honra o JSON). Claude Code, Codex e Gemini
  /// aceitam os dois; o JSON e o denominador comum. O Codex recusa campo desconhecido no topo,
  /// entao vao so os dois campos que todas documentam.</para>
  /// </summary>
  /// <param name="reason">Instrucao para o proximo turno.</param>
  public static JsonObject TurnEndBlock(string reason)
    => new() { ["decision"] = "block", ["reason"] = reason };

  /// <summary>
  /// Formato do Copilot CLI: chaves em camelCase (<c>sessionId</c>, <c>toolName</c>,
  /// <c>toolArgs</c>) e nenhuma das snake_case que Claude Code, Codex e Gemini mandam.
  /// </summary>
  private static bool IsCamelCase(JsonObject json)
    => (json.ContainsKey("sessionId") || json.ContainsKey("toolName") || json.ContainsKey("toolArgs"))
      && !json.ContainsKey("session_id")
      && !json.ContainsKey("hook_event_name");

  private static string? Str(JsonNode? node)
    => node is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;
}
