using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Infrastructure.Workspace;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Workspace;

public sealed class ExecutionChecklistPlanWriterTests : IDisposable
{
  private readonly string _root = Directory.CreateTempSubdirectory("checklist-plan-").FullName;
  private ExecutionWorkspaceInfo Workspace => new(_root, _root, _root, "DRH-1", _root, _root, _root);
  private static ExecutionChecklistDto Snapshot(Guid id, int version, bool branchChecked) => new(id, "DRH-1", "Issue", false, 1,
    DateTime.UtcNow, [new("ac-1", "Criterion", false, "Arquivo exportado completo", 100, false, null, null, null),
      new("step-1", "Step", false, "Preparar branch e Mongo e PR", 140, true, DateTime.UtcNow, "agent", "Historico")],
    [new(4, "ExpertDeveloper", Guid.NewGuid(), branchChecked ? 1 : 0,
      StageChecklistPolicy.For("ExpertDeveloper").Select(i => new StageChecklistItemDto(i.Id, i.Title,
        branchChecked && i.Id == "branch", branchChecked && i.Id == "branch" ? "Branch conferida" : null, null)).ToList())],
    StagePolicyVersion: 1, SnapshotVersion: version);

  [Fact]
  public async Task PlanDistinguishesPendingSuccessAndFailure()
  {
    var dto = Snapshot(Guid.NewGuid(), 1, true);
    var stage = dto.Stages![0];
    dto = dto with { Stages = [stage with { Items = stage.Items.Select(i => i.Id == "pull-request"
      ? i with { Status = "Failed", Evidence = "Provedor indisponivel" } : i).ToList() }] };
    await new ExecutionChecklistPlanWriter().WriteAsync(Workspace, dto, default);
    var text = await File.ReadAllTextAsync(Path.Combine(_root, "plan.md"));
    Assert.Contains("**branch** - Criar a branch a partir da base correta - Sucesso", text);
    Assert.Contains("**pull-request** - Abrir PR seguindo os templates do projeto - Erro", text);
    Assert.Contains("**acceptance-plan** - Definir os criterios de aceite do desenvolvimento - Pendente", text);
    Assert.Contains("Provedor indisponivel", text);
  }

  [Fact]
  public async Task PreservesTechnicalPlanAndWritesOnlyAcceptanceCriteriaInPlanningChecklist()
  {
    var path = Path.Combine(_root, "plan.md");
    await File.WriteAllTextAsync(path, "# Plano tecnico\n\nEscopo original preservado.\n");
    var writer = new ExecutionChecklistPlanWriter();
    var dto = Snapshot(Guid.NewGuid(), 1, false);
    await writer.WriteAsync(Workspace, dto, default);
    var text = await File.ReadAllTextAsync(path);
    Assert.Contains("Escopo original preservado.", text);
    Assert.Contains("- [ ] **branch**", text);
    Assert.Contains("- [ ] ac-1: Arquivo exportado completo", text);
    Assert.DoesNotContain("Preparar branch e Mongo e PR", text);
    Assert.False((await File.ReadAllBytesAsync(path)).Take(3).SequenceEqual(new byte[] { 0xef, 0xbb, 0xbf }));
  }

  [Fact]
  public async Task MarksAreUpdatedWithoutDuplicateBlocksAndOlderSnapshotsCannotOverwriteNewerOnes()
  {
    var writer = new ExecutionChecklistPlanWriter();
    var id = Guid.NewGuid();
    await writer.WriteAsync(Workspace, Snapshot(id, 1, false), default);
    var newer = Snapshot(id, 2, true);
    await writer.WriteAsync(Workspace, newer, default);
    await writer.WriteAsync(Workspace, newer, default);
    await writer.WriteAsync(Workspace, Snapshot(id, 1, false), default);
    var text = await File.ReadAllTextAsync(Path.Combine(_root, "plan.md"));
    Assert.Contains("- [x] **branch**", text);
    Assert.Equal(1, text.Split(ExecutionChecklistPlanWriter.Start).Length - 1);
  }

  [Fact]
  public async Task MalformedManagedBlockDoesNotDestroyExistingPlan()
  {
    var path = Path.Combine(_root, "plan.md");
    var original = "# Plano\n" + ExecutionChecklistPlanWriter.Start + "\nconteudo interrompido";
    await File.WriteAllTextAsync(path, original);
    await Assert.ThrowsAsync<IOException>(() => new ExecutionChecklistPlanWriter().WriteAsync(Workspace, Snapshot(Guid.NewGuid(), 1, false), default));
    Assert.Equal(original, await File.ReadAllTextAsync(path));
  }

  public void Dispose() => Directory.Delete(_root, recursive: true);
}
