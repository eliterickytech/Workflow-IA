using System.Text.Json.Nodes;
using PeopleBudget.Orchestrator.Hooks.Application;
using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Application.Hooks;
using PeopleBudget.Orchestrator.Hooks.Application.Services;
using PeopleBudget.Orchestrator.Hooks.Application.Tools;
using PeopleBudget.Orchestrator.Hooks.Application.Tools.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Domain;
using PeopleBudget.Orchestrator.Hooks.Domain.Coverage;
using PeopleBudget.Orchestrator.Hooks.Infrastructure.Api;
using PeopleBudget.Orchestrator.Hooks.UnitTests.Tools;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.Coverage;

/// <summary>
/// Etapa do checklist obrigatorio no gate de entrega: os itens fixos que o gate verificou (branch e base,
/// PR, comentario na ISSUE) sao marcados pelo sistema; criterio de aceite ou passo pendente bloqueia o fim
/// do turno (com anti-loop) e o end-activity (com --force-close).
/// </summary>
[Collection(ConsoleCaptureCollection.Name)]
public class DeliveryChecklistGateTests
{
  private const string Issue = "DRHOPERACAO-941";
  private const string Execution = "exec-1";
  private const string Ui = "hr-peoplebudget-ui";
  private const string UiFile = "src/app/simulation/collaborator-list.component.ts";
  private const string UiUrl = "https://dev.azure.com/totvstfs/RH/_git/hr-peoplebudget-ui/pullrequest/101";

  private const string Technical = """
    # Tecnico - DRHOPERACAO-941: Colaboradores da simulacao

    ## Onde alterar
    - **hr-peoplebudget-ui** - `src/app/simulation/collaborator-list.component.ts`

    ## Tarefas
    - **T01** - Incluir o filtro em `collaborator-list.component.ts`. Aceite: filtro visivel.
    """;

  private static readonly string Summary = string.Join(' ', Enumerable.Repeat("Filtro de colaboradores na simulacao entregue com testes verdes.", 5));

  private readonly InMemoryWorkspace _workspace = new();
  private readonly IGitClient _git = Substitute.For<IGitClient>();
  private readonly RepositoryMessageTemplates _templates = new();
  private readonly IPullRequestGateway _prs = Substitute.For<IPullRequestGateway>();
  private readonly IJiraGateway _jira = Substitute.For<IJiraGateway>();
  private readonly IExecutionChecklistGateway _checklist = Substitute.For<IExecutionChecklistGateway>();
  private readonly IOrchestratorApi _api = Substitute.For<IOrchestratorApi>();
  private readonly DateTime _t0 = new(2026, 10, 27, 12, 0, 0, DateTimeKind.Utc);
  private readonly DateTimeOffset _prOpened = new(2026, 10, 27, 13, 0, 0, TimeSpan.Zero);
  private readonly List<TrackerComment> _comments = [];
  private List<ChecklistItemView> _items = [];

  public DeliveryChecklistGateTests()
  {
    var ui = _workspace.AddRepo(Ui);
    _workspace.Write(Path.Combine(_workspace.OutDir(Issue), "tecnico.md"), Technical, _t0);
    _git.ChangesAgainstBase(ui).Returns(new BranchChanges("origin/develop", [UiFile])
    {
      Branch = Issue,
      Candidates = [new BaseCandidate("origin/develop", 1)],
      CreatedFrom = "origin/develop",
      RemoteBranchExists = true,
    });
    _workspace.Write(Path.Combine(ui, UiFile), "x", _t0.AddMinutes(10));
    _workspace.Write(Path.Combine(_workspace.OutDir(Issue), DeliveryCoverage.ReviewFileName), "parecer", _t0.AddMinutes(30));
    _prs.Find(Ui, Issue).Returns(new PullRequestQuery(true, [new RemotePullRequest(101, "active", Issue, "develop", UiUrl, _prOpened)], null));
    _jira.GetComments(Issue).Returns(_ => new TrackerCommentsQuery(true, _comments.ToList(), null));
    _checklist.Get(Execution).Returns(_ => new ChecklistQuery(true, true, _items.ToList(), null));
    _checklist.MarkSystem(Execution, Arg.Any<string>(), Arg.Any<string>()).Returns(true);
    _api.GetExecution(Execution).Returns(new ExecutionSnapshot("Running", null, null, 0));
    _items =
    [
      new("branch", "Branch", true, "Criar a branch", false),
      new("ac-1", "Criterion", false, "Filtro visivel", false),
      new("pull-request", "PullRequest", true, "Abrir o PR", false),
      new("tracker-comment", "TrackerComment", true, "Resumo na ISSUE", false),
    ];
  }

