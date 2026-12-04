using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Composition;
using PeopleBudget.Orchestrator.TestCommon.Golden;
using PeopleBudget.Orchestrator.TestCommon.Prompts;

namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Runtime.Composition;

// Caracterizacao (RIC-61 I7): o composer herdou os goldens do PromptBuilder
// deletado — instructions == antigo SystemPrompt, join das mensagens == antigo
// UserPrompt (conteudo IDENTICO, arranjo nativo). Mudanca de texto deve ser um
// ato deliberado (golden regenerado manualmente), nunca efeito de refactor.
public class MafAgentComposerGoldenTests
{
  internal static MafAgentComposer CreateComposer(PromptGoldenScenario scenario)
    => new(
      scenario.Knowledge,
      scenario.SkillRepository,
      scenario.CreateMcpContextCollector(),
      scenario.RepositoryContext,
      Substitute.For<ILogger<MafAgentComposer>>());

  internal static Task<ComposedAgentContext> ComposeAsync(PromptGoldenScenario scenario)
    => PromptGoldenScenario.UnderInvariantCultureAsync(() =>
      CreateComposer(scenario).ComposeAsync(
        scenario.Agent, scenario.Workflow, scenario.Step,
        PromptGoldenScenario.Activity, PromptGoldenScenario.ActivityContext,
        PromptGoldenScenario.Sprint, scenario.Projects,
        PromptGoldenScenario.PreviousStepOutput, scenario.Workspace,
        CancellationToken.None, scenario.User));

  [Fact]
  public async Task Compose_GoldenScenario_InstructionsMatchApproved()
  {
    var composed = await ComposeAsync(new PromptGoldenScenario());

    GoldenAssert.Matches(composed.Instructions, "composer.instructions");
  }

  [Fact]
  public async Task Compose_GoldenScenario_JoinedMessagesMatchApproved()
  {
    var composed = await ComposeAsync(new PromptGoldenScenario());

    Assert.All(composed.Messages, message => Assert.Equal(ChatRole.User, message.Role));
    GoldenAssert.Matches(
      string.Join("\n\n", composed.Messages.Select(message => message.Text)),
      "composer.messages");
  }

  [Fact]
  public async Task Compose_GoldenScenario_CarriesEstimateAndContextInvocations()
  {
    var composed = await ComposeAsync(new PromptGoldenScenario());

    Assert.True(composed.EstimatedTokens > 0);
    Assert.Single(composed.ContextInvocations);
    Assert.True(composed.Messages.Count > 1);
  }
}
