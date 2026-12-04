using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Interfaces.Bootstrap;
using PeopleBudget.Orchestrator.Application.Interfaces.Notifications;
using PeopleBudget.Orchestrator.Application.Services.Bootstrap;
using PeopleBudget.Orchestrator.Domain.Aggregates.Agent;
using PeopleBudget.Orchestrator.Domain.Aggregates.Bootstrap;
using PeopleBudget.Orchestrator.Domain.Aggregates.McpServer;
using PeopleBudget.Orchestrator.Domain.Aggregates.Project;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.Specifications;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Shared.Text;
using UserAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.User.User;
using WorkflowAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.Workflow;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Bootstrap;

/// <summary>
/// Ciclo dos arquivos de bootstrap por projeto (RIC-280): o <c>AGENTS.md</c> generico e o
/// <c>.ai/&lt;slug&gt;/PROJECT.md</c> do projeto. Renderiza do catalogo, versiona cada arquivo so
/// quando o texto dele muda, avisa os membros no sino e confere os arquivos locais no login.
/// Nenhum caminho escreve em disco — a unica porta de disco e de LEITURA
/// (<see cref="IBootstrapLocalFile"/>).
/// </summary>
public class BootstrapDocumentServiceTests
{
  private const string AgentsTemplate = "# AGENTS {{VERSION}}\nharness e Portal, igual para todo projeto";
  private const string ProjectTemplate = "# PROJECT {{VERSION}}\n{{PROJECT}}\n{{WORKFLOWS}}\n{{AGENTS}}\n{{MCP_SERVERS}}";
  private const string ProjectPath = ".ai/workflowai/PROJECT.md";

  private readonly IBootstrapDocumentRepository _documents = Substitute.For<IBootstrapDocumentRepository>();
  private readonly IProjectRepository _projects = Substitute.For<IProjectRepository>();
  private readonly IWorkflowRepository _workflows = Substitute.For<IWorkflowRepository>();
  private readonly IAgentRepository _agents = Substitute.For<IAgentRepository>();
  private readonly IMcpServerRepository _mcp = Substitute.For<IMcpServerRepository>();
  private readonly IUserRepository _users = Substitute.For<IUserRepository>();
  private readonly INotificationService _notifications = Substitute.For<INotificationService>();
  private readonly IBootstrapLocalFile _localFile = Substitute.For<IBootstrapLocalFile>();

  private readonly Guid _actor = Guid.NewGuid();
  private readonly Project _project;
  private readonly Guid _projectId;
  private readonly Guid _memberId;
  private readonly List<WorkflowAggregate> _catalog = new();
  private readonly Dictionary<string, BootstrapDocument> _saved = new(StringComparer.Ordinal);
  private readonly Dictionary<string, BootstrapDocument> _shared = new(StringComparer.Ordinal);

