using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Bson.Serialization.Conventions;
using MongoDB.Bson.Serialization.Serializers;
using PeopleBudget.Orchestrator.Domain.Aggregates.Agent;
using PeopleBudget.Orchestrator.Domain.Aggregates.AiProvider;
using PeopleBudget.Orchestrator.Domain.Aggregates.Audit;
using PeopleBudget.Orchestrator.Domain.Aggregates.EnvironmentSync;
using PeopleBudget.Orchestrator.Domain.Aggregates.Hooks;
using PeopleBudget.Orchestrator.Domain.Aggregates.Project;
using PeopleBudget.Orchestrator.Domain.Aggregates.Skill;
using PromptTemplateAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.PromptTemplate.PromptTemplate;
using PromptFormAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.PromptForm.PromptForm;
using SharedInstructionAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.SharedInstruction.SharedInstruction;
using PromptFormSection = PeopleBudget.Orchestrator.Domain.Aggregates.PromptForm.PromptFormSection;
using McpServerAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.McpServer.McpServer;
using McpToolEntity = PeopleBudget.Orchestrator.Domain.Aggregates.McpServer.McpTool;
using ToolAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Tool.Tool;
using TechnologyAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Technology.Technology;
using CatalogFamilyAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Catalog.CatalogFamily;
using RoleAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Role.Role;
using MemoryAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Memory.Memory;
using SolutionPatternAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.SolutionPattern.SolutionPattern;
using PlaybookAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Playbook.Playbook;
using NotificationAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Notification.Notification;
using KnowledgeQaMessageAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.KnowledgeQa.KnowledgeQaMessage;
using KnowledgeQaQueryEntity = PeopleBudget.Orchestrator.Domain.Aggregates.KnowledgeQa.KnowledgeQaQuery;
using KnowledgeQaComparison = PeopleBudget.Orchestrator.Domain.Aggregates.KnowledgeQa.KnowledgeQaComparison;
using KnowledgeQaComparisonSide = PeopleBudget.Orchestrator.Domain.Aggregates.KnowledgeQa.KnowledgeQaComparisonSide;
using KnowledgeQaComparisonSource = PeopleBudget.Orchestrator.Domain.Aggregates.KnowledgeQa.KnowledgeQaComparisonSource;
using AccessRequestAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.AccessRequest.AccessRequest;
using PrerequisiteAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Prerequisite.Prerequisite;
using DomainAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Domain.Domain;
using DomainUrlEntity = PeopleBudget.Orchestrator.Domain.Aggregates.Domain.DomainUrl;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.SeedWork;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Infrastructure.Approval;
using PeopleBudget.Orchestrator.Infrastructure.CatalogSync;

namespace PeopleBudget.Orchestrator.Infrastructure.Persistence;

public static class MongoClassMapRegistration
{
  private static bool _registered;
  private static readonly object _lock = new();

  public static void Register()
  {
    lock (_lock)
    {
      if (_registered) return;

#pragma warning disable CS0618
      BsonDefaults.GuidRepresentationMode = GuidRepresentationMode.V3;
#pragma warning restore CS0618

      var conventionPack = new ConventionPack
      {
        new CamelCaseElementNameConvention(),
        new IgnoreExtraElementsConvention(true),
        new EnumRepresentationConvention(BsonType.String)
      };
      ConventionRegistry.Register("OrchestratorConventions", conventionPack, _ => true);

      RegisterValueObjects();
      RegisterBaseClasses();
      RegisterAgent();
      RegisterAiProvider();
      RegisterSkill();
      RegisterMemory();
      RegisterPromptTemplate();
      RegisterPromptForm();
      RegisterSharedInstruction();
      RegisterTool();
      RegisterMcpServer();
      RegisterUser();
      RegisterWorkflow();
      RegisterWorkflowExecution();
      RegisterHookEvent();
      RegisterCliSessionLog();
      RegisterProject();
      RegisterSubProject();
      RegisterTechnology();
      RegisterRole();
      RegisterDomain();
      RegisterActivity();
      RegisterNotification();
      RegisterBootstrapDocument();
      RegisterKnowledgeQa();
      RegisterAccessRequest();
      RegisterExecutionGate();
      RegisterExecutionChecklist();
      RegisterAudit();
      RegisterWebhook();
      RegisterRAGDocument();
      RegisterRAGFolderSource();
      RegisterKnowledgeDocuments();
      RegisterCatalogSync();
      RegisterCatalogFamily();
      RegisterApproval();
      RegisterPrerequisite();
      RegisterEnvironmentSync();
      RegisterCuratedKnowledge();

      _registered = true;
    }
  }

  private static void RegisterValueObjects()
  {
    BsonSerializer.RegisterSerializer(new AgentIdSerializer());
    BsonSerializer.RegisterSerializer(new AiProviderIdSerializer());
    BsonSerializer.RegisterSerializer(new AiModelIdSerializer());
    BsonSerializer.RegisterSerializer(new WorkflowIdSerializer());
    BsonSerializer.RegisterSerializer(new ActivityIdSerializer());
    BsonSerializer.RegisterSerializer(new UserIdSerializer());
    BsonSerializer.RegisterSerializer(new SkillIdSerializer());
    BsonSerializer.RegisterSerializer(new MemoryIdSerializer());
    BsonSerializer.RegisterSerializer(new AgentInstructionIdSerializer());
    BsonSerializer.RegisterSerializer(new AgentSkillIdSerializer());
    BsonSerializer.RegisterSerializer(new WorkflowStepIdSerializer());
    BsonSerializer.RegisterSerializer(new ProjectIdSerializer());
    BsonSerializer.RegisterSerializer(new SubProjectIdSerializer());
    BsonSerializer.RegisterSerializer(new SquadIdSerializer());
    BsonSerializer.RegisterSerializer(new AgentToolIdSerializer());
    BsonSerializer.RegisterSerializer(new SubProjectInstructionIdSerializer());
    BsonSerializer.RegisterSerializer(new SubProjectDiagramIdSerializer());
    BsonSerializer.RegisterSerializer(new TechnologyIdSerializer());
    BsonSerializer.RegisterSerializer(new RoleIdSerializer());
    BsonSerializer.RegisterSerializer(new DomainIdSerializer());
    BsonSerializer.RegisterSerializer(new DomainUrlIdSerializer());
    BsonSerializer.RegisterSerializer(new NotificationIdSerializer());
    BsonSerializer.RegisterSerializer(new BootstrapDocumentIdSerializer());
    BsonSerializer.RegisterSerializer(new AccessRequestIdSerializer());
    BsonSerializer.RegisterSerializer(new PrerequisiteIdSerializer());
    BsonSerializer.RegisterSerializer(new CatalogFamilyIdSerializer());
    BsonSerializer.RegisterSerializer(new CatalogFileIdSerializer());

    BsonSerializer.RegisterSerializer(new FlexibleGuidSerializer());
    BsonSerializer.RegisterSerializer(new AuditLogIdSerializer());
    BsonSerializer.RegisterSerializer(new PromptTemplateIdSerializer());
    BsonSerializer.RegisterSerializer(new PromptFormIdSerializer());
    BsonSerializer.RegisterSerializer(new SharedInstructionIdSerializer());
    BsonSerializer.RegisterSerializer(new ToolIdSerializer());
    BsonSerializer.RegisterSerializer(new McpServerIdSerializer());
    BsonSerializer.RegisterSerializer(new McpToolIdSerializer());
    BsonSerializer.RegisterSerializer(new SemanticVersionSerializer());
    BsonSerializer.RegisterSerializer(new TemperatureSerializer());
    BsonSerializer.RegisterSerializer(new MaxTokensSerializer());
    BsonSerializer.RegisterSerializer(new ModelNameSerializer());

    BsonClassMap.RegisterClassMap<CatalogProvenance>(cm =>
    {
      cm.AutoMap();
      cm.SetIgnoreExtraElements(true);
    });

    if (!BsonClassMap.IsClassMapRegistered(typeof(Domain.Aggregates.McpServer.McpServerAuth)))
      BsonClassMap.RegisterClassMap<Domain.Aggregates.McpServer.McpServerAuth>(cm =>
      {
        cm.AutoMap();
        cm.SetIgnoreExtraElements(true);
      });
  }

