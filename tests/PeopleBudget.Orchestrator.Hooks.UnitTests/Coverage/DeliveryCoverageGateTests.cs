using System.Text.Json.Nodes;
using PeopleBudget.Orchestrator.Hooks.Application;
using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Application.Hooks;
using PeopleBudget.Orchestrator.Hooks.Application.Services;
using PeopleBudget.Orchestrator.Hooks.Application.Tools;
using PeopleBudget.Orchestrator.Hooks.Application.Tools.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Domain;
using PeopleBudget.Orchestrator.Hooks.Domain.Coverage;
using PeopleBudget.Orchestrator.Hooks.Infrastructure.Protocol;
using PeopleBudget.Orchestrator.Hooks.UnitTests.Tools;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.Coverage;

/// <summary>
/// Gate de cobertura da entrega (DRHOPERACAO-941, "caso Sabino"): o tecnico.md tinha tarefas em
/// hr-peoplebudget-ui e hr-peoplebudget-management, o agente fez so o front e encerrou. As duas
/// pontas do gate, o hook de fim de turno e o end-activity, usam o mesmo servico.
/// </summary>
[Collection(ConsoleCaptureCollection.Name)]
public class DeliveryCoverageGateTests
{
  [Theory]
  [InlineData("ExpertDeveloper")]
  [InlineData("FrontendSpecialist")]
  public void PortalImplementerStopsAtOwnHandoff_WithoutDemandingTheOtherReposOrClosingTheActivity(string agent)
  {
    var state = Substitute.For<IExecutionState>();
    state.HasActiveExecution.Returns(true);
    var coverage = Substitute.For<IDeliveryCoverage>();
    var templates = Substitute.For<IMessageTemplates>();
    var hook = new DeliveryCoverageGateHook(state, coverage, templates, portalAgent: () => agent);
    Assert.Equal(EHookAction.Allow, hook.Execute(new HookPayload(HookEventName: "Stop")).Action);
    coverage.DidNotReceiveWithAnyArgs().Evaluate(default!, default, default);
  }

  private const string Issue = "DRHOPERACAO-941";
  private const string Ui = "hr-peoplebudget-ui";
  private const string Management = "hr-peoplebudget-management";

  private const string Technical = """
    # Tecnico - DRHOPERACAO-941: Colaboradores da simulacao

    ## Objetivo e escopo
    Exibir os colaboradores da simulacao com o filtro novo.

    ## Onde alterar
    - **hr-peoplebudget-ui** - `src/app/simulation/collaborator-list.component.ts`
      - incluir o filtro
    - **hr-peoplebudget-management** - `PeopleBudget.Management.Application/Services/SimulationManagementCollaboratorService.cs`
      - devolver o campo novo

    ## Tarefas
    - **T01** - Incluir o filtro em `collaborator-list.component.ts`. Aceite: filtro visivel.
    - **T02** - Validar ponta a ponta. Aceite: tela e API coerentes.
    - **T03** - Devolver o campo novo no `SimulationManagementCollaboratorService`. Aceite: GET retorna o campo.
    - **T04** - Testes do componente (`collaborator-list.component.spec.ts`). Aceite: suite verde.

    ## Testes
    | Cenario | Acao e dados | Resultado esperado |
    |---|---|---|
    | filtro | abrir a tela | colaboradores filtrados |
    """;

  private readonly InMemoryWorkspace _workspace = new();
  private readonly IGitClient _git = Substitute.For<IGitClient>();
  private readonly RepositoryMessageTemplates _templates = new();
  private readonly DateTime _t0 = new(2026, 10, 27, 12, 0, 0, DateTimeKind.Utc);
  private readonly IPullRequestGateway _gateway = Substitute.For<IPullRequestGateway>();
  private readonly Dictionary<string, BranchChanges> _gitState = new(StringComparer.OrdinalIgnoreCase);
  private readonly Dictionary<string, PullRequestQuery> _prs = new(StringComparer.OrdinalIgnoreCase);
  private readonly IMongoBaselineGateway _mongo = Substitute.For<IMongoBaselineGateway>();
  private readonly string _uiPath;
  private readonly string _managementPath;

