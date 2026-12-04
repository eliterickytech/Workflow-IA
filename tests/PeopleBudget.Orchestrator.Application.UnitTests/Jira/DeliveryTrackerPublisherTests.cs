using PeopleBudget.Orchestrator.Application.Interfaces.Integrations;
using PeopleBudget.Orchestrator.Application.Models.Integrations;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Jira;

/// <summary>
/// Fim do workflow pelo Portal (MAF): a ISSUE recebe UM comentario de entrega com resumo e o link de
/// cada PR do campo <c>prs</c>, com a credencial do dono da execucao, sem duplicar em reexecucao.
/// </summary>
public class DeliveryTrackerPublisherTests
{
  private const string Issue = "DRHOPERACAO-941";
  private const string BackendPr = "https://dev.azure.com/totvstfs/RH/_git/hr-peoplebudget-management/pullrequest/202";
  private const string FrontendPr = "https://dev.azure.com/totvstfs/RH/_git/hr-peoplebudget-ui/pullrequest/101";

  private readonly IJiraIssueReader _reader = Substitute.For<IJiraIssueReader>();
  private readonly IJiraIssueWriter _writer = Substitute.For<IJiraIssueWriter>();
  private readonly List<JiraCommentItem> _comments = [];
  private readonly string _owner = Guid.NewGuid().ToString();

  public DeliveryTrackerPublisherTests()
  {
    _reader.GetIssueAsync(_owner, Issue, Arg.Any<CancellationToken>())
      .Returns(_ => new JiraIssueContext(Issue, "T", null, null, null, _comments.ToList()));
    _writer.AddCommentAsync(_owner, Issue, Arg.Any<string>(), Arg.Any<CancellationToken>())
      .Returns(call =>
      {
        _comments.Add(new JiraCommentItem("Ricardo", call.ArgAt<string>(2), DateTime.UtcNow, "5001"));
        return new JiraCommentResult(true, null, "5001");
      });
  }

  private WorkflowExecution Completed(params (string Agent, string Status, string[] Prs)[] steps)
  {
    var execution = WorkflowExecution.Start(new WorkflowId(Guid.NewGuid()), "S", $"{Issue} - Filtro", "c", [],
      ownerUserId: _owner);
    var order = 1;
    foreach (var (agent, status, prs) in steps)
      execution.AddStepResult(new AgentId(Guid.NewGuid()), agent, order++, 0, 0m, "ok",
        fields: new Dictionary<string, IReadOnlyList<string>> { ["entrega_status"] = [status], ["prs"] = prs });
    execution.Complete();
    return execution;
  }

  private DeliveryTrackerPublisher Publisher() => new(_reader, _writer);

  [Fact]
  public async Task PublicaAntesDaTransicaoFinalParaPermitirConferirChecklist()
  {
    var execution = Completed(("ExpertDeveloper", "aberto", [BackendPr]));
    execution.Resume();
    var result = await Publisher().PublishAsync(execution);
    Assert.Equal(EDeliveryTrackerOutcome.Created, result.Outcome);
    Assert.Null(execution.CompletedAt);
  }

  [Fact]
  public async Task ComentaUmaVezComOsLinksEReexecucaoNaoDuplica()
  {
    var execution = Completed(("ExpertDeveloper", "aberto", [BackendPr]), ("FrontendSpecialist", "aberto", [FrontendPr]));

    var first = await Publisher().PublishAsync(execution);
    var second = await Publisher().PublishAsync(Completed(("ExpertDeveloper", "aberto", [BackendPr]), ("FrontendSpecialist", "aberto", [FrontendPr])));

    Assert.Equal(EDeliveryTrackerOutcome.Created, first.Outcome);
    Assert.Equal(EDeliveryTrackerOutcome.AlreadyCommented, second.Outcome);
    await _writer.Received(1).AddCommentAsync(_owner, Issue, Arg.Any<string>(), Arg.Any<CancellationToken>());
    var body = Assert.Single(_comments).Body;
    Assert.Contains($"{DeliveryTrackerPublisher.Marker} {Issue}", body);
    Assert.Contains($"* {BackendPr}", body);
    Assert.Contains($"* {FrontendPr}", body);
    Assert.Contains("ExpertDeveloper: entrega aberto, 1 PR(s)", body);
  }

  [Fact]
  public async Task AgenteJaComentouComOsPrs_NaoComenta()
  {
    _comments.Add(new JiraCommentItem("Ricardo", $"Entrega concluida. PRs: {BackendPr}/ e {FrontendPr}", DateTime.UtcNow, "4000"));

    var result = await Publisher().PublishAsync(Completed(("ExpertDeveloper", "aberto", [BackendPr, FrontendPr])));

    Assert.Equal(EDeliveryTrackerOutcome.AlreadyCommented, result.Outcome);
    Assert.Equal("4000", result.CommentId);
    await _writer.DidNotReceiveWithAnyArgs().AddCommentAsync(default!, default!, default!, default);
  }

  [Fact]
  public async Task ReexecucaoComPrNovo_AtualizaOProprioComentario()
  {
    _comments.Add(new JiraCommentItem("Ricardo", $"h3. {DeliveryTrackerPublisher.Marker} {Issue}\n* {BackendPr}", DateTime.UtcNow, "4100"));
    _writer.UpdateCommentAsync(_owner, Issue, "4100", Arg.Any<string>(), Arg.Any<CancellationToken>())
      .Returns(new JiraCommentResult(true, null, "4100"));

    var result = await Publisher().PublishAsync(Completed(("ExpertDeveloper", "aberto", [BackendPr]), ("FrontendSpecialist", "aberto", [FrontendPr])));

    Assert.Equal(EDeliveryTrackerOutcome.Updated, result.Outcome);
    await _writer.Received(1).UpdateCommentAsync(_owner, Issue, "4100",
      Arg.Is<string>(b => b.Contains(BackendPr) && b.Contains(FrontendPr)), Arg.Any<CancellationToken>());
    await _writer.DidNotReceiveWithAnyArgs().AddCommentAsync(default!, default!, default!, default);
  }

  [Fact]
  public async Task SemPrEmitido_NaoConsultaOTracker()
  {
    var execution = Completed(("ExpertDeveloper", "aberto", []));
    var result = await Publisher().PublishAsync(execution);

    Assert.Equal(EDeliveryTrackerOutcome.Skipped, result.Outcome);
    await _reader.DidNotReceiveWithAnyArgs().GetIssueAsync(default!, default!, default);
  }

  [Fact]
  public async Task TrackerIndisponivel_FalhaSemExcecao()
  {
    _reader.GetIssueAsync(_owner, Issue, Arg.Any<CancellationToken>()).Returns((JiraIssueContext?)null);

    var result = await Publisher().PublishAsync(Completed(("ExpertDeveloper", "aberto", [BackendPr])));

    Assert.Equal(EDeliveryTrackerOutcome.Failed, result.Outcome);
    await _writer.DidNotReceiveWithAnyArgs().AddCommentAsync(default!, default!, default!, default);
  }
}
