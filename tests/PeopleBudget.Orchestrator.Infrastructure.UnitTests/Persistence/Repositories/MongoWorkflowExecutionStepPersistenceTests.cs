using PeopleBudget.Orchestrator.TestCommon;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;
using PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence.Repositories;

/// <summary>
/// RIC-214: prova que o resultado dos steps e o feedback de aprovacao ATRAVESSAM o
/// banco. O worker roda em outro processo e RECARREGA a execucao para retomar — o
/// que nao for gravado simplesmente nao existe para ele. Enquanto <c>_steps</c> nao
/// era mapeado, o ponto de retomada era calculado sobre uma lista vazia e aprovar um
/// gate reiniciava o workflow do primeiro step.
/// </summary>
[Collection("mongo")]
public class MongoWorkflowExecutionStepPersistenceTests
{
  private readonly MongoWorkflowExecutionRepository _repository;

  public MongoWorkflowExecutionStepPersistenceTests(MongoFixture fixture)
  {
    fixture.Reset<WorkflowExecution>("executions");
    _repository = new MongoWorkflowExecutionRepository(fixture.Database, new NoOpDomainEventDispatcher());
  }

  private static WorkflowExecution RunningExecution()
  {
    var execution = WorkflowExecution.Enqueue(
      WorkflowId.CreateNew(), "sprint", "DRH-1 - Titulo", "contexto", ["backend"]);
    Assert.True(execution.TryClaim("worker-1", DateTime.UtcNow));
    return execution;
  }

  private static void AddStep(WorkflowExecution execution, int order, string output)
    => execution.AddStepResult(AgentId.CreateNew(), $"agente-{order}", order, 100, 0.01m, output);

  [Fact]
  public async Task StepResults_SurviveTheRoundTrip()
  {
    var execution = RunningExecution();
    AddStep(execution, 1, "saida do step 1");
    AddStep(execution, 2, "saida do step 2");

    await _repository.AddAsync(execution);
    var found = await _repository.GetByIdAsync(execution.Id);

    Assert.NotNull(found);
    Assert.Equal(2, found!.Steps.Count);
    Assert.Contains(found.Steps, s => s.StepOrder == 1 && s.Output == "saida do step 1");
    Assert.Contains(found.Steps, s => s.StepOrder == 2 && s.Output == "saida do step 2");
  }

  /// <summary>O ponto de retomada do worker e <c>Steps.MaxBy(StepOrder)</c>: depois de
  /// aprovar, ele precisa continuar DO ULTIMO step concluido, nao do inicio.</summary>
  [Fact]
  public async Task AfterApprovalAndRequeue_ResumePointIsTheLastCompletedStep()
  {
    var execution = RunningExecution();
    AddStep(execution, 1, "primeiro");
    AddStep(execution, 2, "segundo");
    AddStep(execution, 3, "terceiro");
    execution.AwaitApproval("Step 3 requires approval before continuing.");
    execution.Approve("pode seguir");
    execution.RequeueForWorker();

    await _repository.AddAsync(execution);
    var reloaded = await _repository.GetByIdAsync(execution.Id);

    Assert.NotNull(reloaded);
    var startAfterStep = reloaded!.Steps.MaxBy(step => step.StepOrder)?.StepOrder ?? 0;
    Assert.Equal(3, startAfterStep);
  }

  /// <summary>O comentario escrito na tela e a base do "ajustar": ele so tem valor se
  /// chegar ao processo que reexecuta o step.</summary>
  [Fact]
  public async Task ApprovalFeedback_SurvivesToTheWorker()
  {
    var execution = RunningExecution();
    AddStep(execution, 1, "primeiro");
    execution.AwaitApproval("aguardando");
    execution.Approve("refaz incluindo o teste de borda");

    await _repository.AddAsync(execution);
    var reloaded = await _repository.GetByIdAsync(execution.Id);

    Assert.NotNull(reloaded);
    Assert.Equal("refaz incluindo o teste de borda", reloaded!.ApprovalFeedback);
  }

  /// <summary>Execucao gravada ANTES desta correcao nao tem o campo no documento:
  /// precisa desserializar como lista vazia, nao quebrar.</summary>
  [Fact]
  public async Task ExecutionWithoutSteps_StillRoundTrips()
  {
    var execution = RunningExecution();

    await _repository.AddAsync(execution);
    var found = await _repository.GetByIdAsync(execution.Id);

    Assert.NotNull(found);
    Assert.Empty(found!.Steps);
    Assert.Equal(EExecutionStatus.Running, found.Status);
  }
}
