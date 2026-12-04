using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Composition;
using PeopleBudget.Orchestrator.Application.Interfaces.Execution;
using PeopleBudget.Orchestrator.Application.Models.Execution;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;
using PeopleBudget.Orchestrator.Application.Interfaces.Mcp;
using PeopleBudget.Orchestrator.Application.Models.Mcp;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
// Aliases de tipo: o namespace ...Aggregates.Workflow declara um TIPO Workflow
// homonimo do proprio segmento, entao qualificamos tudo por alias (evita CS0118).
using AgentAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Agent.Agent;
using WorkflowAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.Workflow;
using WorkflowStep = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.WorkflowStep;
using ExecutionWorkspaceInfo = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.ExecutionWorkspaceInfo;
using SkillAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Skill.Skill;
using UserAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.User.User;
using PeopleBudget.Orchestrator.Application.Services.Mcp;

namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Runtime.Composition;

// Cobre MafAgentComposer.ComposeAsync (comportamentos herdados do PromptBuilder
// deletado no RIC-61 I7): montagem instructions/mensagens, normalizacao de
// projetos, ramos de RAG (ok/vazio/excecao/truncagem), workspace/repositorio,
// contexto MCP (auto-invocacao por metadado, tool nao invocavel, parametro
// obrigatorio ausente, falha na invocacao) e encadeamento do output anterior.
public class MafAgentComposerTests
{
  [Fact]
  public async Task Compose_MissingGlobalGuardrailsStopsBeforeRetrieval()
  {
    var shared = Substitute.For<ISharedInstructionRepository>();
    shared.ListForProjectAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
      .Returns(Array.Empty<Domain.Aggregates.SharedInstruction.SharedInstruction>());
    var composer = new MafAgentComposer(_knowledge, _skillRepo,
      new McpContextCollector(_skillRepo, _mcp, Substitute.For<ILogger<McpContextCollector>>()),
      _repoContext, Substitute.For<ILogger<MafAgentComposer>>(), sharedInstructionRepository: shared);
    var agent = NewAgent();
    var (workflow, step) = NewWorkflow(agent);
    await Assert.ThrowsAsync<InvalidOperationException>(() => composer.ComposeAsync(
      agent, workflow, step, "DRH-1", "contexto", "S1", Projects(), null));
    await _knowledge.DidNotReceive().SearchAsync(Arg.Any<KnowledgeSearchRequest>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Compose_FormWithRoleDoesNotRepeatIdentityHeader()
  {
    var form = Domain.Aggregates.PromptForm.PromptForm.Create("agent-instruction", "1.0.0",
      new[] { new Domain.Aggregates.PromptForm.PromptFormSection("papel", 1, true, "") });
    var forms = Substitute.For<IPromptFormRepository>();
    forms.GetByIdAsync(form.Id, Arg.Any<CancellationToken>()).Returns(form);
    var composer = new MafAgentComposer(_knowledge, _skillRepo,
      new McpContextCollector(_skillRepo, _mcp, Substitute.For<ILogger<McpContextCollector>>()),
      _repoContext, Substitute.For<ILogger<MafAgentComposer>>(), promptFormRepository: forms);
    var agent = NewAgent();
    agent.AdoptPromptForm(form.Id, new Dictionary<string, string> { ["papel"] = "PAPEL UNICO" });
    var (workflow, step) = NewWorkflow(agent);
    var composed = await composer.ComposeAsync(agent, workflow, step, "DRH-1", "contexto", "S1", Projects(), null);
    Assert.Contains("#papel\nPAPEL UNICO", composed.Instructions);
    Assert.DoesNotContain("=== SYSTEM PROMPT ===", composed.Instructions);
    Assert.DoesNotContain("You are Analyst", composed.Instructions);
  }

  [Fact]
  public async Task Compose_SharedGuardrailReadFailureStopsBeforeRetrieval()
  {
    var shared = Substitute.For<ISharedInstructionRepository>();
    var project = Guid.NewGuid();
    shared.ListForProjectAsync(project, Arg.Any<CancellationToken>())
      .Returns(Task.FromException<IReadOnlyList<Domain.Aggregates.SharedInstruction.SharedInstruction>>(new IOException("indisponivel")));
    var composer = new MafAgentComposer(_knowledge, _skillRepo,
      new McpContextCollector(_skillRepo, _mcp, Substitute.For<ILogger<McpContextCollector>>()),
      _repoContext, Substitute.For<ILogger<MafAgentComposer>>(), sharedInstructionRepository: shared);
    var agent = NewAgent();
    var (workflow, step) = NewWorkflow(agent);

    var error = await Assert.ThrowsAsync<InvalidOperationException>(() => composer.ComposeAsync(
      agent, workflow, step, "DRH-1", "contexto", "S1", Projects(), null, executionProjectId: project));

    Assert.IsType<IOException>(error.InnerException);
    await _knowledge.DidNotReceive().SearchAsync(Arg.Any<KnowledgeSearchRequest>(), Arg.Any<CancellationToken>());
  }

  private readonly IRagRetriever _knowledge = Substitute.For<IRagRetriever>();
  private readonly ISkillRepository _skillRepo = Substitute.For<ISkillRepository>();
  private readonly IMCPClient _mcp = Substitute.For<IMCPClient>();
  private readonly IRepositoryContextProvider _repoContext = Substitute.For<IRepositoryContextProvider>();

  private MafAgentComposer NewComposer(IPromptTemplateRepository? templates = null) => new(
    _knowledge,
    _skillRepo,
    new McpContextCollector(_skillRepo, _mcp, Substitute.For<ILogger<McpContextCollector>>()),
    _repoContext,
    Substitute.For<ILogger<MafAgentComposer>>(), promptTemplateRepository: templates);

  [Fact]
  public async Task Compose_ReloadsDatabaseTemplateForEachReviewWithoutCopyingItToAgent()
  {
    var agent = AgentAggregate.Create("CodeReviewer", "Review", Guid.NewGuid());
    const string name = "_shared/templates/agents/result/code-reviewer.review-report.md";
    agent.AddInstruction(PromptSections.OutputTemplateCategoryPrefix + "code-reviewer.review-report", name, 91);
    var templates = Substitute.For<IPromptTemplateRepository>();
    var template = Domain.Aggregates.PromptTemplate.PromptTemplate.Create(name, "CHECKLIST INICIAL", Guid.NewGuid());
    templates.GetByNameAsync(name, Arg.Any<CancellationToken>()).Returns(template);
    var (wf, step) = NewWorkflow(agent);
    var composer = NewComposer(templates);

    var first = await composer.ComposeAsync(agent, wf, step, "RIC-282", "contexto", "S1", Projects(), null);
    Assert.Contains("CHECKLIST INICIAL", UserText(first));
    Assert.DoesNotContain("CHECKLIST INICIAL", first.Instructions);

    template.Update(name, "CHECKLIST EDITADO NO PORTAL", Guid.NewGuid(), version: "v2");
    var second = await composer.ComposeAsync(agent, wf, step, "RIC-282", "contexto", "S1", Projects(), null);
    Assert.Contains("CHECKLIST EDITADO NO PORTAL", UserText(second));
    Assert.Contains("Versao: v2", UserText(second));
    Assert.DoesNotContain("CHECKLIST INICIAL", UserText(second));
    Assert.Equal(name, Assert.Single(agent.Instructions).Content);
    await templates.Received(2).GetByNameAsync(name, Arg.Any<CancellationToken>());
  }

  [Theory]
  [InlineData("missing")]
  [InlineData("inactive")]
  [InlineData("empty")]
  [InlineData("foreign-project")]
  [InlineData("unavailable-repository")]
  public async Task Compose_InvalidDatabaseTemplateStopsReview(string condition)
  {
    var agent = AgentAggregate.Create("CodeReviewer", "Review", Guid.NewGuid());
    agent.AddInstruction(PromptSections.OutputTemplateCategoryPrefix + "report", "report", 91);
    var templates = Substitute.For<IPromptTemplateRepository>();
    var template = Domain.Aggregates.PromptTemplate.PromptTemplate.Create("report", condition == "empty" ? " " : "CHECKLIST", Guid.NewGuid());
    if (condition == "inactive") template.Deactivate(Guid.NewGuid());
    if (condition == "foreign-project") template.AssignProject(Guid.NewGuid(), Guid.NewGuid());
    templates.GetByNameAsync("report", Arg.Any<CancellationToken>()).Returns(condition == "missing" ? null : template);
    var (wf, step) = NewWorkflow(agent);
    var composer = NewComposer(condition == "unavailable-repository" ? null : templates);

    await Assert.ThrowsAsync<InvalidOperationException>(() => composer.ComposeAsync(
      agent, wf, step, "RIC-282", "contexto", "S1", Projects(), null, executionProjectId: Guid.NewGuid()));
  }

  private static string UserText(ComposedAgentContext composed)
    => string.Join("\n\n", composed.Messages.Select(message => message.Text));

  // M106: maxTokens/model deixaram de ser por-agente — o budget de knowledge
  // e a constante PromptSections.KnowledgeTokenBudget (128k tokens).
  private static AgentAggregate NewAgent()
    => AgentAggregate.Create("Analyst", "Agente de analise", Guid.NewGuid());

  private static (WorkflowAggregate Wf, WorkflowStep Step) NewWorkflow(AgentAggregate agent, bool useRag = false)
  {
    var wf = WorkflowAggregate.Create(
      "WF", "desc", EWorkflowType.Simple, EWorkflowContext.Backend, Guid.NewGuid(), useRAG: useRag);
    wf.AddStep(agent.Id, agent.Name, 1);
    return (wf, wf.Steps.First());
  }

  private static ExecutionWorkspaceInfo NewWorkspace()
    => new("C:/root", "C:/src", "C:/repo", "feature/x", "C:/artifacts", "C:/logs");

  private static List<string> Projects() => new() { "ProjA", "ProjB" };

  private static KnowledgeSearchResult KResult(string content)
    => new(content, 0.9, "tdn", EKnowledgeLane.ProjectKnowledge, 0.8, 0.7,
           new List<string>(), new List<string>(), true);

  private void StubKnowledge(params KnowledgeSearchResult[] results)
    => _knowledge.SearchAsync(Arg.Any<KnowledgeSearchRequest>(), Arg.Any<CancellationToken>())
        .Returns((IReadOnlyList<KnowledgeSearchResult>)results.ToList());

  private void StubMcpSuccess(string output)
    => _mcp.InvokeToolAsync(
        Arg.Any<string>(), Arg.Any<Dictionary<string, object>>(),
        Arg.Any<CancellationToken>(), Arg.Any<MCPInvocationContext?>())
      .Returns(new MCPToolResult(true, output));

  // ---- Estrutura basica / normalizacao ----

  [Fact]
  public async Task Compose_Minimal_ProducesInstructionsAndMessagesAndDedupsProjects()
  {
    var agent = NewAgent();
    var (wf, step) = NewWorkflow(agent);
    var composer = NewComposer();

    var composed = await composer.ComposeAsync(
      agent, wf, step, "DRH-1", "contexto", "S1",
      new List<string> { "  ProjA ", "proja", "", "ProjB" }, null);

    Assert.Contains("=== SYSTEM PROMPT ===", composed.Instructions);
    Assert.Contains("You are Analyst.", composed.Instructions);
    Assert.Contains("Description: Agente de analise", composed.Instructions);
    // M106: o header nao expoe mais o modelo (deixou de ser por-agente).
    Assert.DoesNotContain("Model:", composed.Instructions);
    // Sem instrucoes e sem skills: essas secoes nao aparecem.
    Assert.DoesNotContain("=== AGENT INSTRUCTIONS ===", composed.Instructions);
    Assert.DoesNotContain("=== AGENT SKILLS ===", composed.Instructions);
    // Todas as mensagens compostas sao turns de user (uma por secao).
    Assert.All(composed.Messages, message => Assert.Equal(ChatRole.User, message.Role));
    var userText = UserText(composed);
    // Projetos normalizados: trim + distinct case-insensitive + descarta vazio.
    Assert.Contains("=== PROJECTS ===", userText);
    Assert.Contains("ProjA, ProjB", userText);
    Assert.Contains("=== WORKFLOW CONTEXT ===", userText);
    Assert.Contains("=== TASK ===", userText);
    // Sem RAG/workspace/mcp/previous.
    Assert.Contains("RetrievalStatus: no_matches", userText);
    Assert.DoesNotContain("=== WORKSPACE ===", userText);
    Assert.DoesNotContain("=== PREVIOUS STEP OUTPUT ===", userText);
    Assert.True(composed.EstimatedTokens > 0);
    await _knowledge.Received(1).SearchAsync(Arg.Is<KnowledgeSearchRequest>(r => r.Query.Contains("contexto")), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Compose_WithNoProjects_OmitsProjectsSection()
  {
    var agent = NewAgent();
    var (wf, step) = NewWorkflow(agent);
    var composer = NewComposer();

    var composed = await composer.ComposeAsync(
      agent, wf, step, "DRH-1", "ctx", "S1", new List<string>(), null);

    Assert.DoesNotContain("=== PROJECTS ===", UserText(composed));
  }

  [Fact]
  public async Task Compose_WithInstructionsAndSkills_IncludesOrderedSectionsAndSkipsInactiveAndMissing()
  {
    var agent = NewAgent();
    agent.AddInstruction("System", "Seja conciso", 2);
    agent.AddInstruction("Style", "Use PT", 1);

    var active = SkillAggregate.Create("BuscarTDN", "consulta TDN", ESkillCategory.Knowledge, Guid.NewGuid());
    active.AddParameter("query", "string", false, null, "q");
    _skillRepo.GetByIdAsync(active.Id, Arg.Any<CancellationToken>()).Returns(active);

    var inactive = SkillAggregate.Create("Velha", "d", ESkillCategory.Knowledge, Guid.NewGuid());
    inactive.Deactivate();
    _skillRepo.GetByIdAsync(inactive.Id, Arg.Any<CancellationToken>()).Returns(inactive);

    // Skill ausente no repositorio (GetById devolve null) -> ignorada.
    var missingSkillId = new SkillId(Guid.NewGuid());

    agent.AssignSkill(active.Id);
    agent.AssignSkill(inactive.Id);
    agent.AssignSkill(missingSkillId);

    var (wf, step) = NewWorkflow(agent);
    var composer = NewComposer();

    var composed = await composer.ComposeAsync(agent, wf, step, "DRH-1", "ctx", "S1", Projects(), null);

    Assert.Contains("=== AGENT INSTRUCTIONS ===", composed.Instructions);
    // Ordenacao por Order: Style(1) antes de System(2).
    var stylePos = composed.Instructions.IndexOf("[Style] Use PT", StringComparison.Ordinal);
    var systemPos = composed.Instructions.IndexOf("[System] Seja conciso", StringComparison.Ordinal);
    Assert.True(stylePos >= 0 && systemPos > stylePos);
    // Somente a skill ativa entra, com resumo de parametros.
    Assert.Contains("=== AGENT SKILLS ===", composed.Instructions);
    Assert.Contains("BuscarTDN (Knowledge)", composed.Instructions);
    Assert.Contains("Parametros: query:string", composed.Instructions);
    Assert.DoesNotContain("Velha", composed.Instructions);
  }

  // ---- RAG ----

  [Fact]
  public async Task Compose_WithRagResults_IncludesKnowledgeSection()
  {
    var agent = NewAgent();
    var (wf, step) = NewWorkflow(agent, useRag: true);
    StubKnowledge(KResult("conteudo relevante"));
    var user = UserAggregate.CreateLocal("dev@x.com", "Dev", "hash");
    var composer = NewComposer();

    var composed = await composer.ComposeAsync(
      agent, wf, step, "DRH-1", "ctx", "S1", Projects(), null, null, CancellationToken.None, user);

    Assert.Contains("=== RELEVANT KNOWLEDGE ===", UserText(composed));
    Assert.Contains("conteudo relevante", UserText(composed));
    await _knowledge.Received(1).SearchAsync(Arg.Any<KnowledgeSearchRequest>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Compose_WithRagButNoResults_ReportsNoMatches()
  {
    var agent = NewAgent();
    var (wf, step) = NewWorkflow(agent, useRag: true);
    StubKnowledge();
    var composer = NewComposer();

    var composed = await composer.ComposeAsync(agent, wf, step, "DRH-1", "ctx", "S1", Projects(), null);

    Assert.Contains("RetrievalStatus: no_matches", UserText(composed));
  }

  [Fact]
  public async Task Compose_WhenKnowledgeThrows_StopsBeforeAgentInvocation()
  {
    var agent = NewAgent();
    var (wf, step) = NewWorkflow(agent, useRag: true);
    _knowledge.SearchAsync(Arg.Any<KnowledgeSearchRequest>(), Arg.Any<CancellationToken>())
      .Returns(Task.FromException<IReadOnlyList<KnowledgeSearchResult>>(new InvalidOperationException("boom")));
    var composer = NewComposer();

    await Assert.ThrowsAsync<InvalidOperationException>(() => composer.ComposeAsync(
      agent, wf, step, "DRH-1", "ctx", "S1", Projects(), null));
  }

  [Fact]
  public async Task Compose_WhenKnowledgeContentExceedsBudget_TruncatesEntry()
  {
    // Budget fixo de 128k tokens (M106) -> maxChars ~170666; o conteudo
    // precisa exceder isso para disparar a truncagem com reticencias.
    var agent = NewAgent();
    var (wf, step) = NewWorkflow(agent, useRag: true);
    StubKnowledge(KResult(new string('x', 200_000)));
    var composer = NewComposer();

    var composed = await composer.ComposeAsync(agent, wf, step, "DRH-1", "ctx", "S1", Projects(), null);

    Assert.Contains("=== RELEVANT KNOWLEDGE ===", UserText(composed));
    // Conteudo grande e cortado com reticencias.
    Assert.Contains("...", UserText(composed));
  }

  // ---- Workspace / contexto de repositorio ----

  [Fact]
  public async Task Compose_WithWorkspaceAndRepoContext_IncludesBothSections()
  {
    var agent = NewAgent();
    var (wf, step) = NewWorkflow(agent);
    _repoContext.BuildContextAsync(
        Arg.Any<ExecutionWorkspaceInfo>(), Arg.Any<string>(),
        Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
      .Returns("contexto do repo");
    var composer = NewComposer();

    var composed = await composer.ComposeAsync(
      agent, wf, step, "DRH-1", "ctx", "S1", Projects(), null, NewWorkspace());

    var userText = UserText(composed);
    Assert.Contains("=== WORKSPACE ===", userText);
    Assert.Contains("WorkingBranch: feature/x", userText);
    Assert.Contains("=== REPOSITORY INDEX ===", userText);
    Assert.Contains("contexto do repo", userText);
    // A secao TASK reflete o workspace (nao "n/a").
    Assert.Contains("RepositoryPath: C:/repo", userText);
  }

  [Fact]
  public async Task Compose_WithWorkspaceButEmptyRepoContext_ReportsNoCodeMatches()
  {
    var agent = NewAgent();
    var (wf, step) = NewWorkflow(agent);
    _repoContext.BuildContextAsync(
        Arg.Any<ExecutionWorkspaceInfo>(), Arg.Any<string>(),
        Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
      .Returns(string.Empty);
    var composer = NewComposer();

    var composed = await composer.ComposeAsync(
      agent, wf, step, "DRH-1", "ctx", "S1", Projects(), null, NewWorkspace());

    Assert.Contains("=== WORKSPACE ===", UserText(composed));
    Assert.Contains("Nenhum arquivo relevante recuperado", UserText(composed));
  }

  [Fact]
  public async Task Compose_WhenRepoContextThrows_StopsBeforeAgentInvocation()
  {
    var agent = NewAgent();
    var (wf, step) = NewWorkflow(agent);
    _repoContext.BuildContextAsync(
        Arg.Any<ExecutionWorkspaceInfo>(), Arg.Any<string>(),
        Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
      .Returns(Task.FromException<string>(new InvalidOperationException("git falhou")));
    var composer = NewComposer();

    await Assert.ThrowsAsync<InvalidOperationException>(() => composer.ComposeAsync(
      agent, wf, step, "DRH-1", "ctx", "S1", Projects(), null, NewWorkspace()));
  }

  // ---- Contexto MCP ----

  [Fact]
  public async Task Compose_WithAutoInvokableMcpSkill_ListsToolAndCollectsContext()
  {
    var agent = NewAgent();
    var skill = SkillAggregate.Create("McpKnowledge", "consulta", ESkillCategory.Knowledge, Guid.NewGuid());
    skill.ConfigureMCP("mongodb", "find");
    // I5: auto-invocacao decidida por metadado (espelho do backfill M115).
    skill.ConfigureAutoInvoke(autoInvoke: true, isReadOnly: true);
    // Parametros sem Source exercitam o fallback por nome do ResolveParameterValue.
    skill.AddParameter("issuekey", "string", false);
    skill.AddParameter("jql", "string", false);
    skill.AddParameter("query", "string", false);
    skill.AddParameter("projectkey", "string", false);
    skill.AddParameter("collection", "string", false, "docs");
    skill.AddParameter("body", "string", false);
    skill.AddParameter("branch", "string", false, "main");
    skill.AddParameter("targetbranch", "string", false);
    skill.AddParameter("unmapped", "string", false, "z");
    _skillRepo.GetByIdAsync(skill.Id, Arg.Any<CancellationToken>()).Returns(skill);
    agent.AssignSkill(skill.Id);
    var (wf, step) = NewWorkflow(agent);
    StubMcpSuccess("saida do mcp");
    var composer = NewComposer();

    var composed = await composer.ComposeAsync(
      agent, wf, step, "DRH-1", "ctx", "S1", Projects(), null, NewWorkspace());

    var userText = UserText(composed);
    Assert.Contains("=== MCP TOOLS AVAILABLE ===", userText);
    Assert.Contains("- McpKnowledge: find @ mongodb", userText);
    Assert.Contains("=== MCP COLLECTED CONTEXT ===", userText);
    Assert.Contains("[McpKnowledge]", userText);
    Assert.Contains("saida do mcp", userText);
    Assert.Single(composed.ContextInvocations);
    await _mcp.Received(1).InvokeToolAsync(
      Arg.Any<string>(), Arg.Any<Dictionary<string, object>>(),
      Arg.Any<CancellationToken>(), Arg.Any<MCPInvocationContext?>());
  }

  [Fact]
  public async Task Compose_WithNonAutoInvokableMcpSkill_ListsToolWithoutInvoking()
  {
    var agent = NewAgent();
    // Sem metadados de auto-invocacao (default false) -> so anunciada, nunca invocada.
    var skill = SkillAggregate.Create("Deploy", "publica", ESkillCategory.DevOps, Guid.NewGuid());
    skill.ConfigureMCP("azure", "deploy_app");
    _skillRepo.GetByIdAsync(skill.Id, Arg.Any<CancellationToken>()).Returns(skill);
    agent.AssignSkill(skill.Id);
    var (wf, step) = NewWorkflow(agent);
    var composer = NewComposer();

    var composed = await composer.ComposeAsync(agent, wf, step, "DRH-1", "ctx", "S1", Projects(), null);

    Assert.Contains("=== MCP TOOLS AVAILABLE ===", UserText(composed));
    Assert.Contains("- Deploy: deploy_app @ azure", UserText(composed));
    Assert.DoesNotContain("=== MCP COLLECTED CONTEXT ===", UserText(composed));
    await _mcp.DidNotReceive().InvokeToolAsync(
      Arg.Any<string>(), Arg.Any<Dictionary<string, object>>(),
      Arg.Any<CancellationToken>(), Arg.Any<MCPInvocationContext?>());
  }

  [Fact]
  public async Task Compose_WhenRequiredMcpParamUnresolved_SkipsInvocation()
  {
    var agent = NewAgent();
    var skill = SkillAggregate.Create("McpKnowledge", "consulta", ESkillCategory.Knowledge, Guid.NewGuid());
    skill.ConfigureMCP("srv", "find");
    skill.ConfigureAutoInvoke(autoInvoke: true, isReadOnly: true);
    // Parametro obrigatorio sem source, sem mapeamento por nome e sem default
    // -> nao resolve -> pula invocacao.
    skill.AddParameter("weirdparam", "string", true, null);
    _skillRepo.GetByIdAsync(skill.Id, Arg.Any<CancellationToken>()).Returns(skill);
    agent.AssignSkill(skill.Id);
    var (wf, step) = NewWorkflow(agent);
    var composer = NewComposer();

    var composed = await composer.ComposeAsync(agent, wf, step, "DRH-1", "ctx", "S1", Projects(), null);

    Assert.Contains("=== MCP TOOLS AVAILABLE ===", UserText(composed));
    Assert.DoesNotContain("=== MCP COLLECTED CONTEXT ===", UserText(composed));
    await _mcp.DidNotReceive().InvokeToolAsync(
      Arg.Any<string>(), Arg.Any<Dictionary<string, object>>(),
      Arg.Any<CancellationToken>(), Arg.Any<MCPInvocationContext?>());
  }

  [Fact]
  public async Task Compose_WhenMcpInvokeThrows_SwallowsAndOmitsCollectedContext()
  {
    var agent = NewAgent();
    var skill = SkillAggregate.Create("McpKnowledge", "consulta", ESkillCategory.Knowledge, Guid.NewGuid());
    skill.ConfigureMCP("srv", "find");
    skill.ConfigureAutoInvoke(autoInvoke: true, isReadOnly: true);
    _skillRepo.GetByIdAsync(skill.Id, Arg.Any<CancellationToken>()).Returns(skill);
    agent.AssignSkill(skill.Id);
    var (wf, step) = NewWorkflow(agent);
    _mcp.InvokeToolAsync(
        Arg.Any<string>(), Arg.Any<Dictionary<string, object>>(),
        Arg.Any<CancellationToken>(), Arg.Any<MCPInvocationContext?>())
      .Returns(Task.FromException<MCPToolResult>(new InvalidOperationException("mcp caiu")));
    var composer = NewComposer();

    var composed = await composer.ComposeAsync(agent, wf, step, "DRH-1", "ctx", "S1", Projects(), null);

    Assert.Contains("=== MCP TOOLS AVAILABLE ===", UserText(composed));
    Assert.DoesNotContain("=== MCP COLLECTED CONTEXT ===", UserText(composed));
  }

  [Fact]
  public async Task Compose_WhenMcpReturnsFailure_DoesNotCollectContext()
  {
    var agent = NewAgent();
    var skill = SkillAggregate.Create("McpKnowledge", "consulta", ESkillCategory.Knowledge, Guid.NewGuid());
    skill.ConfigureMCP("srv", "find");
    skill.ConfigureAutoInvoke(autoInvoke: true, isReadOnly: true);
    _skillRepo.GetByIdAsync(skill.Id, Arg.Any<CancellationToken>()).Returns(skill);
    agent.AssignSkill(skill.Id);
    var (wf, step) = NewWorkflow(agent);
    _mcp.InvokeToolAsync(
        Arg.Any<string>(), Arg.Any<Dictionary<string, object>>(),
        Arg.Any<CancellationToken>(), Arg.Any<MCPInvocationContext?>())
      .Returns(new MCPToolResult(false, string.Empty, "erro"));
    var composer = NewComposer();

    var composed = await composer.ComposeAsync(agent, wf, step, "DRH-1", "ctx", "S1", Projects(), null);

    Assert.Contains("=== MCP TOOLS AVAILABLE ===", UserText(composed));
    Assert.DoesNotContain("=== MCP COLLECTED CONTEXT ===", UserText(composed));
  }

  // ---- Encadeamento ----

  [Fact]
  public async Task Compose_WithPreviousStepOutput_IncludesChainSection()
  {
    var agent = NewAgent();
    var (wf, step) = NewWorkflow(agent);
    var composer = NewComposer();

    var composed = await composer.ComposeAsync(
      agent, wf, step, "DRH-1", "ctx", "S1", Projects(), "resultado anterior");

    Assert.Contains("=== PREVIOUS STEP OUTPUT ===", UserText(composed));
    Assert.Contains("resultado anterior", UserText(composed));
  }
}
