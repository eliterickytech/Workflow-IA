using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Contracts;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Executors;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Maf;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Models;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Parsing;
using PeopleBudget.Orchestrator.AgentFramework.UnitTests.Runtime.Workflow.Executors;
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
/// A retomada entra no passo que a ROTA escolheu (RIC-227).
///
/// <para>O grafo para em cada passo com gate e e RECONSTRUIDO na retomada. A entrada era
/// deduzida por "maior ordem concluida + 1", o que descartava a decisao de rota tomada antes
/// da parada. Medido em 05/08 na DRHOPERACAO-53: o Product Owner declarou aderencia 100, a
/// rota escolheu o Arquiteto (ordem 3), o gate parou o grafo e a retomada entrou na Mesa
/// Redonda (ordem 2) porque 2 vem depois de 1.</para>
///
/// <para>O alcance e maior que o atalho do refinamento: como todo passo do <c>sdd-simple</c>
/// exige aprovacao, NENHUMA rota condicional sobrevivia a um gate — inclusive a do Arquiteto,
/// que roteia por escopo entre backend e frontend.</para>
/// </summary>
public class ResumeEntersTheChosenStepTests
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

  private readonly ICliConcurrencyLimiter _cliLimiter =
    new CliConcurrencyLimiter(Microsoft.Extensions.Options.Options.Create(new MafConcurrencyOptions()));

  private readonly PeopleBudget.Orchestrator.Application.Interfaces.Activities.IActivityImpactSync _activityImpact =
    Substitute.For<PeopleBudget.Orchestrator.Application.Interfaces.Activities.IActivityImpactSync>();

  public ResumeEntersTheChosenStepTests()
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
      .Returns(ci =>
      {
        var order = ci.Arg<WorkflowStepExecutionContext>().Step.Order;
        if (order != 1)
          return new WorkflowStepExecutionResult("ok", 1, 0m);

        return new WorkflowStepExecutionResult("ok", 1, 0m, new StepFieldsParseResult(
          new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase)
          {
            ["aderencia_refinamento"] = new[] { "100" }
          },
          Array.Empty<string>()));
      });
  }

  private MafWorkflowExecutor CreateSut()
    => new(_workflowRepository, _agentRepository, _executionRepository, _llmKeyResolver,
           _userRepository, _activityContextResolver, _lifecycle, _stepRuntime,
           _cliLimiter, _gateRepository,
           Microsoft.Extensions.Options.Options.Create(new MafConcurrencyOptions()),
           _logger, _activityImpact);

  private static AgentId Aid() => AgentId.CreateNew();

  private static WorkflowStepReflectionFactory.RouteSpec ShortcutTo(int order)
    => new("aderencia_refinamento", EWorkflowRouteOperator.GreaterThanOrEqual, "90", order);

  private static WorkflowStepReflectionFactory.RouteSpec DefaultTo(int order)
    => new(null, EWorkflowRouteOperator.Equals, null, order, IsDefault: true);

  /// <summary>Tres passos, todos com gate — o desenho real do sdd-simple. O passo 1 roteia
  /// para o 3 e a retomada tem que entrar no 3, nunca no 2.</summary>
  private void GivenShortcutWorkflow()
    => _workflowRepository
      .GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>())
      .Returns(WorkflowStepReflectionFactory.WorkflowWith(
        EWorkflowType.FullGraph,
        WorkflowStepReflectionFactory.CreateStep(
          1, Aid(), "ProductOwner", requiresApproval: true,
          routes: new[] { ShortcutTo(3), DefaultTo(2) }),
        WorkflowStepReflectionFactory.CreateStep(2, Aid(), "RoundtableFacilitator", requiresApproval: true),
        WorkflowStepReflectionFactory.CreateStep(3, Aid(), "SystemsArchitect", requiresApproval: true)));

  private WorkflowExecutionAggregate GivenExecutionPausedAt(int? stepOrder)
  {
    var execution = WorkflowExecutionAggregate.Start(
      WorkflowId.CreateNew(), "s", "a", "c", new List<string>());
    execution.AwaitApproval("gate", stepOrder);
    execution.Approve("segue");
    _executionRepository.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(execution);
    return execution;
  }

  [Fact]
  public async Task Resume_AfterGate_EntersTheStepTheRouteChose()
  {
    GivenShortcutWorkflow();
    var execution = GivenExecutionPausedAt(3);

    var result = await CreateSut().ResumeAsync(execution.Id);

    Assert.Contains(result.Steps, step => step.StepOrder == 3);
    Assert.DoesNotContain(result.Steps, step => step.StepOrder == 2);
  }

  /// <summary>O passo pendente vale UMA retomada. Deixa-lo gravado faria a proxima parada
  /// reentrar no mesmo lugar.</summary>
  [Fact]
  public async Task Resume_ConsumesThePendingStep()
  {
    GivenShortcutWorkflow();
    var execution = GivenExecutionPausedAt(3);

    var result = await CreateSut().ResumeAsync(execution.Id);

    Assert.DoesNotContain(3, result.AwaitingStepOrders);
  }

  /// <summary>
  /// Ramo paralelo nao pode ser perdido (RIC-227, Frente 19).
  ///
  /// <para>Com o Arquiteto declarando <c>scope = [backend, frontend]</c> as duas rotas casam e
  /// DOIS nos param ao mesmo tempo. Guardar um escalar fazia o segundo sobrescrever o primeiro
  /// e um ramo inteiro sumia — o especialista de frontend nunca rodava. Medido na
  /// DRHOPERACAO-53 em 05/08: gates <c>step-4</c> e <c>step-5</c> abertos, e um so registro.</para>
  /// </summary>
  [Fact]
  public void TwoBranchesPausedAtOnce_KeepBoth()
  {
    var execution = WorkflowExecutionAggregate.Start(
      WorkflowId.CreateNew(), "s", "a", "c", new List<string>());

    execution.AwaitApproval("gate do backend", 4);
    execution.AwaitApproval("gate do frontend", 5);

    Assert.Equal(new[] { 4, 5 }, execution.AwaitingStepOrders.Order());
  }

  /// <summary>Uma retomada por ramo, comecando pelo de menor ordem — os nos param em ordem
  /// indeterminada, e sem criterio a retomada escolheria um ramo diferente a cada rodada.</summary>
  [Fact]
  public void EachResume_TakesOneBranch_LowestFirst()
  {
    var execution = WorkflowExecutionAggregate.Start(
      WorkflowId.CreateNew(), "s", "a", "c", new List<string>());
    execution.AwaitApproval("gate do frontend", 5);
    execution.AwaitApproval("gate do backend", 4);

    Assert.Equal(4, execution.ConsumeAwaitingStepOrder());
    Assert.Equal(5, execution.ConsumeAwaitingStepOrder());
    Assert.Null(execution.ConsumeAwaitingStepOrder());
  }

  /// <summary>O mesmo passo alcancado duas vezes nao pode virar duas paradas.</summary>
  [Fact]
  public void SameStepPausedTwice_IsRegisteredOnce()
  {
    var execution = WorkflowExecutionAggregate.Start(
      WorkflowId.CreateNew(), "s", "a", "c", new List<string>());

    execution.AwaitApproval("gate", 6);
    execution.AwaitApproval("gate de novo", 6);

    Assert.Single(execution.AwaitingStepOrders);
  }

  /// <summary>Execucao gravada antes deste campo nao tem passo pendente: a retomada volta a
  /// deduzir por ordem, que e o comportamento historico.</summary>
  [Fact]
  public async Task Resume_WithoutPendingStep_FallsBackToNextByOrder()
  {
    GivenShortcutWorkflow();
    var execution = GivenExecutionPausedAt(null);

    var result = await CreateSut().ResumeAsync(execution.Id);

    Assert.Contains(result.Steps, step => step.StepOrder == 1);
  }

  /// <summary>Parar num gate grava QUAL passo parou — e a informacao que a retomada consome.
  /// Sem ela gravada, o resto nao tem como funcionar.</summary>
  [Fact]
  public async Task Gate_RecordsWhichStepIsWaiting()
  {
    GivenShortcutWorkflow();

    var execution = await CreateSut().ExecuteAsync(
      WorkflowId.CreateNew(), "s", "a", "c", new List<string>());

    Assert.Equal(EExecutionStatus.AwaitingApproval, execution.Status);
    Assert.Equal(new[] { 1 }, execution.AwaitingStepOrders);
  }
}