  public DeliveryCoverageGateTests()
  {
    _uiPath = _workspace.AddRepo(Ui);
    _managementPath = _workspace.AddRepo(Management);
    _git.ChangesAgainstBase(_uiPath).Returns(_ => _gitState[Ui]);
    _git.ChangesAgainstBase(_managementPath).Returns(_ => _gitState[Management]);
    _gateway.Find(Arg.Any<string>(), Arg.Any<string>())
      .Returns(call => _prs.TryGetValue(call.ArgAt<string>(0), out var query) ? query : Prs(("active", "develop", 10)));
    _mongo.Check(Arg.Any<string>()).Returns(new MongoBaselineCheck(true, "complete", "ok", []));
    _workspace.Write(Path.Combine(_workspace.OutDir(Issue), "tecnico.md"), Technical, _t0);
    Changes(Ui, "src/app/simulation/collaborator-list.component.ts", "src/app/simulation/collaborator-list.component.spec.ts");
    Changes(Management);
  }

  /// <summary>Branch da ISSUE criada de origin/develop, com push feito e working tree limpo; o PR
  /// padrao do gateway aponta para develop.</summary>
  private void Changes(string repo, params string[] files)
  {
    var root = repo == Ui ? _uiPath : _managementPath;
    _gitState[repo] = new BranchChanges("origin/develop", files)
    {
      Branch = Issue,
      Candidates = [new BaseCandidate("origin/develop", 1), new BaseCandidate("origin/master", 6)],
      CreatedFrom = "origin/develop",
      RemoteBranchExists = true,
    };
    foreach (var file in files)
      _workspace.Write(Path.Combine(root, file), "x", _t0.AddMinutes(10));
  }

  private void Git(string repo, Func<BranchChanges, BranchChanges> change) => _gitState[repo] = change(_gitState[repo]);

  private static PullRequestQuery Prs(params (string Status, string Target, int Id)[] prs)
    => new(true, prs.Select(p => new RemotePullRequest(p.Id, p.Status, Issue, p.Target, null)).ToList(), null);

  /// <summary>Cobertura completa e parecer novo: o gate chega na etapa de entrega.</summary>
  private void CodeAndReviewDone()
  {
    Changes(Management, "PeopleBudget.Management.Application/Services/SimulationManagementCollaboratorService.cs");
    _workspace.Write(Path.Combine(_workspace.OutDir(Issue), DeliveryCoverage.ReviewFileName), "parecer", _t0.AddMinutes(30));
  }

  private string BaseFile => Path.Combine(_workspace.OutDir(Issue), BranchBaseRegistry.FileName);

  private DeliveryCoverage Coverage() => new(_workspace, _git, _templates, _gateway, _mongo);

  private const string ManagementService = "PeopleBudget.Management.Application/Services/SimulationManagementCollaboratorService.cs";

  /// <summary>Codigo e parecer prontos, com o servico da T03 consultando o MongoDB pelo driver.</summary>
  private void MongoCodeAndReviewDone()
  {
    CodeAndReviewDone();
    _workspace.Write(Path.Combine(_managementPath, ManagementService),
      "var filter = Builders<Collaborator>.Filter.Eq(c => c.Active, true); return _collection.Find(filter);", _t0.AddMinutes(10));
  }

  [Fact]
  public void DiffComMongo_SemRevisao_BloqueiaComInstrucaoDoEspecialista()
  {
    MongoCodeAndReviewDone();
    _mongo.Check(Management).Returns(new MongoBaselineCheck(true, "review-missing", "nenhuma", []));

    var verdict = Coverage().Evaluate(Issue);

    Assert.Equal(EDeliveryCoverageStatus.MongoBaselinePending, verdict.Status);
    Assert.Contains("o diff altera acesso ao MongoDB", verdict.Message);
    Assert.Contains($"- hr-peoplebudget-management: sem revisao MongoDB para {ManagementService}", verdict.Message);
    Assert.Contains("mongo_review_request", verdict.Message);
    Assert.Contains("no-impact", verdict.Message);
    Assert.Equal(EHookAction.Block, Hook(new InMemoryExecutionState(Issue)).Execute(StopPayload()).Action);
    _mongo.DidNotReceive().Check(Ui);
  }

