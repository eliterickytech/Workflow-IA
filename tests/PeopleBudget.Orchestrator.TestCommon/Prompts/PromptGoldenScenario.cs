using System.Globalization;
using Microsoft.Extensions.Logging;
using NSubstitute;
using PeopleBudget.Orchestrator.Application.Interfaces.Execution;
using PeopleBudget.Orchestrator.Application.Models.Execution;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;
using PeopleBudget.Orchestrator.Application.Interfaces.Mcp;
using PeopleBudget.Orchestrator.Application.Models.Mcp;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Aggregates.Skill;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using AgentAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Agent.Agent;
using ExecutionWorkspaceInfo = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.ExecutionWorkspaceInfo;
using SkillAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Skill.Skill;
using UserAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.User.User;
using WorkflowAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.Workflow;
using WorkflowStep = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.WorkflowStep;
using PeopleBudget.Orchestrator.Application.Services.Mcp;

namespace PeopleBudget.Orchestrator.TestCommon.Prompts;

/// <summary>
/// Cenario deterministico compartilhado pelos testes de caracterizacao (golden)
/// do prompt (RIC-61): agente com instructions e tres skills (auto-invocavel,
/// apenas anunciada e sem binding MCP), workflow com RAG, workspace, previous
/// output e mocks fixos das dependencias do MafAgentComposer — cobre todas as
/// secoes do prompt atual. Qualquer mudanca no texto gerado a partir daqui deve
/// ser um ato deliberado (golden regenerado manualmente).
/// </summary>
public sealed class PromptGoldenScenario
{
  public const string Activity = "DRH-1000";
  public const string ActivityContext = "Golden activity context";
  public const string Sprint = "S1";
  public const string PreviousStepOutput = "Previous step output body";

  public static readonly Guid ActivityGuid = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
  public static readonly Guid ExecutionGuid = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

  public IRagRetriever Knowledge { get; } = Substitute.For<IRagRetriever>();
  public ISkillRepository SkillRepository { get; } = Substitute.For<ISkillRepository>();
  public IMCPClient McpClient { get; } = Substitute.For<IMCPClient>();
  public IRepositoryContextProvider RepositoryContext { get; } = Substitute.For<IRepositoryContextProvider>();

  public AgentAggregate Agent { get; }
  public WorkflowAggregate Workflow { get; }
  public WorkflowStep Step { get; }
  public ExecutionWorkspaceInfo Workspace { get; }
  public UserAggregate User { get; }

  public List<string> Projects => new() { "ProjA", "ProjB" };

  public PromptGoldenScenario()
  {
    Agent = AgentAggregate.Create("Analyst", "Golden characterization agent", Guid.NewGuid());
    Agent.AddInstruction("Style", "Answer in Portuguese", 1);
    Agent.AddInstruction("System", "Be concise", 2);

    // Metadados de auto-invocacao explicitos (RIC-61 I5) espelhando o que a
    // M115 backfilla em producao: flags na skill + source por parametro
    // ("unmapped" fica sem source de proposito, exercitando o fallback).
    var autoInvokable = SkillAggregate.Create(
      "McpKnowledge", "Queries the knowledge base", ESkillCategory.Knowledge, Guid.NewGuid());
    autoInvokable.ConfigureMCP("mongodb", "find");
    autoInvokable.ConfigureAutoInvoke(autoInvoke: true, isReadOnly: true);
    autoInvokable.AddParameter("issuekey", "string", false, source: SkillParameterSources.Activity);
    autoInvokable.AddParameter("jql", "string", false, source: SkillParameterSources.ActivityJql);
    autoInvokable.AddParameter("query", "string", false, source: SkillParameterSources.ActivityContext);
    autoInvokable.AddParameter("projectkey", "string", false, source: SkillParameterSources.Project);
    autoInvokable.AddParameter("collection", "string", false, "docs", source: SkillParameterSources.Default);
    autoInvokable.AddParameter("body", "string", false, source: SkillParameterSources.ActivityContext);
    autoInvokable.AddParameter("branch", "string", false, "main", source: SkillParameterSources.WorkingBranch);
    autoInvokable.AddParameter("targetbranch", "string", false, source: SkillParameterSources.TargetBranch);
    autoInvokable.AddParameter("unmapped", "string", false, "z");

    var announcedOnly = SkillAggregate.Create(
      "Deploy", "Publishes the application", ESkillCategory.DevOps, Guid.NewGuid());
    announcedOnly.ConfigureMCP("azure", "deploy_app");

    var withoutMcpBinding = SkillAggregate.Create(
      "Guidelines", "Behavioral guidelines", ESkillCategory.Documentation, Guid.NewGuid());

    foreach (var skill in new[] { autoInvokable, announcedOnly, withoutMcpBinding })
    {
      SkillRepository.GetByIdAsync(skill.Id, Arg.Any<CancellationToken>()).Returns(skill);
      Agent.AssignSkill(skill.Id);
    }

    Workflow = WorkflowAggregate.Create(
      "Golden Workflow",
      "Workflow used by golden tests",
      EWorkflowType.Simple,
      EWorkflowContext.Backend,
      Guid.NewGuid(),
      useRAG: true);
    Workflow.AddStep(Agent.Id, Agent.Name, 1);
    Step = Workflow.Steps.First();

    Workspace = new ExecutionWorkspaceInfo("C:/root", "C:/src", "C:/repo", "feature/x", "C:/artifacts", "C:/logs");
    User = UserAggregate.CreateLocal("dev@example.com", "Dev", "hash");

    Knowledge
      .SearchAsync(Arg.Any<KnowledgeSearchRequest>(), Arg.Any<CancellationToken>())
      .Returns((IReadOnlyList<KnowledgeSearchResult>)new List<KnowledgeSearchResult>
      {
        new("Golden knowledge content", 0.9, "tdn", EKnowledgeLane.ProjectKnowledge, 0.8, 0.7,
            new List<string>(), new List<string>(), true)
      });

    RepositoryContext
      .BuildContextAsync(
        Arg.Any<ExecutionWorkspaceInfo>(), Arg.Any<string>(),
        Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
      .Returns("Golden repository context body");

    McpClient
      .InvokeToolAsync(
        Arg.Any<string>(), Arg.Any<Dictionary<string, object>>(),
        Arg.Any<CancellationToken>(), Arg.Any<MCPInvocationContext?>())
      .Returns(new MCPToolResult(true, "Golden MCP collected output"));
  }

  /// <summary>McpContextCollector real sobre os mocks fixos do cenario — o
  /// composer e instanciado no projeto de teste do AgentFramework (TestCommon
  /// nao referencia o AgentFramework).</summary>
  public McpContextCollector CreateMcpContextCollector()
    => new(SkillRepository, McpClient, Substitute.For<ILogger<McpContextCollector>>());

  /// <summary>
  /// Executa a acao sob cultura invariante — a secao de knowledge formata
  /// scores com ":F2" na cultura corrente e os goldens precisam ser identicos
  /// em qualquer maquina.
  /// </summary>
  public static async Task<T> UnderInvariantCultureAsync<T>(Func<Task<T>> action)
  {
    var originalCulture = CultureInfo.CurrentCulture;
    CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
    try
    {
      return await action();
    }
    finally
    {
      CultureInfo.CurrentCulture = originalCulture;
    }
  }
}
