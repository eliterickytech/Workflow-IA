using System.Text.Json.Nodes;
using PeopleBudget.Orchestrator.Hooks.Domain;
using PeopleBudget.Orchestrator.Hooks.Infrastructure.Protocol;
using PeopleBudget.Orchestrator.Hooks.UnitTests.Tools;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests;

/// <summary>
/// Formato da resposta de contexto por CLI. O Copilot CLI so consome <c>additionalContext</c> no
/// topo do JSON; com o formato do Claude, o contexto da sessao e a pergunta do harness nunca
/// chegavam ao modelo nele. O Codex, ao contrario, recusa campo desconhecido no topo e falha a
/// saida inteira, entao o topo nao pode ir para todos.
/// </summary>
[Collection(ConsoleCaptureCollection.Name)]
public class HookProtocolContextOutputTests
{
  private static JsonObject EmitContext(string payloadJson)
  {
    var originalIn = Console.In;
    var originalOut = Console.Out;
    var output = new StringWriter();
    try
    {
      Console.SetIn(new StringReader(payloadJson));
      var payload = HookProtocol.ReadPayload();
      Console.SetOut(output);
      Assert.Equal(HookProtocol.ExitAllow, HookProtocol.Emit(HookDecision.Context("CONTEXTO", "SessionStart"), payload));
    }
    finally
    {
      Console.SetIn(originalIn);
      Console.SetOut(originalOut);
    }

    return (JsonObject)JsonNode.Parse(output.ToString())!;
  }

  [Fact]
  public void Copilot_RecebeAdditionalContextNoTopo()
  {
    var json = EmitContext("""{"sessionId":"s1","timestamp":1,"cwd":"C:/repo","source":"new"}""");

    Assert.Equal("CONTEXTO", json["additionalContext"]?.GetValue<string>());
    Assert.Null(json["hookSpecificOutput"]);
  }

  [Theory]
  [InlineData("""{"session_id":"s1","hook_event_name":"SessionStart","source":"startup"}""")]
  [InlineData("""{"session_id":"s1","hook_event_name":"SessionStart","cwd":"C:/repo","timestamp":"2026-10-11"}""")]
  public void ClaudeCodexGemini_RecebemHookSpecificOutputSemNadaNoTopo(string payloadJson)
  {
    var json = EmitContext(payloadJson);

    Assert.Single(json);
    Assert.Equal("CONTEXTO", json["hookSpecificOutput"]?["additionalContext"]?.GetValue<string>());
    Assert.Equal("SessionStart", json["hookSpecificOutput"]?["hookEventName"]?.GetValue<string>());
  }

  [Fact]
  public void PayloadVazio_UsaOFormatoAninhado()
  {
    var json = EmitContext("");

    Assert.NotNull(json["hookSpecificOutput"]);
    Assert.Null(json["additionalContext"]);
  }
}
