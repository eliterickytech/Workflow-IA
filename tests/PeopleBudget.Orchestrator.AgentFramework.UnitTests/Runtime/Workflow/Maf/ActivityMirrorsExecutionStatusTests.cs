using Microsoft.Extensions.Logging;
using NSubstitute;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Contracts;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Executors;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Maf;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Models;
using PeopleBudget.Orchestrator.AgentFramework.UnitTests.Runtime.Workflow.Executors;
using PeopleBudget.Orchestrator.Application.Interfaces.Activities;
using PeopleBudget.Orchestrator.Application.Interfaces.Execution;
using PeopleBudget.Orchestrator.Application.Models.Execution;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using AgentAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Agent.Agent;
using WorkflowExecutionAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.WorkflowExecution;
using PeopleBudget.Orchestrator.AgentFramework.Configuration;

namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Runtime.Workflow.Maf;

/// <summary>
/// A atividade espelha o status da execucao assim que o trabalho COMECA (RIC-227).
///
/// <para>A atividade nao tem status proprio: a tela mostra o da ultima execucao, denormalizado
/// em <c>lastExecutionStatusId</c>. Esse espelho so era atualizado ao decidir um gate ou
/// aprovar um passo — nenhum dos dois acontece quando o worker reivindica e comeca. A atividade
/// ficava "Pendente" na tela com a execucao ja em andamento.</para>
/// </summary>
public class ActivityMirrorsExecutionStatusTests
{
  private readonly IWorkflowRepository _workflowRepository = Substitute.For<IWorkflowRepository>();
  private readonly IExecutionGateRepository _gateRepository = Substitute.For<IExecutionGateRepository>();
  private readonly IAgentRepository _agentRepository = Substitute.For<IAgentRepository>();
  private readonly IWorkflowExecutionRepository _executionRepository = Substitute.For<IWorkflowExecutionRepository>();
  private readonly ILlmKeyResolver _llmKeyResolver = Substitute.For<ILlmKeyResolver>();
  private readonly IUserRepository _userRepository = Substitute.For<IUserRepository>();
  private readonly IActivityContextResolver _activityContextResolver = Substitute.For<IActivityContextResolver>();
  private readonly IWorkflowExecutionLifecycleService _lifecycle = Substitute.For<IWorkflowExecutionLifecycleService>();
  private readonly IWorkflowStepRuntimeService _stepRuntime = Substitute.For<IWorkflowStepRuntimeService>();
  private readonly ILogger<MafWorkflowExecutor> _logger = Substitute.For<ILogger<MafWorkflowExecutor>>();
  private readonly IActivityExecutionSync _activitySync = Substitute.For<IActivityExecutionSync>();

  private readonly ICliConcurrencyLimiter _cliLimiter =
    new CliConcurrencyLimiter(Microsoft.Extensions.Options.Options.Create(new MafConcurrencyOptions()));

  public ActivityMirrorsExecutionStatusTests()
  {
    _agentRepository.GetByIdAsync(Arg.Any<AgentId>(), Arg.Any<CancellationToken>())
      .Returns(AgentAggregate.Create("Dev", "d", Guid.NewGuid()));
    _llmKeyResolver.ResolveAsync(
        Arg.Any<AgentAggregate>(),
        Arg.Any<PeopleBudget.Orchestrator.Domain.Aggregates.User.User?>(),
        Arg.Any<AiProviderId?>(),
        Arg.Any<CancellationToken>())
      .Returns(new ResolvedLlmConfig("key", "gpt-4o", null, "tier"));
    _activityContextResolver.ResolveAsync(
        Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
      .Returns("ctx");
    _stepRuntime.ExecuteAsync(Arg.Any<WorkflowStepExecutionContext>(), Arg.Any<CancellationToken>())
      .Returns(new WorkflowStepExecutionResult("ok", 1, 0m));
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>())
      .Returns(WorkflowStepReflectionFactory.WorkflowWith(
        EWorkflowType.Simple,
        WorkflowStepReflectionFactory.CreateStep(1, AgentId.CreateNew())));
  }

  private MafWorkflowExecutor CreateSut()
    => new(_workflowRepository, _agentRepository, _executionRepository, _llmKeyResolver,
           _userRepository, _activityContextResolver, _lifecycle, _stepRuntime,
           _cliLimiter, _gateRepository,
           Microsoft.Extensions.Options.Options.Create(new MafConcurrencyOptions()),
           _logger, null, _activitySync);

  private WorkflowExecutionAggregate GivenClaimedExecution()
  {
    var execution = WorkflowExecutionAggregate.Enqueue(
      WorkflowId.CreateNew(), string.Empty, "DRH-1 - Titulo", "ctx", [],
      activityId: Guid.NewGuid(), workflowName: "sdd-simple");
    execution.TryClaim("worker-1", DateTime.UtcNow);
    return execution;
  }

  /// <summary>Comecar a conduzir ja espelha: e o instante em que a tela deve sair de
  /// "Pendente".</summary>
  [Fact]
  public async Task RunClaimed_MirrorsOnTheActivityBeforeTheFirstStep()
  {
    var execution = GivenClaimedExecution();

    await CreateSut().RunClaimedAsync(execution);

    await _activitySync.Received().SyncAsync(
      Arg.Is<WorkflowExecutionAggregate>(e => e.Id == execution.Id), Arg.Any<CancellationToken>());
  }

  /// <summary>E espelha de novo no fim, senao a atividade fica "Em andamento" para sempre.</summary>
  [Fact]
  public async Task RunClaimed_MirrorsAgainWhenItFinishes()
  {
    var execution = GivenClaimedExecution();

    var result = await CreateSut().RunClaimedAsync(execution);

    Assert.Equal(EExecutionStatus.Completed, result.Status);
    await _activitySync.Received(2).SyncAsync(
      Arg.Any<WorkflowExecutionAggregate>(), Arg.Any<CancellationToken>());
  }

  /// <summary>Espelho quebrado nao derruba a execucao: e denormalizacao de tela, e a verdade
  /// continua no documento da execucao.</summary>
  [Fact]
  public async Task WhenTheMirrorFails_TheExecutionStillFinishes()
  {
    _activitySync
      .SyncAsync(Arg.Any<WorkflowExecutionAggregate>(), Arg.Any<CancellationToken>())
      .Returns(Task.FromException(new InvalidOperationException("atividade sumiu")));

    var result = await CreateSut().RunClaimedAsync(GivenClaimedExecution());

    Assert.Equal(EExecutionStatus.Completed, result.Status);
  }
}
