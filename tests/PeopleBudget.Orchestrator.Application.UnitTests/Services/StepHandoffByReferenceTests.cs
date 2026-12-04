using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Services;

/// <summary>
/// RIC-227, Frente 14. O que precisa ficar provado: com a entrega ja gravada em disco, o passo
/// seguinte recebe o CAMINHO e nao o texto inteiro — e, sem arquivo, nada e perdido, porque
/// mandar o agente abrir um arquivo inexistente troca contexto por uma ida em falso.
/// </summary>
public class StepHandoffByReferenceTests : IDisposable
{
  private const string Activity = "RIC-227";

  private readonly string _temp = Path.Combine(Path.GetTempPath(), $"pb-handoff-{Guid.NewGuid():N}");

  private ExecutionWorkspaceInfo Workspace(string? deliverables = null)
    => new(
      RootPath: _temp,
      SourceRepositoryPath: _temp,
      RepositoryPath: _temp,
      WorkingBranch: "RIC-227",
      ArtifactsPath: Path.Combine(_temp, "artifacts"),
      LogsPath: Path.Combine(_temp, "logs"),
      DeliverablesPath: deliverables ?? Path.Combine(_temp, "out"));

  private string WriteDeliverable(string relativePath, string content)
  {
    var full = Path.Combine(Path.Combine(_temp, "out"), relativePath);
    Directory.CreateDirectory(Path.GetDirectoryName(full)!);
    File.WriteAllText(full, content);
    return full;
  }

  [Fact]
  public void Resolve_UsesDeliverables_AndResolvesActivityPlaceholder()
  {
    var path = StepArtifactPath.Resolve(Workspace(), "{Activity}/spec.md", Activity);

    Assert.Equal(Path.Combine(Path.Combine(_temp, "out"), "RIC-227/spec.md"), path);
  }

  [Fact]
  public void Resolve_FallsBackToArtifacts_WhenDeliverablesIsEmpty()
  {
    var path = StepArtifactPath.Resolve(Workspace(deliverables: string.Empty), "spec.md", Activity);

    Assert.Equal(Path.Combine(_temp, "artifacts", "spec.md"), path);
  }

  [Fact]
  public void ResolveExisting_IsNull_WhenFileWasNotWrittenYet()
    => Assert.Null(StepArtifactPath.ResolveExisting(Workspace(), "spec.md", Activity));

  [Fact]
  public void ResolveExisting_ReturnsPath_WhenDeliverableIsOnDisk()
  {
    var written = WriteDeliverable("spec.md", "conteudo");

    Assert.Equal(written, StepArtifactPath.ResolveExisting(Workspace(), "spec.md", Activity));
  }

  [Fact]
  public void ChainContext_CarriesFullText_WhenThereIsNoArtifact()
  {
    var output = new string('x', PromptSections.PreviousOutputPreviewChars * 2);

    var section = PromptSections.BuildChainContextSection(output, null);

    Assert.Contains(output, section);
    Assert.DoesNotContain("gravada em", section);
  }

  [Fact]
  public void ChainContext_CarriesPathAndPreview_WhenArtifactExists()
  {
    var output = new string('x', PromptSections.PreviousOutputPreviewChars * 2);

    var section = PromptSections.BuildChainContextSection(output, @"C:\out\RIC-227\spec.md");

    Assert.Contains(@"C:\out\RIC-227\spec.md", section);
    Assert.DoesNotContain(output, section);
    Assert.True(
      section.Length < output.Length,
      "o handoff por referencia precisa ser MENOR que o texto que substitui");
  }

  [Fact]
  public void ChainContext_KeepsShortOutputWhole_EvenWithArtifact()
  {
    var section = PromptSections.BuildChainContextSection("resumo curto", @"C:\out\spec.md");

    Assert.Contains("resumo curto", section);
    Assert.Contains(@"C:\out\spec.md", section);
  }

  [Fact]
  public void ChainContext_IsEmpty_WhenThereIsNoPreviousOutput()
    => Assert.Equal(string.Empty, PromptSections.BuildChainContextSection(null, @"C:\out\spec.md"));

  public void Dispose()
  {
    try { if (Directory.Exists(_temp)) Directory.Delete(_temp, recursive: true); }
    catch (IOException) { }
    GC.SuppressFinalize(this);
  }
}
