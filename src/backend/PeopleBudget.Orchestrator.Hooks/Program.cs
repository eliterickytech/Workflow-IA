using PeopleBudget.Orchestrator.Hooks.Application;
using PeopleBudget.Orchestrator.Hooks.Domain;
using PeopleBudget.Orchestrator.Hooks.Application.Hooks;
using PeopleBudget.Orchestrator.Hooks.Application.Services;
using PeopleBudget.Orchestrator.Hooks.Application.Tools;
using PeopleBudget.Orchestrator.Hooks.Application.Tools.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Domain.Tools.ReferenceBaseExport;
using PeopleBudget.Orchestrator.Hooks.Infrastructure;
using PeopleBudget.Orchestrator.Hooks.Infrastructure.Api;
using PeopleBudget.Orchestrator.Hooks.Infrastructure.Build;
using PeopleBudget.Orchestrator.Hooks.Infrastructure.Files;
using PeopleBudget.Orchestrator.Hooks.Infrastructure.Git;
using PeopleBudget.Orchestrator.Hooks.Infrastructure.Jira;
using PeopleBudget.Orchestrator.Hooks.Infrastructure.Protocol;
using PeopleBudget.Orchestrator.Hooks.Infrastructure.ReferenceBaseExport;
using PeopleBudget.Orchestrator.Hooks.Infrastructure.State;
using PeopleBudget.Orchestrator.Hooks.Infrastructure.Tools;
using PeopleBudget.Orchestrator.Hooks.Domain.Harness;
using PeopleBudget.Orchestrator.Hooks.Infrastructure.Harness;
using PeopleBudget.Orchestrator.Shared.Auth;
using PeopleBudget.Orchestrator.Shared.Hooks;

var portalProcess = !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(CliExecutionRole.AgentEnvVar))
  || !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(UserSessionFile.TokenKey));
var registeredGlobal = args is ["global", _, _, ..];
if (args is ["global", var client, var action, ..])
{
  if (portalProcess && action != "mcp-proxy") return HookProtocol.ExitAllow;
  if (!InstalledHarnessInvocation.Configure(client))
  {
    Console.Error.WriteLine("Perfil global do Workflow AI indisponivel. Execute a Sincronizacao do Ambiente.");
    return args[2] == "mcp-proxy" ? 1 : HookProtocol.ExitAllow;
  }

  args = args[2..];
  if (args[0] == "start-services")
    return await InstalledHarnessInvocation.Current!.StartServicesAsync();
}
else if (!portalProcess && args is ["kiro-event", _, ..])
{
  InstalledHarnessInvocation.Configure("kiro");
}
else if (!portalProcess && args.Length > 0 && HookEventPlan.IsEvent(args[0])
  && InstalledHarnessProfile.Read(UserSessionFile.DefaultHome()) is not null)
{
  return HookProtocol.ExitAllow;
}

if (args.Length > 0)
{
  switch (args[0])
  {
    case "publish": return HooksPublisher.Run(args[1..]);
    case "coverage": return CoverageRunner.Run(args[1..]);
    case "mcp-proxy":
      var proxyArgs = args[1..];
      if (InstalledHarnessInvocation.Current is { } installedProxy && !portalProcess)
        proxyArgs = ["--url", installedProxy.Profile.GatewayUrl];
      var gatewayUrl = PeopleBudget.Orchestrator.Hooks.Infrastructure.McpGateway.McpGatewayProxy.ResolveUrl(proxyArgs);
      var gatewayApi = gatewayUrl.TrimEnd('/');
      if (gatewayApi.EndsWith("/mcp", StringComparison.Ordinal))
        gatewayApi = gatewayApi[..^4];
      return await PeopleBudget.Orchestrator.Hooks.Infrastructure.McpGateway.McpGatewayProxy.RunAsync(
        proxyArgs, new PeopleBudgetHomeState(CreateUserSessions(gatewayApi)).LoadBearer);
    case "sync-workspace":
      return WorkspaceSynchronizer.Run(
        new OrchestratorApiClient(new PeopleBudgetHomeState(CreateUserSessions(HookEnvironment.ApiBaseUrl()))),
        () => DateTime.UtcNow.ToString("O", System.Globalization.CultureInfo.InvariantCulture));
  }
}

static IUserSessionReader CreateUserSessions(string apiUrl)
{
  var workspace = new WorkspaceAdapter();
  return new ChainedUserSessionReader(
    new EnvironmentUserSessionReader(), new LocalHarnessCredentialReader(apiUrl, workspace.Slug));
}

var userSessions = CreateUserSessions(HookEnvironment.ApiBaseUrl());
var state = new PeopleBudgetHomeState(userSessions);
var telemetry = new OrchestratorTelemetryClient(state);
var api = new OrchestratorApiClient(state);
var approvalClient = new ToolApprovalClient();
var git = new ProcessGitClient();
var workspace = new WorkspaceAdapter(api);
var jira = new JiraGateway(state);
var templates = new FileMessageTemplates(workspace);
var runner = new HookRunner(telemetry);
var deliveryCoverage = new PeopleBudget.Orchestrator.Hooks.Application.Services.DeliveryCoverage(
  workspace, git, templates, new OrchestratorPullRequestClient(state), new OrchestratorMongoBaselineClient(state), jira,
  new OrchestratorChecklistClient(state));
