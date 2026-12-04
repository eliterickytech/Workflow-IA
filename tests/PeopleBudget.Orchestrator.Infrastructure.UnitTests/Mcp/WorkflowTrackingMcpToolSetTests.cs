using MediatR;
using PeopleBudget.Orchestrator.Application.Commands.Executions;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Infrastructure.Mcp.Native;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Mcp;

/// <summary>
/// Concluir e falhar execucao pelas tools tem que ter o mesmo efeito do Portal. A versao anterior
/// devolvia "CompletedInAgentTrace" sem tocar a execucao: o agente achava que tinha fechado a
/// atividade e ela seguia "Em andamento" no painel.
/// </summary>
public class WorkflowTrackingMcpToolSetTests
{
  private readonly IMediator _mediator = Substitute.For<IMediator>();
  private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();
  private static readonly Guid ExecutionId = Guid.Parse("242aed16-f580-48c7-a3d9-a37fa92ef247");

  public WorkflowTrackingMcpToolSetTests()
  {
    _user.UserId.Returns(Guid.Parse("be577142-d017-46d6-9cff-8ded1411d998"));
    _user.Email.Returns("dev@totvs.com.br");
  }

  [Fact]
  public async Task Complete_EnviaOComandoRealComQuemChamou()
  {
    await new WorkflowTrackingMcpToolSet(_mediator, _user).InvokeAsync(
      "workflow_api_complete_execution",
      new Dictionary<string, object> { ["executionId"] = ExecutionId.ToString(), ["finalVerdict"] = "Concluida no Jira" });

    await _mediator.Received(1).Send(
      Arg.Is<CompleteExecutionCommand>(c => c.ExecutionId == ExecutionId && c.FinalVerdict == "Concluida no Jira"
        && c.ActorUserId == "be577142-d017-46d6-9cff-8ded1411d998" && c.ActorEmail == "dev@totvs.com.br"),
      Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Fail_EnviaOComandoRealComOMotivo()
  {
    await new WorkflowTrackingMcpToolSet(_mediator, _user).InvokeAsync(
      "workflow_api_fail_execution",
      new Dictionary<string, object> { ["executionId"] = ExecutionId.ToString(), ["reason"] = "Cancelada no Jira" });

    await _mediator.Received(1).Send(
      Arg.Is<FailExecutionCommand>(c => c.ExecutionId == ExecutionId && c.Reason == "Cancelada no Jira"),
      Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Cancel_EnviaOCancelamentoRealComMotivoEAtor()
  {
    await new WorkflowTrackingMcpToolSet(_mediator, _user).InvokeAsync(
      "workflow_api_cancel_execution",
      new Dictionary<string, object> { ["executionId"] = ExecutionId.ToString(), ["reason"] = "Cancelada no Jira" });

    await _mediator.Received(1).Send(
      Arg.Is<CancelExecutionCommand>(c => c.ExecutionId == ExecutionId && c.Reason == "Cancelada no Jira"
        && c.ActorEmail == "dev@totvs.com.br"),
      Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task RecordStep_ComTokens_GravaAEtapaNaExecucao()
  {
    var output = await new WorkflowTrackingMcpToolSet(_mediator, _user).InvokeAsync(
      "workflow_api_record_step",
      new Dictionary<string, object>
      {
        ["executionId"] = ExecutionId.ToString(), ["agentName"] = "Backend", ["stepOrder"] = 2,
        ["output"] = "Edit x3", ["tokensUsed"] = 1200,
      });

    await _mediator.Received(1).Send(
      Arg.Is<UpsertExternalStepRunCommand>(c => c.ExecutionId == ExecutionId && c.AgentName == "Backend"
        && c.StepOrder == 2 && c.TokensUsed == 1200 && c.CostUsd == null && c.ActorEmail == "dev@totvs.com.br"),
      Arg.Any<CancellationToken>());
    Assert.Contains("\"status\":\"Recorded\"", output);
  }

  [Fact]
  public async Task RecordStep_ExecucaoDoWorker_MantemOContratoDoRastro()
  {
    _mediator.Send(Arg.Any<UpsertExternalStepRunCommand>(), Arg.Any<CancellationToken>())
      .Returns<Task<ExecutionDto>>(_ => throw new ExternalStepRunRejectedException("worker"));

    var output = await new WorkflowTrackingMcpToolSet(_mediator, _user).InvokeAsync(
      "workflow_api_record_step",
      new Dictionary<string, object>
      {
        ["executionId"] = ExecutionId.ToString(), ["agentName"] = "Backend", ["stepOrder"] = 2, ["output"] = "ok",
      });

    Assert.Contains("RecordedInAgentTrace", output);
  }

  [Fact]
  public async Task Complete_IdInvalido_FalhaSemFingirSucesso()
  {
    await Assert.ThrowsAsync<ArgumentException>(() => new WorkflowTrackingMcpToolSet(_mediator, _user).InvokeAsync(
      "workflow_api_complete_execution", new Dictionary<string, object> { ["executionId"] = "nao-e-guid" }));

    await _mediator.DidNotReceiveWithAnyArgs().Send(default(CompleteExecutionCommand)!, default);
  }
}