  private static void RegisterBaseClasses()
  {
    BsonClassMap.RegisterClassMap<Entity<AgentId>>(cm => cm.MapIdMember(e => e.Id));
    BsonClassMap.RegisterClassMap<AggregateRoot<AgentId>>(cm => { });

    BsonClassMap.RegisterClassMap<Entity<AiProviderId>>(cm => cm.MapIdMember(e => e.Id));
    BsonClassMap.RegisterClassMap<AggregateRoot<AiProviderId>>(cm => { });
    BsonClassMap.RegisterClassMap<Entity<AiModelId>>(cm => cm.MapIdMember(e => e.Id));

    BsonClassMap.RegisterClassMap<Entity<PrerequisiteId>>(cm => cm.MapIdMember(e => e.Id));
    BsonClassMap.RegisterClassMap<AggregateRoot<PrerequisiteId>>(cm => { });

    BsonClassMap.RegisterClassMap<Entity<UserId>>(cm => cm.MapIdMember(e => e.Id));
    BsonClassMap.RegisterClassMap<AggregateRoot<UserId>>(cm => { });

    BsonClassMap.RegisterClassMap<Entity<SkillId>>(cm => cm.MapIdMember(e => e.Id));
    BsonClassMap.RegisterClassMap<AggregateRoot<SkillId>>(cm => { });


    BsonClassMap.RegisterClassMap<Entity<MemoryId>>(cm => cm.MapIdMember(e => e.Id));
    BsonClassMap.RegisterClassMap<AggregateRoot<MemoryId>>(cm => { });

    BsonClassMap.RegisterClassMap<Entity<WorkflowId>>(cm => cm.MapIdMember(e => e.Id));
    BsonClassMap.RegisterClassMap<AggregateRoot<WorkflowId>>(cm => { });

    BsonClassMap.RegisterClassMap<Entity<ActivityId>>(cm => cm.MapIdMember(e => e.Id));
    BsonClassMap.RegisterClassMap<AggregateRoot<ActivityId>>(cm => { });

    BsonClassMap.RegisterClassMap<Entity<NotificationId>>(cm => cm.MapIdMember(e => e.Id));
    BsonClassMap.RegisterClassMap<AggregateRoot<NotificationId>>(cm => { });

    BsonClassMap.RegisterClassMap<Entity<BootstrapDocumentId>>(cm => cm.MapIdMember(e => e.Id));
    BsonClassMap.RegisterClassMap<AggregateRoot<BootstrapDocumentId>>(cm => { });

    BsonClassMap.RegisterClassMap<Entity<AgentInstructionId>>(cm => cm.MapIdMember(e => e.Id));
    BsonClassMap.RegisterClassMap<Entity<AgentSkillId>>(cm => cm.MapIdMember(e => e.Id));
    BsonClassMap.RegisterClassMap<Entity<AgentToolId>>(cm => cm.MapIdMember(e => e.Id));
    BsonClassMap.RegisterClassMap<Entity<WorkflowStepId>>(cm => cm.MapIdMember(e => e.Id));

    BsonClassMap.RegisterClassMap<Entity<ProjectId>>(cm => cm.MapIdMember(e => e.Id));
    BsonClassMap.RegisterClassMap<AggregateRoot<ProjectId>>(cm => { });

    BsonClassMap.RegisterClassMap<Entity<SubProjectId>>(cm => cm.MapIdMember(e => e.Id));
    BsonClassMap.RegisterClassMap<AggregateRoot<SubProjectId>>(cm => { });
    BsonClassMap.RegisterClassMap<Entity<SubProjectInstructionId>>(cm => cm.MapIdMember(e => e.Id));
    BsonClassMap.RegisterClassMap<Entity<SubProjectDiagramId>>(cm => cm.MapIdMember(e => e.Id));

    BsonClassMap.RegisterClassMap<Entity<TechnologyId>>(cm => cm.MapIdMember(e => e.Id));
    BsonClassMap.RegisterClassMap<AggregateRoot<TechnologyId>>(cm => { });

    BsonClassMap.RegisterClassMap<Entity<RoleId>>(cm => cm.MapIdMember(e => e.Id));
    BsonClassMap.RegisterClassMap<AggregateRoot<RoleId>>(cm => { });

    BsonClassMap.RegisterClassMap<Entity<DomainId>>(cm => cm.MapIdMember(e => e.Id));
    BsonClassMap.RegisterClassMap<AggregateRoot<DomainId>>(cm => { });
    BsonClassMap.RegisterClassMap<Entity<DomainUrlId>>(cm => cm.MapIdMember(e => e.Id));

    BsonClassMap.RegisterClassMap<Entity<PromptTemplateId>>(cm => cm.MapIdMember(e => e.Id));
    BsonClassMap.RegisterClassMap<AggregateRoot<PromptTemplateId>>(cm => { });

    BsonClassMap.RegisterClassMap<Entity<PromptFormId>>(cm => cm.MapIdMember(e => e.Id));
    BsonClassMap.RegisterClassMap<AggregateRoot<PromptFormId>>(cm => { });

    BsonClassMap.RegisterClassMap<Entity<ToolId>>(cm => cm.MapIdMember(e => e.Id));
    BsonClassMap.RegisterClassMap<AggregateRoot<ToolId>>(cm => { });

    BsonClassMap.RegisterClassMap<Entity<McpServerId>>(cm => cm.MapIdMember(e => e.Id));
    BsonClassMap.RegisterClassMap<AggregateRoot<McpServerId>>(cm => { });
    BsonClassMap.RegisterClassMap<Entity<McpToolId>>(cm => cm.MapIdMember(e => e.Id));

    BsonClassMap.RegisterClassMap<Entity<CatalogFamilyId>>(cm => cm.MapIdMember(e => e.Id));
    BsonClassMap.RegisterClassMap<AggregateRoot<CatalogFamilyId>>(cm => { });

    BsonClassMap.RegisterClassMap<Entity<CatalogFileId>>(cm => cm.MapIdMember(e => e.Id));
    BsonClassMap.RegisterClassMap<AggregateRoot<CatalogFileId>>(cm => { });
  }

  private static void RegisterAgent()
  {
    BsonClassMap.RegisterClassMap<Agent>(cm =>
    {
      cm.AutoMap();
      cm.MapField("_instructions").SetElementName("instructions");
      cm.MapField("_skills").SetElementName("skills");
      cm.MapField("_tools").SetElementName("tools");
      cm.MapField("_subAgentIds").SetElementName("subAgentIds");
      cm.MapField("_outputs").SetElementName("outputs");
      cm.MapField("_fields").SetElementName("fields");
      cm.MapField("_knowledgeScopes").SetElementName("knowledgeScopes");
      cm.UnmapMember(a => a.Instructions);
      cm.UnmapMember(a => a.Skills);
      cm.UnmapMember(a => a.Tools);
      cm.UnmapMember(a => a.SubAgentIds);
      cm.UnmapMember(a => a.Outputs);
      cm.UnmapMember(a => a.Fields);
      cm.UnmapMember(a => a.KnowledgeScopes);
      cm.GetMemberMap(a => a.LlmProviderId).SetElementName("llm_providerId");
      cm.GetMemberMap(a => a.LlmProviderModelId).SetElementName("llm_provider_modelId");
      cm.SetIgnoreExtraElements(true);
    });

    BsonClassMap.RegisterClassMap<AgentInstruction>(cm =>
    {
      cm.AutoMap();
      cm.SetIgnoreExtraElements(true);
    });

    BsonClassMap.RegisterClassMap<AgentSkill>(cm =>
    {
      cm.AutoMap();
      cm.SetIgnoreExtraElements(true);
    });

    BsonClassMap.RegisterClassMap<AgentTool>(cm =>
    {
      cm.AutoMap();
      cm.SetIgnoreExtraElements(true);
    });

    BsonClassMap.RegisterClassMap<AgentOutput>(cm =>
    {
      cm.AutoMap();
      cm.SetIgnoreExtraElements(true);
    });
  }

  private static void RegisterAiProvider()
  {
    BsonClassMap.RegisterClassMap<AiProvider>(cm =>
    {
      cm.AutoMap();
      cm.MapField("_models").SetElementName("models");
      cm.UnmapMember(provider => provider.Models);
      cm.SetIgnoreExtraElements(true);
    });

    BsonClassMap.RegisterClassMap<AiModel>(cm =>
    {
      cm.AutoMap();
      cm.SetIgnoreExtraElements(true);
      var nullableDecimal = new NullableSerializer<decimal>(new DecimalSerializer(BsonType.Decimal128));
      cm.GetMemberMap(m => m.InputCostPer1MUsd).SetSerializer(nullableDecimal);
      cm.GetMemberMap(m => m.OutputCostPer1MUsd).SetSerializer(nullableDecimal);
    });
  }

  private static void RegisterHookEvent()
  {
    BsonClassMap.RegisterClassMap<HookEvent>(cm =>
    {
      cm.AutoMap();
      cm.SetIgnoreExtraElements(true);
    });
  }

  private static void RegisterPrerequisite()
  {
    BsonClassMap.RegisterClassMap<PrerequisiteAggregate>(cm =>
    {
      cm.AutoMap();
      cm.SetIgnoreExtraElements(true);
    });
  }

  private static void RegisterCliSessionLog()
  {
    BsonClassMap.RegisterClassMap<PeopleBudget.Orchestrator.Domain.Aggregates.Cli.CliSessionLog>(cm =>
    {
      cm.AutoMap();
      cm.UnmapMember(log => log.Truncated);
      cm.SetIgnoreExtraElements(true);
    });
  }

  private static void RegisterUser()
  {
    BsonClassMap.RegisterClassMap<User>(cm =>
    {
      cm.AutoMap();
      cm.MapField("_projects").SetElementName("projects");
      cm.MapField("_resolvedToolPaths").SetElementName("resolvedToolPaths");
      cm.UnmapMember(user => user.Projects);
      cm.UnmapMember(user => user.ResolvedToolPaths);
      cm.UnmapMember(user => user.PrimaryEmail);
      cm.UnmapMember(user => user.PrimaryDisplayName);
      cm.UnmapMember(user => user.AnyActive);
      cm.UnmapMember(user => user.MembershipCount);
      cm.SetIgnoreExtraElements(true);
    });

    BsonClassMap.RegisterClassMap<UserProjectMembership>(cm =>
    {
      cm.AutoMap();
      cm.MapMember(m => m.Id).SetElementName("_id").SetSerializer(new FlexibleGuidSerializer());
      cm.MapField("_roleRefs").SetElementName("roleIds");
      cm.UnmapMember(m => m.RoleIds);
      cm.MapField("_squadRefs").SetElementName("squadIds");
      cm.UnmapMember(m => m.SquadIds);
      cm.MapField("_subProjectPaths").SetElementName("subProjectPaths");
      cm.UnmapMember(m => m.SubProjectPaths);
      cm.MapField("_llmProviders").SetElementName("llmProviders");
      cm.UnmapMember(m => m.LlmProviders);
      cm.MapField("_mcpServers").SetElementName("mcpServers");
      cm.UnmapMember(m => m.McpServers);
      cm.SetIgnoreExtraElements(true);
    });

    BsonClassMap.RegisterClassMap<MembershipRoleRef>(cm =>
    {
      cm.AutoMap();
      cm.MapMember(r => r.Id).SetElementName("_id").SetSerializer(new FlexibleGuidSerializer());
      cm.MapMember(r => r.RoleId).SetElementName("roleId");
      cm.SetIgnoreExtraElements(true);
    });

    BsonClassMap.RegisterClassMap<MembershipSquadRef>(cm =>
    {
      cm.AutoMap();
      cm.MapMember(r => r.Id).SetElementName("_id").SetSerializer(new FlexibleGuidSerializer());
      cm.MapMember(r => r.SquadId).SetElementName("squadId");
      cm.SetIgnoreExtraElements(true);
    });

    BsonClassMap.RegisterClassMap<UserLlmProviderRef>(cm =>
    {
      cm.AutoMap();
      cm.MapMember(r => r.Id).SetElementName("_id").SetSerializer(new FlexibleGuidSerializer());
      cm.MapMember(r => r.LlmProviderId).SetElementName("llmProviderId");
      cm.MapMember(r => r.ApiTokenEncrypted).SetElementName("apiToken");
      cm.MapMember(r => r.PreferredChannel).SetElementName("preferredChannel");
      cm.SetIgnoreExtraElements(true);
    });

    BsonClassMap.RegisterClassMap<UserMcpServerRef>(cm =>
    {
      cm.AutoMap();
      cm.MapMember(r => r.Id).SetElementName("_id").SetSerializer(new FlexibleGuidSerializer());
      cm.MapMember(r => r.McpServerId).SetElementName("mcpServerId");
      cm.MapMember(r => r.ApiTokenEncrypted).SetElementName("apiToken");
      cm.MapMember(r => r.TokenLast4).SetElementName("tokenLast4");
    cm.MapMember(r => r.ExpiresAt).SetElementName("expiresAt");
      cm.SetIgnoreExtraElements(true);
    });

    BsonClassMap.RegisterClassMap<MembershipSettings>(cm =>
    {
      cm.AutoMap();
      cm.UnmapMember(s => s.IsComplete);
      cm.SetIgnoreExtraElements(true);
    });

    BsonClassMap.RegisterClassMap<SubProjectPath>(cm =>
    {
      cm.AutoMap();
      cm.MapMember(p => p.Id).SetElementName("_id").SetSerializer(new FlexibleGuidSerializer());
      cm.MapMember(p => p.SubProjectId).SetElementName("subProjectId");
      cm.SetIgnoreExtraElements(true);
    });

    BsonClassMap.RegisterClassMap<TrackerCredentials>(cm =>
    {
      cm.AutoMap();
      cm.MapMember(c => c.Provider).SetSerializer(new EnumSerializer<ETrackerProvider>(BsonType.String));
      cm.SetIgnoreExtraElements(true);
    });

    BsonClassMap.RegisterClassMap<RepositoryCredentials>(cm =>
    {
      cm.AutoMap();
      cm.MapMember(c => c.Provider).SetSerializer(new EnumSerializer<ERepositoryProvider>(BsonType.String));
      cm.SetIgnoreExtraElements(true);
    });

  }