  [Fact]
  public void DiffComMongo_SemLinhaDeBase_PedeCapturaAntesEDepois()
  {
    MongoCodeAndReviewDone();
    _mongo.Check(Management).Returns(new MongoBaselineCheck(true, "captures-incomplete", "2 consultas", [
      new("collaborators-active", "Collaborator", "before", "ativos-primeira-pagina", "Sem captura de linha de base."),
      new("collaborators-by-cycle", "Collaborator", "after", "ciclo-2026", "Sem captura depois da alteracao."),
    ]));

    var verdict = Coverage().Evaluate(Issue);

    Assert.Equal(EDeliveryCoverageStatus.MongoBaselinePending, verdict.Status);
    Assert.Contains("Capture a linha de base com mongo_review_capture (cenario ativos-primeira-pagina) antes de alterar", verdict.Message);
    Assert.Contains("Capture o depois com mongo_review_capture (cenario ciclo-2026)", verdict.Message);
    Assert.Contains("BaselineMissing collaborators-active", verdict.PendingSummary);
  }

  [Fact]
  public void DiffComMongo_NaoComparavel_ExplicaOMotivo()
  {
    MongoCodeAndReviewDone();
    _mongo.Check(Management).Returns(new MongoBaselineCheck(true, "captures-incomplete", "1", [
      new("q", "Collaborator", "comparable", "ativos", "nReturned diferente (20 antes, 19 depois): nao e a mesma pergunta."),
    ]));

    Assert.Contains("nao comparaveis: nReturned diferente", Coverage().Evaluate(Issue).Message);
  }

  [Theory]
  [InlineData("no-impact")]
  [InlineData("complete")]
  public void DiffComMongo_SemImpactoOuCapturasCompletas_Libera(string state)
  {
    MongoCodeAndReviewDone();
    _mongo.Check(Management).Returns(new MongoBaselineCheck(true, state, "ok", []));

    Assert.Equal(EDeliveryCoverageStatus.Ok, Coverage().Evaluate(Issue).Status);
    _mongo.Received(1).Check(Management);
  }

  [Fact]
  public void DiffSemMongo_NaoConsultaARevisao()
  {
    CodeAndReviewDone();

    Assert.Equal(EDeliveryCoverageStatus.Ok, Coverage().Evaluate(Issue).Status);
    _mongo.DidNotReceiveWithAnyArgs().Check(default!);
  }

  [Fact]
  public void DiffComMongo_ApiFora_AvisaNoStopERecusaNoEndActivity()
  {
    MongoCodeAndReviewDone();
    _mongo.Check(Management).Returns(MongoBaselineCheck.Unverified("API indisponivel: connection refused"));
    var (tool, _, _) = Tool();

    var decision = Hook(new InMemoryExecutionState(Issue)).Execute(StopPayload());
    var (exit, stdout) = Capture(() => tool.Run(["end-activity", "--issue", Issue, "--status", "completed"]));

    Assert.Equal(EHookAction.Warn, decision.Action);
    Assert.Equal(TrackActivityTool.ExitCoverageRefused, exit);
    Assert.Contains("revisao MongoDB nao verificada (API indisponivel", stdout);
  }