  private DeliveryCoverage Coverage() => new(_workspace, _git, _templates, _prs, null, _jira, _checklist);

  private void Delivered() => _comments.Add(new TrackerComment("9001", "Ricardo", _prOpened.AddMinutes(5), null, $"{Summary}\n{UiUrl}"));

  private static HookPayload Stop() => new(HookEventName: "Stop", SessionId: "s");

  [Fact]
  public void EntregaCompleta_MarcaOsFixosEBloqueiaPeloCriterioPendente()
  {
    Delivered();

    var verdict = Coverage().Evaluate(Issue, null, Execution);

    Assert.Equal(EDeliveryCoverageStatus.ChecklistPending, verdict.Status);
    Assert.True(verdict.Blocks);
    Assert.Contains("- [ac-1] Filtro visivel", verdict.Message);
    Assert.DoesNotContain("[pull-request]", verdict.Message);
    Assert.Contains("checklist_check", verdict.Message);
    Assert.Contains(UiUrl, verdict.DeliverySummary);
    _checklist.Received(1).MarkSystem(Execution, ChecklistRule.Branch, Arg.Is<string>(e => e.Contains("origin/develop")));
    _checklist.Received(1).MarkSystem(Execution, ChecklistRule.PullRequest, Arg.Is<string>(e => e.Contains(UiUrl)));
    _checklist.Received(1).MarkSystem(Execution, ChecklistRule.TrackerComment, Arg.Is<string>(e => e.Contains("9001")));
  }

  [Fact]
  public void ChecklistCompleto_LiberaParaOFechamento()
  {
    Delivered();
    _items = _items.Select(i => i with { Checked = i.Id == "ac-1" || i.Checked }).ToList();

    Assert.Equal(EDeliveryCoverageStatus.DeliveryComplete, Coverage().Evaluate(Issue, null, Execution).Status);
  }

  [Fact]
  public void FixoJaMarcado_NaoRemarca()
  {
    Delivered();
    _items = _items.Select(i => i with { Checked = true }).ToList();

    Coverage().Evaluate(Issue, null, Execution);

    _checklist.DidNotReceiveWithAnyArgs().MarkSystem(default!, default!, default!);
  }

  [Fact]
  public void EtapaAnteriorPendente_PrevaleceMasRegistraABranch()
  {
    var verdict = Coverage().Evaluate(Issue, null, Execution);

    Assert.Equal(EDeliveryCoverageStatus.TrackerCommentPending, verdict.Status);
    _checklist.Received(1).MarkSystem(Execution, ChecklistRule.Branch, Arg.Any<string>());
    _checklist.Received(1).MarkSystem(Execution, ChecklistRule.PullRequest, Arg.Any<string>());
    _checklist.DidNotReceive().MarkSystem(Execution, ChecklistRule.TrackerComment, Arg.Any<string>());
  }

  [Fact]
  public void SemTecnicoMd_ChecklistAindaBloqueia()
  {
    _workspace.Write(Path.Combine(_workspace.OutDir(Issue), "tecnico.md"), "sem tarefas", _t0);

    var verdict = Coverage().Evaluate(Issue, null, Execution);

    Assert.Equal(EDeliveryCoverageStatus.ChecklistPending, verdict.Status);
    Assert.Contains("[branch]", verdict.Message);
  }