  private static void RegisterSkill()
  {
    BsonClassMap.RegisterClassMap<Skill>(cm =>
    {
      cm.AutoMap();
      cm.MapField("_parameters").SetElementName("parameters");
      cm.UnmapMember(s => s.Parameters);
      cm.SetIgnoreExtraElements(true);
    });

    BsonClassMap.RegisterClassMap<SkillParameter>(cm =>
    {
      cm.AutoMap();
      cm.SetIgnoreExtraElements(true);
    });

    BsonClassMap.RegisterClassMap<SkillAttachment>(cm =>
    {
      cm.AutoMap();
      cm.SetIgnoreExtraElements(true);
    });
  }

  private static void RegisterMemory()
  {
    BsonClassMap.RegisterClassMap<MemoryAggregate>(cm =>
    {
      cm.AutoMap();
      cm.SetIgnoreExtraElements(true);
    });
  }

  private static void RegisterPromptTemplate()
  {
    BsonClassMap.RegisterClassMap<PromptTemplateAggregate>(cm =>
    {
      cm.AutoMap();
      cm.SetIgnoreExtraElements(true);
    });
  }

  private static void RegisterPromptForm()
  {
    BsonClassMap.RegisterClassMap<PromptFormAggregate>(cm =>
    {
      cm.AutoMap();
      cm.MapField("_sections").SetElementName("sections");
      cm.UnmapMember(f => f.Sections);
      cm.SetIgnoreExtraElements(true);
    });

    BsonClassMap.RegisterClassMap<PromptFormSection>(cm =>
    {
      cm.AutoMap();
      cm.SetIgnoreExtraElements(true);
    });
  }

  private static void RegisterSharedInstruction()
  {
    BsonClassMap.RegisterClassMap<SharedInstructionAggregate>(cm =>
    {
      cm.AutoMap();
      cm.SetIgnoreExtraElements(true);
    });
  }

  private static void RegisterCatalogSync()
  {
    BsonClassMap.RegisterClassMap<CatalogSyncStateDocument>(cm => { cm.AutoMap(); cm.SetIgnoreExtraElements(true); });
    BsonClassMap.RegisterClassMap<SyncLockDocument>(cm => { cm.AutoMap(); cm.SetIgnoreExtraElements(true); });
    BsonClassMap.RegisterClassMap<CatalogFamilyStatusDocument>(cm => { cm.AutoMap(); cm.SetIgnoreExtraElements(true); });
    BsonClassMap.RegisterClassMap<CatalogSyncRunDocument>(cm => { cm.AutoMap(); cm.SetIgnoreExtraElements(true); });
    BsonClassMap.RegisterClassMap<CatalogRunItemDocument>(cm => { cm.AutoMap(); cm.SetIgnoreExtraElements(true); });
  }

  /// <summary>RIC-197 (Sincronizacao do Ambiente): user_sync_control com processos
  /// embarcados — cada elemento de array com _id CSUUID proprio (convencao users).</summary>
  private static void RegisterEnvironmentSync()
  {
    BsonClassMap.RegisterClassMap<UserSyncControl>(cm =>
    {
      cm.AutoMap();
      cm.GetMemberMap(c => c.UserId).SetSerializer(new FlexibleGuidSerializer());
      cm.GetMemberMap(c => c.ProjectId).SetSerializer(new FlexibleGuidSerializer());
      cm.MapField("_processes").SetElementName("processes");
      cm.UnmapMember(c => c.Processes);
      cm.SetIgnoreExtraElements(true);
    });

    BsonClassMap.RegisterClassMap<SyncProcess>(cm =>
    {
      cm.AutoMap();
      cm.MapMember(p => p.Id).SetElementName("_id").SetSerializer(new FlexibleGuidSerializer());
      cm.MapField("_targetPaths").SetElementName("targetPaths");
      cm.UnmapMember(p => p.TargetPaths);
      cm.SetIgnoreExtraElements(true);
    });
  }

  /// <summary>
  /// RIC-88 (T12c): documento operacional do gate de aprovacao (POCO, nao agregado). _id Guid pelo
  /// serializer global; camelCase e enum-como-string pelas convencoes registradas.
  /// </summary>
  private static void RegisterApproval()
  {
    BsonClassMap.RegisterClassMap<ApprovalDocument>(cm => { cm.AutoMap(); cm.SetIgnoreExtraElements(true); });
  }

  private static void RegisterTool()
  {
    BsonClassMap.RegisterClassMap<ToolAggregate>(cm =>
    {
      cm.AutoMap();
      cm.MapMember(t => t.WhenToUse).SetDefaultValue(string.Empty);
      cm.MapMember(t => t.Example).SetDefaultValue(string.Empty);
      cm.SetIgnoreExtraElements(true);
    });
  }

  private static void RegisterMcpServer()
  {
    BsonClassMap.RegisterClassMap<McpServerAggregate>(cm =>
    {
      cm.AutoMap();
      cm.MapField("_tools").SetElementName("tools");
      cm.UnmapMember(s => s.Tools);
      cm.MapMember(s => s.Category)
        .SetDefaultValue(Domain.Enums.EMcpServerCategory.Shared);
      cm.SetIgnoreExtraElements(true);
    });

    BsonClassMap.RegisterClassMap<McpToolEntity>(cm =>
    {
      cm.AutoMap();
      cm.MapMember(t => t.IsEnabled).SetDefaultValue(true);
      cm.SetIgnoreExtraElements(true);
    });
  }

