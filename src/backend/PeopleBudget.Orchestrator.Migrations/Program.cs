using Microsoft.Extensions.Configuration;
using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;
using PeopleBudget.Orchestrator.Migrations.Scripts;

var config = new ConfigurationBuilder()
  .AddJsonFile("appsettings.json", optional: true)
  .AddUserSecrets<Program>()
  .AddEnvironmentVariables()
  .Build();

var connectionString = config["MongoDB:ConnectionString"];
var databaseName = config["MongoDB:DatabaseName"];

if (string.IsNullOrEmpty(connectionString) || string.IsNullOrEmpty(databaseName))
{
  Console.WriteLine("[ERRO] MongoDB:ConnectionString e MongoDB:DatabaseName sÃ£o obrigatÃ³rios.");
  Console.WriteLine("       Configure via User Secrets: dotnet user-secrets set \"MongoDB:ConnectionString\" \"...\"");
  return 1;
}

Console.WriteLine("=== PeopleBudget Orchestrator - Migrations ===");
Console.WriteLine($"Database: {databaseName}");
Console.WriteLine();

var client = new MongoClient(connectionString);
var database = client.GetDatabase(databaseName);
var context = new MongoMigrationContext(database, config);
var runner = new MigrationRunner(context);

var migrations = new IMigration[]
{
  new M001_Schema(),
  new M002_SeedCatalogs(),
  new M003_DropCodeKnowledge(),
  new M004_DropReusableKnowledgeLanes(),
  new M005_SeedBootstrapDocument(),
  new M006_SkillsPerProject(),
  new M007_DropLegacyBootstrapTemplates(),
  new M008_LeanBootstrapTemplate(),
  new M009_CopilotAutoModel(),
  new M010_DropStaleCatalogConfigFiles(),
  new M011_SeedMissingHookTemplate(),
  new M012_DropMiddleWorkflow(),
  new M013_DropEmptySkills(),
  new M014_BranchBaseByIssueType(),
  new M015_LeanSatelliteAgentsTemplate(),
  new M016_McpRequiresByTool(),
  new M017_SeedMcpGatewayOnlyTemplate(),
  new M018_SeedLotCancellationSkill(),
  new M019_HarnessQuestion(),
  new M020_HarnessOnAlwaysRestarts(),
  new M021_HarnessYesStartsThenOn(),
  new M022_HarnessMissingHooksHint(),
  new M023_GenericAgentsAndProjectFile(),
  new M024_DropManualWorkflowPaths(),
  new M025_RestoreSeedSkillAttachments(),
  new M026_HookEventsPerProject(),
  new M027_LeanTechnicalRefinement(),
  new M029_ToolUsageGuide(),
  new M030_PlaywrightToolUsageGuide(),
  new M031_DropLegacyHookPromptTemplates(),
  new M032_LeanSpecAssistantTechnicalPackage(),
  new M033_SquadProjectBackfill(),
  new M035_AuditLogOriginIssueIndex(),
  new M036_SingleTechnicalDocument(),
  new M037_TrimOkHookActionsFromExecutions(),
  new M038_DynamicWorkflowCatalog(),
  new M039_SkillsCredentialFromDatabase(),
  new M040_GitPrOpenOrganizationUrl(),
  new M041_JiraAttachmentsTool(),
  new M042_ProductDatabaseServersOnlyDatabaseTools(),
  new M043_HarnessWorkflow(),
  new M044_HarnessSessionDrivesActivity(),
  new M045_DrawioToolsFromOfficialServer(),
  new M046_McpUserTokenFromDatabase(),
  new M047_ToolDescriptionsInPortugueseAndPersonalMcps(),
  new M048_AgentsKnowMcpTools(),
  new M049_CatalogMissingServerTools(),
  new M050_DeactivateLegacyDrawioTools(),
  new M051_McpSkills(),
  new M052_AzureDevOpsLegacyToolsAndMicrosoftLearn(),
  new M053_DevopsSubAgentBranchAndPullRequest(),
  new M054_AlignPullRequestSkillResponsibilities(),
  new M055_MongoDbSpecialistAndEfficiency(),
  new M056_FullstackCodeReviewer(),
  new M057_CodeReviewerDatabaseTemplate(),
  new M058_KnowledgeDocumentSources(),
  new M059_ActivityKnowledgeRequired(),
  new M060_ProjectScopedKnowledge(),
  new M061_TechnicalRefinementJiraFormat(),
  new M062_DbScripts(),
  new M063_ConvertedDbScripts(),
  new M064_DatadogMonitoring(),
  new M065_DatadogSkillProjectFilters(),
  new M066_IssueRegistrationPriorityZero(),
  new M067_JiraUpdateIssueTools(),
  new M068_ImplementersJiraCycle(),
  new M069_DeliveryCoverageGateTemplates(),
  new M070_ExecutionsActivityIndex(),
  new M071_MongoBaselineGateTemplates(),
  new M072_MongoReviewWorkMetrics(),
  new M073_DeliveryTrackerCommentAndClosure(),
  new M074_UserMembershipSquadProject(),
  new M075_MongoReviewSuggestionFields(),
  new M076_KnowledgeQaCompareIndex(),
  new M077_ExecutionChecklist(),
  new M078_PromptCompositionConflicts(),
  new M079_CliStepPreambleTemplate(),
  new M080_LocalExecutionQueueIndex(),
  new M081_ImplementerBranchAndDelivery(),
  new M082_ImplementerGitGuardMessages(),
  new M083_DeliveryEvidenceAndVerdicts(),
  new M084_MongoReviewDispatchAndChecklist(),
  new M085_StageChecklists(),
  new M086_PlanStageChecklist(),
  new M087_BlockedDeliveryContract(),
  new M088_CommitNoVerifyInstructions(),
  new M089_MongoReviewApplicability(),
  new M090_MongoReviewBsonIds(),
  new M091_ChecklistItemOutcomes(),
  new M092_HumanHandoffWorkflowPolicy(),
  new M093_DatadogRumAccessExtraction(),
  new M094_DatadogTrhoTotvsTenant(),
  new M095_ExplicitDeveloperRepositoryTarget(),
  new M096_ValueClassExtraction(),
  new M097_AcceptanceCriteriaRework(),
  new M098_AcceptanceCriteriaSequence(),
  new M099_AcceptanceScopeApproval(),
  new M100_KiroCliProvider(),
  new M101_SyncLessonsWithoutMemories(),
  new M102_AgentDevelopmentPlans(),
  new M103_SddRequirementsFirst(),
  new M104_NativeMafHttpConnectors(),
  new M105_BidirectionalLessonsSync(),
  new M106_PortalWorkspacePaths(),
  new M107_RetireProjectConfig(),
  new M108_HarnessProfileCatalog()
};

