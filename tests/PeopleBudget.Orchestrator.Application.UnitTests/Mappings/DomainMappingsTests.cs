using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.Aggregates.Agent;
using PeopleBudget.Orchestrator.Domain.Aggregates.Audit;
using PeopleBudget.Orchestrator.Domain.Aggregates.Project;
using PeopleBudget.Orchestrator.Domain.Aggregates.Skill;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using RoleAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Role.Role;
using SquadAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Squad.Squad;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Mappings;

// Cobre as extensoes ToDto() de DomainMappings.cs (Agent/Skill/Workflow/Project/
// SubProject/User/UserSettings/Audit), incluindo colecoes-filhas, ordenacao e
// ramos null vs preenchido.
public class DomainMappingsTests
{
  // ── AgentMappings ─────────────────────────────────────────────────────────

  [Fact]
  public void Agent_ToDto_MapsScalarsChildrenAndOrdersInstructions()
  {
    var actor = Guid.NewGuid();
    var agent = Agent.Create("Arquiteto", "Desenha a solucao.", actor);
    agent.AddInstruction("B", "segundo", 2);
    agent.AddInstruction("A", "primeiro", 1);
    var skillId = new SkillId(Guid.NewGuid());
    agent.AssignSkill(skillId);
    var toolId = ToolId.CreateNew();
    agent.AssignTool(toolId);
    var subAgentId = new AgentId(Guid.NewGuid());
    agent.AddSubAgent(subAgentId);

    var dto = agent.ToDto();

    Assert.Equal(agent.Id.Value.ToString(), dto.Id);
    Assert.Equal("Arquiteto", dto.Name);
    Assert.Equal("Desenha a solucao.", dto.Description);
    Assert.True(dto.IsActive);
    Assert.Equal(actor.ToString(), dto.CreatedBy);
    // Instructions ordenadas por Order (1 antes de 2).
    Assert.Equal(2, dto.Instructions.Count);
    Assert.Equal("primeiro", dto.Instructions[0].Content);
    Assert.Equal(1, dto.Instructions[0].Order);
    Assert.Equal("segundo", dto.Instructions[1].Content);
    // Skills.
    Assert.Single(dto.Skills);
    Assert.Equal(skillId.Value.ToString(), dto.Skills[0].SkillId);
    Assert.True(dto.Skills[0].IsActive);
    // Tools.
    Assert.NotNull(dto.Tools);
    Assert.Single(dto.Tools!);
    Assert.Equal(toolId.Value.ToString(), dto.Tools![0].ToolId);
    // SubAgents.
    Assert.Single(dto.SubAgentIds);
    Assert.Equal(subAgentId.Value.ToString(), dto.SubAgentIds[0]);
  }

  // ── SkillMappings ─────────────────────────────────────────────────────────

  [Fact]
  public void Skill_ToDto_WithDisplayNameContentAndParameters_MapsAllFields()
  {
    var actor = Guid.NewGuid();
    // Pos-refactor: Skill nao tem mais HandlerType; carrega DisplayName + Content
    // (SKILL.md). O binding MCP continua no aggregate mas NAO e exposto no DTO.
    var skill = Skill.Create("Buscar TDN", "Consulta base.", ESkillCategory.Knowledge, actor, "conteudo", "Buscar");
    skill.AddParameter("path", "string", required: true, defaultValue: "/", description: "caminho");

    var dto = skill.ToDto();

    Assert.Equal(skill.Id.Value.ToString(), dto.Id);
    Assert.Equal("Buscar TDN", dto.Name);
    Assert.Equal("Buscar", dto.DisplayName);
    Assert.Equal(ESkillCategory.Knowledge, dto.Category);
    Assert.Equal("conteudo", dto.Content);
    Assert.True(dto.IsActive);
    Assert.Equal(actor.ToString(), dto.CreatedBy);
    Assert.Single(dto.Parameters);
    Assert.Equal("path", dto.Parameters[0].Name);
    Assert.Equal("string", dto.Parameters[0].Type);
    Assert.True(dto.Parameters[0].Required);
    Assert.Equal("/", dto.Parameters[0].DefaultValue);
    Assert.Equal("caminho", dto.Parameters[0].Description);
  }