  private static void RegisterWorkflow()
  {
    BsonClassMap.RegisterClassMap<Workflow>(cm =>
    {
      cm.AutoMap();
      cm.MapField("_steps").SetElementName("steps");
      cm.UnmapMember(w => w.Steps);
      cm.UnmapMember(w => w.CatalogTitle);
      cm.UnmapMember(w => w.CatalogUseWhen);
      cm.UnmapMember(w => w.CatalogPhases);
      cm.UnmapMember(w => w.RequiresApproval);
      cm.SetIgnoreExtraElements(true);
    });

    BsonClassMap.RegisterClassMap<WorkflowStep>(cm =>
    {
      cm.AutoMap();
      cm.MapField("_routes").SetElementName("routes");
      cm.UnmapMember(s => s.Routes);
      cm.SetIgnoreExtraElements(true);
    });

    BsonClassMap.RegisterClassMap<WorkflowStepRoute>(cm =>
    {
      cm.AutoMap();
      cm.SetIgnoreExtraElements(true);
    });
  }
  /// <summary>
  /// Mapeamento da execucao de workflow. Cada colecao interna precisa do par
  /// <c>MapField</c> (campo privado, que e quem tem os dados) + <c>UnmapMember</c>
  /// (propriedade de leitura, que o driver nao consegue desserializar).
  ///
  /// RIC-214: <c>_steps</c> nao tinha o <c>MapField</c> — so o <c>UnmapMember</c> da
  /// propriedade. O resultado dos steps ficava apenas em memoria, e como o worker
  /// RECARREGA a execucao do banco para retomar, ele calculava o ponto de partida
  /// (<c>startAfterStep</c>) sobre uma lista vazia: aprovar um gate reiniciava o
  /// workflow do primeiro step. <c>ApprovalFeedback</c> tinha o mesmo problema — o
  /// comentario do usuario morria no limite de processo.
  /// </summary>
  private static void RegisterWorkflowExecution()
  {
    BsonClassMap.RegisterClassMap<Entity<Guid>>(cm => cm.MapIdMember(e => e.Id).SetSerializer(new FlexibleGuidSerializer()));
    BsonClassMap.RegisterClassMap<AggregateRoot<Guid>>(cm => { });

    BsonClassMap.RegisterClassMap<WorkflowExecution>(cm =>
    {
      cm.AutoMap();
      cm.MapField("_stepRuns").SetElementName("stepRuns");
      cm.UnmapMember(e => e.StepRuns);
      cm.MapField("_humanHandoffApprovals").SetElementName("humanHandoffApprovals");
      cm.MapField("_additionalHumanHandoffs").SetElementName("additionalHumanHandoffs");
      cm.UnmapMember(e => e.HumanHandoffApprovals);
      cm.MapField("_technicalAdvisories").SetElementName("technicalAdvisories");
      cm.UnmapMember(e => e.TechnicalAdvisories);
      cm.MapField("_plannedSteps").SetElementName("plannedSteps");
      cm.UnmapMember(e => e.PlannedSteps);
      cm.MapField("_loopIterations").SetElementName("loopIterations");
      cm.UnmapMember(e => e.LoopIterations);
      cm.MapField("_joinStates").SetElementName("joinStates");
      cm.UnmapMember(e => e.JoinStates);
      cm.UnmapMember(e => e.Duration);

      cm.MapField("_projects").SetElementName("projects");
      cm.UnmapMember(e => e.Projects);

      cm.MapProperty(e => e.Workspace).SetElementName("workspace");

      cm.MapField("_steps").SetElementName("executionSteps");
      cm.UnmapMember(e => e.Steps);

      cm.MapField("_healthWarnings").SetElementName("healthWarnings");
      cm.UnmapMember(e => e.HealthWarnings);

      cm.MapField("_actions").SetElementName("actions");
      cm.UnmapMember(e => e.Actions);
      cm.UnmapMember(e => e.Artifacts);

      cm.UnmapMember(e => e.Issue);

      cm.GetMemberMap(e => e.ActivityId).SetSerializer(
        new MongoDB.Bson.Serialization.Serializers.NullableSerializer<Guid>(new FlexibleGuidSerializer()));

      cm.GetMemberMap(e => e.Status)
        .SetSerializer(new Serializers.ExecutionStatusEnumAsGuidSerializer())
        .SetElementName("statusId");
      cm.UnmapMember(e => e.StatusId);
      cm.MapProperty(e => e.StatusName)
        .SetElementName("statusName")
        .SetIgnoreIfDefault(false);

      cm.GetMemberMap(e => e.ProjectId).SetSerializer(
        new MongoDB.Bson.Serialization.Serializers.NullableSerializer<Guid>(new FlexibleGuidSerializer()));

      cm.SetIgnoreExtraElements(true);
    });

    BsonClassMap.RegisterClassMap<ExecutionStepRun>(cm =>
    {
      cm.AutoMap();
      cm.MapIdMember(r => r.Id).SetSerializer(new FlexibleGuidSerializer());
      cm.GetMemberMap(r => r.AgentId).SetSerializer(
        new MongoDB.Bson.Serialization.Serializers.NullableSerializer<Guid>(new FlexibleGuidSerializer()));
      cm.GetMemberMap(r => r.SubProjectId).SetSerializer(
        new MongoDB.Bson.Serialization.Serializers.NullableSerializer<Guid>(new FlexibleGuidSerializer()));
      cm.SetIgnoreExtraElements(true);
    });

    BsonClassMap.RegisterClassMap<ExecutionPlannedStep>(cm =>
    {
      cm.AutoMap();
      cm.SetIgnoreExtraElements(true);
    });
  }

  private static void RegisterActivity()
  {
    BsonClassMap.RegisterClassMap<Domain.Aggregates.Activity.Activity>(cm =>
    {
      cm.AutoMap();
      cm.MapField("_subProjectIds").SetElementName("subProjectIds");
      cm.UnmapMember(a => a.SubProjectIds);
      cm.UnmapMember(a => a.SubProjectRefs);
      cm.GetMemberMap(a => a.ProjectId).SetSerializer(new FlexibleGuidSerializer());
      cm.GetMemberMap(a => a.CreatedBy).SetSerializer(new FlexibleGuidSerializer());
      cm.GetMemberMap(a => a.UpdatedBy).SetSerializer(
        new MongoDB.Bson.Serialization.Serializers.NullableSerializer<Guid>(new FlexibleGuidSerializer()));
      cm.GetMemberMap(a => a.LastExecutionId).SetSerializer(
        new MongoDB.Bson.Serialization.Serializers.NullableSerializer<Guid>(new FlexibleGuidSerializer()));
      cm.GetMemberMap(a => a.LastExecutionStatusId).SetSerializer(
        new MongoDB.Bson.Serialization.Serializers.NullableSerializer<Guid>(new FlexibleGuidSerializer()));
      cm.GetMemberMap(a => a.LastExecutedBy).SetSerializer(
        new MongoDB.Bson.Serialization.Serializers.NullableSerializer<Guid>(new FlexibleGuidSerializer()));
      cm.SetIgnoreExtraElements(true);
    });

    BsonClassMap.RegisterClassMap<Domain.Aggregates.Activity.ActivitySubProjectRef>(cm =>
    {
      cm.AutoMap();
      cm.MapMember(r => r.Id).SetElementName("_id").SetSerializer(new FlexibleGuidSerializer());
      cm.MapMember(r => r.SubProjectId).SetElementName("subProjectId").SetSerializer(new FlexibleGuidSerializer());
      cm.SetIgnoreExtraElements(true);
    });
  }

  private static void RegisterNotification()
  {
    BsonClassMap.RegisterClassMap<NotificationAggregate>(cm =>
    {
      cm.AutoMap();
      cm.GetMemberMap(n => n.ProjectId).SetSerializer(new FlexibleGuidSerializer());
      cm.GetMemberMap(n => n.UserId).SetSerializer(new FlexibleGuidSerializer());
      cm.SetIgnoreExtraElements(true);
    });
  }

  /// <summary>AGENTS.md por projeto (RIC-280). <c>ProjectId</c> nulo e o modelo compartilhado;
  /// <c>IsSharedTemplate</c> e derivado e nao vai ao banco.</summary>
  private static void RegisterBootstrapDocument()
  {
    BsonClassMap.RegisterClassMap<Domain.Aggregates.Bootstrap.BootstrapDocument>(cm =>
    {
      cm.AutoMap();
      cm.GetMemberMap(d => d.ProjectId).SetSerializer(
        new MongoDB.Bson.Serialization.Serializers.NullableSerializer<Guid>(new FlexibleGuidSerializer()));
      cm.UnmapMember(d => d.IsSharedTemplate);
      cm.SetIgnoreExtraElements(true);
    });
  }

  /// <summary>Historico do Pergunte para IA (RIC-229). A colecao de consultas e
  /// mapeada pelo CAMPO privado: `Queries` e so leitura e o driver nao escreve nela.</summary>
  private static void RegisterKnowledgeQa()
  {
    BsonClassMap.RegisterClassMap<Entity<KnowledgeQaMessageId>>(cm => cm.MapIdMember(e => e.Id));
    BsonClassMap.RegisterClassMap<AggregateRoot<KnowledgeQaMessageId>>(cm => { });

    BsonClassMap.RegisterClassMap<KnowledgeQaMessageAggregate>(cm =>
    {
      cm.AutoMap();
      cm.MapField("_queries").SetElementName("queries");
      cm.UnmapMember(m => m.Queries);
      cm.GetMemberMap(m => m.UserId).SetSerializer(new FlexibleGuidSerializer());
      cm.GetMemberMap(m => m.ProjectId).SetSerializer(
        new MongoDB.Bson.Serialization.Serializers.NullableSerializer<Guid>(new FlexibleGuidSerializer()));
      cm.SetIgnoreExtraElements(true);
    });

    BsonClassMap.RegisterClassMap<KnowledgeQaQueryEntity>(cm =>
    {
      cm.AutoMap();
      cm.SetIgnoreExtraElements(true);
    });

    BsonClassMap.RegisterClassMap<KnowledgeQaComparison>(cm =>
    {
      cm.AutoMap();
      cm.SetIgnoreExtraElements(true);
    });

    BsonClassMap.RegisterClassMap<KnowledgeQaComparisonSide>(cm =>
    {
      cm.AutoMap();
      cm.SetIgnoreExtraElements(true);
    });

    BsonClassMap.RegisterClassMap<KnowledgeQaComparisonSource>(cm =>
    {
      cm.AutoMap();
      cm.SetIgnoreExtraElements(true);
    });
  }

  private static void RegisterAccessRequest()
  {
    BsonClassMap.RegisterClassMap<Entity<AccessRequestId>>(cm => cm.MapIdMember(e => e.Id));
    BsonClassMap.RegisterClassMap<AggregateRoot<AccessRequestId>>(cm => { });

    BsonClassMap.RegisterClassMap<AccessRequestAggregate>(cm =>
    {
      cm.AutoMap();
      cm.UnmapMember(r => r.IsPending);
      cm.GetMemberMap(r => r.UserId).SetIgnoreIfNull(true);
      cm.GetMemberMap(r => r.DecidedBy).SetSerializer(
        new MongoDB.Bson.Serialization.Serializers.NullableSerializer<Guid>(new FlexibleGuidSerializer()));
      cm.SetIgnoreExtraElements(true);
    });
  }

  private static void RegisterExecutionGate()
  {
    BsonClassMap.RegisterClassMap<Domain.Aggregates.Workflow.ExecutionGate>(cm =>
    {
      cm.AutoMap();
      cm.GetMemberMap(g => g.ExecutionId).SetSerializer(new FlexibleGuidSerializer());
      cm.GetMemberMap(g => g.ActivityId).SetSerializer(
        new MongoDB.Bson.Serialization.Serializers.NullableSerializer<Guid>(new FlexibleGuidSerializer()));
      cm.GetMemberMap(g => g.DecidedBy).SetSerializer(
        new MongoDB.Bson.Serialization.Serializers.NullableSerializer<Guid>(new FlexibleGuidSerializer()));
      cm.SetIgnoreExtraElements(true);
    });
  }

  private static void RegisterExecutionChecklist()
  {
    BsonClassMap.RegisterClassMap<ExecutionChecklist>(cm =>
    {
      cm.AutoMap();
      cm.MapField("_items").SetElementName("items");
      cm.MapField("_stageEvidence").SetElementName("stageEvidence");
      cm.MapField("_acceptanceScopes").SetElementName("acceptanceScopes");
      cm.MapField("_agentPlans").SetElementName("agentPlans");
      cm.UnmapMember(c => c.AgentPlans);
      cm.UnmapMember(c => c.AcceptanceScopes);
      cm.UnmapMember(c => c.StageEvidence);
      cm.UnmapMember(c => c.Items);
      cm.UnmapMember(c => c.Pending);
      cm.UnmapMember(c => c.IsComplete);
      cm.UnmapMember(c => c.ExecutionId);
      cm.GetMemberMap(c => c.ActivityId).SetSerializer(
        new MongoDB.Bson.Serialization.Serializers.NullableSerializer<Guid>(new FlexibleGuidSerializer()));
      cm.SetIgnoreExtraElements(true);
    });

    BsonClassMap.RegisterClassMap<ExecutionChecklistItem>(cm =>
    {
      cm.AutoMap();
      cm.SetIgnoreExtraElements(true);
    });
  }

