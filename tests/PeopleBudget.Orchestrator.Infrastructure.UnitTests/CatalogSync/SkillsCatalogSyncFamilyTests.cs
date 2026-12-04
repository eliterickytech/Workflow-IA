using Microsoft.Extensions.Logging.Abstractions;
using PeopleBudget.Orchestrator.Application.Interfaces.Capabilities;
using PeopleBudget.Orchestrator.Application.Models.CatalogSync;
using PeopleBudget.Orchestrator.Domain.Aggregates.Project;
using PeopleBudget.Orchestrator.Domain.Aggregates.Skill;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.Specifications;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Infrastructure.Capabilities;
using PeopleBudget.Orchestrator.Infrastructure.CatalogSync;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.CatalogSync;

/// <summary>
/// A familia <c>skills</c> projeta POR PROJETO (RIC-281): um projeto Jira recebe
/// <c>jira-connector</c> em <c>.ai/&lt;slug&gt;/skills/</c>, um projeto Linear recebe
/// <c>linear-connector</c>, e os anexos vao junto do SKILL.md.
/// </summary>
public class SkillsCatalogSyncFamilyTests
{
  private static readonly Guid Actor = Guid.NewGuid();

  private readonly ISkillRepository _skills = Substitute.For<ISkillRepository>();
  private readonly IProjectRepository _projects = Substitute.For<IProjectRepository>();
  private readonly Project _jira;
  private readonly Project _linear;
  private readonly List<Skill> _catalog = new();

  public SkillsCatalogSyncFamilyTests()
  {
    _jira = Project.Create("Jira", "proj-jira", "d", Actor);
    _jira.SetCapabilities(ETrackerProvider.Jira, ERepositoryProvider.AzureDevOps, Actor);
    _linear = Project.Create("Linear", "proj-linear", "d", Actor);
    _linear.SetCapabilities(ETrackerProvider.Linear, null, Actor);

    _projects.GetAllAsync(Arg.Any<CancellationToken>()).Returns(new List<Project> { _jira, _linear });
    _projects.GetByIdAsync(Arg.Any<ProjectId>(), Arg.Any<CancellationToken>())
      .Returns(call => new[] { _jira, _linear }.FirstOrDefault(p => p.Id == call.Arg<ProjectId>()));
    _skills.FindAsync(Arg.Any<ISpecification<Skill>>(), Arg.Any<CancellationToken>()).Returns(_ => _catalog.ToList());

    AddShared("git-commit");
    AddShared("jira-connector", "tracker:jira");
    AddShared("linear-connector", "tracker:linear");
    var weekly = AddShared("weekly-leader-report", "tracker:jira");
    weekly.ReplaceAttachments([new SkillAttachment("template.md", "# modelo")]);
  }

  private Skill AddShared(string name, params string[] requires)
  {
    var skill = Skill.Create(name, "d", ESkillCategory.Knowledge, Actor, content: $"# {name}");
    skill.ReplaceRequires(requires);
    _catalog.Add(skill);
    return skill;
  }

  private SkillsCatalogSyncFamily Familia() => new(
    _skills, _projects,
    new ProjectCapabilityProfileResolver(_projects, NullLogger<ProjectCapabilityProfileResolver>.Instance));

  private static string NovaRaiz()
  {
    var raiz = Directory.CreateTempSubdirectory().FullName;
    Directory.CreateDirectory(Path.Combine(raiz, ".ai"));
    return raiz;
  }

  private static CatalogSyncScope ScopeOf(Project project) => new(Guid.NewGuid(), project.Id.Value)
  {
    AccessibleProjectIds = new[] { project.Id.Value }
  };

