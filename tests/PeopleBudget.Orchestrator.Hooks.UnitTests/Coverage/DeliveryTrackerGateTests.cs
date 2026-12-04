using System.Text.Json.Nodes;
using PeopleBudget.Orchestrator.Hooks.Application;
using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Application.Hooks;
using PeopleBudget.Orchestrator.Hooks.Application.Services;
using PeopleBudget.Orchestrator.Hooks.Application.Tools;
using PeopleBudget.Orchestrator.Hooks.Application.Tools.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Domain;
using PeopleBudget.Orchestrator.Hooks.Domain.Coverage;
using PeopleBudget.Orchestrator.Hooks.Infrastructure.Jira;
using PeopleBudget.Orchestrator.Hooks.Infrastructure.Protocol;
using PeopleBudget.Orchestrator.Hooks.UnitTests.Tools;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.Coverage;

/// <summary>
/// Etapa do gate de entrega depois do PR verificado: comentario na ISSUE com resumo e o link de cada
/// PR, feito depois da abertura do PR, e o pedido de concluir a atividade no Portal enquanto a
/// execucao estiver aberta.
/// </summary>
[Collection(ConsoleCaptureCollection.Name)]
public class DeliveryTrackerGateTests
{
  private const string Issue = "DRHOPERACAO-941";
  private const string Ui = "hr-peoplebudget-ui";
  private const string Management = "hr-peoplebudget-management";
  private const string UiUrl = "https://dev.azure.com/totvstfs/RH/_git/hr-peoplebudget-ui/pullrequest/101";
  private const string ManagementUrl = "https://dev.azure.com/totvstfs/RH/_git/hr-peoplebudget-management/pullrequest/202";
  private const string ManagementService = "PeopleBudget.Management.Application/Services/SimulationManagementCollaboratorService.cs";

  private const string Technical = """
    # Tecnico - DRHOPERACAO-941: Colaboradores da simulacao

    ## Onde alterar
    - **hr-peoplebudget-ui** - `src/app/simulation/collaborator-list.component.ts`
    - **hr-peoplebudget-management** - `PeopleBudget.Management.Application/Services/SimulationManagementCollaboratorService.cs`

    ## Tarefas
    - **T01** - Incluir o filtro em `collaborator-list.component.ts`. Aceite: filtro visivel.
    - **T02** - Devolver o campo novo no `SimulationManagementCollaboratorService`. Aceite: GET retorna o campo.
    """;

  private static readonly string Summary = string.Join(' ', Enumerable.Repeat("Filtro de colaboradores na simulacao entregue com testes verdes.", 5));

  private readonly InMemoryWorkspace _workspace = new();
  private readonly IGitClient _git = Substitute.For<IGitClient>();
  private readonly RepositoryMessageTemplates _templates = new();
  private readonly IPullRequestGateway _prs = Substitute.For<IPullRequestGateway>();
  private readonly IJiraGateway _jira = Substitute.For<IJiraGateway>();
  private readonly IOrchestratorApi _api = Substitute.For<IOrchestratorApi>();
  private readonly DateTime _t0 = new(2026, 10, 27, 12, 0, 0, DateTimeKind.Utc);
  private readonly DateTimeOffset _prOpened = new(2026, 10, 27, 13, 0, 0, TimeSpan.Zero);
  private readonly List<TrackerComment> _comments = [];

  public DeliveryTrackerGateTests()
  {
    var ui = _workspace.AddRepo(Ui);
    var management = _workspace.AddRepo(Management);
    _workspace.Write(Path.Combine(_workspace.OutDir(Issue), "tecnico.md"), Technical, _t0);
    _git.ChangesAgainstBase(ui).Returns(Branch("src/app/simulation/collaborator-list.component.ts"));
    _git.ChangesAgainstBase(management).Returns(Branch(ManagementService));
    _workspace.Write(Path.Combine(ui, "src/app/simulation/collaborator-list.component.ts"), "x", _t0.AddMinutes(10));
    _workspace.Write(Path.Combine(management, ManagementService), "x", _t0.AddMinutes(10));
    _workspace.Write(Path.Combine(_workspace.OutDir(Issue), DeliveryCoverage.ReviewFileName), "parecer", _t0.AddMinutes(30));
    _prs.Find(Ui, Issue).Returns(Pr(101, UiUrl));
    _prs.Find(Management, Issue).Returns(Pr(202, ManagementUrl));
    _jira.GetComments(Issue).Returns(_ => new TrackerCommentsQuery(true, _comments.ToList(), null));
    _api.GetExecution("exec-1").Returns(new ExecutionSnapshot("Running", null, null, 0));
  }

  private BranchChanges Branch(string file) => new("origin/develop", [file])
  {
    Branch = Issue,
    Candidates = [new BaseCandidate("origin/develop", 1)],
    CreatedFrom = "origin/develop",
    RemoteBranchExists = true,
  };