  [Fact]
  public void Skill_ToDto_WithoutContentOrParameters_MapsNullsAndEmpty()
  {
    var skill = Skill.Create("simples", "desc", ESkillCategory.VCS, Guid.NewGuid());

    var dto = skill.ToDto();

    Assert.Null(dto.DisplayName);
    Assert.Null(dto.Content);
    Assert.Empty(dto.Parameters);
  }

  // ── WorkflowMappings ──────────────────────────────────────────────────────

  [Fact]
  public void Workflow_ToDto_MapsStepsOrderedAndDerivedApproval()
  {
    var actor = Guid.NewGuid();
    var wf = Workflow.Create("SDD", "desc", EWorkflowType.Simple, EWorkflowContext.Backend, actor, useRAG: true, enableCheckpoints: false);
    wf.AddStep(new AgentId(Guid.NewGuid()), "ProductOwner", order: 2, requiresApproval: true, timeoutMinutes: 15);
    wf.AddStep(new AgentId(Guid.NewGuid()), "Architect", order: 1, requiresApproval: false, timeoutMinutes: 30);

    var dto = wf.ToDto();

    Assert.Equal(wf.Id.Value.ToString(), dto.Id);
    Assert.Equal("SDD", dto.Name);
    Assert.Equal(EWorkflowType.Simple, dto.Type);
    Assert.Equal(EWorkflowContext.Backend, dto.Context);
    Assert.True(dto.RequiresApproval);
    Assert.True(dto.UseRAG);
    Assert.False(dto.EnableCheckpoints);
    Assert.True(dto.IsActive);
    Assert.Equal(actor.ToString(), dto.CreatedBy);
    Assert.Equal(2, dto.Steps.Count);
    // Ordenados por Order.
    Assert.Equal(1, dto.Steps[0].Order);
    Assert.Equal("Architect", dto.Steps[0].AgentName);
    Assert.Equal("ProductOwner", dto.Steps[1].AgentName);
    Assert.True(dto.Steps[1].RequiresApproval);
    Assert.Equal(15, dto.Steps[1].TimeoutMinutes);
    Assert.Equal("Normal", dto.Steps[1].StepType);
    Assert.Null(dto.Steps[1].ConditionalField);
  }

  [Fact]
  public void Workflow_ToDto_NoSteps_HasNoApprovalAndEmptySteps()
  {
    var wf = Workflow.Create("w", "d", EWorkflowType.Middle, EWorkflowContext.General, Guid.NewGuid());

    var dto = wf.ToDto();

    Assert.False(dto.RequiresApproval);
    Assert.Empty(dto.Steps);
  }

  // ── ProjectMappings ───────────────────────────────────────────────────────

  [Fact]
  public void Project_ToDto_MapsScalars()
  {
    var actor = Guid.NewGuid();
    var project = Project.Create("HR", "hr-peoplebudget", "Orquestrador.", actor);

    var dto = project.ToDto();

    Assert.Equal(project.Id.Value.ToString(), dto.Id);
    Assert.Equal("HR", dto.Name);
    Assert.Equal("hr-peoplebudget", dto.Slug);
    Assert.Equal("Orquestrador.", dto.Description);
    Assert.True(dto.IsActive);
    Assert.Equal(actor.ToString(), dto.CreatedBy);
  }

  // ── SubProjectMappings ────────────────────────────────────────────────────

  [Fact]
  public void SubProject_ToDto_Standalone_UsesEmptyProjectIdAndDefaultDisplayName()
  {
    var sub = SubProject.Create("Worker", null, "Servico.", null, null, Guid.NewGuid());

    var dto = sub.ToDto();

    Assert.Equal("Worker", dto.Name);
    // DisplayName cai para Name quando nulo.
    Assert.Equal("Worker", dto.DisplayName);
    // ProjectId transiente nao preenchido => string vazia.
    Assert.Equal(string.Empty, dto.ProjectId);
    Assert.Null(dto.TechnologyId);
    Assert.Null(dto.RepoPath);
    Assert.Empty(dto.Instructions);
    Assert.Empty(dto.Diagrams);
  }

