using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Infrastructure.Cli;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Cli;

/// <summary>
/// Consumo MEDIDO do copilot (<c>--output-format json</c>) e do codex (<c>exec --json</c>). As
/// amostras do copilot foram colhidas da CLI 1.0.104 em 29/10/2026 e encurtadas nos campos longos,
/// preservando chaves, ordem e os valores lidos. A do codex usa o envelope documentado, mais a
/// falha real colhida da 0.57.
/// </summary>
public class CliJsonRunOutputCopilotCodexTests
{
  /// <summary>copilot, resposta direta sem ferramenta: uma chamada, todo o prompt gravado em cache.</summary>
  private const string CopilotSimple = """
    {"type":"session.mcp_server_status_changed","data":{"serverName":"github-mcp-server","status":"pending"},"ephemeral":true,"id":"8128c18d"}
    {"type":"session.auto_mode_resolved","data":{"chosenModel":"gpt-5.6-luna","fallback":false},"id":"be2b3c51"}
    {"type":"user.message","data":{"content":"Responda apenas: OK","turnId":"0"},"id":"007ad1b8"}
    {"type":"assistant.turn_start","data":{"turnId":"0"},"id":"2e9a635f"}
    {"type":"assistant.message_start","data":{"messageId":"75963584","phase":"final_answer"},"ephemeral":true,"id":"baa1e28b"}
    {"type":"assistant.message_delta","data":{"messageId":"75963584","deltaContent":"OK"},"ephemeral":true,"id":"a2e3f58b"}
    {"type":"model.call_finished","data":{"turnId":"0","dispatchDurationMs":2294,"outcome":"success"},"ephemeral":true,"id":"e14c25e4"}
    {"type":"assistant.message","data":{"messageId":"75963584","model":"gpt-5.6-luna","providerId":"copilot","content":"OK","toolRequests":[],"turnId":"0","phase":"final_answer"},"id":"70b0665b"}
    {"type":"model.call_final_result","data":{"model":"gpt-5.6-luna","isByok":false,"result":"success"},"ephemeral":true,"id":"21915e98"}
    {"type":"assistant.turn_end","data":{"turnId":"0"},"id":"0840a34b"}
    {"type":"session.usage_checkpoint","data":{"totalNanoAiu":329814000,"totalPremiumRequests":1,"accountingSnapshot":{"totalPremiumRequestCost":1,"totalUserRequests":1,"tokenDetails":{"input":{"tokenCount":3},"cache_read":{"tokenCount":0},"cache_write":{"tokenCount":14632},"output":{"tokenCount":5}},"totalApiDurationMs":1716,"modelMetrics":{"gpt-5.6-luna":{"requests":{"count":1,"cost":1},"usage":{"inputTokens":14635,"outputTokens":5,"cacheReadTokens":0,"cacheWriteTokens":14632,"reasoningTokens":0}}},"currentModel":"gpt-5.6-luna","lastCallInputTokens":14635,"lastCallOutputTokens":5}},"id":"732faaf6"}
    {"type":"assistant.idle","data":{},"ephemeral":true,"id":"bdc6334b"}
    {"type":"result","timestamp":"2026-10-29T12:58:31.134Z","sessionId":"fb62a1ec","exitCode":0,"usage":{"premiumRequests":1,"totalApiDurationMs":1716,"sessionDurationMs":8789}}
    """;

