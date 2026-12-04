using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using PeopleBudget.Orchestrator.AgentFramework.Configuration;
using PeopleBudget.Orchestrator.AgentFramework.Mcp;
using PeopleBudget.Orchestrator.AgentFramework.Providers.OpenAI.Services;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Factories;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Models;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Routing;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Interfaces.Execution;
using PeopleBudget.Orchestrator.Application.Interfaces.Preflight;
using PeopleBudget.Orchestrator.Application.Models.Execution;
using PeopleBudget.Orchestrator.Domain.Aggregates.Agent;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Infrastructure.Execution;

namespace PeopleBudget.Orchestrator.IntegrationTests.Execution;

public class ApiWorkspaceExecutionTests
{
  [Fact]
  public async Task ApiKey_ExecutesWorkspaceToolThroughRealSdkAndMafWithoutCli()
  {
    var root = Path.Combine(Path.GetTempPath(), "api-activity-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(root);
    try
    {
      using var http = new HttpClient(new ModelEndpoint());
      var settings = Options.Create(new AgentFrameworkOptions());
      var sessions = Substitute.For<ICliSessionManager>();
      var router = new ChatClientRouter(sessions, new AgentConnectionInfoResolver(settings), new OpenAIChatClientFactory(http),
        settings, Options.Create(new Application.Configuration.CliLauncherOptions()), NullLoggerFactory.Instance);
      var provider = Substitute.For<IAgentToolProvider>();
      provider.CreateAsync(Arg.Any<AgentExecutionRequest>(), Arg.Any<CancellationToken>()).Returns(new ProvidedAgentTools());
      var guard = Substitute.For<IWorkspaceToolGuard>();
      var tools = new WorkspaceAgentTools(new WorkspaceToolRunner(guard, Substitute.For<IUserToolPaths>()));
      var backend = new MicrosoftAgentFrameworkExecutionBackend(router, provider,
        new AgentExecutionRunOptionsFactory(settings, NullLogger<AgentExecutionRunOptionsFactory>.Instance),
        new AgentExecutionResultFactory(), new AgentExecutionTimeoutFactory(settings),
        NullLogger<MicrosoftAgentFrameworkExecutionBackend>.Instance, tools);
      var agent = Agent.Create("ExpertDeveloper", "Implementa a atividade", Guid.NewGuid());
      var workflow = Workflow.Create("api-test", "Teste de execucao", EWorkflowType.Simple, EWorkflowContext.Backend, Guid.NewGuid());
      workflow.AddStep(agent.Id, agent.Name, 1);
      var request = new AgentExecutionRequest(agent, "TEST-1", "Grave a evidencia", [], workflow, workflow.Steps.Single(),
        ComposedPromptContext.FromFlat("Execute a tarefa com workspace_write.", "Grave evidence.txt.", 0),
        new ResolvedLlmConfig("test-key", "gpt-5.3-codex", "https://api.openai.com/v1/", "UserToken", "codex"),
        new ExecutionWorkspaceInfo(root, root, root, "codex/test", root, root, root, root), RouteModeOverride: "api");

      var result = await backend.ExecuteAsync(request);

      Assert.True(result.Success, result.Error);
      Assert.Equal("evidencia real", await File.ReadAllTextAsync(Path.Combine(root, "evidence.txt")));
      Assert.Equal("api:openai", result.UsageSource);
      Assert.Contains(result.ToolInvocations!, invocation => invocation.ToolName == "workspace_write" && invocation.Success);
      await guard.Received(1).EnsureAllowedAsync(Arg.Any<WorkspaceToolContext>(), Arg.Any<WorkspaceToolCall>(),
        Arg.Any<string>(), "PreToolUse", Arg.Any<CancellationToken>());
      Assert.Empty(sessions.ReceivedCalls());
    }
    finally { Directory.Delete(root, recursive: true); }
  }

  private sealed class ModelEndpoint : HttpMessageHandler
  {
    private int _calls;
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
      Assert.Equal("/v1/responses", request.RequestUri!.AbsolutePath);
      var body = await request.Content!.ReadAsStringAsync(ct);
      Assert.Contains("gpt-5.3-codex", body);
      _calls++;
      var output = _calls == 1
        ? """[{"type":"function_call","id":"fc_1","call_id":"call_1","name":"workspace_write","arguments":"{\"root\":\"repository\",\"path\":\"evidence.txt\",\"content\":\"evidencia real\",\"expectedHash\":null}","status":"completed"}]"""
        : """[{"type":"message","id":"msg_1","role":"assistant","status":"completed","content":[{"type":"output_text","text":"Arquivo gravado e verificado.","annotations":[]}]}]""";
      if (_calls > 1) Assert.Contains("Arquivo gravado", body);
      return new HttpResponseMessage(HttpStatusCode.OK)
      {
        Content = new StringContent(JsonSerializer.Serialize(new
        {
          id = "resp_" + _calls, @object = "response", created_at = 1700000000, status = "completed",
          model = "gpt-5.3-codex", output = JsonDocument.Parse(output).RootElement,
          usage = new { input_tokens = 20, output_tokens = 10, total_tokens = 30 }
        }), Encoding.UTF8, "application/json")
      };
    }
  }
}
