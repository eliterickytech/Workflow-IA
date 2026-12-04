using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Models.Scoping;
using PeopleBudget.Orchestrator.Application.Commands.SubProjects;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Queries.SubProjects;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
// Aliases de tipo pros aggregates: evitam colisao entre os segmentos de
// namespace "Project"/"SubProject" e os TIPOS homonimos (CS0118). Nao
// importamos o namespace Domain.Aggregates.Project.
using ProjectAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Project.Project;
using SubProjectAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Project.SubProject;

namespace PeopleBudget.Orchestrator.Application.UnitTests.SubProjects;

// Cobre Commands/SubProjects e Queries/SubProjects. Escrita passa pelo aggregate
// Project (IProjectRepository); leitura usa a fachada ISubProjectRepository.
// Subprojeto e filho embutido: sem Slug, TechnologyId como value object.
public class SubProjectHandlersTests
{
  private readonly IProjectRepository _projects = Substitute.For<IProjectRepository>();
  private readonly ISubProjectRepository _subProjects = Substitute.For<ISubProjectRepository>();
  private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();

  public SubProjectHandlersTests()
    => _currentUser.IsGlobalAdmin.Returns(true);

  private static SubProjectAggregate SubFor(Guid projectId, string name)
  {
    var sub = SubProjectAggregate.Create(name, name, "d", null, null, Guid.NewGuid());
    sub.AttachProject(new ProjectId(projectId));
    return sub;
  }

  private static ProjectAggregate NewProject()
    => ProjectAggregate.Create("HR-PEOPLEBUDGET", "hr-peoplebudget", "Produto", Guid.NewGuid());

  // Projeto ja com um subprojeto embutido; retorna (projeto, subprojeto).
  private static (ProjectAggregate Project, SubProjectAggregate Sub) NewProjectWithSub()
  {
    var project = NewProject();
    var sub = project.AddSubProject("Worker", "Worker", "servico worker", null, null, Guid.NewGuid());
    return (project, sub);
  }

  // ---- CreateSubProjectCommandHandler ----