  /// <summary>
  /// copilot com duas ferramentas (view e glob): tres chamadas ao modelo, as duas primeiras so
  /// pedem ferramenta e vem com <c>content</c> vazio.
  /// </summary>
  private const string CopilotWithTools = """
    {"type":"user.message","data":{"content":"Leia o arquivo","turnId":"0"},"id":"u1"}
    {"type":"assistant.turn_start","data":{"turnId":"0"},"id":"t0"}
    {"type":"assistant.message","data":{"messageId":"7bd3e6d2","content":"","toolRequests":[{"toolCallId":"call_UZ","name":"view","arguments":{"path":"teste.txt"},"type":"function"}],"turnId":"0"},"id":"m0"}
    {"type":"tool.execution_complete","data":{"toolCallId":"call_UZ","turnId":"0","success":true,"result":{"content":"conteudo de teste\n"}},"id":"x0"}
    {"type":"assistant.turn_end","data":{"turnId":"0"},"id":"e0"}
    {"type":"assistant.message","data":{"messageId":"f9d926d1","content":"","toolRequests":[{"toolCallId":"call_zN","name":"glob","arguments":{"pattern":"*"},"type":"function"}],"turnId":"1"},"id":"m1"}
    {"type":"tool.execution_complete","data":{"toolCallId":"call_zN","turnId":"1","success":true,"result":{"content":"teste.txt"}},"id":"x1"}
    {"type":"assistant.message","data":{"messageId":"cdb218af","content":"FEITO","toolRequests":[],"turnId":"2","phase":"final_answer"},"id":"m2"}
    {"type":"assistant.turn_end","data":{"turnId":"2"},"id":"e2"}
    {"type":"session.usage_checkpoint","data":{"totalPremiumRequests":1,"accountingSnapshot":{"totalPremiumRequestCost":1,"totalApiDurationMs":4588,"modelMetrics":{"gpt-5.6-luna":{"requests":{"count":3,"cost":1},"usage":{"inputTokens":44912,"outputTokens":182,"cacheReadTokens":39242,"cacheWriteTokens":5661,"reasoningTokens":16}}}}},"id":"c1"}
    {"type":"result","sessionId":"s1","exitCode":0,"usage":{"premiumRequests":1,"totalApiDurationMs":4588,"sessionDurationMs":16033}}
    """;

  /// <summary>Envelope documentado do <c>codex exec --json</c>, com um comando e a resposta.</summary>
  private const string CodexSuccess = """
    {"type":"thread.started","thread_id":"0199a213-81c0-7800-8aa1-bbab2a035a53"}
    {"type":"turn.started"}
    {"type":"item.completed","item":{"id":"item_0","type":"reasoning","text":"listar os arquivos"}}
    {"type":"item.started","item":{"id":"item_1","type":"command_execution","command":"ls","status":"in_progress"}}
    {"type":"item.completed","item":{"id":"item_1","type":"command_execution","command":"ls","aggregated_output":"a.txt\nb.txt","exit_code":0,"status":"completed"}}
    {"type":"item.completed","item":{"id":"item_2","type":"agent_message","text":"Sao 2 arquivos."}}
    {"type":"turn.completed","usage":{"input_tokens":24763,"cached_input_tokens":24448,"output_tokens":122,"reasoning_output_tokens":64}}
    """;

  /// <summary>Falha real colhida da codex 0.57: modelo padrao nao suportado na conta.</summary>
  private const string CodexFailed = """
    {"type":"thread.started","thread_id":"01a187be-9822-7d92-a20d-3d9bcaeaf99c"}
    {"type":"turn.started"}
    {"type":"error","message":"Reconnecting... 1/5"}
    {"type":"error","message":"unexpected status 400 Bad Request: model_not_found"}
    {"type":"turn.failed","error":{"message":"unexpected status 400 Bad Request: model_not_found"}}
    """;

  [Fact]
  public void Copilot_ReadsTheFinalAnswer()
    => Assert.Equal("OK", CliJsonRunOutput.Parse(CopilotSimple).Text);

  /// <summary>O <c>inputTokens</c> do copilot ja inclui o cache: 14.635 = 3 + 0 + 14.632.</summary>
  [Fact]
  public void Copilot_InputExcludesCache_AndTheSumMatchesWhatTheCliReported()
  {
    var parsed = CliJsonRunOutput.ParseRun(CopilotSimple);
    var usage = parsed.Usage;

    Assert.NotNull(usage);
    Assert.Equal(3, usage!.InputTokens);
    Assert.Equal(5, usage.OutputTokens);
    Assert.Equal(0, usage.CacheReadTokens);
    Assert.Equal(14632, usage.CacheCreationTokens);
    Assert.Equal(14640, usage.TotalTokens);
    Assert.Equal(0m, usage.CostUsd);
    Assert.Equal(1, usage.Turns);
    Assert.Equal(1716, usage.ApiDurationMs);
    Assert.True(parsed.UsageIsSessionTotal);
  }