  public BootstrapDocumentServiceTests()
  {
    _project = Project.Create("WorkflowAI", "workflowai", "Orquestrador", _actor);
    _projectId = _project.Id.Value;

    _projects.GetByIdAsync(Arg.Is<ProjectId>(p => p.Value == _projectId), Arg.Any<CancellationToken>()).Returns(_project);
    _projects.GetAllAsync(Arg.Any<CancellationToken>()).Returns(new List<Project> { _project });

    _shared[BootstrapDocument.AgentsFileName] =
      BootstrapDocument.CreateSharedTemplate(BootstrapDocument.AgentsFileName, AgentsTemplate, _actor);
    _shared[BootstrapDocument.ProjectFileName] =
      BootstrapDocument.CreateSharedTemplate(BootstrapDocument.ProjectFileName, ProjectTemplate, _actor);

    _documents.GetSharedTemplateAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
      .Returns(call => _shared.GetValueOrDefault(call.Arg<string>()));
    _documents.GetByProjectAsync(_projectId, Arg.Any<string>(), Arg.Any<CancellationToken>())
      .Returns(call => _saved.GetValueOrDefault(call.ArgAt<string>(1)));
    _documents.ListByProjectAsync(_projectId, Arg.Any<CancellationToken>())
      .Returns(_ => (IReadOnlyList<BootstrapDocument>)_saved.Values.Where(d => d.IsActive).ToList());
    _documents.AddAsync(Arg.Do<BootstrapDocument>(d => _saved[d.FileName] = d), Arg.Any<CancellationToken>())
      .Returns(Task.CompletedTask);

    _workflows.FindAsync(Arg.Any<ISpecification<WorkflowAggregate>>(), Arg.Any<CancellationToken>())
      .Returns(_ => _catalog.ToList());
    _agents.FindAsync(Arg.Any<ISpecification<Agent>>(), Arg.Any<CancellationToken>())
      .Returns(new List<Agent>());
    _mcp.GetAllAsync(Arg.Any<CancellationToken>()).Returns(new List<McpServer>());

    var membership = UserProjectMembership.Create(new ProjectId(_projectId), "dev@x.com", "hash", null, "Dev");
    var member = UserAggregate.CreateWithMembership(membership);
    _memberId = member.Id.Value;
    IReadOnlyList<UserAggregate> members = new List<UserAggregate> { member };
    _users.ListAsync(Arg.Any<ProjectId?>(), Arg.Any<RoleId?>(), Arg.Any<bool?>(), Arg.Any<string?>(),
      Arg.Any<int>(), Arg.Any<int>(), Arg.Any<IReadOnlyCollection<Guid>?>(), Arg.Any<CancellationToken>())
      .Returns((members, members.Count));
  }

  private BootstrapDocumentService NewService() => new(
    _documents, _projects, _workflows, _agents, _mcp, _users,
    new BootstrapDocumentRenderer(), _notifications, _localFile,
    Substitute.For<ILogger<BootstrapDocumentService>>());

  private WorkflowAggregate AddWorkflow(string key)
  {
    var workflow = WorkflowAggregate.Create(key, "quando", EWorkflowType.Simple, EWorkflowContext.Backend, _actor);
    workflow.AddStep(AgentId.CreateNew(), "PO", 1);
    _catalog.Add(workflow);
    return workflow;
  }

  private static BootstrapDocumentDto File(IReadOnlyList<BootstrapDocumentDto> documents, string path)
    => documents.Single(d => d.FileName == path);

  [Fact]
  public async Task Refresh_PrimeiraVez_CriaOsDoisArquivosNaVersaoInicialEAvisaOsMembrosUmaVez()
  {
    AddWorkflow("basic");

    var documents = await NewService().RefreshProjectAsync(_projectId, _actor);

    Assert.Equal([BootstrapDocument.AgentsFileName, ProjectPath], documents.Select(d => d.FileName));
    var agents = File(documents, BootstrapDocument.AgentsFileName);
    var project = File(documents, ProjectPath);
    Assert.Equal("1.0.0", agents.Version);
    Assert.Contains("# AGENTS 1.0.0", agents.RenderedContent);
    Assert.Contains("# PROJECT 1.0.0", project.RenderedContent);
    Assert.Contains("`basic`", project.RenderedContent);
    Assert.Equal(CanonicalContent.Hash(project.RenderedContent!), project.ContentHash);
    await _documents.Received(2).AddAsync(Arg.Any<BootstrapDocument>(), Arg.Any<CancellationToken>());
    await _documents.DidNotReceive().UpdateAsync(Arg.Any<BootstrapDocument>(), Arg.Any<CancellationToken>());
    await _notifications.Received(1).UpsertBySourceAsync(
      _memberId, _projectId, BootstrapDocumentService.OutdatedSourceKey(_projectId),
      Arg.Any<string>(), Arg.Any<string>(), ENotificationCategory.Warning,
      BootstrapDocumentService.SyncRoute, Arg.Any<CancellationToken>());
  }

  /// <summary>O AGENTS.md nao cita o projeto: a raiz do hub e uma so para todos os projetos.</summary>
  [Fact]
  public async Task Refresh_AgentsMdNaoTrazNadaDoProjeto()
  {
    AddWorkflow("basic");

    var documents = await NewService().RefreshProjectAsync(_projectId, _actor);

    var agents = File(documents, BootstrapDocument.AgentsFileName).RenderedContent!;
    Assert.DoesNotContain("workflowai", agents);
    Assert.DoesNotContain("`basic`", agents);
  }