  private static void RegisterAudit()
  {
    BsonClassMap.RegisterClassMap<AuditLog>(cm =>
    {
      cm.AutoMap();
      cm.MapIdMember(a => a.Id);
      cm.SetIgnoreExtraElements(true);
      foreach (var name in AuditHttpMembers)
        cm.GetMemberMap(name).SetIgnoreIfNull(true);
    });
  }

  /// <summary>Campos do contexto HTTP do audit log (perfil, alvo, origem/ISSUE, rota real).
  /// Gravados so quando existem: evento sem HTTP nao carrega uma dezena de nulls, e o indice
  /// parcial de <c>originIssueKey</c> (M035) so cobre evento com ISSUE. Documento antigo sem
  /// esses campos le como null.</summary>
  private static readonly string[] AuditHttpMembers =
  {
    nameof(AuditLog.Method), nameof(AuditLog.Path), nameof(AuditLog.RouteTemplate),
    nameof(AuditLog.QueryString), nameof(AuditLog.StatusCode), nameof(AuditLog.DurationMs),
    nameof(AuditLog.ActorRoles), nameof(AuditLog.TargetType), nameof(AuditLog.TargetId),
    nameof(AuditLog.TargetLabel), nameof(AuditLog.OriginExecutionId),
    nameof(AuditLog.OriginIssueKey), nameof(AuditLog.OriginIssueTitle),
  };

  private static void RegisterWebhook()
  {
    BsonClassMap.RegisterClassMap<Domain.Aggregates.Webhook.WebhookDeliveryHistory>(cm =>
    {
      cm.AutoMap();
      cm.MapField("_projects").SetElementName("projects");
      cm.UnmapMember(h => h.Projects);
      cm.MapField("_attempts").SetElementName("attempts");
      cm.UnmapMember(h => h.Attempts);
      cm.SetIgnoreExtraElements(true);
    });

    BsonClassMap.RegisterClassMap<Domain.Aggregates.Webhook.WebhookDeliveryAttempt>(cm =>
    {
      cm.AutoMap();
      cm.SetIgnoreExtraElements(true);
    });
  }

  private static void RegisterProject()
  {
    BsonClassMap.RegisterClassMap<Project>(cm =>
    {
      cm.AutoMap();
      cm.MapField("_subProjects").SetElementName("subProjects");
      cm.UnmapMember(p => p.SubProjects);
      cm.SetIgnoreExtraElements(true);
    });
  }

  private static void RegisterSubProject()
  {
    BsonClassMap.RegisterClassMap<SubProject>(cm =>
    {
      cm.AutoMap();
      cm.MapField("_instructions").SetElementName("instructions");
      cm.MapField("_diagrams").SetElementName("diagrams");
      cm.UnmapMember(s => s.Instructions);
      cm.UnmapMember(s => s.Diagrams);
      cm.UnmapMember(s => s.ProjectId);
      cm.SetIgnoreExtraElements(true);
    });

    BsonClassMap.RegisterClassMap<SubProjectInstruction>(cm =>
    {
      cm.AutoMap();
      cm.SetIgnoreExtraElements(true);
    });

    BsonClassMap.RegisterClassMap<SubProjectDiagram>(cm =>
    {
      cm.AutoMap();
      cm.SetIgnoreExtraElements(true);
    });
  }

  /// <summary>Padroes de solucao e playbooks curados (colecoes <c>solution_patterns</c> e
  /// <c>playbooks</c>). Id Guid herdado de <c>Entity&lt;Guid&gt;</c>, ja mapeado em
  /// <see cref="RegisterWorkflowExecution"/>: por isso registra depois dele.</summary>
  private static void RegisterCuratedKnowledge()
  {
    BsonClassMap.RegisterClassMap<SolutionPatternAggregate>(cm =>
    {
      cm.AutoMap();
      cm.SetIgnoreExtraElements(true);
    });

    BsonClassMap.RegisterClassMap<PlaybookAggregate>(cm =>
    {
      cm.AutoMap();
      cm.SetIgnoreExtraElements(true);
    });
  }

  private static void RegisterTechnology()
  {
    BsonClassMap.RegisterClassMap<TechnologyAggregate>(cm =>
    {
      cm.AutoMap();
      cm.SetIgnoreExtraElements(true);
    });
  }

  private static void RegisterCatalogFamily()
  {
    BsonClassMap.RegisterClassMap<CatalogFamilyAggregate>(cm =>
    {
      cm.AutoMap();
      cm.SetIgnoreExtraElements(true);
    });
  }

  private static void RegisterRole()
  {
    BsonClassMap.RegisterClassMap<RoleAggregate>(cm =>
    {
      cm.AutoMap();
      cm.SetIgnoreExtraElements(true);
    });
  }

  private static void RegisterDomain()
  {
    BsonClassMap.RegisterClassMap<DomainAggregate>(cm =>
    {
      cm.AutoMap();
      cm.MapField("_urls").SetElementName("urls");
      cm.UnmapMember(d => d.Urls);
      cm.GetMemberMap(d => d.CreatedBy).SetSerializer(new FlexibleGuidSerializer());
      cm.GetMemberMap(d => d.UpdatedBy).SetSerializer(
        new MongoDB.Bson.Serialization.Serializers.NullableSerializer<Guid>(new FlexibleGuidSerializer()));
      cm.SetIgnoreExtraElements(true);
    });

    BsonClassMap.RegisterClassMap<DomainUrlEntity>(cm =>
    {
      cm.AutoMap();
      cm.SetIgnoreExtraElements(true);
    });
  }

  private static void RegisterRAGDocument()
  {
    BsonClassMap.RegisterClassMap<RAGDocument>(cm =>
    {
      cm.AutoMap();
      cm.MapIdMember(d => d.Id).SetSerializer(new FlexibleGuidSerializer());
      cm.SetIgnoreExtraElements(true);
    });
  }

  private static void RegisterRAGFolderSource()
  {
    BsonClassMap.RegisterClassMap<RAGFolderSource>(cm =>
    {
      cm.AutoMap();
      cm.MapIdMember(d => d.Id).SetSerializer(new FlexibleGuidSerializer());
      cm.SetIgnoreExtraElements(true);
    });
  }

  private static void RegisterKnowledgeDocuments()
  {
    BsonClassMap.RegisterClassMap<KnowledgeMemoryDocumentBase>(cm =>
    {
      cm.AutoMap();
      cm.MapIdMember(d => d.Id).SetSerializer(new FlexibleGuidSerializer());
      cm.SetIgnoreExtraElements(true);
    });



    BsonClassMap.RegisterClassMap<ExecutionMemoryDocument>(cm =>
    {
      cm.AutoMap();
      cm.GetMemberMap(d => d.ExecutionId).SetSerializer(new FlexibleGuidSerializer());
      cm.GetMemberMap(d => d.WorkflowId).SetSerializer(new FlexibleGuidSerializer());
      cm.SetIgnoreExtraElements(true);
    });

    BsonClassMap.RegisterClassMap<RagEvalQuestionDocument>(cm =>
    {
      cm.AutoMap();
      cm.MapIdMember(d => d.Id).SetSerializer(new FlexibleGuidSerializer());
      cm.SetIgnoreExtraElements(true);
    });

    BsonClassMap.RegisterClassMap<RagEvalRunDocument>(cm =>
    {
      cm.AutoMap();
      cm.MapIdMember(d => d.Id).SetSerializer(new FlexibleGuidSerializer());
      cm.SetIgnoreExtraElements(true);
    });

    BsonClassMap.RegisterClassMap<RagEvalRunTotals>(cm =>
    {
      cm.AutoMap();
      cm.SetIgnoreExtraElements(true);
    });

    BsonClassMap.RegisterClassMap<RagEvalQuestionRunResult>(cm =>
    {
      cm.AutoMap();
      cm.GetMemberMap(d => d.QuestionId).SetSerializer(new FlexibleGuidSerializer());
      cm.SetIgnoreExtraElements(true);
    });
  }
}

#region Serializers

internal class AgentIdSerializer : SerializerBase<AgentId>
{
  public override AgentId Deserialize(BsonDeserializationContext ctx, BsonDeserializationArgs args)
  {
    var bsonType = ctx.Reader.GetCurrentBsonType();
    if (bsonType == BsonType.Null) { ctx.Reader.ReadNull(); return null!; }
    return bsonType == BsonType.Binary
      ? new(BsonGuidReader.Read(ctx.Reader.ReadBinaryData()))
      : new(Guid.Parse(ctx.Reader.ReadString()));
  }

  public override void Serialize(BsonSerializationContext ctx, BsonSerializationArgs args, AgentId value)
  {
    if (value is null) { ctx.Writer.WriteNull(); return; }
    ctx.Writer.WriteBinaryData(new BsonBinaryData(value.Value, GuidRepresentation.CSharpLegacy));
  }
}

internal class AiProviderIdSerializer : SerializerBase<AiProviderId>
{
  public override AiProviderId Deserialize(BsonDeserializationContext ctx, BsonDeserializationArgs args)
  {
    var bsonType = ctx.Reader.GetCurrentBsonType();
    if (bsonType == BsonType.Null) { ctx.Reader.ReadNull(); return null!; }
    return bsonType == BsonType.Binary
      ? new(BsonGuidReader.Read(ctx.Reader.ReadBinaryData()))
      : new(Guid.Parse(ctx.Reader.ReadString()));
  }

  public override void Serialize(BsonSerializationContext ctx, BsonSerializationArgs args, AiProviderId value)
  {
    if (value is null) { ctx.Writer.WriteNull(); return; }
    ctx.Writer.WriteBinaryData(new BsonBinaryData(value.Value, GuidRepresentation.CSharpLegacy));
  }
}

