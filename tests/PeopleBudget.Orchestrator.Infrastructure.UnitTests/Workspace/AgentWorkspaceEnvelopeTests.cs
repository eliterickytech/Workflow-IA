using Microsoft.Extensions.Logging.Abstractions;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Infrastructure.Workspace;
using AgentAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Agent.Agent;
using SkillAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Skill.Skill;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Workspace;

/// <summary>
/// Envelope do workspace (RIC-227, Frentes 7 e 13): o agente enxerga no disco APENAS as
/// skills atribuidas a ele.
///
/// E o que sustenta duas garantias ao mesmo tempo. Um Product Owner sem <c>jira-connector</c>
/// nao consegue ler a issue na fonte — por isso o envelope existe. E um Desenvolvedor com
/// <c>git-branch-setup</c> a mao criaria branch fora da etapa de arquitetura — por isso ele
/// copia so o que foi atribuido, nunca o catalogo inteiro.
/// </summary>
public class AgentWorkspaceEnvelopeTests : IDisposable
{
  private readonly ISkillRepository _skills = Substitute.For<ISkillRepository>();
  private readonly string _catalogRoot;
  private readonly string _workspace;

  public AgentWorkspaceEnvelopeTests()
  {
    _catalogRoot = NewTempDir();
    _workspace = NewTempDir();

    foreach (var name in new[] { "jira-connector", "git-branch-setup", "workflow-sdd-simple" })
    {
      var folder = Path.Combine(_catalogRoot, SkillCatalogPath.Folder("workflowai", name).Replace('/', Path.DirectorySeparatorChar));
      Directory.CreateDirectory(folder);
      File.WriteAllText(Path.Combine(folder, "SKILL.md"), $"# {name}");
    }

    Directory.CreateDirectory(Path.Combine(_catalogRoot, "src", "backend"));
  }

  private static string NewTempDir()
  {
    var path = Path.Combine(Path.GetTempPath(), "pb-envelope-" + Guid.NewGuid().ToString("N")[..8]);
    Directory.CreateDirectory(path);
    return path;
  }

  private AgentAggregate AgentWithSkills(string agentName, params string[] skillNames)
  {
    var agent = AgentAggregate.Create(agentName, "d", Guid.NewGuid());

    foreach (var skillName in skillNames)
    {
      var skill = SkillAggregate.Create(skillName, "d", ESkillCategory.Documentation, Guid.NewGuid(), content: $"# Portal: {skillName}");
      agent.AssignSkill(skill.Id);
      _skills.GetByIdAsync(skill.Id, Arg.Any<CancellationToken>()).Returns(skill);
    }

    return agent;
  }

  private static string[] MaterializedSkillsIn(string workspace)
  {
    var target = Path.Combine(workspace, ".claude", "skills");
    return Directory.Exists(target)
      ? Directory.GetDirectories(target).Select(Path.GetFileName).OfType<string>().OrderBy(x => x).ToArray()
      : [];
  }

  /// <summary>CT12 — quem nao tem a skill atribuida nao a encontra no disco.</summary>
  [Fact]
  public async Task Materialize_DeveloperWithoutBranchSkill_DoesNotSeeIt()
  {
    var developer = AgentWithSkills("ExpertDeveloper", "jira-connector");

    var materialized = await CreateSut().MaterializeAsync(developer, _workspace);

    Assert.Equal(new[] { "jira-connector" }, materialized);
    Assert.DoesNotContain("git-branch-setup", MaterializedSkillsIn(_workspace));
  }

  [Fact]
  public async Task Materialize_ArchitectWithBranchSkill_SeesIt()
  {
    var architect = AgentWithSkills("SystemsArchitect", "git-branch-setup");

    await CreateSut().MaterializeAsync(architect, _workspace);

    Assert.Contains("git-branch-setup", MaterializedSkillsIn(_workspace));
    Assert.Equal("# Portal: git-branch-setup", await File.ReadAllTextAsync(Path.Combine(_workspace, ".agents", "skills", "git-branch-setup", "SKILL.md")));
  }

  /// <summary>O passo pode rodar em Claude, Copilot, Codex ou Gemini: a skill vai para a pasta de cada CLI.</summary>
  [Theory]
  [InlineData(".claude")]
  [InlineData(".github")]
  [InlineData(".agents")]
  [InlineData(".kiro")]
  public async Task Materialize_CopiaParaAPastaDeCadaCli(string harness)
  {
    var developer = AgentWithSkills("ExpertDeveloper", "jira-connector");

    await CreateSut().MaterializeAsync(developer, _workspace);

    Assert.True(File.Exists(Path.Combine(_workspace, harness, "skills", "jira-connector", "SKILL.md")));
  }

