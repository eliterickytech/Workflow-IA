namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Cli;

/// <summary>
/// Saidas de <c>stream-json</c> colhidas das CLIs reais em 23/09/2026 (RIC-271), com um prompt
/// que obriga uma chamada de ferramenta. Encurtadas nos campos longos, preservando chaves,
/// ordem e os valores que o codigo le.
/// </summary>
internal static class CliStreamSamples
{
  /// <summary>
  /// claude 2.1.143: 3 eventos de assistant, mas 2 mensagens (a primeira chega em dois eventos,
  /// raciocinio e chamada de ferramenta) — e o <c>num_turns</c> do resultado e 2.
  /// </summary>
  public const string Claude = """
    {"type":"system","subtype":"init","cwd":"C:\\tmp","session_id":"s1","tools":["Glob"]}
    {"type":"rate_limit_event","rate_limit_info":{"status":"allowed"}}
    {"type":"assistant","message":{"model":"claude-opus-4-7","id":"msg_011CfKnFLmxhXhV1zbMuTcyb","type":"message","role":"assistant","content":[{"type":"thinking","thinking":"listar"}],"usage":{"input_tokens":6}}}
    {"type":"assistant","message":{"model":"claude-opus-4-7","id":"msg_011CfKnFLmxhXhV1zbMuTcyb","type":"message","role":"assistant","content":[{"type":"tool_use","id":"toolu_01GRbzKw8VaaspxaZsQhHUKc","name":"Glob","input":{"pattern":"*.txt"}}],"usage":{"input_tokens":6}}}
    {"type":"user","message":{"role":"user","content":[{"tool_use_id":"toolu_01GRbzKw8VaaspxaZsQhHUKc","type":"tool_result","content":"a.txt\nb.txt"}]}}
    {"type":"assistant","message":{"model":"claude-opus-4-7","id":"msg_011CfKnFY47VRA99d1NjJLsV","type":"message","role":"assistant","content":[{"type":"text","text":"2"}],"usage":{"input_tokens":1}}}
    {"type":"result","subtype":"success","is_error":false,"duration_ms":4416,"duration_api_ms":5166,"num_turns":2,"result":"2","total_cost_usd":0.38264624999999997,"usage":{"input_tokens":7,"cache_creation_input_tokens":60709,"cache_read_input_tokens":0,"output_tokens":106,"server_tool_use":{"web_search_requests":0}}}
    """;

  /// <summary>gemini 0.52.0: uma chamada de ferramenta e a resposta em pedaco (<c>delta</c>).</summary>
  public const string Gemini = """
    {"type":"init","timestamp":"2026-09-23T05:00:05.703Z","session_id":"f3bd","model":"auto"}
    {"type":"message","timestamp":"2026-09-23T05:00:05.704Z","role":"user","content":"Liste os arquivos"}
    {"type":"tool_use","timestamp":"2026-09-23T05:00:15.658Z","tool_name":"list_directory","tool_id":"list_directory__call_870966","parameters":{"dir_path":"."}}
    {"type":"tool_result","timestamp":"2026-09-23T05:00:15.677Z","tool_id":"list_directory__call_870966","status":"success"}
    {"type":"message","timestamp":"2026-09-23T05:00:17.364Z","role":"assistant","content":"2","delta":true}
    {"type":"result","timestamp":"2026-09-23T05:00:17.393Z","status":"success","stats":{"total_tokens":32359,"input_tokens":30770,"output_tokens":56,"cached":12177,"input":18593,"duration_ms":11690,"tool_calls":1}}
    """;
}