  [Fact]
  public void Copilot_WithTools_SkipsEmptyToolRequestMessages_AndCountsModelCalls()
  {
    var (text, usage) = CliJsonRunOutput.Parse(CopilotWithTools);

    Assert.Equal("FEITO", text);
    Assert.NotNull(usage);
    Assert.Equal(9, usage!.InputTokens);
    Assert.Equal(182, usage.OutputTokens);
    Assert.Equal(39242, usage.CacheReadTokens);
    Assert.Equal(5661, usage.CacheCreationTokens);
    Assert.Equal(3, usage.Turns);
    Assert.Equal(4588, usage.ApiDurationMs);
  }

  [Fact]
  public void Copilot_SumsEveryModel_AndTakesTheLastCheckpoint()
  {
    const string stream = """
      {"type":"assistant.message","data":{"content":"pronto","phase":"final_answer"}}
      {"type":"session.usage_checkpoint","data":{"accountingSnapshot":{"totalApiDurationMs":10,"modelMetrics":{"a":{"requests":{"count":1},"usage":{"inputTokens":100,"outputTokens":1,"cacheReadTokens":0,"cacheWriteTokens":0}}}}}}
      {"type":"session.usage_checkpoint","data":{"accountingSnapshot":{"totalApiDurationMs":900,"modelMetrics":{"a":{"requests":{"count":2},"usage":{"inputTokens":300,"outputTokens":10,"cacheReadTokens":200,"cacheWriteTokens":50}},"b":{"requests":{"count":1},"usage":{"inputTokens":40,"outputTokens":4,"cacheReadTokens":30,"cacheWriteTokens":0}}}}}}
      """;

    var usage = CliJsonRunOutput.Parse(stream).Usage!;

    Assert.Equal(60, usage.InputTokens);
    Assert.Equal(14, usage.OutputTokens);
    Assert.Equal(230, usage.CacheReadTokens);
    Assert.Equal(50, usage.CacheCreationTokens);
    Assert.Equal(3, usage.Turns);
    Assert.Equal(900, usage.ApiDurationMs);
  }

  /// <summary>Sem checkpoint, o <c>session.shutdown</c> tem o mesmo total; a duracao vem do <c>result</c>.</summary>
  [Fact]
  public void Copilot_WithoutCheckpoint_FallsBackToShutdown()
  {
    const string stream = """
      {"type":"assistant.message","data":{"content":"ok","phase":"final_answer"}}
      {"type":"session.shutdown","data":{"modelMetrics":{"m":{"requests":{"count":2},"usage":{"inputTokens":120,"outputTokens":7,"cacheReadTokens":100,"cacheWriteTokens":10}}}}}
      {"type":"result","exitCode":0,"usage":{"premiumRequests":1,"totalApiDurationMs":321}}
      """;

    var parsed = CliJsonRunOutput.ParseRun(stream);

    Assert.Equal("ok", parsed.Text);
    Assert.Equal(new CliUsage(10, 7, 100, 10, 0m, 2, 321), parsed.Usage);
    Assert.True(parsed.UsageIsSessionTotal);
  }

  /// <summary>Os <c>usage_record</c> sao por chamada: somam-se sem repetir o <c>usageId</c>, e nao sao total da sessao.</summary>
  [Fact]
  public void Copilot_WithOnlyUsageRecords_SumsThemOnceEach()
  {
    const string stream = """
      {"type":"session.usage_record","data":{"usage":{"inputTokens":50,"outputTokens":2,"cacheReadTokens":40,"cacheWriteTokens":0,"accounting":{"usageId":"u1"}}}}
      {"type":"session.usage_record","data":{"usage":{"inputTokens":50,"outputTokens":2,"cacheReadTokens":40,"cacheWriteTokens":0,"accounting":{"usageId":"u1"}}}}
      {"type":"session.usage_record","data":{"usage":{"inputTokens":70,"outputTokens":3,"cacheReadTokens":0,"cacheWriteTokens":60,"accounting":{"usageId":"u2"}}}}
      {"type":"assistant.message","data":{"content":"fim","phase":"final_answer"}}
      """;

    var parsed = CliJsonRunOutput.ParseRun(stream);

    Assert.Equal("fim", parsed.Text);
    Assert.Equal(new CliUsage(20, 5, 40, 60, 0m, 2, null), parsed.Usage);
    Assert.False(parsed.UsageIsSessionTotal);
  }