internal class PrerequisiteIdSerializer : SerializerBase<PrerequisiteId>
{
  public override PrerequisiteId Deserialize(BsonDeserializationContext ctx, BsonDeserializationArgs args)
  {
    var bsonType = ctx.Reader.GetCurrentBsonType();
    if (bsonType == BsonType.Null) { ctx.Reader.ReadNull(); return null!; }
    return bsonType == BsonType.Binary
      ? new(BsonGuidReader.Read(ctx.Reader.ReadBinaryData()))
      : new(Guid.Parse(ctx.Reader.ReadString()));
  }

  public override void Serialize(BsonSerializationContext ctx, BsonSerializationArgs args, PrerequisiteId value)
  {
    if (value is null) { ctx.Writer.WriteNull(); return; }
    ctx.Writer.WriteBinaryData(new BsonBinaryData(value.Value, GuidRepresentation.CSharpLegacy));
  }
}

internal class AiModelIdSerializer : SerializerBase<AiModelId>
{
  public override AiModelId Deserialize(BsonDeserializationContext ctx, BsonDeserializationArgs args)
  {
    var bsonType = ctx.Reader.GetCurrentBsonType();
    if (bsonType == BsonType.Null) { ctx.Reader.ReadNull(); return null!; }
    return bsonType == BsonType.Binary
      ? new(BsonGuidReader.Read(ctx.Reader.ReadBinaryData()))
      : new(Guid.Parse(ctx.Reader.ReadString()));
  }

  public override void Serialize(BsonSerializationContext ctx, BsonSerializationArgs args, AiModelId value)
  {
    if (value is null) { ctx.Writer.WriteNull(); return; }
    ctx.Writer.WriteBinaryData(new BsonBinaryData(value.Value, GuidRepresentation.CSharpLegacy));
  }
}

internal class WorkflowIdSerializer : SerializerBase<WorkflowId>
{
  public override WorkflowId Deserialize(BsonDeserializationContext ctx, BsonDeserializationArgs args)
  {
    var bsonType = ctx.Reader.GetCurrentBsonType();
    return bsonType == BsonType.Binary
      ? new(BsonGuidReader.Read(ctx.Reader.ReadBinaryData()))
      : new(Guid.Parse(ctx.Reader.ReadString()));
  }

  public override void Serialize(BsonSerializationContext ctx, BsonSerializationArgs args, WorkflowId value)
    => ctx.Writer.WriteBinaryData(new BsonBinaryData(value.Value, GuidRepresentation.CSharpLegacy));
}

internal class ActivityIdSerializer : SerializerBase<ActivityId>
{
  public override ActivityId Deserialize(BsonDeserializationContext ctx, BsonDeserializationArgs args)
  {
    var bsonType = ctx.Reader.GetCurrentBsonType();
    return bsonType == BsonType.Binary
      ? new(BsonGuidReader.Read(ctx.Reader.ReadBinaryData()))
      : new(Guid.Parse(ctx.Reader.ReadString()));
  }

  public override void Serialize(BsonSerializationContext ctx, BsonSerializationArgs args, ActivityId value)
    => ctx.Writer.WriteBinaryData(new BsonBinaryData(value.Value, GuidRepresentation.CSharpLegacy));
}

internal class UserIdSerializer : SerializerBase<UserId>
{
  public override UserId Deserialize(BsonDeserializationContext ctx, BsonDeserializationArgs args)
  {
    var bsonType = ctx.Reader.GetCurrentBsonType();
    return bsonType == BsonType.Binary
      ? new(BsonGuidReader.Read(ctx.Reader.ReadBinaryData()))
      : new(Guid.Parse(ctx.Reader.ReadString()));
  }

  public override void Serialize(BsonSerializationContext ctx, BsonSerializationArgs args, UserId value)
    => ctx.Writer.WriteBinaryData(new BsonBinaryData(value.Value, GuidRepresentation.CSharpLegacy));
}

internal class SkillIdSerializer : SerializerBase<SkillId>
{
  public override SkillId Deserialize(BsonDeserializationContext ctx, BsonDeserializationArgs args)
  {
    var bsonType = ctx.Reader.GetCurrentBsonType();
    return bsonType == BsonType.Binary
      ? new(BsonGuidReader.Read(ctx.Reader.ReadBinaryData()))
      : new(Guid.Parse(ctx.Reader.ReadString()));
  }

  public override void Serialize(BsonSerializationContext ctx, BsonSerializationArgs args, SkillId value)
    => ctx.Writer.WriteBinaryData(new BsonBinaryData(value.Value, GuidRepresentation.CSharpLegacy));
}

internal class MemoryIdSerializer : SerializerBase<MemoryId>
{
  public override MemoryId Deserialize(BsonDeserializationContext ctx, BsonDeserializationArgs args)
  {
    var bsonType = ctx.Reader.GetCurrentBsonType();
    return bsonType == BsonType.Binary
      ? new(BsonGuidReader.Read(ctx.Reader.ReadBinaryData()))
      : new(Guid.Parse(ctx.Reader.ReadString()));
  }

  public override void Serialize(BsonSerializationContext ctx, BsonSerializationArgs args, MemoryId value)
    => ctx.Writer.WriteBinaryData(new BsonBinaryData(value.Value, GuidRepresentation.CSharpLegacy));
}

internal class CatalogFileIdSerializer : SerializerBase<CatalogFileId>
{
  public override CatalogFileId Deserialize(BsonDeserializationContext ctx, BsonDeserializationArgs args)
  {
    var bsonType = ctx.Reader.GetCurrentBsonType();
    return bsonType == BsonType.Binary
      ? new(BsonGuidReader.Read(ctx.Reader.ReadBinaryData()))
      : new(Guid.Parse(ctx.Reader.ReadString()));
  }

  public override void Serialize(BsonSerializationContext ctx, BsonSerializationArgs args, CatalogFileId value)
    => ctx.Writer.WriteBinaryData(new BsonBinaryData(value.Value, GuidRepresentation.CSharpLegacy));
}

internal class PromptTemplateIdSerializer : SerializerBase<PromptTemplateId>
{
  public override PromptTemplateId Deserialize(BsonDeserializationContext ctx, BsonDeserializationArgs args)
  {
    var bsonType = ctx.Reader.GetCurrentBsonType();
    return bsonType == BsonType.Binary
      ? new(BsonGuidReader.Read(ctx.Reader.ReadBinaryData()))
      : new(Guid.Parse(ctx.Reader.ReadString()));
  }

  public override void Serialize(BsonSerializationContext ctx, BsonSerializationArgs args, PromptTemplateId value)
    => ctx.Writer.WriteBinaryData(new BsonBinaryData(value.Value, GuidRepresentation.CSharpLegacy));
}

/// <summary>Serializa <see cref="PromptFormId"/> como binario CSharpLegacy, no
/// mesmo formato que a migration M181 gravou em `agents.promptFormId`. Trata
/// null explicitamente porque em `Agent` a forma e opcional: null significa que
/// o agente ainda usa o caminho antigo (RIC-213).</summary>
internal class SharedInstructionIdSerializer : SerializerBase<SharedInstructionId>
{
  public override SharedInstructionId Deserialize(BsonDeserializationContext ctx, BsonDeserializationArgs args)
  {
    var bsonType = ctx.Reader.GetCurrentBsonType();
    if (bsonType == BsonType.Null)
    {
      ctx.Reader.ReadNull();
      return null!;
    }

    return bsonType == BsonType.Binary
      ? new(BsonGuidReader.Read(ctx.Reader.ReadBinaryData()))
      : new(Guid.Parse(ctx.Reader.ReadString()));
  }

  public override void Serialize(
    BsonSerializationContext ctx, BsonSerializationArgs args, SharedInstructionId value)
  {
    if (value is null)
    {
      ctx.Writer.WriteNull();
      return;
    }

    ctx.Writer.WriteBinaryData(new BsonBinaryData(value.Value, GuidRepresentation.CSharpLegacy));
  }
}

internal class PromptFormIdSerializer : SerializerBase<PromptFormId>
{
  public override PromptFormId Deserialize(BsonDeserializationContext ctx, BsonDeserializationArgs args)
  {
    var bsonType = ctx.Reader.GetCurrentBsonType();
    if (bsonType == BsonType.Null)
    {
      ctx.Reader.ReadNull();
      return null!;
    }

    return bsonType == BsonType.Binary
      ? new(BsonGuidReader.Read(ctx.Reader.ReadBinaryData()))
      : new(Guid.Parse(ctx.Reader.ReadString()));
  }

  public override void Serialize(BsonSerializationContext ctx, BsonSerializationArgs args, PromptFormId value)
  {
    if (value is null)
    {
      ctx.Writer.WriteNull();
      return;
    }

    ctx.Writer.WriteBinaryData(new BsonBinaryData(value.Value, GuidRepresentation.CSharpLegacy));
  }
}

internal class ToolIdSerializer : SerializerBase<ToolId>
{
  public override ToolId Deserialize(BsonDeserializationContext ctx, BsonDeserializationArgs args)
  {
    var bsonType = ctx.Reader.GetCurrentBsonType();
    if (bsonType == BsonType.Null) { ctx.Reader.ReadNull(); return null!; }
    return bsonType == BsonType.Binary
      ? new(BsonGuidReader.Read(ctx.Reader.ReadBinaryData()))
      : new(Guid.Parse(ctx.Reader.ReadString()));
  }

  public override void Serialize(BsonSerializationContext ctx, BsonSerializationArgs args, ToolId value)
  {
    if (value is null) { ctx.Writer.WriteNull(); return; }
    ctx.Writer.WriteBinaryData(new BsonBinaryData(value.Value, GuidRepresentation.CSharpLegacy));
  }
}

internal class McpServerIdSerializer : SerializerBase<McpServerId>
{
  public override McpServerId Deserialize(BsonDeserializationContext ctx, BsonDeserializationArgs args)
  {
    var bsonType = ctx.Reader.GetCurrentBsonType();
    if (bsonType == BsonType.Null) { ctx.Reader.ReadNull(); return null!; }
    return bsonType == BsonType.Binary
      ? new(BsonGuidReader.Read(ctx.Reader.ReadBinaryData()))
      : new(Guid.Parse(ctx.Reader.ReadString()));
  }