  [Fact]
  public void DiffComMongo_SemBaseline_AntiLoopEOverrideComoAsDemaisPendencias()
  {
    MongoCodeAndReviewDone();
    _mongo.Check(Management).Returns(new MongoBaselineCheck(true, "review-missing", "nenhuma", []));
    var hook = Hook(new InMemoryExecutionState(Issue));
    var actions = Enumerable.Range(0, 4).Select(_ => hook.Execute(StopPayload())).ToList();
    var (tool, api, _) = Tool();
    api.Send("PUT", "/api/executions/exec-1/complete", Arg.Any<JsonNode?>(), Arg.Any<bool>(), Arg.Any<int>())
      .Returns(new ApiResponse(200, "{}"));

    var (refused, _) = Capture(() => tool.Run(["end-activity", "--issue", Issue, "--status", "completed"]));
    var (forced, _) = Capture(() => tool.Run(["end-activity", "--issue", Issue, "--status", "completed",
      "--force-close", "--reason", "Consulta so de leitura administrativa, decidido com o PO"]));

    Assert.All(actions.Take(DeliveryCoverageGateHook.MaxBlocks), d => Assert.Equal(EHookAction.Block, d.Action));
    Assert.Equal(EHookAction.Warn, actions[3].Action);
    Assert.Equal(TrackActivityTool.ExitCoverageRefused, refused);
    Assert.Equal(0, forced);
  }

  [Theory]
  [InlineData("Infra/Repositories/EmployeeRepository.cs", "return await _db.Employees.Find(x => x.Active).ToListAsync();", true)]
  [InlineData("Application/Services/EmployeeService.cs", "var f = Builders<Employee>.Filter.Eq(e => e.Id, id);", true)]
  [InlineData("Application/Queries/GetEmployees.cs", "collection.Aggregate().Match(f)", true)]
  [InlineData("Application/Services/EmployeeService.cs", "return list.Find(x => x.Active);", false)]
  [InlineData("tests/Management.UnitTests/EmployeeRepositoryTests.cs", "IMongoCollection<Employee> c;", false)]
  [InlineData("Management.Migrations/Scripts/M10_Index.cs", "IMongoCollection<Employee> c;", false)]
  [InlineData("src/app/employee.service.ts", "collection.find({})", false)]
  public void HeuristicaDeAcessoMongo(string path, string content, bool expected)
    => Assert.Equal(expected, MongoAccessRule.Touches(path, content));

  [Fact]
  public void BaseRegistradaMaster_SemPr_ExigePrParaMaster()
  {
    CodeAndReviewDone();
    _workspace.Write(BaseFile, "- hr-peoplebudget-management: master 1a2b3c4\n- hr-peoplebudget-ui: master\n", _t0);
    foreach (var repo in new[] { Ui, Management })
      Git(repo, g => g with
      {
        Candidates = [new BaseCandidate("origin/develop", 1), new BaseCandidate("origin/master", 1)],
        CreatedFrom = null,
      });
    _prs[Ui] = Prs(("completed", "master", 3));
    _prs[Management] = Prs();

    var verdict = Coverage().Evaluate(Issue);

    Assert.Equal(EDeliveryCoverageStatus.DeliveryPending, verdict.Status);
    Assert.Contains("Abra o PR do repositorio hr-peoplebudget-management de DRHOPERACAO-941 para master", verdict.Message);
    Assert.Contains("git-pr-open", verdict.Message);
    Assert.DoesNotContain("- hr-peoplebudget-ui:", verdict.Message);
    Assert.Equal(EHookAction.Block, Hook(new InMemoryExecutionState(Issue)).Execute(StopPayload()).Action);
  }

  [Fact]
  public void PrParaDevelopNumaBranchDeMaster_PendenciaDeTarget()
  {
    CodeAndReviewDone();
    Git(Management, g => g with
    {
      CreatedFrom = "origin/master",
      Candidates = [new BaseCandidate("origin/master", 1), new BaseCandidate("origin/develop", 1)],
    });
    _prs[Management] = Prs(("active", "develop", 7));

    var verdict = Coverage().Evaluate(Issue);

    Assert.Contains("PR #7 aponta para develop, mas a branch DRHOPERACAO-941 saiu de master. Corrija o destino ou abra o PR certo", verdict.Message);
    Assert.Contains("- hr-peoplebudget-management: master", _workspace.ReadFile(BaseFile));
  }