  /// <summary>Formato reconhecido sem resposta nem consumo: texto vazio, nunca o JSONL cru.</summary>
  [Fact]
  public void Copilot_RecognizedWithoutAnswer_ReturnsEmptyText()
  {
    var cut = CopilotSimple[..CopilotSimple.IndexOf("{\"type\":\"model.call_finished\"", StringComparison.Ordinal)];

    var (text, usage) = CliJsonRunOutput.Parse(cut);

    Assert.Equal(string.Empty, text);
    Assert.Null(usage);
  }

  [Fact]
  public void Codex_ReadsAnswerAndMeasuredUsage()
  {
    var parsed = CliJsonRunOutput.ParseRun(CodexSuccess);

    Assert.Equal("Sao 2 arquivos.", parsed.Text);
    Assert.False(parsed.UsageIsSessionTotal);
    var usage = parsed.Usage;
    Assert.NotNull(usage);
    Assert.Equal(315, usage!.InputTokens);
    Assert.Equal(24448, usage.CacheReadTokens);
    Assert.Equal(0, usage.CacheCreationTokens);
    Assert.Equal(122, usage.OutputTokens);
    Assert.Equal(24885, usage.TotalTokens);
    Assert.Equal(0m, usage.CostUsd);
    Assert.Equal(2, usage.Turns);
    Assert.Null(usage.ApiDurationMs);
  }

  [Fact]
  public void Codex_SumsEveryCompletedTurn_AndKeepsTheLastAnswer()
  {
    const string stream = """
      {"type":"thread.started","thread_id":"t"}
      {"type":"item.completed","item":{"id":"i0","type":"agent_message","text":"primeira"}}
      {"type":"turn.completed","usage":{"input_tokens":100,"cached_input_tokens":60,"output_tokens":5}}
      {"type":"item.completed","item":{"id":"i1","type":"agent_message","text":"segunda"}}
      {"type":"turn.completed","usage":{"input_tokens":200,"cached_input_tokens":150,"output_tokens":7}}
      """;

    var (text, usage) = CliJsonRunOutput.Parse(stream);

    Assert.Equal("segunda", text);
    Assert.Equal(new CliUsage(90, 12, 210, 0, 0m, 1, null), usage);
  }

  /// <summary>Falha real: sem resposta, o motivo chega ao Portal no lugar do JSONL cru.</summary>
  [Fact]
  public void Codex_FailedTurn_ReturnsTheErrorWithoutUsage()
  {
    var (text, usage) = CliJsonRunOutput.Parse(CodexFailed);

    Assert.Equal("unexpected status 400 Bad Request: model_not_found", text);
    Assert.Null(usage);
  }

  [Fact]
  public void Codex_RecognizedWithoutAnswer_ReturnsEmptyText()
  {
    var (text, usage) = CliJsonRunOutput.Parse("""
      {"type":"thread.started","thread_id":"t"}
      {"type":"turn.started"}
      """);

    Assert.Equal(string.Empty, text);
    Assert.Null(usage);
  }

  [Fact]
  public void UnrecognizedEvents_KeepTheRawOutput()
  {
    const string raw = """{"type":"outro.formato","valor":1}""";

    var (text, usage) = CliJsonRunOutput.Parse(raw);

    Assert.Equal(raw, text);
    Assert.Null(usage);
  }

  [Fact]
  public void Copilot_TypeMismatchInUsage_DoesNotThrow()
  {
    const string stream = """
      {"type":"assistant.message","data":{"content":"ok","phase":"final_answer"}}
      {"type":"session.usage_checkpoint","data":{"accountingSnapshot":{"totalApiDurationMs":"x","modelMetrics":{"m":{"requests":{"count":"um"},"usage":{"inputTokens":"dez"}}}}}}
      """;

    var (text, usage) = CliJsonRunOutput.Parse(stream);

    Assert.Equal("ok", text);
    Assert.Equal(new CliUsage(0, 0, 0, 0, 0m, null, null), usage);
  }
}