  [Fact]
  public void ApiFora_NaoVerificavelSoAvisaNoFimDoTurno()
  {
    Delivered();
    _checklist.Get(Execution).Returns(ChecklistQuery.Unverified("API indisponivel"));

    var verdict = Coverage().Evaluate(Issue, null, Execution);

    Assert.Equal(EDeliveryCoverageStatus.ChecklistUnverifiable, verdict.Status);
    Assert.True(verdict.SoftOnTurnEnd);
    Assert.Equal(EHookAction.Warn, new DeliveryCoverageGateHook(new InMemoryExecutionState(Issue), Coverage(), _templates, _api)
      .Execute(Stop()).Action);
  }

  [Fact]
  public void ExecucaoSemChecklist_OuSemExecucao_SegueOGateDeEntrega()
  {
    Delivered();
    Assert.Equal(EDeliveryCoverageStatus.DeliveryComplete, Coverage().Evaluate(Issue).Status);

    _checklist.Get(Execution).Returns(new ChecklistQuery(true, false, [], null));
    Assert.Equal(EDeliveryCoverageStatus.DeliveryComplete, Coverage().Evaluate(Issue, null, Execution).Status);
  }

  [Fact]
  public void FimDoTurno_BloqueiaComAntiLoop()
  {
    Delivered();
    var hook = new DeliveryCoverageGateHook(new InMemoryExecutionState(Issue), Coverage(), _templates, _api);

    var decisions = Enumerable.Range(0, DeliveryCoverageGateHook.MaxBlocks + 1).Select(_ => hook.Execute(Stop())).ToList();

    Assert.All(decisions.Take(DeliveryCoverageGateHook.MaxBlocks), d => Assert.Equal(EHookAction.Block, d.Action));
    Assert.Contains("[ac-1]", decisions[0].Message);
    Assert.Equal(EHookAction.Warn, decisions[^1].Action);
  }

  [Fact]
  public void EndActivity_RecusaEForceCloseEnviaOOverrideParaAApi()
  {
    Delivered();
    var api = Substitute.For<IApiClient>();
    JsonNode? sent = null;
    api.Send("PUT", "/api/executions/exec-1/complete", Arg.Do<JsonNode?>(b => sent = b), Arg.Any<bool>(), Arg.Any<int>())
      .Returns(new ApiResponse(200, "{}"));

    var (refused, stdout) = Capture(() => Tool(api).Run(["end-activity", "--issue", Issue, "--status", "completed"]));
    var (forced, _) = Capture(() => Tool(api).Run(["end-activity", "--issue", Issue, "--status", "completed",
      "--force-close", "--reason", "criterio validado manualmente com o PO"]));

    Assert.Equal(TrackActivityTool.ExitCoverageRefused, refused);
    Assert.Contains("[ac-1]", stdout);
    Assert.Equal(0, forced);
    Assert.True(sent!["forceClose"]!.GetValue<bool>());
    Assert.Contains("checklist pendente: ac-1", sent["finalVerdict"]!.GetValue<string>());
  }

  [Fact]
  public void ClienteLeARespostaDaApi()
  {
    var query = OrchestratorChecklistClient.Parse("""
      {"executionId":"x","items":[{"id":"branch","kind":"Branch","isFixed":true,"title":"Criar a branch","checked":true},
      {"id":"ac-1","kind":"Criterion","isFixed":false,"title":"Filtro","checked":false}]}
      """);

    Assert.True(query.Verified && query.Exists);
    Assert.Equal(["ac-1"], ChecklistRule.Pending(query.Items, []).Select(i => i.Id));
  }

  private TrackActivityTool Tool(IApiClient api)
  {
    var mirror = new InMemoryMirror();
    mirror.Save(Issue, new JsonObject
    {
      ["issue"] = Issue, ["execution_id"] = Execution, ["started_at"] = "2026-10-27T10:00:00+00:00",
    });
    return new TrackActivityTool(api, mirror, new Clock(), new InMemoryActiveExecution(), Coverage(),
      Substitute.For<ITelemetrySink>(), _templates);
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