var harnessStore = new HarnessModeStore();
var harnessMode = new HarnessModeResolver(harnessStore);

var hooks = new Dictionary<string, Func<IHook>>(StringComparer.Ordinal)
{
  ["mcp_gateway_only"] = () => new McpGatewayOnlyHook(
    templates, () => PeopleBudget.Orchestrator.Hooks.Infrastructure.McpGateway.ConfiguredMcpServers.ForCopilot()),
  ["commit_no_verify_enforcer"] = () => new CommitNoVerifyEnforcerHook(templates),
  ["mongo_review_guard"] = () => new MongoReviewGuardHook(state, workspace, new ProcessRunner(), new MongoReviewGateClient(state)),
  ["branch_name_guard"] = () => new BranchNameGuardHook(state, templates),
  ["push_guard"] = () => new PushGuardHook(templates),
  ["tool_approval_gate"] = () => new ToolApprovalGateHook(approvalClient),
  ["file_scope_guard"] = () => new FileScopeGuardHook(state, workspace, git, templates),
  ["no_inline_comments"] = () => new NoInlineCommentsHook(templates),
  ["ascii_markdown_guard"] = () => new AsciiMarkdownGuardHook(templates),
  ["skill_mirror_guard"] = () => new SkillMirrorGuardHook(templates),
  ["no_inline_issue_id"] = () => new NoInlineIssueIdHook(templates),
  ["secret_scan"] = () => new SecretScanHook(templates),
  ["agent_definition_validator"] = () => new AgentDefinitionValidatorHook(workspace, templates),
  ["prettier_pollution_detector"] = () => new PrettierPollutionDetectorHook(state, workspace, git, templates),
  ["workflow_trigger_gate"] = () => new WorkflowTriggerGateHook(state, templates, workspace),
  ["session_context"] = () => new SessionContextHook(api, templates, state, workspace, harnessMode,
    InstalledHarnessInvocation.Current is { } installed ? installed.RewriteBootstrap : null),
  ["check_workspace"] = () => new CheckWorkspaceHook(workspace, templates),
  ["check_hooks_build"] = () => new CheckHooksBuildHook(new HooksBuildStamp(), templates),
  ["stack_doc_mirror"] = () => new StackDocMirrorHook(workspace, templates),
  ["execution_state_sync"] = () => new ExecutionStateSyncHook(state, api, templates, state),
  ["memory_update_reminder"] = () => new MemoryUpdateReminderHook(state, workspace, templates),
  ["issue_closure_validator"] = () => new IssueClosureValidatorHook(state, api, workspace, jira, templates),
  ["delivery_coverage_gate"] = () => new DeliveryCoverageGateHook(state, deliveryCoverage, templates, api),
  ["gate_decision_reminder"] = () => new GateDecisionReminderHook(state, api, templates),
  ["verify_with_git_diff"] = () => new VerifyWithGitDiffHook(state, git, workspace, templates),
  ["model_call_budget"] = () => new ModelCallBudgetHook(new ModelCallCounterFile(), templates),
  ["usage_tracker"] = () => new UsageTrackerHook(
    state, harnessMode.Resolve, new OrchestratorStepRunClient(state), new UsageSessionFile()),
};

var trackingConfig = ConfigLoader.Load(
  InstalledHarnessInvocation.Current is null || portalProcess ? null : HookEnvironment.ApiBaseUrl());
var apiClient = new HttpApiClient(trackingConfig, userSessions);
var processRunner = new ProcessRunner();
var clock = new SystemClock();
var projectPaths = new ProjectPaths();
var localMirror = new LocalMirror(projectPaths, homeDirectory: null, sessions: userSessions);