  [Fact]
  public void PrCorretoParaABaseDeOrigem_Libera()
  {
    CodeAndReviewDone();

    Assert.Equal(EDeliveryCoverageStatus.Ok, Coverage().Evaluate(Issue).Status);
    Assert.Equal(EHookAction.Allow, Hook(new InMemoryExecutionState(Issue)).Execute(StopPayload()).Action);
  }

  [Fact]
  public void BaseRegistradaDivergeDoMergeBase_PendenciaExplicita()
  {
    CodeAndReviewDone();
    _workspace.Write(BaseFile, "- hr-peoplebudget-management: master\n", _t0);
    _prs[Management] = Prs(("active", "master", 4));

    var verdict = Coverage().Evaluate(Issue);

    Assert.Equal(EDeliveryCoverageStatus.DeliveryPending, verdict.Status);
    Assert.Contains("(master) diverge da base mais proxima pelo merge-base (develop)", verdict.Message);
  }

  [Fact]
  public void CommitsNaoEnviados_PendenciaDePush()
  {
    CodeAndReviewDone();
    Git(Management, g => g with { AheadOfRemote = 2 });
    Git(Ui, g => g with { RemoteBranchExists = false });

    var verdict = Coverage().Evaluate(Issue);

    Assert.Contains("- hr-peoplebudget-management: 2 commit(s) a frente do remoto em DRHOPERACAO-941. Faca push", verdict.Message);
    Assert.Contains("- hr-peoplebudget-ui: branch sem push em DRHOPERACAO-941. Faca push", verdict.Message);
  }

  [Fact]
  public void ApiIndisponivel_SoAvisaNoStopERecusaNoEndActivity()
  {
    CodeAndReviewDone();
    _prs[Management] = PullRequestQuery.Unverified("API indisponivel: connection refused");
    var (tool, _, _) = Tool();

    var decision = Hook(new InMemoryExecutionState(Issue)).Execute(StopPayload());
    var (exit, stdout) = Capture(() => tool.Run(["end-activity", "--issue", Issue, "--status", "completed"]));

    Assert.Equal(EHookAction.Warn, decision.Action);
    Assert.Contains("nao foi possivel verificar o PR de DRHOPERACAO-941 para develop", decision.Message);
    Assert.Equal(TrackActivityTool.ExitCoverageRefused, exit);
    Assert.Contains("nao foi possivel verificar o PR", stdout);
  }

  private DeliveryCoverageGateHook Hook(InMemoryExecutionState state) => new(state, Coverage(), _templates);

  private static HookPayload StopPayload(string eventName = "Stop") => new(HookEventName: eventName, SessionId: "s");

  [Fact]
  public void CasoSabino_RepositorioCitadoSemDiff_BloqueiaComInstrucaoDeBackend()
  {
    var decision = Hook(new InMemoryExecutionState(Issue)).Execute(StopPayload());

    Assert.Equal(EHookAction.Block, decision.Action);
    Assert.Contains("T03 (hr-peoplebudget-management, SimulationManagementCollaboratorService.cs) sem implementacao.", decision.Message);
    Assert.Contains("Implemente como Backend (papel ExpertDeveloper", decision.Message);
    Assert.Contains("nao-aplicavel.md", decision.Message);
    Assert.DoesNotContain("T01 (", decision.Message);
    Assert.DoesNotContain("T02", decision.Message);
  }

  [Fact]
  public void CasoSabino_NoCopilot_BloqueioDoAgentStopSaiComoDecisionBlockNoStdout()
  {
    var payload = new HookPayload(HookEventName: "agentStop", SessionId: "s", IsCamelCase: true);
    var decision = Hook(new InMemoryExecutionState(Issue)).Execute(payload);

    var original = Console.Out;
    var buffer = new StringWriter();
    Console.SetOut(buffer);
    int exit;
    try { exit = HookProtocol.Emit(decision, payload); }
    finally { Console.SetOut(original); }

    Assert.Equal(HookProtocol.ExitAllow, exit);
    var json = JsonNode.Parse(buffer.ToString())!.AsObject();
    Assert.Equal("block", json["decision"]!.GetValue<string>());
    Assert.Contains("T03", json["reason"]!.GetValue<string>());
    Assert.Equal(2, json.Count);
  }