  [Fact]
  public async Task Refresh_SemMudancaNoCatalogo_NaoGravaNemAvisa()
  {
    AddWorkflow("basic");
    var service = NewService();
    await service.RefreshProjectAsync(_projectId, _actor);
    _notifications.ClearReceivedCalls();

    var documents = await service.RefreshProjectAsync(_projectId, _actor);

    Assert.All(documents, d => Assert.Equal("1.0.0", d.Version));
    await _documents.DidNotReceive().UpdateAsync(Arg.Any<BootstrapDocument>(), Arg.Any<CancellationToken>());
    await _notifications.DidNotReceiveWithAnyArgs().UpsertBySourceAsync(
      default, default, default!, default!, default!, default, default, default);
  }

  /// <summary>Workflow novo muda so o PROJECT.md: o AGENTS.md, generico, segue na mesma versao.</summary>
  [Fact]
  public async Task Refresh_CatalogoMudou_IncrementaSoOProjectMdEAvisa()
  {
    AddWorkflow("basic");
    var service = NewService();
    await service.RefreshProjectAsync(_projectId, _actor);
    _notifications.ClearReceivedCalls();

    AddWorkflow("middle");
    var documents = await service.RefreshProjectAsync(_projectId, _actor);

    Assert.Equal("1.0.0", File(documents, BootstrapDocument.AgentsFileName).Version);
    var project = File(documents, ProjectPath);
    Assert.Equal("1.0.1", project.Version);
    Assert.Contains("# PROJECT 1.0.1", project.RenderedContent);
    Assert.Contains("`middle`", project.RenderedContent);
    await _documents.Received(1).UpdateAsync(Arg.Any<BootstrapDocument>(), Arg.Any<CancellationToken>());
    await _notifications.Received(1).UpsertBySourceAsync(
      _memberId, _projectId, Arg.Any<string>(), Arg.Is<string>(t => t.Contains("PROJECT.md")), Arg.Any<string>(),
      ENotificationCategory.Warning, BootstrapDocumentService.SyncRoute, Arg.Any<CancellationToken>());
  }

  /// <summary>Workflow de OUTRO projeto nao entra nem gera versao: o documento e por projeto.</summary>
  [Fact]
  public async Task Refresh_WorkflowDeOutroProjeto_NaoEntraNoDocumento()
  {
    AddWorkflow("basic").AssignProject(Guid.NewGuid(), _actor);

    var documents = await NewService().RefreshProjectAsync(_projectId, _actor);

    Assert.DoesNotContain("`basic`", File(documents, ProjectPath).RenderedContent);
  }

  [Fact]
  public async Task Refresh_SemModeloCompartilhado_DevolveVazioSemGravar()
  {
    _shared.Clear();

    var documents = await NewService().RefreshProjectAsync(_projectId, _actor);

    Assert.Empty(documents);
    await _documents.DidNotReceive().AddAsync(Arg.Any<BootstrapDocument>(), Arg.Any<CancellationToken>());
  }

  /// <summary>Antes da migration do PROJECT.md o AGENTS.md segue sendo renderizado sozinho.</summary>
  [Fact]
  public async Task Refresh_SemModeloDoProjectMd_RenderizaSoOAgentsMd()
  {
    _shared.Remove(BootstrapDocument.ProjectFileName);

    var documents = await NewService().RefreshProjectAsync(_projectId, _actor);

    Assert.Equal([BootstrapDocument.AgentsFileName], documents.Select(d => d.FileName));
  }

