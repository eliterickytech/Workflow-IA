using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Application.Interfaces.Events;
using PeopleBudget.Orchestrator.Application.Models.Events;
using PeopleBudget.Orchestrator.Application.Interfaces.Approval;
using PeopleBudget.Orchestrator.Application.Models.Approval;
using PeopleBudget.Orchestrator.Application.Interfaces.Audit;
using PeopleBudget.Orchestrator.Application.Interfaces.Realtime;
using PeopleBudget.Orchestrator.Infrastructure.Approval;
using PeopleBudget.Orchestrator.Infrastructure.Realtime;
using PeopleBudget.Orchestrator.Application.Interfaces.Auth;
using PeopleBudget.Orchestrator.Application.Models.Auth;
using PeopleBudget.Orchestrator.Application.Interfaces.Data;
using PeopleBudget.Orchestrator.Application.Models.Data;
using PeopleBudget.Orchestrator.Application.Interfaces.Execution;
using PeopleBudget.Orchestrator.Application.Models.Execution;
using PeopleBudget.Orchestrator.Application.Interfaces.Integrations;
using PeopleBudget.Orchestrator.Application.Models.Integrations;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;
using PeopleBudget.Orchestrator.Application.Interfaces.Mcp;
using PeopleBudget.Orchestrator.Application.Models.Mcp;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Infrastructure.Automation;
using PeopleBudget.Orchestrator.Infrastructure.Auth;
using PeopleBudget.Orchestrator.Infrastructure.CatalogSync;
using PeopleBudget.Orchestrator.Infrastructure.LLM;
using PeopleBudget.Orchestrator.Infrastructure.Persistence;
using PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;
using PeopleBudget.Orchestrator.Infrastructure.Tools;
using PeopleBudget.Orchestrator.Infrastructure.Webhooks;
using PeopleBudget.Orchestrator.Infrastructure.Workspace;

using PeopleBudget.Orchestrator.Infrastructure.Events;
using PeopleBudget.Orchestrator.Infrastructure.AskAi;
using PeopleBudget.Orchestrator.Infrastructure.SpecAssistant;
using PeopleBudget.Orchestrator.Application.Configuration;
using PeopleBudget.Orchestrator.Infrastructure.Configuration;
using PeopleBudget.Orchestrator.RAG.Configuration;
using PeopleBudget.Orchestrator.Infrastructure.Mcp.Client;
using PeopleBudget.Orchestrator.Infrastructure.Mcp.Native;

namespace PeopleBudget.Orchestrator.Infrastructure;

public static class DependencyInjection
{
  /// <summary>
  /// Configuracao de Mongo, ou uma falha que diz o que falta.
  ///
  /// <para>Antes era <c>Get&lt;MongoSettings&gt;()!</c>: o <c>!</c> silenciava o nulo e a
  /// ausencia da secao virava <c>NullReferenceException</c> dentro do resolvedor de
  /// dependencias, com pilha de 20 quadros de <c>CallSiteVisitor</c> e nenhuma mencao a
  /// configuracao. Foi assim que a RAG.Api nasceu sem subir: falta a secao <c>MongoDb</c>, e o
  /// erro nao dizia isso.</para>
  ///
  /// <para>Host novo que consome o Infrastructure precisa da secao — o custo de descobrir isso
  /// nao pode ser ler o stack trace do container de DI.</para>
  /// </summary>
  /// <param name="configuration">Configuracao do host.</param>
  /// <returns>As configuracoes de Mongo preenchidas.</returns>
  private static MongoSettings RequireMongoSettings(IConfiguration configuration)
  {
    var settings = configuration.GetSection(MongoSettings.SectionName).Get<MongoSettings>();

    if (settings is null || string.IsNullOrWhiteSpace(settings.ConnectionString))
      throw new InvalidOperationException(
        $"Secao '{MongoSettings.SectionName}' ausente ou sem ConnectionString. Todo host que " +
        "chama AddInfrastructure precisa dela: informe no appsettings do host, em user-secrets " +
        "ou na variavel de ambiente correspondente.");

    if (string.IsNullOrWhiteSpace(settings.DatabaseName))
      throw new InvalidOperationException(
        $"'{MongoSettings.SectionName}:DatabaseName' nao esta configurado.");

    return settings;
  }