  [Fact]
  public void SubagenteDaCli_MensagemMandaDelegar()
  {
    _workspace.Write(Path.Combine(_workspace.ProjectRoot, ".github", "agents", "expert-developer.agent.md"), "agente", _t0);

    var verdict = Coverage().Evaluate(Issue);

    Assert.Contains("Delegue ao subagente ExpertDeveloper (Backend, .github/agents/expert-developer.agent.md)", verdict.Message);
  }

  [Fact]
  public void TarefaCoberta_PassaParaAExigenciaDoCodeReviewer()
  {
    Changes(Management, "PeopleBudget.Management.Application/Services/SimulationManagementCollaboratorService.cs");

    var verdict = Coverage().Evaluate(Issue);
    var decision = Hook(new InMemoryExecutionState(Issue)).Execute(StopPayload());

    Assert.Equal(EDeliveryCoverageStatus.ReviewMissing, verdict.Status);
    Assert.Equal(EHookAction.Block, decision.Action);
    Assert.Contains("Acione o CodeReviewer", decision.Message);
    Assert.Contains("code-review.md", decision.Message);
  }

  [Fact]
  public void ParecerAnteriorAoUltimoDiff_ExigeDeNovo()
  {
    Changes(Management, "PeopleBudget.Management.Application/Services/SimulationManagementCollaboratorService.cs");
    var review = Path.Combine(_workspace.OutDir(Issue), DeliveryCoverage.ReviewFileName);
    _workspace.Write(review, "parecer", _t0.AddMinutes(5));

    var stale = Coverage().Evaluate(Issue);
    _workspace.Write(review, "parecer novo", _t0.AddMinutes(30));
    var fresh = Coverage().Evaluate(Issue);

    Assert.Equal(EDeliveryCoverageStatus.ReviewStale, stale.Status);
    Assert.Contains("Acione o CodeReviewer de novo", stale.Message);
    Assert.Equal(EDeliveryCoverageStatus.Ok, fresh.Status);
    Assert.Equal(EHookAction.Allow, Hook(new InMemoryExecutionState(Issue)).Execute(StopPayload()).Action);
  }

  [Fact]
  public void NaoAplicavelJustificado_NaoBloqueiaPorCobertura()
  {
    _workspace.Write(Path.Combine(_workspace.OutDir(Issue), NotApplicableRegistry.FileName),
      "- T03: nao aplicavel - o campo ja vem pronto da API desde a DRHOPERACAO-900, conferido no Swagger", _t0);

    var verdict = Coverage().Evaluate(Issue);

    Assert.NotEqual(EDeliveryCoverageStatus.Pending, verdict.Status);
    Assert.Equal(EDeliveryCoverageStatus.ReviewMissing, verdict.Status);
  }

  [Fact]
  public void NaoAplicavelSemJustificativa_ContinuaPendente()
  {
    _workspace.Write(Path.Combine(_workspace.OutDir(Issue), NotApplicableRegistry.FileName),
      "- T03: nao aplicavel - n/a", _t0);

    Assert.Equal(EDeliveryCoverageStatus.Pending, Coverage().Evaluate(Issue).Status);
  }

  [Fact]
  public void AntiLoop_TresBloqueiosParaAsMesmasPendenciasDepoisSoAvisa()
  {
    var state = new InMemoryExecutionState(Issue);
    var hook = Hook(state);

    var actions = Enumerable.Range(0, 4).Select(_ => hook.Execute(StopPayload())).ToList();

    Assert.All(actions.Take(DeliveryCoverageGateHook.MaxBlocks), d => Assert.Equal(EHookAction.Block, d.Action));
    Assert.Equal(EHookAction.Warn, actions[3].Action);
    Assert.Contains("so avisa", actions[3].Message);

    Changes(Management, "PeopleBudget.Management.Application/Services/SimulationManagementCollaboratorService.cs");
    Assert.Equal(EHookAction.Block, hook.Execute(StopPayload()).Action);
  }