  public override void Serialize(BsonSerializationContext ctx, BsonSerializationArgs args, McpServerId value)
  {
    if (value is null) { ctx.Writer.WriteNull(); return; }
    ctx.Writer.WriteBinaryData(new BsonBinaryData(value.Value, GuidRepresentation.CSharpLegacy));
  }
}

internal class McpToolIdSerializer : SerializerBase<McpToolId>
{
  public override McpToolId Deserialize(BsonDeserializationContext ctx, BsonDeserializationArgs args)
  {
    var bsonType = ctx.Reader.GetCurrentBsonType();
    if (bsonType == BsonType.Null) { ctx.Reader.ReadNull(); return null!; }
    return bsonType == BsonType.Binary
      ? new(BsonGuidReader.Read(ctx.Reader.ReadBinaryData()))
      : new(Guid.Parse(ctx.Reader.ReadString()));
  }

  public override void Serialize(BsonSerializationContext ctx, BsonSerializationArgs args, McpToolId value)
  {
    if (value is null) { ctx.Writer.WriteNull(); return; }
    ctx.Writer.WriteBinaryData(new BsonBinaryData(value.Value, GuidRepresentation.CSharpLegacy));
  }
}

internal class AgentInstructionIdSerializer : SerializerBase<AgentInstructionId>
{
  public override AgentInstructionId Deserialize(BsonDeserializationContext ctx, BsonDeserializationArgs args)
  {
    var bsonType = ctx.Reader.GetCurrentBsonType();
    return bsonType == BsonType.Binary
      ? new(BsonGuidReader.Read(ctx.Reader.ReadBinaryData()))
      : new(Guid.Parse(ctx.Reader.ReadString()));
  }

  public override void Serialize(BsonSerializationContext ctx, BsonSerializationArgs args, AgentInstructionId value)
    => ctx.Writer.WriteBinaryData(new BsonBinaryData(value.Value, GuidRepresentation.CSharpLegacy));
}

internal class AgentSkillIdSerializer : SerializerBase<AgentSkillId>
{
  public override AgentSkillId Deserialize(BsonDeserializationContext ctx, BsonDeserializationArgs args)
  {
    var bsonType = ctx.Reader.GetCurrentBsonType();
    return bsonType == BsonType.Binary
      ? new(BsonGuidReader.Read(ctx.Reader.ReadBinaryData()))
      : new(Guid.Parse(ctx.Reader.ReadString()));
  }

  public override void Serialize(BsonSerializationContext ctx, BsonSerializationArgs args, AgentSkillId value)
    => ctx.Writer.WriteBinaryData(new BsonBinaryData(value.Value, GuidRepresentation.CSharpLegacy));
}

internal class WorkflowStepIdSerializer : SerializerBase<WorkflowStepId>
{
  public override WorkflowStepId Deserialize(BsonDeserializationContext ctx, BsonDeserializationArgs args)
  {
    var bsonType = ctx.Reader.GetCurrentBsonType();
    if (bsonType == BsonType.Null) { ctx.Reader.ReadNull(); return null!; }
    return bsonType == BsonType.Binary
      ? new(BsonGuidReader.Read(ctx.Reader.ReadBinaryData()))
      : new(Guid.Parse(ctx.Reader.ReadString()));
  }

  public override void Serialize(BsonSerializationContext ctx, BsonSerializationArgs args, WorkflowStepId value)
  {
    if (value is null) { ctx.Writer.WriteNull(); return; }
    ctx.Writer.WriteBinaryData(new BsonBinaryData(value.Value, GuidRepresentation.CSharpLegacy));
  }
}

internal class AuditLogIdSerializer : SerializerBase<AuditLogId>
{
  public override AuditLogId Deserialize(BsonDeserializationContext ctx, BsonDeserializationArgs args)
  {
    var bsonType = ctx.Reader.GetCurrentBsonType();
    return bsonType == BsonType.Binary
      ? new(BsonGuidReader.Read(ctx.Reader.ReadBinaryData()))
      : new(Guid.Parse(ctx.Reader.ReadString()));
  }

  public override void Serialize(BsonSerializationContext ctx, BsonSerializationArgs args, AuditLogId value)
    => ctx.Writer.WriteBinaryData(new BsonBinaryData(value.Value, GuidRepresentation.CSharpLegacy));
}

internal class SemanticVersionSerializer : SerializerBase<SemanticVersion>
{
  public override SemanticVersion Deserialize(BsonDeserializationContext ctx, BsonDeserializationArgs args)
  {
    var bsonType = ctx.Reader.GetCurrentBsonType();
    if (bsonType == BsonType.Document)
    {
      var doc = BsonDocumentSerializer.Instance.Deserialize(ctx, args);
      return new SemanticVersion(doc["major"].AsInt32, doc["minor"].AsInt32, doc["patch"].AsInt32);
    }
    var parts = ctx.Reader.ReadString().Split('.');
    return new SemanticVersion(int.Parse(parts[0]), int.Parse(parts[1]), int.Parse(parts[2]));
  }

  public override void Serialize(BsonSerializationContext ctx, BsonSerializationArgs args, SemanticVersion value)
  {
    ctx.Writer.WriteStartDocument();
    ctx.Writer.WriteName("major"); ctx.Writer.WriteInt32(value.Major);
    ctx.Writer.WriteName("minor"); ctx.Writer.WriteInt32(value.Minor);
    ctx.Writer.WriteName("patch"); ctx.Writer.WriteInt32(value.Patch);
    ctx.Writer.WriteEndDocument();
  }
}

internal class TemperatureSerializer : SerializerBase<Temperature>
{
  public override Temperature Deserialize(BsonDeserializationContext ctx, BsonDeserializationArgs args)
  {
    var bsonType = ctx.Reader.GetCurrentBsonType();
    var value = bsonType switch
    {
      BsonType.Double => (decimal)ctx.Reader.ReadDouble(),
      BsonType.Decimal128 => Decimal128.ToDecimal(ctx.Reader.ReadDecimal128()),
      BsonType.Int32 => ctx.Reader.ReadInt32(),
      _ => (decimal)ctx.Reader.ReadDouble()
    };
    return new Temperature(value);
  }

  public override void Serialize(BsonSerializationContext ctx, BsonSerializationArgs args, Temperature value)
    => ctx.Writer.WriteDouble((double)value.Value);
}

internal class MaxTokensSerializer : SerializerBase<MaxTokens>
{
  public override MaxTokens Deserialize(BsonDeserializationContext ctx, BsonDeserializationArgs args)
  {
    var bsonType = ctx.Reader.GetCurrentBsonType();
    var value = bsonType switch
    {
      BsonType.Int32 => ctx.Reader.ReadInt32(),
      BsonType.Int64 => (int)ctx.Reader.ReadInt64(),
      BsonType.Double => (int)ctx.Reader.ReadDouble(),
      _ => ctx.Reader.ReadInt32()
    };
    return new MaxTokens(value);
  }

  public override void Serialize(BsonSerializationContext ctx, BsonSerializationArgs args, MaxTokens value)
    => ctx.Writer.WriteInt32(value.Value);
}

internal class ModelNameSerializer : SerializerBase<ModelName>
{
  public override ModelName Deserialize(BsonDeserializationContext ctx, BsonDeserializationArgs args)
    => new(ctx.Reader.ReadString());

  public override void Serialize(BsonSerializationContext ctx, BsonSerializationArgs args, ModelName value)
    => ctx.Writer.WriteString(value.Value);
}

internal class ProjectIdSerializer : SerializerBase<ProjectId>
{
  public override ProjectId Deserialize(BsonDeserializationContext ctx, BsonDeserializationArgs args)
  {
    var bsonType = ctx.Reader.GetCurrentBsonType();
    if (bsonType == BsonType.Null) { ctx.Reader.ReadNull(); return null!; }
    return bsonType == BsonType.Binary
      ? new(BsonGuidReader.Read(ctx.Reader.ReadBinaryData()))
      : new(Guid.Parse(ctx.Reader.ReadString()));
  }

  public override void Serialize(BsonSerializationContext ctx, BsonSerializationArgs args, ProjectId value)
  {
    if (value is null) { ctx.Writer.WriteNull(); return; }
    ctx.Writer.WriteBinaryData(new BsonBinaryData(value.Value, GuidRepresentation.CSharpLegacy));
  }
}

internal class AgentToolIdSerializer : SerializerBase<AgentToolId>
{
  public override AgentToolId Deserialize(BsonDeserializationContext ctx, BsonDeserializationArgs args)
  {
    var bsonType = ctx.Reader.GetCurrentBsonType();
    if (bsonType == BsonType.Null) { ctx.Reader.ReadNull(); return null!; }
    return bsonType == BsonType.Binary
      ? new(BsonGuidReader.Read(ctx.Reader.ReadBinaryData()))
      : new(Guid.Parse(ctx.Reader.ReadString()));
  }

  public override void Serialize(BsonSerializationContext ctx, BsonSerializationArgs args, AgentToolId value)
  {
    if (value is null) { ctx.Writer.WriteNull(); return; }
    ctx.Writer.WriteBinaryData(new BsonBinaryData(value.Value, GuidRepresentation.CSharpLegacy));
  }
}

internal class SquadIdSerializer : SerializerBase<SquadId>
{
  public override SquadId Deserialize(BsonDeserializationContext ctx, BsonDeserializationArgs args)
  {
    var bsonType = ctx.Reader.GetCurrentBsonType();
    if (bsonType == BsonType.Null) { ctx.Reader.ReadNull(); return null!; }
    return bsonType == BsonType.Binary
      ? new(BsonGuidReader.Read(ctx.Reader.ReadBinaryData()))
      : new(Guid.Parse(ctx.Reader.ReadString()));
  }

  public override void Serialize(BsonSerializationContext ctx, BsonSerializationArgs args, SquadId value)
  {
    if (value is null) { ctx.Writer.WriteNull(); return; }
    ctx.Writer.WriteBinaryData(new BsonBinaryData(value.Value, GuidRepresentation.CSharpLegacy));
  }
}