  private PullRequestQuery Pr(int id, string url)
    => new(true, [new RemotePullRequest(id, "active", Issue, "develop", url, _prOpened)], null);

  private void Comment(string body, DateTimeOffset at, string id = "9001")
    => _comments.Add(new TrackerComment(id, "Ricardo", at, null, body));

  private DeliveryCoverage Coverage() => new(_workspace, _git, _templates, _prs, null, _jira);

  private DeliveryCoverageGateHook Hook(InMemoryExecutionState state) => new(state, Coverage(), _templates, _api);

  private static HookPayload Stop() => new(HookEventName: "Stop", SessionId: "s");

  [Fact]
  public void PrSemComentario_PendenciaComInstrucaoDeComentar()
  {
    var verdict = Coverage().Evaluate(Issue);

    Assert.Equal(EDeliveryCoverageStatus.TrackerCommentPending, verdict.Status);
    Assert.Contains($"Comente na ISSUE {Issue} com jira_create_comment (ou jira_update_comment no seu comentario)", verdict.Message);
    Assert.Contains(UiUrl, verdict.Message);
    Assert.Contains(ManagementUrl, verdict.Message);
    Assert.Contains("Nenhum comentario da ISSUE foi escrito depois de 2026-10-27 13:00:00 UTC", verdict.Message);
    Assert.Equal(EHookAction.Block, Hook(new InMemoryExecutionState(Issue)).Execute(Stop()).Action);
  }

  [Fact]
  public void ComentarioSemAUrlDeUmPr_PendenciaCitaOPrQueFalta()
  {
    Comment($"{Summary}\nPRs:\n- {UiUrl}", _prOpened.AddMinutes(5));

    var verdict = Coverage().Evaluate(Issue);

    Assert.Equal(EDeliveryCoverageStatus.TrackerCommentPending, verdict.Status);
    Assert.Contains($"O comentario 9001 e o mais proximo, mas nao cumpre o criterio: PRs nao citados: {ManagementUrl}", verdict.Message);
  }

  [Fact]
  public void ComentarioAnteriorAoPr_NaoVale()
  {
    Comment($"{Summary}\n{UiUrl}\n{ManagementUrl}", _prOpened.AddMinutes(-5));

    Assert.Equal(EDeliveryCoverageStatus.TrackerCommentPending, Coverage().Evaluate(Issue).Status);
  }

  [Fact]
  public void ComentarioSoComLinks_ResumoInsuficiente()
  {
    Comment($"Entrega: {UiUrl} {ManagementUrl}", _prOpened.AddMinutes(5));

    var verdict = Coverage().Evaluate(Issue);

    Assert.Equal(EDeliveryCoverageStatus.TrackerCommentPending, verdict.Status);
    Assert.Contains($"resumo com 8 de {TrackerCommentRule.MinSummaryChars} caracteres", verdict.Message);
  }

  [Fact]
  public void ComentarioCompleto_ExecucaoAberta_PedeFechamentoComAntiLoop()
  {
    Comment($"{Summary}\n{UiUrl}\n{ManagementUrl}", _prOpened.AddMinutes(5));
    var state = new InMemoryExecutionState(Issue);
    var hook = Hook(state);

    var decisions = Enumerable.Range(0, DeliveryCoverageGateHook.MaxBlocks + 1).Select(_ => hook.Execute(Stop())).ToList();

    Assert.All(decisions.Take(DeliveryCoverageGateHook.MaxBlocks), d => Assert.Equal(EHookAction.Block, d.Action));
    Assert.Contains("Entrega completa: feche a atividade no Portal com `ma-hooks track_activity end-activity", decisions[0].Message);
    Assert.Contains("workflow_api_complete_execution", decisions[0].Message);
    Assert.Equal(EHookAction.Warn, decisions[^1].Action);
    Assert.DoesNotContain("continua recusando", decisions[^1].Message);
  }

  [Fact]
  public void TudoCumpridoEExecucaoConcluida_Libera()
  {
    Comment($"{Summary}\n{UiUrl}\n{ManagementUrl}", _prOpened.AddMinutes(5));
    _api.GetExecution("exec-1").Returns(new ExecutionSnapshot("Completed", null, null, 0));

    Assert.Equal(EHookAction.Allow, Hook(new InMemoryExecutionState(Issue)).Execute(Stop()).Action);
  }

  [Fact]
  public void ComentarioEditadoDepoisDoPr_Vale()
  {
    _comments.Add(new TrackerComment("9002", "Ricardo", _prOpened.AddDays(-1), _prOpened.AddMinutes(1),
      $"{Summary} {UiUrl} {ManagementUrl}"));

    Assert.Equal(EDeliveryCoverageStatus.DeliveryComplete, Coverage().Evaluate(Issue).Status);
  }

