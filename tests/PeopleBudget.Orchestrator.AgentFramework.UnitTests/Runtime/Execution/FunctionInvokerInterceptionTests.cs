using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Runtime.Execution;

/// <summary>
/// De-risk da WS4-B: confirma que o hook <c>FunctionInvokingChatClient.FunctionInvoker</c>
/// (onde a WS4 poe gating + telemetria) intercepta de fato a invocacao de tool feita pelo
/// loop do <see cref="ChatClientAgent"/>. Se este teste falhar, a abordagem B (middleware)
/// precisa de outro ponto de injecao.
/// </summary>
public class FunctionInvokerInterceptionTests
{
  [Fact]
  public async Task FunctionInvoker_InterceptaInvocacaoDeToolViaChatClientAgent()
  {
    var invokerCalled = false;
    var model = new ScriptedChatClient();

    var chatClient = new ChatClientBuilder(model)
      .UseFunctionInvocation(configure: ficc =>
        ficc.FunctionInvoker = async (ctx, ct) =>
        {
          invokerCalled = true;
          return await ctx.Function.InvokeAsync(ctx.Arguments, ct);
        })
      .Build();

    var tool = AIFunctionFactory.Create(() => "tool-executada", "test_tool", "ferramenta de teste");

    var agent = new ChatClientAgent(chatClient, new ChatClientAgentOptions
    {
      ChatOptions = new ChatOptions { Tools = new List<AITool> { tool } }
    });

    var session = await agent.CreateSessionAsync();
    var response = await agent.RunAsync(
      new[] { new ChatMessage(ChatRole.User, "faca algo") }, session);

    Assert.True(invokerCalled, "O FunctionInvoker do middleware deveria ter interceptado a tool.");
    Assert.True(model.ModelCalls >= 2, "O agente deveria ter chamado o modelo de novo apos a tool.");
  }

  /// <summary>
  /// IChatClient roteirizado: 1a chamada devolve um tool-call para "test_tool";
  /// as demais devolvem texto final. Permite exercitar o loop de function invocation
  /// sem tocar rede.
  /// </summary>
  private sealed class ScriptedChatClient : IChatClient
  {
    private int _calls;

    public int ModelCalls => _calls;

    public Task<ChatResponse> GetResponseAsync(
      IEnumerable<ChatMessage> messages,
      ChatOptions? options = null,
      CancellationToken cancellationToken = default)
    {
      _calls++;

      if (_calls == 1)
      {
        var call = new FunctionCallContent("call-1", "test_tool", new Dictionary<string, object?>());
        var toolMessage = new ChatMessage(ChatRole.Assistant, new List<AIContent> { call });
        return Task.FromResult(new ChatResponse(toolMessage));
      }

      return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, "resposta final")));
    }

    public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
      IEnumerable<ChatMessage> messages,
      ChatOptions? options = null,
      CancellationToken cancellationToken = default)
      => throw new NotSupportedException();

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public void Dispose()
    {
    }
  }
}