  [Fact]
  public void SemTrabalhoIniciado_HookNaoPrendeOTurno()
  {
    Changes(Ui);

    Assert.Equal(EHookAction.Allow, Hook(new InMemoryExecutionState(Issue)).Execute(StopPayload()).Action);
  }

  [Fact]
  public void EndActivity_RecusaComInstrucao()
  {
    var (tool, api, _) = Tool();

    var (exit, stdout) = Capture(() => tool.Run(["end-activity", "--issue", Issue, "--status", "completed"]));

    Assert.Equal(TrackActivityTool.ExitCoverageRefused, exit);
    Assert.Contains("T03 (hr-peoplebudget-management", stdout);
    Assert.Contains("--force-close --reason", stdout);
    api.DidNotReceiveWithAnyArgs().Send(default!, default!, default, default, default);
  }

  [Fact]
  public void EndActivity_ComOverride_EncerraERegistraOMotivo()
  {
    var (tool, api, telemetry) = Tool();
    JsonNode? sent = null;
    api.Send("PUT", "/api/executions/exec-1/complete", Arg.Do<JsonNode?>(b => sent = b), Arg.Any<bool>(), Arg.Any<int>())
      .Returns(new ApiResponse(200, "{}"));

    var (exit, stdout) = Capture(() => tool.Run(
      ["end-activity", "--issue", Issue, "--status", "completed",
       "--force-close", "--reason", "Backend sai na DRHOPERACAO-950, decidido com o PO"]));

    Assert.Equal(0, exit);
    Assert.Contains("--force-close", stdout);
    Assert.Contains("[FORCE-CLOSE] Backend sai na DRHOPERACAO-950", sent!["finalVerdict"]!.GetValue<string>());
    telemetry.Received(1).Record(Arg.Is("delivery_coverage_gate"), Arg.Is("warn"),
      Arg.Is<string?>(o => o!.Contains("Backend sai na DRHOPERACAO-950")), Arg.Is<string?>(e => e == null),
      Arg.Any<DateTimeOffset>(), Arg.Is<string?>(s => s == null));
  }

  [Fact]
  public void EndActivity_OverrideSemMotivo_ErroDeUso()
  {
    var (tool, _, _) = Tool();

    var (exit, _) = Capture(() => tool.Run(["end-activity", "--issue", Issue, "--status", "completed", "--force-close"]));

    Assert.Equal(2, exit);
  }

  [Fact]
  public void EndActivity_FalhaOuCancelamento_NaoPassaPeloGate()
  {
    var (tool, api, _) = Tool();
    api.Send("PUT", "/api/executions/exec-1/fail", Arg.Any<JsonNode?>(), Arg.Any<bool>(), Arg.Any<int>())
      .Returns(new ApiResponse(200, "{}"));

    var (exit, _) = Capture(() => tool.Run(["end-activity", "--issue", Issue, "--status", "failed"]));

    Assert.Equal(0, exit);
  }

  private (TrackActivityTool Tool, IApiClient Api, ITelemetrySink Telemetry) Tool()
  {
    var api = Substitute.For<IApiClient>();
    var telemetry = Substitute.For<ITelemetrySink>();
    var mirror = new InMemoryMirror();
    mirror.Save(Issue, new JsonObject
    {
      ["issue"] = Issue, ["execution_id"] = "exec-1", ["started_at"] = "2026-10-27T10:00:00+00:00",
    });
    var tool = new TrackActivityTool(api, mirror, new Clock(), new InMemoryActiveExecution(),
      Coverage(), telemetry, _templates);
    return (tool, api, telemetry);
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
    public DateTimeOffset UtcNow => new(2026, 10, 27, 12, 0, 0, TimeSpan.Zero);
    public void Sleep(TimeSpan duration) { }
  }
}