var tools = new Dictionary<string, Func<ITool>>(StringComparer.Ordinal)
{
  ["auth_status"] = () => new AuthStatusTool(trackingConfig, userSessions),
  ["auth_login"] = () => new AuthStatusTool(trackingConfig, userSessions),
  ["ensure_tracking_api"] = () => new EnsureTrackingApiTool(trackingConfig, apiClient, processRunner, clock, projectPaths),
  ["track_activity"] = () => new TrackActivityTool(apiClient, localMirror, clock, state, deliveryCoverage, telemetry, templates,
    new HarnessUsageFlusher(state, new OrchestratorStepRunClient(state), new UsageSessionFile())),
  ["decide_gate"] = () => new DecideGateTool(userSessions, apiClient),
  ["get_execution"] = () => new GetExecutionTool(userSessions, apiClient),
  ["list_executions"] = () => new ListExecutionsTool(userSessions, apiClient),
  ["sdd_completeness"] = () => new SddCompletenessTool(projectPaths),
  ["handoff_quality"] = () => new HandoffQualityTool(projectPaths),
  ["step_completion"] = () => new StepCompletionTool(projectPaths, api),
  ["workflow_gates"] = () => new WorkflowGatesTool(api),
  ["lessons_learned_quality"] = () => new LessonsLearnedQualityTool(projectPaths),
  ["meeting_consensus"] = () => new MeetingConsensusTool(projectPaths, localMirror),
  ["validate_branches"] = () => new ValidateBranchesTool(processRunner, workspace),
  ["audit_activities"] = () => new AuditActivitiesTool(userSessions, apiClient, projectPaths),
  ["backfill_activities"] = () => new BackfillActivitiesTool(userSessions, apiClient, projectPaths),
  ["export_reference_base_salary_mass"] = () => new ReferenceBaseExportTool(
    "export_reference_base_salary_mass", ReferenceBaseExportType.SalaryMass, null, OpenProductSource, clock),
  ["export_reference_base_package_gente"] = () => new ReferenceBaseExportTool(
    "export_reference_base_package_gente", ReferenceBaseExportType.Package, "Gente", OpenProductSource, clock),
  ["export_reference_base_package_beneficios"] = () => new ReferenceBaseExportTool(
    "export_reference_base_package_beneficios", ReferenceBaseExportType.Package, "Benefícios", OpenProductSource, clock),
};

static IReferenceBaseExportSource OpenProductSource(string environment)
  => new MongoReferenceBaseExportSource(ProductMongoConnection.Open(environment));

if (args.Length > 0 && args[0] == "harness")
  return HarnessCommand.Run(args[1..], harnessStore, hooks["session_context"]);

if (args.Length > 0 && args[0] == "kiro-session-start")
  return KiroSessionStartCommand.Run(HookProtocol.ReadPayload(), hooks["session_context"],
    harnessMode.IsPortalLaunched, Console.Out, Console.Error);

if (args.Length == 0)
{
  Console.Error.WriteLine(
    $"uso: ma-hooks <evento|hook|tool>\neventos (o que os harnesses chamam):\n  {string.Join("\n  ", HookEventPlan.EventNames.Order())}"
    + $"\nhooks (individuais, para depurar):\n  {string.Join("\n  ", hooks.Keys.Order())}"
    + (tools.Count > 0 ? $"\ntools:\n  {string.Join("\n  ", tools.Keys.Order())}" : string.Empty));
  return HookProtocol.ExitAllow;
}

var subcommand = args[0];

if (subcommand == "kiro-event")
{
  var eventName = args.Length > 1 ? args[1] : string.Empty;
  var payload = HookProtocol.ReadPayload();
  var managedIdeWorkspace = args.Length > 2 && args[2] == "ide-workspace";
  if (registeredGlobal && !managedIdeWorkspace && InstalledHarnessInvocation.Current is { } kiro &&
      kiro.HasLocalKiroHook(eventName, payload.Cwd) && eventName != "SessionStart")
    return HookProtocol.ExitAllow;
  if (eventName == "SessionStart" && InstalledHarnessInvocation.Current is { } start
      && harnessMode.Resolve(payload.SessionId) == EHarnessMode.Undecided && !start.ClaimKiroStartup(payload.SessionId))
    return HookProtocol.ExitAllow;
  return KiroHookEventCommand.Run(eventName, payload, harnessMode.IsPortalLaunched,
    payload => RunEvent(eventName, payload), Console.Out, Console.Error);
}

HookDecision RunEvent(string eventName, HookPayload payload)
{
  var mode = harnessMode.Resolve(payload.SessionId);
  var planned = HarnessHookPolicy.Filter(HookEventPlan.HooksFor(eventName, payload.ToolName), mode);
  var eventRunner = HarnessHookPolicy.SendsTelemetry(mode) ? runner : new HookRunner(NoTelemetry.Instance);

  var decisions = new List<HookDecision>(planned.Count);
  foreach (var name in planned)
  {
    if (hooks.TryGetValue(name, out var create))
      decisions.Add(eventRunner.Run(create(), payload));
  }

  return HookDecisionMerge.Merge(decisions);
}

if (HookEventPlan.IsEvent(subcommand))
{
  var payload = HookProtocol.ReadPayload();
  if (InstalledHarnessInvocation.Current?.Client == "copilot")
    payload = payload with { IsCamelCase = true };
  if (string.IsNullOrWhiteSpace(payload.HookEventName))
    payload = payload with { HookEventName = subcommand };
  return HookProtocol.Emit(RunEvent(subcommand, payload), payload);
}

if (hooks.TryGetValue(subcommand, out var createHook))
{
  var payload = HookProtocol.ReadPayload();
  var decision = runner.Run(createHook(), payload);
  return HookProtocol.Emit(decision, payload);
}

if (tools.TryGetValue(subcommand, out var createTool))
{
  return createTool().Run(args[1..]);
}

Console.Error.WriteLine($"ma-hooks: subcomando desconhecido '{subcommand}' (ignorado).");
return HookProtocol.ExitAllow;