  [Fact]
  public void SubProject_ToDto_AttachedWithChildren_MapsProjectIdAndCollections()
  {
    var actor = Guid.NewGuid();
    var project = Project.Create("HR", "hr", "desc", actor);
    var techId = new TechnologyId(Guid.NewGuid());
    // Mudar de um caminho absoluto para um caminho relativo valido conforme exigido pela modelagem
    var sub = project.AddSubProject("Worker", "Worker Service", "Servico.", techId, "../repo", actor);
    project.AddSubProjectInstruction(sub.Id, "Categoria", "Titulo", "Conteudo", 1);
    project.AddSubProjectDiagram(sub.Id, "Diagrama", "graph TD; A-->B", "mermaid");

    var dto = sub.ToDto();

    Assert.Equal(project.Id.Value.ToString(), dto.ProjectId);
    Assert.Equal("Worker Service", dto.DisplayName);
    Assert.Equal(techId.Value.ToString(), dto.TechnologyId);
    // Verificar o caminho relativo esperado
    Assert.Equal("../repo", dto.RepoPath);
    Assert.Single(dto.Instructions);
    Assert.Equal("Titulo", dto.Instructions[0].Title);
    Assert.Equal("Conteudo", dto.Instructions[0].Content);
    Assert.Single(dto.Diagrams);
    Assert.Equal("Diagrama", dto.Diagrams[0].Name);
    Assert.Equal("mermaid", dto.Diagrams[0].Format);
  }

  // ── UserMappings ──────────────────────────────────────────────────────────

  private static UserProjectMembership NewMembership(RoleId roleId, SquadId squadId)
    => UserProjectMembership.Create(ProjectId.CreateNew(), "User@X.com", "hash", null, "User X", new[] { roleId }, new[] { squadId });

  [Fact]
  public void RoleRefs_And_SquadRefs_Resolved_UseCatalogNames()
  {
    var roleId = RoleId.CreateNew();
    var squadId = SquadId.CreateNew();
    var membership = NewMembership(roleId, squadId);
    var role = RoleAggregate.Create("Administrador", "desc", "#fff", "star", Guid.NewGuid());
    var squad = SquadAggregate.Create("Squad A", "squad-a", "desc", Guid.NewGuid());
    var roles = new Dictionary<Guid, RoleAggregate> { { roleId.Value, role } };
    var squads = new Dictionary<Guid, SquadAggregate> { { squadId.Value, squad } };

    var roleRefs = membership.RoleRefs(roles);
    var squadRefs = membership.SquadRefs(squads);

    Assert.Single(roleRefs);
    Assert.Equal(roleId.Value.ToString(), roleRefs[0].Id);
    Assert.Equal("Administrador", roleRefs[0].Name);
    Assert.Equal("#fff", roleRefs[0].Color);
    Assert.Equal("star", roleRefs[0].Icon);
    Assert.Single(squadRefs);
    Assert.Equal("Squad A", squadRefs[0].Name);
    Assert.Equal("squad-a", squadRefs[0].Slug);
  }

  [Fact]
  public void RoleRefs_And_SquadRefs_Unresolved_FallbackToId()
  {
    var roleId = RoleId.CreateNew();
    var squadId = SquadId.CreateNew();
    var membership = NewMembership(roleId, squadId);

    var roleRefs = membership.RoleRefs(new Dictionary<Guid, RoleAggregate>());
    var squadRefs = membership.SquadRefs(new Dictionary<Guid, SquadAggregate>());

    Assert.Equal(roleId.Value.ToString(), roleRefs[0].Name);
    Assert.Null(roleRefs[0].Color);
    Assert.Equal(squadId.Value.ToString(), squadRefs[0].Name);
    Assert.Equal(string.Empty, squadRefs[0].Slug);
  }

  [Fact]
  public void Membership_ToDto_WithoutSettings_NeedsConfiguration()
  {
    var membership = NewMembership(RoleId.CreateNew(), SquadId.CreateNew());
    var userId = Guid.NewGuid();
    var roles = new List<UserRoleRefDto>();
    var squads = new List<UserSquadRefDto>();

    var dto = membership.ToDto(userId, roles, squads);

    Assert.Equal(userId.ToString(), dto.Id);
    // Email normalizado para minusculas.
    Assert.Equal("user@x.com", dto.Email);
    Assert.Equal("User X", dto.DisplayName);
    Assert.True(dto.IsActive);
    Assert.True(dto.NeedsConfiguration);
  }