  [Fact]
  public async Task Create_WhenProjectFound_AddsSubProjectAndUpdates()
  {
    var project = NewProject();
    _projects.GetByIdAsync(Arg.Any<ProjectId>(), Arg.Any<CancellationToken>()).Returns(project);
    var handler = new CreateSubProjectCommandHandler(_projects);
    var techId = Guid.NewGuid();
    var req = new CreateSubProjectRequest(
      "UI", "FrontEnd", "camada de apresentacao", project.Id.Value.ToString(), techId.ToString(), "../repo/ui");

    var dto = await handler.Handle(new CreateSubProjectCommand(req, Guid.NewGuid()), CancellationToken.None);

    Assert.Equal("UI", dto.Name);
    Assert.Equal("FrontEnd", dto.DisplayName);
    Assert.Equal("camada de apresentacao", dto.Description);
    // Ramo com TechnologyId preenchido.
    Assert.Equal(techId.ToString(), dto.TechnologyId);
    Assert.Equal("../repo/ui", dto.RepoPath);
    Assert.Equal(project.Id.Value.ToString(), dto.ProjectId);
    await _projects.Received(1).UpdateAsync(project, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Create_WithoutTechnology_LeavesTechnologyNull()
  {
    var project = NewProject();
    _projects.GetByIdAsync(Arg.Any<ProjectId>(), Arg.Any<CancellationToken>()).Returns(project);
    var handler = new CreateSubProjectCommandHandler(_projects);
    // TechnologyId em branco -> ramo que mantem null.
    var req = new CreateSubProjectRequest("Lib", null, "biblioteca", project.Id.Value.ToString(), "  ", null);

    var dto = await handler.Handle(new CreateSubProjectCommand(req, Guid.NewGuid()), CancellationToken.None);

    Assert.Null(dto.TechnologyId);
    // DisplayName ausente cai para o Name (regra do aggregate).
    Assert.Equal("Lib", dto.DisplayName);
  }

  [Fact]
  public async Task Create_WhenProjectMissing_ThrowsDomainException()
  {
    _projects.GetByIdAsync(Arg.Any<ProjectId>(), Arg.Any<CancellationToken>()).Returns((ProjectAggregate?)null);
    var handler = new CreateSubProjectCommandHandler(_projects);
    var req = new CreateSubProjectRequest("X", null, "d", Guid.NewGuid().ToString(), null, null);

    await Assert.ThrowsAsync<DomainException>(
      () => handler.Handle(new CreateSubProjectCommand(req, Guid.NewGuid()), CancellationToken.None));
  }

  // ---- UpdateSubProjectCommandHandler ----

  [Fact]
  public async Task Update_WhenFound_AppliesChangesAndUpdates()
  {
    var (project, sub) = NewProjectWithSub();
    _projects.GetBySubProjectIdAsync(Arg.Any<SubProjectId>(), Arg.Any<CancellationToken>()).Returns(project);
    var handler = new UpdateSubProjectCommandHandler(_projects);
    var techId = Guid.NewGuid();
    var req = new UpdateSubProjectRequest("Worker v2", "WorkerNovo", "nova desc", techId.ToString(), "../repo/worker");

    var dto = await handler.Handle(
      new UpdateSubProjectCommand(sub.Id.Value.ToString(), req, Guid.NewGuid()), CancellationToken.None);

    Assert.Equal("Worker v2", dto.Name);
    Assert.Equal("WorkerNovo", dto.DisplayName);
    Assert.Equal("nova desc", dto.Description);
    Assert.Equal(techId.ToString(), dto.TechnologyId);
    await _projects.Received(1).UpdateAsync(project, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Update_WithoutTechnology_ClearsTechnology()
  {
    var (project, sub) = NewProjectWithSub();
    _projects.GetBySubProjectIdAsync(Arg.Any<SubProjectId>(), Arg.Any<CancellationToken>()).Returns(project);
    var handler = new UpdateSubProjectCommandHandler(_projects);
    // Ramo TechnologyId em branco -> null.
    var req = new UpdateSubProjectRequest("Worker", null, "d", null, null);

    var dto = await handler.Handle(
      new UpdateSubProjectCommand(sub.Id.Value.ToString(), req, Guid.NewGuid()), CancellationToken.None);

    Assert.Null(dto.TechnologyId);
  }

  [Fact]
  public async Task Update_WhenProjectMissing_ThrowsDomainException()
  {
    _projects.GetBySubProjectIdAsync(Arg.Any<SubProjectId>(), Arg.Any<CancellationToken>()).Returns((ProjectAggregate?)null);
    var handler = new UpdateSubProjectCommandHandler(_projects);
    var req = new UpdateSubProjectRequest("N", null, "d", null, null);

    await Assert.ThrowsAsync<DomainException>(
      () => handler.Handle(new UpdateSubProjectCommand(Guid.NewGuid().ToString(), req, Guid.NewGuid()), CancellationToken.None));
  }

  // ---- DeactivateSubProjectCommandHandler ----

  [Fact]
  public async Task Deactivate_WhenFound_DeactivatesAndUpdates()
  {
    var (project, sub) = NewProjectWithSub();
    _projects.GetBySubProjectIdAsync(Arg.Any<SubProjectId>(), Arg.Any<CancellationToken>()).Returns(project);
    var handler = new DeactivateSubProjectCommandHandler(_projects);

    var dto = await handler.Handle(new DeactivateSubProjectCommand(sub.Id.Value.ToString()), CancellationToken.None);

    Assert.False(dto.IsActive);
    await _projects.Received(1).UpdateAsync(project, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Deactivate_WhenProjectMissing_ThrowsDomainException()
  {
    _projects.GetBySubProjectIdAsync(Arg.Any<SubProjectId>(), Arg.Any<CancellationToken>()).Returns((ProjectAggregate?)null);
    var handler = new DeactivateSubProjectCommandHandler(_projects);

    await Assert.ThrowsAsync<DomainException>(
      () => handler.Handle(new DeactivateSubProjectCommand(Guid.NewGuid().ToString()), CancellationToken.None));
  }

  // ---- AddSubProjectDiagramCommandHandler ----

  [Fact]
  public async Task AddDiagram_WhenFound_AddsDiagramAndUpdates()
  {
    var (project, sub) = NewProjectWithSub();
    _projects.GetBySubProjectIdAsync(Arg.Any<SubProjectId>(), Arg.Any<CancellationToken>()).Returns(project);
    var handler = new AddSubProjectDiagramCommandHandler(_projects, _currentUser);
    var req = new AddSubProjectDiagramRequest("Fluxo", "graph TD; A-->B", "mermaid");

    var dto = await handler.Handle(
      new AddSubProjectDiagramCommand(sub.Id.Value.ToString(), req), CancellationToken.None);

    var diagram = Assert.Single(dto.Diagrams);
    Assert.Equal("Fluxo", diagram.Name);
    Assert.Equal("mermaid", diagram.Format);
    await _projects.Received(1).UpdateAsync(project, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task AddDiagram_WhenProjectMissing_ThrowsDomainException()
  {
    _projects.GetBySubProjectIdAsync(Arg.Any<SubProjectId>(), Arg.Any<CancellationToken>()).Returns((ProjectAggregate?)null);
    var handler = new AddSubProjectDiagramCommandHandler(_projects, _currentUser);
    var req = new AddSubProjectDiagramRequest("N", "c", "mermaid");

    await Assert.ThrowsAsync<DomainException>(
      () => handler.Handle(new AddSubProjectDiagramCommand(Guid.NewGuid().ToString(), req), CancellationToken.None));
  }

  // ---- AddSubProjectInstructionCommandHandler ----

  [Fact]
  public async Task AddInstruction_WhenFound_AddsInstructionAndUpdates()
  {
    var (project, sub) = NewProjectWithSub();
    _projects.GetBySubProjectIdAsync(Arg.Any<SubProjectId>(), Arg.Any<CancellationToken>()).Returns(project);
    var handler = new AddSubProjectInstructionCommandHandler(_projects, _currentUser);
    var req = new AddSubProjectInstructionRequest("Build", "Como buildar", "dotnet build", 1);

    var dto = await handler.Handle(
      new AddSubProjectInstructionCommand(sub.Id.Value.ToString(), req), CancellationToken.None);

    var instruction = Assert.Single(dto.Instructions);
    Assert.Equal("Build", instruction.Category);
    Assert.Equal("Como buildar", instruction.Title);
    Assert.Equal(1, instruction.Order);
    await _projects.Received(1).UpdateAsync(project, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task AddInstruction_WhenProjectMissing_ThrowsDomainException()
  {
    _projects.GetBySubProjectIdAsync(Arg.Any<SubProjectId>(), Arg.Any<CancellationToken>()).Returns((ProjectAggregate?)null);
    var handler = new AddSubProjectInstructionCommandHandler(_projects, _currentUser);
    var req = new AddSubProjectInstructionRequest("Cat", "T", "C", 0);

    await Assert.ThrowsAsync<DomainException>(
      () => handler.Handle(new AddSubProjectInstructionCommand(Guid.NewGuid().ToString(), req), CancellationToken.None));
  }

  // ---- UpdateSubProjectInstructionCommandHandler ----

  [Fact]
  public async Task UpdateInstruction_WhenFound_UpdatesAndPersists()
  {
    var (project, sub) = NewProjectWithSub();
    sub.AddInstruction("Build", "Antigo", "old", 1);
    var insId = sub.Instructions.First().Id.Value.ToString();
    _projects.GetBySubProjectIdAsync(Arg.Any<SubProjectId>(), Arg.Any<CancellationToken>()).Returns(project);
    var handler = new UpdateSubProjectInstructionCommandHandler(_projects, _currentUser);
    var req = new UpdateSubProjectInstructionRequest("Arquitetura", "Novo", "new content", 3);

    var dto = await handler.Handle(
      new UpdateSubProjectInstructionCommand(sub.Id.Value.ToString(), insId, req), CancellationToken.None);

    var ins = Assert.Single(dto.Instructions);
    Assert.Equal("Arquitetura", ins.Category);
    Assert.Equal("Novo", ins.Title);
    Assert.Equal("new content", ins.Content);
    Assert.Equal(3, ins.Order);
    await _projects.Received(1).UpdateAsync(project, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task UpdateInstruction_WhenInstructionMissing_ThrowsDomainException()
  {
    var (project, sub) = NewProjectWithSub();
    _projects.GetBySubProjectIdAsync(Arg.Any<SubProjectId>(), Arg.Any<CancellationToken>()).Returns(project);
    var handler = new UpdateSubProjectInstructionCommandHandler(_projects, _currentUser);
    var req = new UpdateSubProjectInstructionRequest("c", "t", "x", 0);

    await Assert.ThrowsAsync<DomainException>(
      () => handler.Handle(new UpdateSubProjectInstructionCommand(sub.Id.Value.ToString(), Guid.NewGuid().ToString(), req), CancellationToken.None));
  }

  [Fact]
  public async Task UpdateInstruction_WhenProjectMissing_ThrowsDomainException()
  {
    _projects.GetBySubProjectIdAsync(Arg.Any<SubProjectId>(), Arg.Any<CancellationToken>()).Returns((ProjectAggregate?)null);
    var handler = new UpdateSubProjectInstructionCommandHandler(_projects, _currentUser);
    var req = new UpdateSubProjectInstructionRequest("c", "t", "x", 0);

    await Assert.ThrowsAsync<DomainException>(
      () => handler.Handle(new UpdateSubProjectInstructionCommand(Guid.NewGuid().ToString(), Guid.NewGuid().ToString(), req), CancellationToken.None));
  }

  // ---- RemoveSubProjectInstructionCommandHandler ----

  [Fact]
  public async Task RemoveInstruction_WhenFound_RemovesAndPersists()
  {
    var (project, sub) = NewProjectWithSub();
    sub.AddInstruction("Build", "T", "c", 1);
    var insId = sub.Instructions.First().Id.Value.ToString();
    _projects.GetBySubProjectIdAsync(Arg.Any<SubProjectId>(), Arg.Any<CancellationToken>()).Returns(project);
    var handler = new RemoveSubProjectInstructionCommandHandler(_projects, _currentUser);

    var dto = await handler.Handle(
      new RemoveSubProjectInstructionCommand(sub.Id.Value.ToString(), insId), CancellationToken.None);

    Assert.Empty(dto.Instructions);
    await _projects.Received(1).UpdateAsync(project, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task RemoveInstruction_WhenProjectMissing_ThrowsDomainException()
  {
    _projects.GetBySubProjectIdAsync(Arg.Any<SubProjectId>(), Arg.Any<CancellationToken>()).Returns((ProjectAggregate?)null);
    var handler = new RemoveSubProjectInstructionCommandHandler(_projects, _currentUser);

    await Assert.ThrowsAsync<DomainException>(
      () => handler.Handle(new RemoveSubProjectInstructionCommand(Guid.NewGuid().ToString(), Guid.NewGuid().ToString()), CancellationToken.None));
  }

  // ---- ReorderSubProjectInstructionsCommandHandler ----

  [Fact]
  public async Task ReorderInstructions_WhenFound_ReordersAndPersists()
  {
    var (project, sub) = NewProjectWithSub();
    sub.AddInstruction("a", "t1", "c1", 5);
    sub.AddInstruction("b", "t2", "c2", 6);
    var firstId = sub.Instructions.First(i => i.Title == "t1").Id.Value.ToString();
    var secondId = sub.Instructions.First(i => i.Title == "t2").Id.Value.ToString();
    _projects.GetBySubProjectIdAsync(Arg.Any<SubProjectId>(), Arg.Any<CancellationToken>()).Returns(project);
    var handler = new ReorderSubProjectInstructionsCommandHandler(_projects, _currentUser);
    var req = new ReorderSubProjectInstructionsRequest(new List<string> { secondId, firstId });

    var dto = await handler.Handle(
      new ReorderSubProjectInstructionsCommand(sub.Id.Value.ToString(), req), CancellationToken.None);

    // dto.Instructions vem ordenado por Order (ToDto aplica OrderBy(Order)).
    Assert.Equal("t2", dto.Instructions[0].Title);
    Assert.Equal("t1", dto.Instructions[1].Title);
    await _projects.Received(1).UpdateAsync(project, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task ReorderInstructions_WhenProjectMissing_ThrowsDomainException()
  {
    _projects.GetBySubProjectIdAsync(Arg.Any<SubProjectId>(), Arg.Any<CancellationToken>()).Returns((ProjectAggregate?)null);
    var handler = new ReorderSubProjectInstructionsCommandHandler(_projects, _currentUser);
    var req = new ReorderSubProjectInstructionsRequest(new List<string> { Guid.NewGuid().ToString() });

    await Assert.ThrowsAsync<DomainException>(
      () => handler.Handle(new ReorderSubProjectInstructionsCommand(Guid.NewGuid().ToString(), req), CancellationToken.None));
  }

  // ---- UpdateSubProjectDiagramCommandHandler ----

  [Fact]
  public async Task UpdateDiagram_WhenFound_UpdatesAndPersists()
  {
    var (project, sub) = NewProjectWithSub();
    sub.AddDiagram("Fluxo", "old", "mermaid");
    var did = sub.Diagrams.First().Id.Value.ToString();
    _projects.GetBySubProjectIdAsync(Arg.Any<SubProjectId>(), Arg.Any<CancellationToken>()).Returns(project);
    var handler = new UpdateSubProjectDiagramCommandHandler(_projects, _currentUser);
    var req = new UpdateSubProjectDiagramRequest("Arquitetura", "graph LR; X-->Y", "mermaid");

    var dto = await handler.Handle(
      new UpdateSubProjectDiagramCommand(sub.Id.Value.ToString(), did, req), CancellationToken.None);

    var d = Assert.Single(dto.Diagrams);
    Assert.Equal("Arquitetura", d.Name);
    Assert.Equal("graph LR; X-->Y", d.Content);
    await _projects.Received(1).UpdateAsync(project, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task UpdateDiagram_WhenDiagramMissing_ThrowsDomainException()
  {
    var (project, sub) = NewProjectWithSub();
    _projects.GetBySubProjectIdAsync(Arg.Any<SubProjectId>(), Arg.Any<CancellationToken>()).Returns(project);
    var handler = new UpdateSubProjectDiagramCommandHandler(_projects, _currentUser);
    var req = new UpdateSubProjectDiagramRequest("n", "c", "mermaid");

    await Assert.ThrowsAsync<DomainException>(
      () => handler.Handle(new UpdateSubProjectDiagramCommand(sub.Id.Value.ToString(), Guid.NewGuid().ToString(), req), CancellationToken.None));
  }

  [Fact]
  public async Task UpdateDiagram_WhenProjectMissing_ThrowsDomainException()
  {
    _projects.GetBySubProjectIdAsync(Arg.Any<SubProjectId>(), Arg.Any<CancellationToken>()).Returns((ProjectAggregate?)null);
    var handler = new UpdateSubProjectDiagramCommandHandler(_projects, _currentUser);
    var req = new UpdateSubProjectDiagramRequest("n", "c", "mermaid");

    await Assert.ThrowsAsync<DomainException>(
      () => handler.Handle(new UpdateSubProjectDiagramCommand(Guid.NewGuid().ToString(), Guid.NewGuid().ToString(), req), CancellationToken.None));
  }

  // ---- RemoveSubProjectDiagramCommandHandler ----

  [Fact]
  public async Task RemoveDiagram_WhenFound_RemovesAndPersists()
  {
    var (project, sub) = NewProjectWithSub();
    sub.AddDiagram("Fluxo", "c", "mermaid");
    var did = sub.Diagrams.First().Id.Value.ToString();
    _projects.GetBySubProjectIdAsync(Arg.Any<SubProjectId>(), Arg.Any<CancellationToken>()).Returns(project);
    var handler = new RemoveSubProjectDiagramCommandHandler(_projects, _currentUser);

    var dto = await handler.Handle(
      new RemoveSubProjectDiagramCommand(sub.Id.Value.ToString(), did), CancellationToken.None);

    Assert.Empty(dto.Diagrams);
    await _projects.Received(1).UpdateAsync(project, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task RemoveDiagram_WhenProjectMissing_ThrowsDomainException()
  {
    _projects.GetBySubProjectIdAsync(Arg.Any<SubProjectId>(), Arg.Any<CancellationToken>()).Returns((ProjectAggregate?)null);
    var handler = new RemoveSubProjectDiagramCommandHandler(_projects, _currentUser);

    await Assert.ThrowsAsync<DomainException>(
      () => handler.Handle(new RemoveSubProjectDiagramCommand(Guid.NewGuid().ToString(), Guid.NewGuid().ToString()), CancellationToken.None));
  }

  // ---- SetSubProjectStackKeyCommandHandler ----

  [Fact]
  public async Task SetStackKey_WhenFound_SetsAndPersists()
  {
    var (project, sub) = NewProjectWithSub();
    _projects.GetBySubProjectIdAsync(Arg.Any<SubProjectId>(), Arg.Any<CancellationToken>()).Returns(project);
    var handler = new SetSubProjectStackKeyCommandHandler(_projects);
    var req = new SetSubProjectStackKeyRequest("management");

    var dto = await handler.Handle(new SetSubProjectStackKeyCommand(sub.Id.Value.ToString(), req), CancellationToken.None);

    Assert.Equal("management", dto.StackKey);
    await _projects.Received(1).UpdateAsync(project, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task SetStackKey_WhenProjectMissing_ThrowsDomainException()
  {
    _projects.GetBySubProjectIdAsync(Arg.Any<SubProjectId>(), Arg.Any<CancellationToken>()).Returns((ProjectAggregate?)null);
    var handler = new SetSubProjectStackKeyCommandHandler(_projects);
    var req = new SetSubProjectStackKeyRequest("x");

    await Assert.ThrowsAsync<DomainException>(
      () => handler.Handle(new SetSubProjectStackKeyCommand(Guid.NewGuid().ToString(), req), CancellationToken.None));
  }

  // ---- GetSubProjectByIdQueryHandler ----

  [Fact]
  public async Task GetById_WhenFound_ReturnsDto()
  {
    var sub = SubProjectAggregate.Create("Management", "Management", "gestao", null, null, Guid.NewGuid());
    _subProjects.GetByIdAsync(Arg.Any<SubProjectId>(), Arg.Any<CancellationToken>()).Returns(sub);
    var handler = new GetSubProjectByIdQueryHandler(_subProjects, _currentUser);

    var dto = await handler.Handle(new GetSubProjectByIdQuery(sub.Id.Value.ToString()), CancellationToken.None);

    Assert.Equal(sub.Id.Value.ToString(), dto.Id);
    Assert.Equal("Management", dto.Name);
  }

  [Fact]
  public async Task GetById_WhenMissing_ThrowsDomainException()
  {
    _subProjects.GetByIdAsync(Arg.Any<SubProjectId>(), Arg.Any<CancellationToken>()).Returns((SubProjectAggregate?)null);
    var handler = new GetSubProjectByIdQueryHandler(_subProjects, _currentUser);

    await Assert.ThrowsAsync<DomainException>(
      () => handler.Handle(new GetSubProjectByIdQuery(Guid.NewGuid().ToString()), CancellationToken.None));
  }

  // ---- ListSubProjectsQueryHandler ----

  [Fact]
  public async Task List_ScopesSubProjectsToAccessibleProjects()
  {
    var projectA = Guid.NewGuid();
    var projectB = Guid.NewGuid();
    _subProjects.GetAllAsync(Arg.Any<CancellationToken>())
      .Returns((IReadOnlyList<SubProjectAggregate>)new List<SubProjectAggregate>
      {
        SubFor(projectA, "A-Worker"),
        SubFor(projectB, "B-Worker"),
      });
    // Escopo narrowed a projectA; o subprojeto de projectB nao pode vazar.
    _currentUser.GetProjectScopeAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
      .Returns(ProjectScope.Of(new[] { projectA }));
    var handler = new ListSubProjectsQueryHandler(_subProjects, _currentUser);

    var result = await handler.Handle(new ListSubProjectsQuery(), CancellationToken.None);

    Assert.Single(result);
    Assert.Equal("A-Worker", result[0].Name);
  }

  [Fact]
  public async Task List_AsGlobalAdmin_ReturnsAllSubProjects()
  {
    _subProjects.GetAllAsync(Arg.Any<CancellationToken>())
      .Returns((IReadOnlyList<SubProjectAggregate>)new List<SubProjectAggregate>
      {
        SubFor(Guid.NewGuid(), "A"),
        SubFor(Guid.NewGuid(), "B"),
      });
    _currentUser.GetProjectScopeAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
      .Returns(ProjectScope.All);
    var handler = new ListSubProjectsQueryHandler(_subProjects, _currentUser);

    var result = await handler.Handle(new ListSubProjectsQuery(), CancellationToken.None);

    Assert.Equal(2, result.Count);
  }
}