var command = args.Length > 0 ? args[0].ToLower() : "up";

switch (command)
{
  case "inspect-activity-hooks":
    if (args.Length < 3 || !Guid.TryParse(args[1], out var hookActivityId))
    {
      Console.WriteLine("Uso: inspect-activity-hooks <activityId> <arquivo-json>");
      return 1;
    }
    await ActivityHookDiagnostics.WriteAsync(database, hookActivityId, args[2]);
    break;
  case "inspect-execution":
    if (args.Length < 3 || !Guid.TryParse(args[1], out var diagnosticExecutionId))
    {
      Console.WriteLine("Uso: inspect-execution <executionId> <arquivo-json>");
      return 1;
    }
    var diagnosticId = new MongoDB.Bson.BsonBinaryData(diagnosticExecutionId, MongoDB.Bson.GuidRepresentation.CSharpLegacy);
    var diagnosticExecution = await database.GetCollection<MongoDB.Bson.BsonDocument>("executions")
      .Find(new MongoDB.Bson.BsonDocument("_id", diagnosticId))
      .Project<MongoDB.Bson.BsonDocument>(new MongoDB.Bson.BsonDocument
      {
        { "activity", 1 }, { "activityId", 1 }, { "workflowId", 1 }, { "projectId", 1 }, { "ownerUserId", 1 },
        { "statusName", 1 }, { "driver", 1 }, { "failureReason", 1 }, { "steps", 1 },
        { "stepRuns", 1 }, { "plannedSteps", 1 }, { "startedAt", 1 }, { "endedAt", 1 },
        { "currentStepOrder", 1 }, { "claimedBy", 1 }, { "queuedAt", 1 }, { "targetMachineName", 1 }, { "targetProcessUser", 1 }
      }).FirstOrDefaultAsync();
    if (diagnosticExecution is null)
    {
      Console.WriteLine("Execucao nao encontrada.");
      return 1;
    }
    var diagnosticDocument = new MongoDB.Bson.BsonDocument("execution", diagnosticExecution);
    if (diagnosticExecution.GetValue("ownerUserId", BsonNull.Value) is BsonString diagnosticOwner
        && Guid.TryParse(diagnosticOwner.AsString, out var diagnosticOwnerId))
    {
      var diagnosticUser = await database.GetCollection<BsonDocument>("users")
        .Find(new BsonDocument("_id", new BsonBinaryData(diagnosticOwnerId, GuidRepresentation.CSharpLegacy)))
        .Project<BsonDocument>(new BsonDocument
        {
          { "projects.projectId", 1 }, { "projects.llmProviders.llmProviderId", 1 },
          { "projects.llmProviders.resolvedPath", 1 }
        }).FirstOrDefaultAsync();
      diagnosticDocument["ownerCliPaths"] = diagnosticUser ?? new BsonDocument();
    }
    if (diagnosticExecution.TryGetValue("workflowId", out var diagnosticWorkflowId))
    {
      var diagnosticWorkflow = await database.GetCollection<MongoDB.Bson.BsonDocument>("workflows")
        .Find(new MongoDB.Bson.BsonDocument("_id", diagnosticWorkflowId))
        .Project<MongoDB.Bson.BsonDocument>(new MongoDB.Bson.BsonDocument { { "name", 1 }, { "steps", 1 } })
        .FirstOrDefaultAsync();
      diagnosticDocument["workflow"] = diagnosticWorkflow ?? new MongoDB.Bson.BsonDocument();
    }
    var diagnosticJson = diagnosticDocument.ToJson(new MongoDB.Bson.IO.JsonWriterSettings
    {
      Indent = true, OutputMode = MongoDB.Bson.IO.JsonOutputMode.RelaxedExtendedJson
    });
    await File.WriteAllTextAsync(args[2], diagnosticJson, new System.Text.UTF8Encoding(false));
    Console.WriteLine($"Diagnostico somente leitura salvo. Status: {diagnosticExecution.GetValue("statusName", MongoDB.Bson.BsonNull.Value)}.");
    break;

  case "up":
    await runner.RunAsync(migrations, args.Length > 1 ? args[1] : null);
    break;

  case "down":
    var version = args.Length > 1 ? args[1] : null;
    if (version == null)
    {
      Console.WriteLine("[ERRO] Informe a versÃ£o para rollback: dotnet run -- down 1.3.0");
      return 1;
    }
    var target = migrations.FirstOrDefault(m => m.Version == version);
    if (target == null)
    {
      Console.WriteLine($"[ERRO] MigraÃ§Ã£o versÃ£o '{version}' nÃ£o encontrada.");
      return 1;
    }
    await runner.RollbackAsync(target);
    break;

  case "status":
    var applied = await runner.GetAppliedVersionsAsync();
    Console.WriteLine("MigraÃ§Ãµes aplicadas:");
    foreach (var v in applied.OrderBy(x => System.Version.Parse(x)))
      Console.WriteLine($"  [OK] {v}");
    var pending = migrations
      .Where(m => !applied.Contains(m.Version))
      .OrderBy(m => System.Version.Parse(m.Version));
    Console.WriteLine("MigraÃ§Ãµes pendentes:");
    foreach (var m in pending)
      Console.WriteLine($"  [--] {m.Version} - {m.Name}");
    break;

  case "mark-applied":
    var markVersion = args.Length > 1 ? args[1] : null;
    if (markVersion == null)
    {
      Console.WriteLine("[ERRO] Informe a versÃ£o: dotnet run -- mark-applied 1.23.0");
      return 1;
    }
    var markTarget = migrations.FirstOrDefault(m => m.Version == markVersion);
    if (markTarget == null)
    {
      Console.WriteLine($"[ERRO] MigraÃ§Ã£o versÃ£o '{markVersion}' nÃ£o encontrada.");
      return 1;
    }
    await runner.MarkAppliedAsync(markTarget);
    break;

  default:
    Console.WriteLine("Comandos: up | down <version> | mark-applied <version> | status | inspect-execution <id> <arquivo-json> | inspect-activity-hooks <id> <arquivo-json>");
    return 1;
}

Console.WriteLine();
Console.WriteLine("[FIM] ExecuÃ§Ã£o concluÃ­da.");
return 0;

internal partial class Program { }