  [Fact]
  public void Membership_ToDto_WithCompleteSettings_DoesNotNeedConfiguration()
  {
    var membership = NewMembership(RoleId.CreateNew(), SquadId.CreateNew());
    membership.UpdateSettings(MembershipSettings.Create(
      TrackerCredentials.Create(ETrackerProvider.Jira, "u", null, null, null, "enc", "1234"),
      RepositoryCredentials.Create(ERepositoryProvider.GitHub, "u", null, null, "enc", "5678")));
    // Config completa exige tracker + repositorio + ao menos 1 caminho de
    // subprojeto (paths vivem no vinculo, nao mais em Settings).
    membership.SetSubProjectPaths(new[] { SubProjectPath.Create(null, "C:/repo") });

    var dto = membership.ToDto(Guid.NewGuid(), new List<UserRoleRefDto>(), new List<UserSquadRefDto>());

    Assert.False(dto.NeedsConfiguration);
  }

  // ── UserSettingsMappings (ToSettingsDto no vinculo) ────────────────────────

  [Fact]
  public void Membership_ToSettingsDto_NoSettingsOrPaths_ReturnsEmpty()
  {
    var membership = NewMembership(RoleId.CreateNew(), SquadId.CreateNew());

    var dto = membership.ToSettingsDto();

    Assert.Empty(dto.SubProjectPaths);
    Assert.Null(dto.Tracker);
    Assert.Null(dto.Repository);
  }

  [Fact]
  public void Membership_ToSettingsDto_Populated_MapsPathsTrackerAndRepository()
  {
    var subId = new SubProjectId(Guid.NewGuid());
    var membership = NewMembership(RoleId.CreateNew(), SquadId.CreateNew());
    membership.SetSubProjectPaths(new[] { SubProjectPath.Create(subId, "C:/w") });
    membership.UpdateSettings(MembershipSettings.Create(
      TrackerCredentials.Create(ETrackerProvider.AzureDevOps, "user", "host", "org", "proj", "encrypted", "9999"),
      RepositoryCredentials.Create(ERepositoryProvider.Bitbucket, "user", "host", "org", "encrypted", "8888")));

    var dto = membership.ToSettingsDto();

    Assert.Single(dto.SubProjectPaths);
    Assert.Equal(subId.Value.ToString(), dto.SubProjectPaths[0].SubProjectId);
    Assert.Equal("C:/w", dto.SubProjectPaths[0].Path);
    Assert.NotNull(dto.Tracker);
    Assert.Equal("azuredevops", dto.Tracker!.Provider);
    Assert.Equal("user", dto.Tracker.User);
    Assert.Equal("host", dto.Tracker.Host);
    Assert.Equal("org", dto.Tracker.Organization);
    Assert.Equal("proj", dto.Tracker.Project);
    Assert.True(dto.Tracker.PatConfigured);
    Assert.Equal("9999", dto.Tracker.PatLast4);
    Assert.NotNull(dto.Repository);
    Assert.Equal("bitbucket", dto.Repository!.Provider);
    Assert.True(dto.Repository.PatConfigured);
    Assert.Equal("8888", dto.Repository.PatLast4);
  }

  [Fact]
  public void Membership_ToSettingsDto_TrackerWithoutPat_And_NoRepository()
  {
    var membership = NewMembership(RoleId.CreateNew(), SquadId.CreateNew());
    membership.UpdateSettings(MembershipSettings.Create(
      TrackerCredentials.Create(ETrackerProvider.Linear, "u", null, null, null, "", null),
      null));

    var dto = membership.ToSettingsDto();

    Assert.Equal("linear", dto.Tracker!.Provider);
    Assert.False(dto.Tracker.PatConfigured);
    Assert.Null(dto.Tracker.PatLast4);
    Assert.Null(dto.Repository);
  }

  // ── AuditMappings ─────────────────────────────────────────────────────────

  [Fact]
  public void AuditLog_ToDto_MapsAllFields()
  {
    var details = new Dictionary<string, string> { { "field", "value" } };
    var log = AuditLog.Create(
      "user_created",
      Guid.NewGuid().ToString(),
      "Actor@X.com",
      Guid.NewGuid().ToString(),
      "Target@X.com",
      details,
      "127.0.0.1",
      "unit-test");

    var dto = log.ToDto();

    Assert.Equal(log.Id.Value.ToString(), dto.Id);
    Assert.Equal("user_created", dto.Action);
    Assert.Equal("actor@x.com", dto.ActorEmail);
    Assert.Equal("target@x.com", dto.TargetEmail);
    Assert.Equal("127.0.0.1", dto.IpAddress);
    Assert.Equal("unit-test", dto.UserAgent);
    Assert.True(dto.Details.ContainsKey("field"));
    Assert.Equal("value", dto.Details["field"]);
  }
}