  [Fact]
  public async Task Scan_ProjetoJira_VeJiraENaoLinear()
  {
    var itens = await Familia().ScanAsync(NovaRaiz(), ScopeOf(_jira), null);

    var chaves = itens.Select(i => i.Key).ToList();
    Assert.Contains("proj-jira/git-commit", chaves);
    Assert.Contains("proj-jira/jira-connector", chaves);
    Assert.Contains("proj-jira/weekly-leader-report", chaves);
    Assert.DoesNotContain("proj-jira/linear-connector", chaves);
    Assert.DoesNotContain(chaves, c => c.StartsWith("proj-linear/", StringComparison.Ordinal));
    Assert.All(itens, i => Assert.Null(i.BaselineHash));
    Assert.Equal(".ai/proj-jira/skills/jira-connector/SKILL.md",
      itens.Single(i => i.Key == "proj-jira/jira-connector").SourcePath);
  }

  [Fact]
  public async Task Scan_ProjetoLinear_VeLinearENaoJira()
  {
    var itens = await Familia().ScanAsync(NovaRaiz(), ScopeOf(_linear), null);

    var chaves = itens.Select(i => i.Key).ToList();
    Assert.Contains("proj-linear/linear-connector", chaves);
    Assert.DoesNotContain("proj-linear/jira-connector", chaves);
  }

  /// <summary>Escopo de sistema (sem recorte) projeta cada projeto com o seu conjunto.</summary>
  [Fact]
  public async Task Scan_EscopoDeSistema_ProjetaCadaProjetoComOSeuConjunto()
  {
    var itens = await Familia().ScanAsync(NovaRaiz(), CatalogSyncScope.System, null);

    Assert.Contains(itens, i => i.Key == "proj-jira/jira-connector");
    Assert.Contains(itens, i => i.Key == "proj-linear/linear-connector");
    Assert.DoesNotContain(itens, i => i.Key == "proj-linear/jira-connector");
  }

  [Fact]
  public async Task Export_GravaSkillEAnexoNaPastaDoProjeto()
  {
    var raiz = NovaRaiz();
    var familia = Familia();
    var itens = await familia.ScanAsync(raiz, ScopeOf(_jira), null);
    var weekly = itens.Single(i => i.Key == "proj-jira/weekly-leader-report");

    Assert.True(await familia.ExportAsync(weekly, raiz, Actor));

    Assert.Equal("# weekly-leader-report",
      await File.ReadAllTextAsync(Path.Combine(raiz, ".ai", "proj-jira", "skills", "weekly-leader-report", "SKILL.md")));
    Assert.Equal("# modelo",
      await File.ReadAllTextAsync(Path.Combine(raiz, ".ai", "proj-jira", "skills", "weekly-leader-report", "template.md")));
  }

  [Fact]
  public async Task Scan_ArquivoSemSkillVisivel_EOrfao_ERemoveOrphanApagaAPasta()
  {
    var raiz = NovaRaiz();
    var pasta = Path.Combine(raiz, ".ai", "proj-jira", "skills", "linear-connector");
    Directory.CreateDirectory(pasta);
    await File.WriteAllTextAsync(Path.Combine(pasta, "SKILL.md"), "# sobrou de quando o projeto era Linear");
    var familia = Familia();

    var itens = await familia.ScanAsync(raiz, ScopeOf(_jira), null);
    var orfao = itens.Single(i => i.Key == "proj-jira/linear-connector");

    Assert.NotNull(orfao.FileContent);
    Assert.Null(orfao.DbContent);
    Assert.True(await familia.RemoveOrphanAsync(orfao, raiz));
    Assert.False(Directory.Exists(pasta));
  }

  [Fact]
  public async Task Import_AtualizaASkillQueOProjetoEnxerga()
  {
    var raiz = NovaRaiz();
    var familia = Familia();
    var itens = await familia.ScanAsync(raiz, ScopeOf(_jira), null);
    var item = itens.Single(i => i.Key == "proj-jira/jira-connector");
    var editado = new CatalogSyncItem
    {
      Family = item.Family, Key = item.Key, SourcePath = item.SourcePath,
      FileContent = "# editado no disco", DbContent = item.DbContent, FileHash = "h-file"
    };

    Assert.True(await familia.ImportAsync(editado, raiz, Actor));

    var jira = _catalog.Single(s => s.Name == "jira-connector");
    Assert.Equal("# editado no disco", jira.Content);
    await _skills.Received(1).UpdateAsync(jira, Arg.Any<CancellationToken>());
  }
}
