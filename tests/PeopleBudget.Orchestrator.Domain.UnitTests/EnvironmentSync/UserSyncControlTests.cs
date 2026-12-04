using PeopleBudget.Orchestrator.Domain.Aggregates.EnvironmentSync;
using PeopleBudget.Orchestrator.Domain.Enums;
using Xunit;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.EnvironmentSync;

/// <summary>RIC-197: transicoes de status do processo e upsert idempotente do
/// catalogo no <see cref="UserSyncControl"/> (identidade por Key).</summary>
public class UserSyncControlTests
{
  private static (string, string, string, string) Def(string key, string name = "Nome")
    => (key, name, "descricao", "tooltip");

  [Fact]
  public void Create_requires_user_and_project()
  {
    Assert.Throws<ArgumentException>(() => UserSyncControl.Create(Guid.Empty, Guid.NewGuid()));
    Assert.Throws<ArgumentException>(() => UserSyncControl.Create(Guid.NewGuid(), Guid.Empty));

    var control = UserSyncControl.Create(Guid.NewGuid(), Guid.NewGuid());
    Assert.NotEqual(Guid.Empty, control.Id);
    Assert.Empty(control.Processes);
  }

  [Fact]
  public void UpsertCatalog_adds_new_as_pending_with_own_id()
  {
    var control = UserSyncControl.Create(Guid.NewGuid(), Guid.NewGuid());

    control.UpsertCatalog(new[] { Def("agents-md"), Def("mcp-config") });

    Assert.Equal(2, control.Processes.Count);
    Assert.All(control.Processes, p =>
    {
      Assert.Equal(ESyncStatus.Pending, p.Status);
      Assert.NotEqual(Guid.Empty, p.Id);
    });
  }

  /// <summary>Re-upsert preserva status/hash dos existentes (identidade = Key),
  /// atualiza os textos e remove processos fora do catalogo atual.</summary>
  [Fact]
  public void UpsertCatalog_is_idempotent_preserving_state_and_pruning_removed()
  {
    var control = UserSyncControl.Create(Guid.NewGuid(), Guid.NewGuid());
    control.UpsertCatalog(new[] { Def("agents-md"), Def("wrapper-gemini") });
    var process = control.GetProcess("agents-md")!;
    process.MarkCompleted("hash-1", new[] { "AGENTS.md" });
    var originalId = process.Id;

    control.UpsertCatalog(new[] { Def("agents-md", "Novo rotulo"), Def("skills") });

    Assert.Equal(2, control.Processes.Count);
    var kept = control.GetProcess("agents-md")!;
    Assert.Equal(originalId, kept.Id);
    Assert.Equal(ESyncStatus.Completed, kept.Status);
    Assert.Equal("hash-1", kept.ContentHash);
    Assert.Equal("Novo rotulo", kept.DisplayName);
    Assert.Null(control.GetProcess("wrapper-gemini"));
    Assert.Equal(ESyncStatus.Pending, control.GetProcess("skills")!.Status);
  }

  [Fact]
  public void Status_transitions_carry_hash_paths_and_error()
  {
    var process = SyncProcess.Create("mcp-config", "Config de MCP", "d", "t");

    process.MarkRunning();
    Assert.Equal(ESyncStatus.Running, process.Status);

    process.MarkCompleted("abc", new[] { ".vscode/mcp.json" });
    Assert.Equal(ESyncStatus.Completed, process.Status);
    Assert.Equal("abc", process.ContentHash);
    Assert.Equal(new[] { ".vscode/mcp.json" }, process.TargetPaths.ToArray());
    Assert.Null(process.Error);

    process.MarkFailed("EPERM");
    Assert.Equal(ESyncStatus.Failed, process.Status);
    Assert.Equal("EPERM", process.Error);

    process.MarkPending();
    Assert.Equal(ESyncStatus.Pending, process.Status);
    Assert.Null(process.Error);

    process.MarkSkipped("provider nao liberado");
    Assert.Equal(ESyncStatus.Skipped, process.Status);
  }

  [Fact]
  public void AllSettledWithoutFailure_requires_every_process_completed_or_skipped()
  {
    var control = UserSyncControl.Create(Guid.NewGuid(), Guid.NewGuid());
    Assert.False(control.AllSettledWithoutFailure());

    control.UpsertCatalog(new[] { Def("agents-md"), Def("wrapper-gemini") });
    Assert.False(control.AllSettledWithoutFailure());

    control.GetProcess("agents-md")!.MarkCompleted("h", new[] { "AGENTS.md" });
    control.GetProcess("wrapper-gemini")!.MarkSkipped();
    Assert.True(control.AllSettledWithoutFailure());

    control.GetProcess("agents-md")!.MarkFailed("erro");
    Assert.False(control.AllSettledWithoutFailure());
  }
}
