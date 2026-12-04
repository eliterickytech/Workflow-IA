using Microsoft.Extensions.Logging.Abstractions;
using PeopleBudget.Orchestrator.Application.Interfaces.Execution;
using PeopleBudget.Orchestrator.Application.Models.Execution;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Infrastructure.Cli;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Cli;

public class ExecutionProgressTests
{
  [Fact]
  public async Task KiroCreditsAndExecutionIdentityAreSavedWithMonotonicCursor()
  {
    var store = new Store();
    using var scope = ExecutionProgressScope.Begin(store, Guid.NewGuid(), 1, "Backend", NullLogger.Instance)!;
    scope.SetCliTelemetry(new("kiro", "V3", "auto", "Remote", "worker", "sess_native", 0.25m));
    await scope.CompleteAsync("Finished");
    Assert.Equal(0.25m, store.Last!.Cli!.Credits);
    Assert.Equal("sess_native", store.Last.Cli.ExternalSessionId);
    Assert.Equal("Remote", store.Last.Cli.Channel);
    Assert.True(store.Last.Sequence > 1);
  }
  [Fact]
  public async Task ClaudeFragmentado_ContaFerramentaUmaVezSemPersistirConteudo()
  {
    var store = new Store();
    using var scope = ExecutionProgressScope.Begin(store, Guid.NewGuid(), 4, "Backend", NullLogger.Instance)!;
    var observer = new CliProgressObserver(scope, "claude");
    var sample = CliStreamSamples.Claude + "\n";
    foreach (var character in sample) observer.Observe(character.ToString());
    observer.Observe(sample);
    await scope.CompleteAsync("Finished");

    Assert.Equal(1, scope.Snapshot.ToolCalls);
    Assert.Equal("Pesquisando arquivos", scope.Snapshot.CurrentAction);
    Assert.NotNull(scope.Snapshot.FirstOutputAt);
    Assert.NotNull(scope.Snapshot.FirstResponseAt);
    Assert.NotNull(scope.Snapshot.LastOutputAt);
    Assert.DoesNotContain("listar", System.Text.Json.JsonSerializer.Serialize(scope.Snapshot));
    Assert.All(scope.Snapshot.Phases, phase => Assert.NotNull(phase.EndedAt));
    Assert.Equal("Finished", store.Last!.Status);
  }

  [Fact]
  public async Task GeminiReconheceFerramenta_TextoOuJsonInvalidoNaoInventamAcao()
  {
    using var scope = ExecutionProgressScope.Begin(new Store(), Guid.NewGuid(), 1, "Backend", NullLogger.Instance)!;
    var observer = new CliProgressObserver(scope, "gemini");
    observer.Observe("segredo no stderr\n{invalido}\n[]\n");
    Assert.Null(scope.Snapshot.CurrentAction);
    observer.Observe(CliStreamSamples.Gemini + "\n");
    Assert.Equal(1, scope.Snapshot.ToolCalls);
    Assert.Equal("Pesquisando arquivos", scope.Snapshot.CurrentAction);
    await scope.CompleteAsync("Finished");
  }

  [Fact]
  public async Task LinhaMuitoGrandeNaoImpedeProcessarProximoEvento()
  {
    using var scope = ExecutionProgressScope.Begin(new Store(), Guid.NewGuid(), 1, "Backend", NullLogger.Instance)!;
    var observer = new CliProgressObserver(scope, "claude");
    observer.Observe(new string('x', 300_000) + "\n" + CliStreamSamples.Claude + "\n");
    Assert.Equal(1, scope.Snapshot.ToolCalls);
    await scope.CompleteAsync("Finished");
  }

  [Fact]
  public async Task RamosConcorrentesNaoCompartilhamEscopo()
  {
    var store = new Store();
    using var parent = ExecutionProgressScope.Begin(store, Guid.NewGuid(), 1, "Pai", NullLogger.Instance)!;
    await Task.WhenAll(Enumerable.Range(0, 4).Select(index => Task.Run(async () => {
      using var child = ExecutionProgressScope.Begin(store, Guid.NewGuid(), index, "Filho", NullLogger.Instance)!;
      await Task.Yield();
      Assert.Same(child, ExecutionProgressScope.Current);
      child.SetPhase("LoadingInstructions");
      await child.CompleteAsync("Finished");
    })));
    Assert.Same(parent, ExecutionProgressScope.Current);
    Assert.Equal("RegisteringStep", parent.Snapshot.Phase);
    await parent.CompleteAsync("Finished");
  }

  [Fact]
  public async Task FalhaDeObservabilidadeNaoFalhaExecucao_NemRecebeEventosAposEncerrar()
  {
    using var scope = ExecutionProgressScope.Begin(new FailingStore(), Guid.NewGuid(), 1, "Backend", NullLogger.Instance)!;
    scope.SetPhase("RetrievingKnowledge");
    await scope.CompleteAsync("Cancelled");
    var snapshot = scope.Snapshot;
    scope.ObserveOutput("nao deve entrar", true);
    scope.SetPhase("Executing");
    Assert.Equal(snapshot, scope.Snapshot);
    Assert.Equal("Cancelled", snapshot.Status);
  }

  private sealed class Store : IExecutionProgressStore
  {
    public ExecutionProgressSnapshot? Last;
    public Task SaveAsync(ExecutionProgressSnapshot snapshot, CancellationToken ct) { Last = snapshot; return Task.CompletedTask; }
    public Task<IReadOnlyList<ExecutionProgressSnapshot>> GetAsync(Guid id, CancellationToken ct) => Task.FromResult<IReadOnlyList<ExecutionProgressSnapshot>>([]);
  }
  private sealed class FailingStore : IExecutionProgressStore
  {
    public Task SaveAsync(ExecutionProgressSnapshot snapshot, CancellationToken ct) => throw new InvalidOperationException("offline");
    public Task<IReadOnlyList<ExecutionProgressSnapshot>> GetAsync(Guid id, CancellationToken ct) => throw new InvalidOperationException();
  }
}