internal class SubProjectIdSerializer : SerializerBase<SubProjectId>
{
  public override SubProjectId Deserialize(BsonDeserializationContext ctx, BsonDeserializationArgs args)
  {
    var bsonType = ctx.Reader.GetCurrentBsonType();
    if (bsonType == BsonType.Null) { ctx.Reader.ReadNull(); return null!; }
    return bsonType == BsonType.Binary
      ? new(BsonGuidReader.Read(ctx.Reader.ReadBinaryData()))
      : new(Guid.Parse(ctx.Reader.ReadString()));
  }

  public override void Serialize(BsonSerializationContext ctx, BsonSerializationArgs args, SubProjectId value)
  {
    if (value is null) { ctx.Writer.WriteNull(); return; }
    ctx.Writer.WriteBinaryData(new BsonBinaryData(value.Value, GuidRepresentation.CSharpLegacy));
  }
}

internal class SubProjectInstructionIdSerializer : SerializerBase<SubProjectInstructionId>
{
  public override SubProjectInstructionId Deserialize(BsonDeserializationContext ctx, BsonDeserializationArgs args)
  {
    var bsonType = ctx.Reader.GetCurrentBsonType();
    return bsonType == BsonType.Binary
      ? new(BsonGuidReader.Read(ctx.Reader.ReadBinaryData()))
      : new(Guid.Parse(ctx.Reader.ReadString()));
  }

  public override void Serialize(BsonSerializationContext ctx, BsonSerializationArgs args, SubProjectInstructionId value)
    => ctx.Writer.WriteBinaryData(new BsonBinaryData(value.Value, GuidRepresentation.CSharpLegacy));
}

internal class SubProjectDiagramIdSerializer : SerializerBase<SubProjectDiagramId>
{
  public override SubProjectDiagramId Deserialize(BsonDeserializationContext ctx, BsonDeserializationArgs args)
  {
    var bsonType = ctx.Reader.GetCurrentBsonType();
    return bsonType == BsonType.Binary
      ? new(BsonGuidReader.Read(ctx.Reader.ReadBinaryData()))
      : new(Guid.Parse(ctx.Reader.ReadString()));
  }

  public override void Serialize(BsonSerializationContext ctx, BsonSerializationArgs args, SubProjectDiagramId value)
    => ctx.Writer.WriteBinaryData(new BsonBinaryData(value.Value, GuidRepresentation.CSharpLegacy));
}

internal class TechnologyIdSerializer : SerializerBase<TechnologyId>
{
  public override TechnologyId Deserialize(BsonDeserializationContext ctx, BsonDeserializationArgs args)
  {
    var bsonType = ctx.Reader.GetCurrentBsonType();
    if (bsonType == BsonType.Null) { ctx.Reader.ReadNull(); return null!; }
    return bsonType == BsonType.Binary
      ? new(BsonGuidReader.Read(ctx.Reader.ReadBinaryData()))
      : new(Guid.Parse(ctx.Reader.ReadString()));
  }

  public override void Serialize(BsonSerializationContext ctx, BsonSerializationArgs args, TechnologyId value)
  {
    if (value is null) { ctx.Writer.WriteNull(); return; }
    ctx.Writer.WriteBinaryData(new BsonBinaryData(value.Value, GuidRepresentation.CSharpLegacy));
  }
}

internal class CatalogFamilyIdSerializer : SerializerBase<CatalogFamilyId>
{
  public override CatalogFamilyId Deserialize(BsonDeserializationContext ctx, BsonDeserializationArgs args)
  {
    var bsonType = ctx.Reader.GetCurrentBsonType();
    if (bsonType == BsonType.Null) { ctx.Reader.ReadNull(); return null!; }
    return bsonType == BsonType.Binary
      ? new(BsonGuidReader.Read(ctx.Reader.ReadBinaryData()))
      : new(Guid.Parse(ctx.Reader.ReadString()));
  }

  public override void Serialize(BsonSerializationContext ctx, BsonSerializationArgs args, CatalogFamilyId value)
  {
    if (value is null) { ctx.Writer.WriteNull(); return; }
    ctx.Writer.WriteBinaryData(new BsonBinaryData(value.Value, GuidRepresentation.CSharpLegacy));
  }
}

internal class RoleIdSerializer : SerializerBase<RoleId>
{
  public override RoleId Deserialize(BsonDeserializationContext ctx, BsonDeserializationArgs args)
  {
    var bsonType = ctx.Reader.GetCurrentBsonType();
    if (bsonType == BsonType.Null) { ctx.Reader.ReadNull(); return null!; }
    return bsonType == BsonType.Binary
      ? new(BsonGuidReader.Read(ctx.Reader.ReadBinaryData()))
      : new(Guid.Parse(ctx.Reader.ReadString()));
  }

  public override void Serialize(BsonSerializationContext ctx, BsonSerializationArgs args, RoleId value)
  {
    if (value is null) { ctx.Writer.WriteNull(); return; }
    ctx.Writer.WriteBinaryData(new BsonBinaryData(value.Value, GuidRepresentation.CSharpLegacy));
  }
}

internal class DomainIdSerializer : SerializerBase<DomainId>
{
  public override DomainId Deserialize(BsonDeserializationContext ctx, BsonDeserializationArgs args)
  {
    var bsonType = ctx.Reader.GetCurrentBsonType();
    return bsonType == BsonType.Binary
      ? new(BsonGuidReader.Read(ctx.Reader.ReadBinaryData()))
      : new(Guid.Parse(ctx.Reader.ReadString()));
  }

  public override void Serialize(BsonSerializationContext ctx, BsonSerializationArgs args, DomainId value)
    => ctx.Writer.WriteBinaryData(new BsonBinaryData(value.Value, GuidRepresentation.CSharpLegacy));
}

internal class DomainUrlIdSerializer : SerializerBase<DomainUrlId>
{
  public override DomainUrlId Deserialize(BsonDeserializationContext ctx, BsonDeserializationArgs args)
  {
    var bsonType = ctx.Reader.GetCurrentBsonType();
    return bsonType == BsonType.Binary
      ? new(BsonGuidReader.Read(ctx.Reader.ReadBinaryData()))
      : new(Guid.Parse(ctx.Reader.ReadString()));
  }

  public override void Serialize(BsonSerializationContext ctx, BsonSerializationArgs args, DomainUrlId value)
    => ctx.Writer.WriteBinaryData(new BsonBinaryData(value.Value, GuidRepresentation.CSharpLegacy));
}

internal class NotificationIdSerializer : SerializerBase<NotificationId>
{
  public override NotificationId Deserialize(BsonDeserializationContext ctx, BsonDeserializationArgs args)
  {
    var bsonType = ctx.Reader.GetCurrentBsonType();
    return bsonType == BsonType.Binary
      ? new(BsonGuidReader.Read(ctx.Reader.ReadBinaryData()))
      : new(Guid.Parse(ctx.Reader.ReadString()));
  }

  public override void Serialize(BsonSerializationContext ctx, BsonSerializationArgs args, NotificationId value)
    => ctx.Writer.WriteBinaryData(new BsonBinaryData(value.Value, GuidRepresentation.CSharpLegacy));
}

internal class BootstrapDocumentIdSerializer : SerializerBase<BootstrapDocumentId>
{
  public override BootstrapDocumentId Deserialize(BsonDeserializationContext ctx, BsonDeserializationArgs args)
  {
    var bsonType = ctx.Reader.GetCurrentBsonType();
    return bsonType == BsonType.Binary
      ? new(BsonGuidReader.Read(ctx.Reader.ReadBinaryData()))
      : new(Guid.Parse(ctx.Reader.ReadString()));
  }

  public override void Serialize(BsonSerializationContext ctx, BsonSerializationArgs args, BootstrapDocumentId value)
    => ctx.Writer.WriteBinaryData(new BsonBinaryData(value.Value, GuidRepresentation.CSharpLegacy));
}

internal class AccessRequestIdSerializer : SerializerBase<AccessRequestId>
{
  public override AccessRequestId Deserialize(BsonDeserializationContext ctx, BsonDeserializationArgs args)
  {
    var bsonType = ctx.Reader.GetCurrentBsonType();
    if (bsonType == BsonType.Null) { ctx.Reader.ReadNull(); return null!; }
    return bsonType == BsonType.Binary
      ? new(BsonGuidReader.Read(ctx.Reader.ReadBinaryData()))
      : new(Guid.Parse(ctx.Reader.ReadString()));
  }

  public override void Serialize(BsonSerializationContext ctx, BsonSerializationArgs args, AccessRequestId value)
  {
    if (value is null) { ctx.Writer.WriteNull(); return; }
    ctx.Writer.WriteBinaryData(new BsonBinaryData(value.Value, GuidRepresentation.CSharpLegacy));
  }
}

internal static class BsonGuidReader
{
  public static Guid Read(BsonBinaryData value)
  {
    try
    {
      return value.ToGuid(GuidRepresentation.CSharpLegacy);
    }
    catch (InvalidOperationException)
    {
      try
      {
        return value.ToGuid(GuidRepresentation.Standard);
      }
      catch (InvalidOperationException)
      {
        return value.ToGuid();
      }
    }
  }
}

internal class FlexibleGuidSerializer : SerializerBase<Guid>
{
  public override Guid Deserialize(BsonDeserializationContext ctx, BsonDeserializationArgs args)
  {
    var bsonType = ctx.Reader.GetCurrentBsonType();
    return bsonType switch
    {
      BsonType.Binary => BsonGuidReader.Read(ctx.Reader.ReadBinaryData()),
      BsonType.String => ParseFlexible(ctx.Reader.ReadString()),
      BsonType.Null => ReadNullAsEmpty(ctx),
      _ => ParseFlexible(ctx.Reader.ReadString())
    };
  }

  public override void Serialize(BsonSerializationContext ctx, BsonSerializationArgs args, Guid value)
    => ctx.Writer.WriteBinaryData(new BsonBinaryData(value, GuidRepresentation.CSharpLegacy));

  private static Guid ParseFlexible(string value)
    => Guid.TryParse(value, out var guid) ? guid : Guid.Empty;

  private static Guid ReadNullAsEmpty(BsonDeserializationContext ctx)
  {
    ctx.Reader.ReadNull();
    return Guid.Empty;
  }
}

#endregion