  /// <summary>
  /// As skills <c>workflow-*</c> nunca entram: nenhum agente de passo as tem atribuidas. Foi
  /// encontrando uma delas no disco que o agente do passo 1, em 03/08, assumiu o papel de
  /// orquestrador e conduziu o fluxo inteiro dentro do proprio passo.
  /// </summary>
  [Fact]
  public async Task Materialize_NeverBringsWorkflowOrchestrationSkills()
  {
    var agent = AgentWithSkills("ProductOwner", "jira-connector");

    await CreateSut().MaterializeAsync(agent, _workspace);

    Assert.DoesNotContain(
      MaterializedSkillsIn(_workspace),
      name => name.StartsWith("workflow-", StringComparison.OrdinalIgnoreCase));
  }

  [Fact]
  public async Task Materialize_AgentWithoutSkills_CreatesNothing()
  {
    var agent = AgentWithSkills("RoundtableFacilitator");

    var materialized = await CreateSut().MaterializeAsync(agent, _workspace);

    Assert.Empty(materialized);
  }

  /// <summary>Workspace inexistente nao lanca: rodar sem uma skill e degradacao, derrubar a
  /// execucao e perda de trabalho.</summary>
  [Fact]
  public async Task Materialize_MissingWorkspaceWithAssignedSkills_BlocksInsteadOfUsingStaleCopies()
  {
    var agent = AgentWithSkills("ProductOwner", "jira-connector");

    await Assert.ThrowsAsync<InvalidOperationException>(() => CreateSut().MaterializeAsync(agent, Path.Combine(_workspace, "nao-existe")));
  }

  [Fact]
  public async Task Materialize_UsesPortalContentAndAttachmentsWithoutLocalCatalog()
  {
    var agent = AgentAggregate.Create("ExpertDeveloper", "d", Guid.NewGuid());
    var skill = SkillAggregate.Create("git-branch-setup", "d", ESkillCategory.Documentation, Guid.NewGuid(), content: "PROCEDIMENTO ATUAL DO PORTAL");
    skill.ReplaceAttachments([new PeopleBudget.Orchestrator.Domain.Aggregates.Skill.SkillAttachment("references/base.md", "BASE CADASTRADA")]);
    agent.AssignSkill(skill.Id);
    _skills.GetByIdAsync(skill.Id, Arg.Any<CancellationToken>()).Returns(skill);
    var sut = new AgentWorkspaceEnvelope(_skills, NullLogger<AgentWorkspaceEnvelope>.Instance, repositoryRoot: Path.Combine(_catalogRoot, "inexistente"));
    await sut.MaterializeAsync(agent, _workspace);
    var path = Path.Combine(_workspace, ".agents", "skills", "git-branch-setup");
    Assert.Equal("PROCEDIMENTO ATUAL DO PORTAL", await File.ReadAllTextAsync(Path.Combine(path, "SKILL.md")));
    Assert.Equal("BASE CADASTRADA", await File.ReadAllTextAsync(Path.Combine(path, "references", "base.md")));
  }

  private AgentWorkspaceEnvelope CreateSut()
    => new(_skills, NullLogger<AgentWorkspaceEnvelope>.Instance, repositoryRoot: _catalogRoot);

  [Fact]
  public async Task MaterializeResources_ReturnsCurrentPortalContent_NotFilesLeftByOtherAgents()
  {
    var agent = AgentAggregate.Create("ExpertDeveloper", "d", Guid.NewGuid());
    var skill = SkillAggregate.Create("portal-read", "Descricao atual", ESkillCategory.Documentation, Guid.NewGuid(), content: "ATUAL");
    skill.ReplaceAttachments([new("references/current.md", "ANEXO ATUAL")]);
    agent.AssignSkill(skill.Id);
    _skills.GetByIdAsync(skill.Id, Arg.Any<CancellationToken>()).Returns(skill);
    var stale = Path.Combine(_workspace, ".kiro", "skills", "unassigned");
    Directory.CreateDirectory(stale);
    File.WriteAllText(Path.Combine(stale, "SKILL.md"), "PROCEDIMENTO ANTIGO");
    var resource = Assert.Single(await CreateSut().MaterializeResourcesAsync(agent, _workspace, null));
    Assert.Equal("portal-read", resource.Name);
    Assert.Equal("ATUAL", resource.Content);
    Assert.Equal("Descricao atual", resource.Description);
    Assert.Equal("ANEXO ATUAL", Assert.Single(resource.Attachments).Content);
  }

  public void Dispose()
  {
    foreach (var path in new[] { _catalogRoot, _workspace })
    {
      try { if (Directory.Exists(path)) Directory.Delete(path, recursive: true); }
      catch (IOException) { }
    }
  }
}