  /// <summary>Slug trocado: o PROJECT.md da pasta velha e desativado, senao a sincronizacao seguiria
  /// gravando nela.</summary>
  [Fact]
  public async Task Refresh_ProjectMdDeOutroCaminho_EDesativado()
  {
    var stale = BootstrapDocument.CreateForProject(_projectId, ".ai/slug-antigo/PROJECT.md", _actor);
    _saved[stale.FileName] = stale;

    await NewService().RefreshProjectAsync(_projectId, _actor);

    Assert.False(stale.IsActive);
    Assert.True(_saved[ProjectPath].IsActive);
    await _documents.Received(1).UpdateAsync(stale, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task RefreshAffected_SemProjeto_RenderizaTodosOsAtivosESeguraFalha()
  {
    _projects.GetAllAsync(Arg.Any<CancellationToken>()).Returns(Task.FromException<IReadOnlyList<Project>>(new InvalidOperationException("banco fora")));

    await NewService().RefreshAffectedAsync(null, _actor);

    await _documents.DidNotReceive().AddAsync(Arg.Any<BootstrapDocument>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task NotifyIfOutdated_ArquivosLocaisIguais_ApagaOAviso()
  {
    AddWorkflow("basic");
    var service = NewService();
    var documents = await service.RefreshProjectAsync(_projectId, _actor);
    foreach (var document in documents)
      _localFile.ReadContentHashAsync(document.FileName, Arg.Any<CancellationToken>()).Returns(document.ContentHash);
    _notifications.ClearReceivedCalls();

    await service.NotifyIfOutdatedAsync(_memberId, _projectId);

    await _notifications.Received(1).ClearBySourceAsync(
      BootstrapDocumentService.OutdatedSourceKey(_projectId), _memberId, Arg.Any<CancellationToken>());
  }

  /// <summary>Um arquivo em dia nao esconde o outro defasado: o aviso cita so o que difere.</summary>
  [Fact]
  public async Task NotifyIfOutdated_SoOProjectMdDiferente_AvisaCitandoEle()
  {
    AddWorkflow("basic");
    var service = NewService();
    var documents = await service.RefreshProjectAsync(_projectId, _actor);
    _localFile.ReadContentHashAsync(BootstrapDocument.AgentsFileName, Arg.Any<CancellationToken>())
      .Returns(File(documents, BootstrapDocument.AgentsFileName).ContentHash);
    _localFile.ReadContentHashAsync(ProjectPath, Arg.Any<CancellationToken>()).Returns("outro-hash");
    _notifications.ClearReceivedCalls();

    await service.NotifyIfOutdatedAsync(_memberId, _projectId);

    await _notifications.Received(1).UpsertBySourceAsync(
      _memberId, _projectId, BootstrapDocumentService.OutdatedSourceKey(_projectId),
      Arg.Is<string>(t => t.Contains("PROJECT.md") && t.Contains("desatualizado")),
      Arg.Is<string>(c => c.Contains("sera sobrescrito") && !c.Contains("do AGENTS.md")),
      ENotificationCategory.Warning, BootstrapDocumentService.SyncRoute, Arg.Any<CancellationToken>());
  }

  /// <summary>Primeiro login num projeto nunca renderizado: o servico renderiza (so banco) e,
  /// como os arquivos nao existem em disco, avisa que falta materializar.</summary>
  [Fact]
  public async Task NotifyIfOutdated_SemArquivoLocal_RenderizaEAvisaQueFaltaMaterializar()
  {
    AddWorkflow("basic");
    _localFile.ReadContentHashAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns((string?)null);

    await NewService().NotifyIfOutdatedAsync(_memberId, _projectId);

    Assert.Equal(2, _saved.Count);
    await _notifications.Received().UpsertBySourceAsync(
      _memberId, _projectId, Arg.Any<string>(), Arg.Any<string>(),
      Arg.Is<string>(c => c.Contains("ainda nao foi materializado")),
      ENotificationCategory.Warning, BootstrapDocumentService.SyncRoute, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task NotifyIfOutdated_FalhaDeLeitura_NaoPropaga()
  {
    AddWorkflow("basic");
    _localFile.ReadContentHashAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
      .Returns(Task.FromException<string?>(new IOException("disco")));

    await NewService().NotifyIfOutdatedAsync(_memberId, _projectId);
  }

  [Fact]
  public async Task MarkMaterialized_ApagaOAvisoDoUsuario()
  {
    await NewService().MarkMaterializedAsync(_memberId, _projectId);

    await _notifications.Received(1).ClearBySourceAsync(
      BootstrapDocumentService.OutdatedSourceKey(_projectId), _memberId, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task UpdateTemplate_ProjectMdCompartilhado_ReRenderizaOsProjetos()
  {
    AddWorkflow("basic");
    var service = NewService();
    await service.RefreshProjectAsync(_projectId, _actor);

    var template = await service.UpdateTemplateAsync(BootstrapDocument.ProjectFileName,
      null, "# NOVO {{VERSION}}\n{{PROJECT}}\n{{WORKFLOWS}}\n{{AGENTS}}\n{{MCP_SERVERS}}", _actor);

    Assert.False(template.IsOverride);
    Assert.Equal(BootstrapDocument.ProjectFileName, template.FileName);
    Assert.StartsWith("# NOVO {{VERSION}}", template.Template);
    await _documents.Received(1).UpdateAsync(Arg.Is<BootstrapDocument>(d => d.IsSharedTemplate), Arg.Any<CancellationToken>());
    Assert.Contains("# NOVO 1.0.1", _saved[ProjectPath].RenderedContent);
  }

  /// <summary>Sem os marcadores do catalogo o PROJECT.md de todo projeto perderia uma lista em
  /// silencio: o modelo compartilhado recusa o texto incompleto.</summary>
  [Fact]
  public async Task UpdateTemplate_ProjectMdSemMarcadores_Falha()
  {
    await Assert.ThrowsAsync<Domain.Exceptions.DomainException>(
      () => NewService().UpdateTemplateAsync(BootstrapDocument.ProjectFileName, null, "# sem marcadores {{VERSION}}", _actor));
  }

  /// <summary>O AGENTS.md e um so para todos os projetos do hub: marcador de projeto e recusado.</summary>
  [Theory]
  [InlineData("{{PROJECT}}")]
  [InlineData("{{WORKFLOWS}}")]
  [InlineData("{{PROJECT_SLUG}}")]
  public async Task UpdateTemplate_AgentsMdComMarcadorDeProjeto_Falha(string placeholder)
  {
    var error = await Assert.ThrowsAsync<Domain.Exceptions.DomainException>(
      () => NewService().UpdateTemplateAsync(BootstrapDocument.AgentsFileName, null, $"# AGENTS {{{{VERSION}}}}\n{placeholder}", _actor));

    Assert.Contains("generico", error.Message);
  }

  [Fact]
  public async Task UpdateTemplate_AgentsMdSobrescritaDeProjeto_Falha()
  {
    await Assert.ThrowsAsync<Domain.Exceptions.DomainException>(
      () => NewService().UpdateTemplateAsync(BootstrapDocument.AgentsFileName, _projectId, "# SO ESTE {{VERSION}}", _actor));
  }

  [Fact]
  public async Task UpdateTemplate_ProjectMdDoProjeto_GravaSobrescritaERenderizaComEla()
  {
    AddWorkflow("basic");

    var template = await NewService().UpdateTemplateAsync(
      BootstrapDocument.ProjectFileName, _projectId, "# SO ESTE PROJETO {{VERSION}}", _actor);

    Assert.True(template.IsOverride);
    Assert.Equal(_projectId.ToString(), template.ProjectId);
    Assert.Contains("# SO ESTE PROJETO 1.0.0", _saved[ProjectPath].RenderedContent);
  }

  [Fact]
  public async Task GetTemplate_InformaAsRegrasDeCadaModelo()
  {
    var service = NewService();

    var agents = await service.GetTemplateAsync(BootstrapDocument.AgentsFileName, null);
    var project = await service.GetTemplateAsync(BootstrapDocument.ProjectFileName, null);

    Assert.Equal(["{{VERSION}}"], agents!.RequiredPlaceholders);
    Assert.Contains("{{PROJECT}}", agents.ForbiddenPlaceholders);
    Assert.Contains("{{WORKFLOWS}}", project!.RequiredPlaceholders);
    Assert.Empty(project.ForbiddenPlaceholders);
  }

  [Fact]
  public async Task GetTemplate_ModeloDesconhecido_Falha()
  {
    await Assert.ThrowsAsync<Domain.Exceptions.DomainException>(
      () => NewService().GetTemplateAsync("OUTRO.md", null));
  }
}
