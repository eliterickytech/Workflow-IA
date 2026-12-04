using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using PeopleBudget.Orchestrator.AgentFramework.Providers.OpenAI.Contracts;
using PeopleBudget.Orchestrator.AgentFramework.Providers.OpenAI.Services;

namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Providers.OpenAI.Services;

public class ResponsesExecutionTests
{
  [Theory]
  [InlineData("gpt-5.3-codex", "https://api.openai.com/v1/")]
  [InlineData("gpt-5.3-codex", "https://proxy.example/v1/")]
  [InlineData("gpt-5.2-codex", "https://api.openai.com/v1/")]
  public async Task Responses_RunsRealAgentToolLoopAndReportsUsage(string model, string endpoint)
  {
    var handler = new ResponsesHandler();
    using var http = new HttpClient(handler);
    using var client = new OpenAIChatClientFactory(http).Create(
      new AgentConnectionInfo(AgentProviderKind.OpenAI, "test-key", endpoint, model, "agent", "desc", "instructions"));
    var invoked = false;
    var tool = AIFunctionFactory.Create(() => { invoked = true; return "evidence-from-tool"; }, "verify_activity", "Verifica atividade.");
    var agent = new ChatClientAgent(client, new ChatClientAgentOptions
    {
      ChatOptions = new ChatOptions { Tools = [tool] }
    });
    var response = await agent.RunAsync("Execute a verificacao", await agent.CreateSessionAsync());

    Assert.True(invoked);
    Assert.Equal(2, handler.Bodies.Count);
    Assert.All(handler.Paths, path => Assert.Equal("/v1/responses", path));
    using var first = JsonDocument.Parse(handler.Bodies[0]);
    Assert.Equal(model, first.RootElement.GetProperty("model").GetString());
    Assert.Contains("verify_activity", handler.Bodies[0]);
    Assert.Contains("function_call_output", handler.Bodies[1]);
    Assert.Contains("evidence-from-tool", handler.Bodies[1]);
    Assert.Contains("Atividade verificada", response.ToString());
    Assert.NotNull(response.Usage);
    Assert.True(response.Usage.InputTokenCount > 0);
  }

  [Fact]
  public void MissingApiKey_IsRejectedBeforeNetwork()
    => Assert.Throws<InvalidOperationException>(() => new OpenAIChatClientFactory().Create(
      new AgentConnectionInfo(AgentProviderKind.OpenAI, "", "https://api.openai.com/v1/", "gpt-5.3-codex", "agent", "desc", "")));

  [Theory]
  [InlineData("https://compatible.example/v1/", "custom-model")]
  [InlineData("https://api.openai.com/v1/", "gpt-4o")]
  public void ExistingModels_PreserveChatCompletions(string endpoint, string model)
  {
    using var client = new OpenAIChatClientFactory().Create(
      new AgentConnectionInfo(AgentProviderKind.OpenAI, "test-key", endpoint, model, "agent", "desc", ""));
    Assert.NotNull(client.GetService<global::OpenAI.Chat.ChatClient>());
  }

  private sealed class ResponsesHandler : HttpMessageHandler
  {
    public List<string> Bodies { get; } = [];
    public List<string> Paths { get; } = [];

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
      Assert.Equal("Bearer", request.Headers.Authorization?.Scheme);
      Assert.Equal("test-key", request.Headers.Authorization?.Parameter);
      Paths.Add(request.RequestUri!.AbsolutePath);
      Bodies.Add(await request.Content!.ReadAsStringAsync(ct));
      var output = Bodies.Count == 1
        ? """[{"type":"function_call","id":"fc_1","call_id":"call_1","name":"verify_activity","arguments":"{}","status":"completed"}]"""
        : """[{"type":"message","id":"msg_1","role":"assistant","status":"completed","content":[{"type":"output_text","text":"Atividade verificada","annotations":[]}]}]""";
      return new HttpResponseMessage(HttpStatusCode.OK)
      {
        Content = new StringContent($$$"""
          {"id":"resp_{{{Bodies.Count}}}","object":"response","created_at":1700000000,"status":"completed","model":"gpt-5.3-codex","output":{{{output}}},"usage":{"input_tokens":12,"output_tokens":8,"total_tokens":20}}
          """, Encoding.UTF8, "application/json")
      };
    }
  }
}