  public static IServiceCollection AddInfrastructure(
    this IServiceCollection services,
    IConfiguration configuration)
  {
    MongoClassMapRegistration.Register();

    EnsureDistributedCache(services);

    EnsureMemoryCache(services);

    services.Configure<MongoSettings>(configuration.GetSection(MongoSettings.SectionName));
    services.Configure<AiSettings>(configuration.GetSection(AiSettings.SectionName));
    services.Configure<PeopleBudget.Orchestrator.Infrastructure.Configuration.ApprovalLaunchOptions>(
      configuration.GetSection(PeopleBudget.Orchestrator.Infrastructure.Configuration.ApprovalLaunchOptions.SectionName));
    services.Configure<ExecutionAutomationSettings>(configuration.GetSection(ExecutionAutomationSettings.SectionName));
    services.Configure<Application.Configuration.ExecutionBudgetOptions>(
      configuration.GetSection(Application.Configuration.ExecutionBudgetOptions.SectionName));
    services.Configure<RagMemorySettings>(configuration.GetSection(RagMemorySettings.SectionName));
    services.Configure<RagChunkingSettings>(configuration.GetSection(RagChunkingSettings.SectionName));
    services.Configure<RagRankingSettings>(configuration.GetSection(RagRankingSettings.SectionName));
    services.Configure<RagIndexingSettings>(configuration.GetSection(RagIndexingSettings.SectionName));
    services.Configure<WebhookDeliverySettings>(configuration.GetSection(WebhookDeliverySettings.SectionName));
    services.Configure<PasswordPolicyOptions>(configuration.GetSection("PasswordPolicy"));
    services.Configure<LockoutOptions>(configuration.GetSection("Lockout"));
    services.Configure<Configuration.EmailOptions>(configuration.GetSection(Configuration.EmailOptions.SectionName));
    services.Configure<CatalogSyncSettings>(configuration.GetSection(CatalogSyncSettings.SectionName));

    services.AddSingleton<ICanonicalContentHasher, CanonicalContentHasher>();
    services.AddSingleton<IRepoRootResolver, RepoRootResolver>();
    services.AddScoped<ICatalogSyncStore, MongoCatalogSyncStore>();
    services.AddScoped<ICatalogFamilyRepository, MongoCatalogFamilyRepository>();
    services.AddScoped<ICatalogFileRepository, MongoCatalogFileRepository>();
    services.AddScoped<CatalogReadInspection>();
    services.AddScoped<ICatalogSyncFamily, SkillsCatalogSyncFamily>();
    services.AddScoped<ICatalogSyncFamily, LessonsLearnedCatalogSyncFamily>();
    services.AddScoped<ICatalogSyncFamily, SubProjectInstructionsCatalogSyncFamily>();
    services.AddScoped<ICatalogSyncFamily, SubProjectDiagramsCatalogSyncFamily>();
    services.AddScoped<ICatalogSyncFamily, TemplatesCatalogSyncFamily>();
    services.AddScoped<ICatalogSyncFamily, CatalogFilesSyncFamily>();
    services.AddScoped<ICatalogSyncFamily, ActivityOutputsSyncFamily>();
    services.AddScoped<ICatalogSyncFamily, AgentsActivityCatalogSyncFamily>();
    services.AddScoped<ICatalogSyncFamily, InstructionsActivityCatalogSyncFamily>();
    services.AddScoped<ICatalogSyncFamily, GuardrailsActivityCatalogSyncFamily>();
    services.AddScoped<ICatalogSyncFamily, BootstrapDocumentSyncFamily>();
    services.AddScoped<IBootstrapDocumentRepository, MongoBootstrapDocumentRepository>();
    services.AddSingleton<Application.Interfaces.Bootstrap.IBootstrapDocumentRenderer,
                          Application.Services.Bootstrap.BootstrapDocumentRenderer>();
    services.AddScoped<Application.Interfaces.Bootstrap.IBootstrapLocalFile, Bootstrap.BootstrapLocalFile>();
    services.AddScoped<Application.Interfaces.Bootstrap.IBootstrapDocumentService,
                       Application.Services.Bootstrap.BootstrapDocumentService>();
    services.AddScoped<Application.Interfaces.CatalogSync.IActivityWorkspaceCleaner, CatalogSync.ActivityWorkspaceCleaner>();
    services.AddScoped<Application.Interfaces.Materialization.IHarnessTokenFile, CatalogSync.HarnessTokenFile>();
    services.Configure<Application.Configuration.MaterializationOptions>(
      configuration.GetSection(Application.Configuration.MaterializationOptions.SectionName));
    services.AddSingleton<ChannelRagIndexingQueue>();
    services.AddSingleton<Application.Interfaces.Rag.IRagIndexingQueue>(
      sp => sp.GetRequiredService<ChannelRagIndexingQueue>());
    services.AddHostedService<RagIndexingHostedService>();

    services.AddSingleton<RAG.Jobs.IRagJobQueue, RAG.Jobs.RagJobQueue>();
    services.AddHostedService<RAG.Jobs.RagJobRunner>();
    services.AddScoped<IMemoryIndexWriter, MemoryIndexWriter>();
    services.AddScoped<Application.Interfaces.CatalogSync.ICatalogSyncService, CatalogSyncService>();

    services.AddScoped<IUserSyncControlRepository, MongoUserSyncControlRepository>();
    services.AddScoped<EnvironmentSync.ISyncProcessRunner, EnvironmentSync.ReadInputsRunner>();
    services.AddScoped<EnvironmentSync.ISyncProcessRunner, EnvironmentSync.SkillsCatalogRunner>();
    services.AddScoped<EnvironmentSync.ISyncProcessRunner, EnvironmentSync.LessonsLearnedSyncRunner>();
    services.AddScoped<EnvironmentSync.ISyncProcessRunner, EnvironmentSync.HarnessCredentialRunner>();
    services.AddScoped<EnvironmentSync.ISyncProcessRunner, EnvironmentSync.UserHarnessProfileRunner>();
    services.AddScoped<EnvironmentSync.ISyncProcessRunner>(sp => new EnvironmentSync.CatalogFamilyDelegatingRunner(
      sp.GetRequiredService<IEnumerable<ICatalogSyncFamily>>(),
      sp.GetRequiredService<ICanonicalContentHasher>(),
      EnvironmentSync.EnvironmentSyncCatalog.SubProjectInstructions, "subproject-instructions"));
    services.AddScoped<EnvironmentSync.ISyncProcessRunner>(sp => new EnvironmentSync.CatalogFamilyDelegatingRunner(
      sp.GetRequiredService<IEnumerable<ICatalogSyncFamily>>(),
      sp.GetRequiredService<ICanonicalContentHasher>(),
      EnvironmentSync.EnvironmentSyncCatalog.SubProjectDiagrams, "subproject-diagrams"));
    services.AddScoped<EnvironmentSync.ISyncProcessRunner>(sp => new EnvironmentSync.CatalogFamilyDelegatingRunner(
      sp.GetRequiredService<IEnumerable<ICatalogSyncFamily>>(),
      sp.GetRequiredService<ICanonicalContentHasher>(),
      EnvironmentSync.EnvironmentSyncCatalog.Templates, "templates"));
    services.AddScoped<EnvironmentSync.ISyncProcessRunner>(sp => new EnvironmentSync.CatalogFamilyDelegatingRunner(
      sp.GetRequiredService<IEnumerable<ICatalogSyncFamily>>(),
      sp.GetRequiredService<ICanonicalContentHasher>(),
      EnvironmentSync.EnvironmentSyncCatalog.CatalogFiles, "catalog-files"));
    services.AddScoped<EnvironmentSync.ISyncProcessRunner, EnvironmentSync.BootstrapMaterializeRunner>();
    services.AddScoped<EnvironmentSync.ISyncProcessRunner, EnvironmentSync.RecordRunner>();
    services.AddScoped<Application.Interfaces.EnvironmentSync.IEnvironmentSyncService, EnvironmentSync.EnvironmentSyncService>();

    services.AddSingleton<IMongoClient>(sp =>
      new MongoClient(RequireMongoSettings(configuration).ConnectionString));

    services.AddScoped<IMongoDatabase>(sp =>
      sp.GetRequiredService<IMongoClient>()
        .GetDatabase(RequireMongoSettings(configuration).DatabaseName));

    services.AddHostedService<MongoWarmupHostedService>();

    services.AddScoped<IAgentRepository, MongoAgentRepository>();
    services.AddScoped<ISkillRepository, MongoSkillRepository>();
    services.AddScoped<IMemoryRepository, MongoMemoryRepository>();
    services.AddScoped<IWorkflowRepository, MongoWorkflowRepository>();
    services.AddScoped<IApprovalStore, MongoApprovalStore>();
    services.AddScoped<IRealtimeNotifier, NullRealtimeNotifier>();
    services.AddScoped<MongoWorkflowExecutionRepository>();
    services.AddScoped<IDomainEventDispatcher, MediatorDomainEventDispatcher>();

    services.AddScoped<IWorkflowExecutionRepository>(BuildExecutionRepository);
    services.AddScoped<IWebhookDeliveryHistoryRepository, MongoWebhookDeliveryHistoryRepository>();
    services.AddScoped<IProjectRepository, MongoProjectRepository>();
    services.AddScoped<IAccessRequestRepository, MongoAccessRequestRepository>();
    services.AddScoped<IActivityRepository, MongoActivityRepository>();
    services.AddScoped<INotificationRepository, MongoNotificationRepository>();
    services.AddScoped<INotificationNotifier, NullNotificationNotifier>();
    services.AddScoped<Application.Interfaces.Notifications.INotificationService,
                       Application.Services.NotificationService>();
    services.AddScoped<Application.Interfaces.Notifications.ISystemHealthNotifier,
                       Application.Services.SystemHealthNotifier>();
    services.AddHostedService<Health.SystemHealthNotifierHostedService>();
    services.AddScoped<ISubProjectRepository, MongoSubProjectRepository>();
    services.AddScoped<ITechnologyRepository, MongoTechnologyRepository>();
    services.AddScoped<ISolutionPatternRepository, MongoSolutionPatternRepository>();
    services.AddScoped<IPlaybookRepository, MongoPlaybookRepository>();
    services.AddScoped<IRoleRepository, MongoRoleRepository>();
    services.AddScoped<IDomainRepository, MongoDomainRepository>();
    services.AddScoped<IUserRepository, MongoUserRepository>();
    services.AddScoped<IExecutionGateRepository, MongoExecutionGateRepository>();
    services.AddScoped<IExecutionChecklistRepository, MongoExecutionChecklistRepository>();
    services.AddScoped<IExecutionProgressStore, MongoExecutionProgressStore>();
    services.AddScoped<PeopleBudget.Orchestrator.Application.Interfaces.Catalogs.ICatalogReader,
                       Catalogs.MongoCatalogReader>();
    services.AddScoped<PeopleBudget.Orchestrator.Application.Interfaces.Cli.IUserCliPathService,
                       Application.Services.UserCliPathService>();
    services.AddScoped<PeopleBudget.Orchestrator.Application.Interfaces.Cli.IUserLlmGrants,
                       Application.Services.UserLlmGrants>();
    services.AddScoped<PeopleBudget.Orchestrator.Application.Interfaces.Agents.IAgentResolver,
                       Agents.MongoAgentResolver>();
    services.AddSingleton<Cli.CliApprovalLaunch>();
    services.AddScoped<IWorkspaceToolRunner, Execution.WorkspaceToolRunner>();
    services.AddScoped<IWorkspaceToolGuard, Execution.WorkspaceToolGuard>();
    services.AddSingleton<Cli.CliScriptSessionLaunch>();
    services.AddSingleton<Cli.CliMcpGatewayLaunch>();
    services.AddSingleton<PeopleBudget.Orchestrator.Application.Interfaces.Cli.ICliDurableSessionStore, ScopedCliDurableSessionStore>();
    services.AddSingleton<Cli.KiroSessionJournal>();
    services.AddSingleton<PeopleBudget.Orchestrator.Application.Interfaces.Cli.ICliSessionManager,
                          Cli.CliSessionManager>();
    services.AddSingleton<PeopleBudget.Orchestrator.Application.Interfaces.Cli.ICliConversationStore,
                          Cli.CliConversationStore>();
    services.AddScoped<PeopleBudget.Orchestrator.Application.Interfaces.Cli.ICliReadinessProbe,
                       Cli.CliReadinessProbe>();
    services.AddSingleton<PeopleBudget.Orchestrator.Application.Interfaces.Cli.ICliModelProbe,
                          Cli.CliModelProbe>();
    services.AddSingleton<PeopleBudget.Orchestrator.Application.Interfaces.Preflight.IUserToolPaths,
                          Cli.UserToolPaths>();
    services.AddScoped<PeopleBudget.Orchestrator.Application.Interfaces.Preflight.IShellCommandRunner,
                       Cli.ShellCommandRunner>();
    services.AddScoped<PeopleBudget.Orchestrator.Application.Interfaces.Cli.ICliPathDiscoveryService,
                       Cli.CliPathDiscoveryService>();
    services.AddScoped<PeopleBudget.Orchestrator.Application.Interfaces.Preflight.ICliSmokeTester,
                       Cli.CliSmokeTester>();
    services.AddScoped<PeopleBudget.Orchestrator.Application.Interfaces.Preflight.IInstallerService,
                       Cli.InstallerService>();
    services.AddScoped<ISquadRepository, MongoSquadRepository>();
    services.AddScoped<IProjectSettingsRepository, MongoProjectSettingsRepository>();
    services.AddScoped<IUserProjectWorkspaceRepository, MongoUserProjectWorkspaceRepository>();
    services.AddScoped<IHookEventRepository, MongoHookEventRepository>();
    services.AddScoped<ICliSessionLogRepository, MongoCliSessionLogRepository>();
    services.AddScoped<IMcpServerRepository, MongoMcpServerRepository>();
    services.AddScoped<IKnowledgeQaMessageRepository, MongoKnowledgeQaMessageRepository>();
    services.AddScoped<IAiProviderRepository, MongoAiProviderRepository>();
    services.AddScoped<IPrerequisiteRepository, MongoPrerequisiteRepository>();
    services.AddScoped<IPromptTemplateRepository, MongoPromptTemplateRepository>();
    services.AddScoped<IPromptFormRepository, MongoPromptFormRepository>();
    services.AddScoped<ISharedInstructionRepository, MongoSharedInstructionRepository>();
    services.AddScoped<IToolRepository, MongoToolRepository>();
    services.AddScoped<IPasswordHasher, BCryptPasswordHasher>();
    services.AddScoped<Application.Interfaces.Security.ISecretProtector,
                       Security.DataProtectionSecretProtector>();
    services.AddSingleton<IPasswordPolicy, ConfigurablePasswordPolicy>();
    services.AddScoped<IAuditLogRepository, MongoAuditLogRepository>();
    services.AddScoped<Application.Interfaces.Audit.IAuditRequestContext, Audit.AuditRequestContext>();
    services.AddScoped<IAuditLogService, Audit.AuditLogService>();
    services.AddScoped<Application.Interfaces.Audit.IAuditContextResolver, Audit.AuditContextResolver>();
    services.AddScoped<IAccountLockoutService, AccountLockoutService>();
    services.AddScoped<IGoogleTokenValidator, GoogleTokenValidator>();
    services.AddSingleton<PeopleBudget.Orchestrator.Application.Interfaces.Cli.ICliSessionUserResolver,
                          Cli.CliSessionUserResolver>();
    services.AddKeyedScoped<Application.Interfaces.Email.IEmailSender, Email.SmtpEmailSender>(
      Email.EmailProviders.Smtp);
    services.AddScoped<Application.Interfaces.Email.IEmailSender>(sp =>
    {
      var key = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<Configuration.EmailOptions>>()
        .Value.ResolveProviderKey();
      var sender = sp.GetKeyedService<Application.Interfaces.Email.IEmailSender>(key);
      if (sender is not null)
        return sender;
      sp.GetRequiredService<ILoggerFactory>()
        .CreateLogger("PeopleBudget.Orchestrator.Infrastructure.Email.ProviderResolver")
        .LogWarning("Provider de e-mail '{Provider}' desconhecido; usando SMTP.", key);
      return sp.GetRequiredKeyedService<Application.Interfaces.Email.IEmailSender>(Email.EmailProviders.Smtp);
    });
    services.AddSingleton<Email.ChannelEmailQueue>();
    services.AddSingleton<Application.Interfaces.Email.IEmailQueue>(
      sp => sp.GetRequiredService<Email.ChannelEmailQueue>());
    services.AddHostedService<Email.EmailDispatcherHostedService>();
    services.AddScoped<Application.Interfaces.Email.IAccountEmailService, Email.AccountEmailService>();

    services.AddScoped<IOpenAIConnectionContextAccessor, OpenAIConnectionContextAccessor>();
    services.AddScoped<IRagUserContext>(sp => sp.GetRequiredService<IOpenAIConnectionContextAccessor>());
    services.AddScoped<IRagProjectScopeResolver, Application.Services.RagProjectScopeResolver>();
    services.AddScoped<IOpenAIConnectionResolver, OpenAIConnectionResolver>();
    services.AddScoped<IOpenAIClientFactory, OpenAIClientFactory>();
    services.AddScoped<OpenAIEmbeddingGenerator>();
    services.AddScoped<IRagEmbeddingGenerator>(sp => sp.GetRequiredService<OpenAIEmbeddingGenerator>());
    services.AddScoped<IRagChatClientFactory, RagChatClientFactory>();
    services.AddScoped<FileSystemSearchService>();
    services.AddScoped<IRagVectorSearch, MongoVectorSearch>();
    services.AddScoped<IDocumentIndexer, MongoVectorSearch>();
    services.AddScoped<IRagRetrievalComparer, RagRetrievalComparer>();
    services.AddScoped<ILlmKeyResolver, LlmKeyResolver>();
    services.AddScoped<IGitBranchWorkspaceMaterializer, GitBranchWorkspaceMaterializer>();
    services.AddScoped<IRepositoryBuildRunner, DotnetBuildRunner>();
    services.AddScoped<Domain.Interfaces.Services.IRepositoryDeliveryWorkspaceResolver, RepositoryDeliveryWorkspaceResolver>();
    services.AddScoped<IRepositoryContextProvider, RepositoryContextProvider>();
    services.AddScoped<IRepositoryImplementationRunner, ApplyPatchImplementationRunner>();
    services.AddScoped<IRepositoryTestRunner, DotnetTestRunner>();
    services.AddScoped<IOrchestratorDatabaseReadService, OrchestratorDatabaseReadService>();
    services.AddScoped<IProductDatabaseReadService>(sp => new ProductDatabaseReadService(sp.GetRequiredService<IMongoClient>()));
    services.AddSingleton<ProductMongoClients>();
    services.AddScoped<ProductDatabaseEnvironments>();
    services.AddScoped<IProductDatabaseEnvironments>(sp => sp.GetRequiredService<ProductDatabaseEnvironments>());
    services.AddScoped<Application.Interfaces.DbScripts.IDbScriptStore, DbScripts.MongoDbScriptStore>();
    services.AddScoped<Application.Interfaces.DbScripts.IDbScriptService, DbScripts.DbScriptService>();
    services.AddScoped<Application.Interfaces.DbScripts.IDbScriptExecutor, DbScripts.DbScriptExecutor>();
    services.AddScoped<Application.Interfaces.DbScripts.IDatadogRumClient, DbScripts.DatadogRumClient>();
    services.AddScoped<DbScripts.IDbScriptDatabaseOpener, DbScripts.ProductDbScriptDatabaseOpener>();
    services.AddSingleton<Application.Interfaces.DbScripts.IDbScriptRunQueue, DbScripts.DbScriptRunQueue>();
    services.TryAddScoped<Application.Interfaces.DbScripts.IDbScriptRunNotifier, DbScripts.NullDbScriptRunNotifier>();
    services.AddHostedService<DbScripts.DbScriptRunnerHostedService>();
    services.AddScoped<Application.Interfaces.MongoReview.IMongoReviewStore, MongoReview.MongoReviewStore>();
    services.AddScoped<Application.Interfaces.MongoReview.IMongoReviewRevision, MongoReview.MongoReviewRevision>();
    services.AddScoped<Application.Interfaces.MongoReview.IMongoReviewService, MongoReview.MongoReviewService>();
    services.AddScoped<Application.Interfaces.MongoReview.IMongoSpecialistJobs, MongoReview.MongoSpecialistJobs>();
    services.AddScoped<Application.Interfaces.Rag.IScriptValidationService,
                       AskAi.ScriptValidationService>();
    services.AddScoped<Application.Interfaces.Rag.IDatabaseQuestionAnswerer,
                       AskAi.CliDatabaseQuestionAnswerer>();
    services.AddScoped<RagRetriever>();
    services.AddScoped<IRagRetriever>(sp => new CachedRagRetriever(
      sp.GetRequiredService<RagRetriever>(),
      sp.GetRequiredService<IMemoryCache>(),
      sp.GetRequiredService<ILogger<CachedRagRetriever>>(),
      sp.GetRequiredService<IRagProjectScopeResolver>()));
    services.AddScoped<IRagTextSearch, MongoTextSearch>();
    services.AddScoped<IRagSourceProvider, MongoSourceProvider>();
    services.AddScoped<IPromptCompletion, ChannelAwarePromptCompletion>();
    services.AddScoped<IRagAnswerGenerator, CliAnswerGenerator>();
    services.AddScoped<ISpecRefiner, CliSpecRefiner>();
    services.AddScoped<Integrations.JiraUserClientFactory>();
    services.AddScoped<IJiraIssueReader, Integrations.JiraIssueReader>();
    services.AddScoped<IJiraIssueWriter, Integrations.JiraIssueWriter>();
    services.AddScoped<IJiraSprintReader, Integrations.JiraSprintReader>();
    services.AddScoped<ISprintPanelSettingsProvider, Integrations.MongoSprintPanelSettingsProvider>();
    services.TryAddSingleton(TimeProvider.System);
    services.AddScoped<ISpecRefinementRepository, MongoSpecRefinementRepository>();
    services.AddScoped<ISpecPublisher, Application.Services.SpecPublisher>();
    services.AddScoped<IRagIndexReader, MongoIndexReader>();
    services.AddScoped<IRagQueryLogger, MongoRagQueryLogger>();
    services.AddScoped<IRagDiagnostics, RagDiagnostics>();
    services.AddScoped<IRagMemoryDistiller, MemoryDistiller>();
    services.AddScoped<IRagDocumentIndexer, FolderDocumentIndexer>();
    services.AddHostedService<KnowledgeIndexingHostedService>();
    services.AddScoped<IRagEvalQuestionRepository, MongoRagEvalQuestionRepository>();
    services.AddScoped<IRagEvalRunRepository, MongoRagEvalRunRepository>();
    services.AddScoped<IRagEvaluator, RagEvaluator>();
    services.AddScoped<IRagEvalCompareRunRepository, MongoRagEvalCompareRunRepository>();
    services.AddScoped<IRagRetrievalComparisonEvaluator, RagRetrievalComparisonEvaluator>();
    services.AddScoped<IRagMemoryBackfill, MemoryBackfillService>();
    services.AddScoped<IRagMemoryCurator, MongoMemoryCurator>();
    services.AddScoped<IExecutionMemoryReader, MongoExecutionMemoryReader>();
    services.AddScoped<IRagReranker, LlmReranker>();
    services.AddScoped<IRagQueryClassifier, LlmQueryClassifier>();
    services.AddScoped<IMCPClient, MCPClient>();
    services.AddScoped<Application.Interfaces.Capabilities.IUserCapabilityProfileResolver,
                       Capabilities.UserCapabilityProfileResolver>();
    services.AddScoped<Application.Interfaces.Capabilities.IProjectCapabilityProfileResolver,
                       Capabilities.ProjectCapabilityProfileResolver>();
    services.AddScoped<Application.Interfaces.Mcp.IMcpCredentialResolver, Mcp.Client.McpCredentialResolver>();
    services.AddScoped<Application.Interfaces.Integrations.IIntegrationCredentialProvider,
                       Integrations.IntegrationCredentialProvider>();
    services.AddScoped<Application.Interfaces.Auth.ISessionTokenIssuer, Auth.JwtSessionTokenIssuer>();
    services.AddScoped<Application.Interfaces.Mcp.IMcpGatewayService, Application.Services.Mcp.McpGatewayService>();
    services.AddScoped<IWorkspaceResolver, WorkspaceResolver>();
    services.AddScoped<Application.Interfaces.Execution.IAgentWorkspaceEnvelope,
                       Workspace.AgentWorkspaceEnvelope>();
    services.AddSingleton<Application.Interfaces.Cli.ICliExecutableResolver, Cli.CliExecutableResolver>();
    services.AddScoped<IActivityContextResolver, Integrations.ActivityContextResolver>();
    services.AddScoped<Application.Interfaces.Execution.IStepWorkspaceResolver,
      Workspace.StepWorkspaceResolver>();
      services.AddScoped<Application.Interfaces.Execution.IExecutionChecklistPlanWriter,
        Workspace.ExecutionChecklistPlanWriter>();
    services.AddScoped<Application.Services.SddRefinementContext>();
    services.AddScoped<Application.Interfaces.Execution.IRefinementReadinessProbe,
      Execution.RefinementReadinessProbe>();
    services.AddHttpClient<IJiraIssueService, JiraIssueService>()
      .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { UseCookies = false });
    services.AddScoped<Application.Interfaces.Integrations.ICallerJiraTrackerCredentials,
                       Integrations.CurrentUserJiraTrackerCredentials>();
    services.AddHttpClient<Application.Interfaces.Integrations.IConnectionTester,
                           Integrations.HttpConnectionTester>();
    services.AddHttpClient<Application.Interfaces.Integrations.IPullRequestLookup,
                           Integrations.AzureDevOpsPullRequestLookup>();
    services.AddHttpClient("native-connectors", client => client.Timeout = TimeSpan.FromSeconds(60))
      .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
    services.AddScoped<Mcp.Native.Connectors.NativeConnectorServices>();
    services.AddScoped<Mcp.Native.Connectors.NativeFileAccess>();
    services.AddSingleton<Mcp.Native.Connectors.NativeDiagramStore>();
    services.AddSingleton<Mcp.Native.Connectors.NativeBrowserStore>();
    services.AddScoped<Mcp.Native.INativeMcpToolSet, Mcp.Native.Connectors.BrowserNativeTools>();
    services.AddScoped<Mcp.Native.INativeMcpToolSet, Mcp.Native.Connectors.AzureDevOpsNativeTools>();
    services.AddScoped<Mcp.Native.INativeMcpToolSet, Mcp.Native.Connectors.DatadogNativeTools>();
    services.AddScoped<Mcp.Native.INativeMcpToolSet, Mcp.Native.Connectors.DiagramNativeTools>();
    services.AddScoped<Mcp.Native.INativeMcpToolSet, Mcp.Native.Connectors.MarkdownNativeTools>();
    foreach (var connectorKey in Mcp.Native.Connectors.ServiceApiNativeTools.Names.Keys)
    {
      var key = connectorKey;
      services.AddScoped<Mcp.Native.INativeMcpToolSet>(provider => new Mcp.Native.Connectors.ServiceApiNativeTools(
        key, provider.GetRequiredService<Mcp.Native.Connectors.NativeConnectorServices>()));
    }
    services.AddScoped<Mcp.Native.IJiraAttachmentStore, Mcp.Native.JiraAttachmentStore>();
    services.AddScoped<Mcp.Native.JiraTools>();
    services.AddScoped<Mcp.Native.INativeMcpToolSet, Mcp.Native.JiraMcpToolSet>();
    services.AddScoped<Mcp.Native.INativeMcpToolSet, Mcp.Native.DatabaseReadMcpToolSet>();
    services.AddScoped<Mcp.Native.INativeMcpToolSet, Mcp.Native.WorkflowTrackingMcpToolSet>();
    services.AddScoped<Mcp.Native.NativeMcpInvocationContext>();
    services.AddScoped<Mcp.Native.INativeMcpToolSet, Mcp.Native.ProductDatabaseReadMcpToolSet>();
    services.AddScoped<Mcp.Native.INativeMcpToolSet, Mcp.Native.DevOpsMcpToolSet>();
    services.AddScoped<Mcp.Native.INativeMcpToolSet, Mcp.Native.MongoReviewMcpToolSet>();
    services.AddScoped<Mcp.Native.INativeMcpToolSet, Mcp.Native.ChecklistMcpToolSet>();
    services.AddScoped<Mcp.Native.INativeMcpToolSet, Mcp.Native.DbScriptMcpToolSet>();
    services.AddScoped<Application.Interfaces.Mcp.INativeMcpToolHost, Mcp.Native.NativeOrchestratorMcpToolHost>();
    services.AddScoped<IMcpTransportClient, InProcessMcpTransportClient>();
    services.AddScoped<MCPClientFactory>();
    services.AddScoped<Application.Interfaces.Mcp.IMcpToolDiscovery, Mcp.Catalog.McpToolDiscovery>();
    services.AddHttpClient<WebhookNotifier>();
    services.AddScoped<IWebhookNotifier>(sp => sp.GetRequiredService<WebhookNotifier>());