  [Fact]
  public void TrackerFora_AvisaNoStopERecusaNoEndActivity()
  {
    _jira.GetComments(Issue).Returns(TrackerCommentsQuery.Unverified("API indisponivel: connection refused"));
    var (tool, _) = Tool();

    var decision = Hook(new InMemoryExecutionState(Issue)).Execute(Stop());
    var (exit, stdout) = Capture(() => tool.Run(["end-activity", "--issue", Issue, "--status", "completed"]));

    Assert.Equal(EHookAction.Warn, decision.Action);
    Assert.Contains("nao foi possivel conferir o comentario de entrega no tracker (API indisponivel", decision.Message);
    Assert.Equal(TrackActivityTool.ExitCoverageRefused, exit);
    Assert.Contains("--force-close --reason", stdout);
  }

  [Fact]
  public void EndActivity_SemComentario_Recusa()
  {
    var (tool, api) = Tool();

    var (exit, stdout) = Capture(() => tool.Run(["end-activity", "--issue", Issue, "--status", "completed"]));

    Assert.Equal(TrackActivityTool.ExitCoverageRefused, exit);
    Assert.Contains("jira_create_comment", stdout);
    api.DidNotReceiveWithAnyArgs().Send(default!, default!, default, default, default);
  }

  [Fact]
  public void EndActivity_EntregaCompleta_EncerraComOsLinksNoVeredito()
  {
    Comment($"{Summary}\n{UiUrl}\n{ManagementUrl}", _prOpened.AddMinutes(5));
    var (tool, api) = Tool();
    JsonNode? sent = null;
    api.Send("PUT", "/api/executions/exec-1/complete", Arg.Do<JsonNode?>(b => sent = b), Arg.Any<bool>(), Arg.Any<int>())
      .Returns(new ApiResponse(200, "{}"));

    var (exit, _) = Capture(() => tool.Run(["end-activity", "--issue", Issue, "--status", "completed", "--final-verdict", "ok"]));

    Assert.Equal(0, exit);
    var verdict = sent!["finalVerdict"]!.GetValue<string>();
    Assert.StartsWith("ok | [ENTREGA] PRs: ", verdict);
    Assert.Contains(UiUrl, verdict);
    Assert.Contains(ManagementUrl, verdict);
    Assert.Contains("comentario no tracker: 9001", verdict);
  }

  [Fact]
  public void SemDataDoPr_ReferenciaEOInicioDaExecucao()
  {
    _prs.Find(Ui, Issue).Returns(new PullRequestQuery(true, [new RemotePullRequest(101, "active", Issue, "develop", UiUrl)], null));
    var started = _prOpened.AddHours(-2);
    Comment($"{Summary}\n{UiUrl}\n{ManagementUrl}", started.AddMinutes(-1));

    Assert.Equal(EDeliveryCoverageStatus.TrackerCommentPending, Coverage().Evaluate(Issue, started).Status);

    _comments.Clear();
    Comment($"{Summary}\n{UiUrl}\n{ManagementUrl}", _prOpened.AddMinutes(1));
    Assert.Equal(EDeliveryCoverageStatus.DeliveryComplete, Coverage().Evaluate(Issue, started).Status);
  }

  [Theory]
  [InlineData("veja https://totvstfs.visualstudio.com/RH/_git/x/pullrequest/202 ok", true)]
  [InlineData("veja pullrequest/2021", false)]
  [InlineData("sem link", false)]
  public void CitaPrPelaUrlOuPeloNumero(string body, bool expected)
    => Assert.Equal(expected, TrackerCommentRule.Cites(body, new DeliveredPullRequest(Management, 202, ManagementUrl, null)));

  [Fact]
  public void DataDoJiraSemDoisPontosNoOffset()
    => Assert.Equal(new DateTimeOffset(2026, 10, 27, 15, 0, 0, TimeSpan.Zero), JiraGateway.JiraDate("2026-10-27T12:00:00.000-0300"));

  private (TrackActivityTool Tool, IApiClient Api) Tool()
  {
    var api = Substitute.For<IApiClient>();
    var mirror = new InMemoryMirror();
    mirror.Save(Issue, new JsonObject
    {
      ["issue"] = Issue, ["execution_id"] = "exec-1", ["started_at"] = "2026-10-27T10:00:00+00:00",
    });
    return (new TrackActivityTool(api, mirror, new Clock(), new InMemoryActiveExecution(), Coverage(),
      Substitute.For<ITelemetrySink>(), _templates), api);
  }

  private static (int Exit, string Stdout) Capture(Func<int> action)
  {
    var original = Console.Out;
    var buffer = new StringWriter();
    Console.SetOut(buffer);
    try { return (action(), buffer.ToString()); }
    finally { Console.SetOut(original); }
  }

  private sealed class Clock : IClock
  {
    public DateTimeOffset UtcNow => new(2026, 10, 27, 14, 0, 0, TimeSpan.Zero);
    public void Sleep(TimeSpan duration) { }
  }
}