    return services;
  }
  /// <summary>
  /// Monta a cadeia de decorators do repositorio de execucao, de dentro para fora:
  /// Mongo (persiste) -> Realtime (empurra o resumo para o SignalR) -> DomainEvent (publica os
  /// eventos do aggregate).
  ///
  /// <para>O despacho de eventos fica por ULTIMO de proposito: assim o assinante so reage
  /// depois de a tela ja ter recebido o novo estado. Invertido, uma notificacao poderia chegar
  /// ao usuario antes de a execucao aparecer atualizada na tela.</para>
  /// </summary>
  /// <param name="sp">Provedor de servicos do escopo.</param>
  /// <returns>O repositorio decorado.</returns>
  private static IWorkflowExecutionRepository BuildExecutionRepository(IServiceProvider sp)
    => new DomainEventDispatchingExecutionRepository(
      new RealtimeDispatchingExecutionRepository(
        sp.GetRequiredService<MongoWorkflowExecutionRepository>(),
        sp.GetRequiredService<IRealtimeNotifier>(),
        sp.GetRequiredService<ILogger<RealtimeDispatchingExecutionRepository>>()),
      sp.GetRequiredService<IDomainEventDispatcher>());

  /// <summary>
  /// Garante um <c>IDistributedCache</c> para o pipeline do <c>Microsoft.Extensions.AI</c>
  /// (<c>UseDistributedCache</c> no chat e nos embeddings).
  ///
  /// <para>A dependencia nasce aqui, na Infrastructure, mas era registrada apenas no host da
  /// API — entao o CLI subia e morria em
  /// <c>Unable to resolve service for type IDistributedCache</c> ao ativar o
  /// <c>RagChatClientFactory</c>. Registrar no proprio modulo que precisa fecha o buraco para
  /// qualquer host, presente ou futuro.</para>
  ///
  /// <para><c>AddDistributedMemoryCache</c> usa TryAdd por dentro: host que ja tenha registrado
  /// uma implementacao distribuida de verdade (Redis, por exemplo) mantem a sua.</para>
  /// </summary>
  /// <param name="services">Colecao de servicos.</param>
  private static void EnsureDistributedCache(IServiceCollection services)
    => services.AddDistributedMemoryCache();

  /// <summary>
  /// Garante o cache EM MEMORIA do processo, de que o <see cref="CachedRagRetriever"/> depende.
  ///
  /// <para>Mesmo buraco do cache distribuido, e cometido de novo: a API registrava
  /// <c>AddMemoryCache</c> no proprio Program.cs, o Worker nao — entao o decorator subia na API
  /// e derrubava a execucao no Worker com <c>No service for type IMemoryCache</c>. Quem
  /// introduz a dependencia e este modulo; e aqui que ela tem de ser satisfeita.</para>
  ///
  /// <para><c>AddMemoryCache</c> tambem usa TryAdd: host que ja registrou o seu mantem a
  /// configuracao (limite de tamanho, expiracao) que escolheu.</para>
  /// </summary>
  /// <param name="services">Colecao de servicos.</param>
  private static void EnsureMemoryCache(IServiceCollection services)
    => services.AddMemoryCache();

}
