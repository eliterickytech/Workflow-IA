using PeopleBudget.Orchestrator.Domain.Aggregates.Bootstrap;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates;

/// <summary>
/// AGENTS.md por projeto (RIC-280): o modelo compartilhado guarda o texto com marcadores; o
/// documento do projeto guarda a renderizacao e so ganha versao nova quando o texto final muda.
/// </summary>
public class BootstrapDocumentTests
{
  private static readonly Guid Actor = Guid.NewGuid();

  [Fact]
  public void CreateSharedTemplate_GuardaTextoSemProjetoNemRenderizacao()
  {
    var sut = BootstrapDocument.CreateSharedTemplate("AGENTS.md", "# {{PROJECT}}", Actor);

    Assert.True(sut.IsSharedTemplate);
    Assert.Null(sut.ProjectId);
    Assert.Equal("# {{PROJECT}}", sut.Template);
    Assert.Equal(string.Empty, sut.RenderedContent);
    Assert.Null(sut.ContentHash);
    Assert.Equal(SemanticVersion.Initial, sut.Version);
    Assert.True(sut.IsActive);
    Assert.Equal(Actor, sut.CreatedBy);
  }

  [Fact]
  public void CreateSharedTemplate_SemTexto_Falha()
  {
    Assert.Throws<DomainException>(() => BootstrapDocument.CreateSharedTemplate("AGENTS.md", "  ", Actor));
  }

  [Fact]
  public void CreateForProject_NasceSeguindoOModeloCompartilhado()
  {
    var projectId = Guid.NewGuid();

    var sut = BootstrapDocument.CreateForProject(projectId, "AGENTS.md", Actor);

    Assert.False(sut.IsSharedTemplate);
    Assert.Equal(projectId, sut.ProjectId);
    Assert.Null(sut.Template);
    Assert.Null(sut.ContentHash);
    Assert.Equal(SemanticVersion.Initial, sut.Version);
  }

  [Fact]
  public void CreateForProject_SemProjeto_Falha()
  {
    Assert.Throws<DomainException>(() => BootstrapDocument.CreateForProject(Guid.Empty, "AGENTS.md", Actor));
  }

  [Fact]
  public void UpdateTemplate_NoCompartilhado_TextoVazioFalha()
  {
    var sut = BootstrapDocument.CreateSharedTemplate("AGENTS.md", "a", Actor);

    Assert.Throws<DomainException>(() => sut.UpdateTemplate(null, Actor));
  }

  [Fact]
  public void UpdateTemplate_NoProjeto_VazioRemoveASobrescrita()
  {
    var sut = BootstrapDocument.CreateForProject(Guid.NewGuid(), "AGENTS.md", Actor);

    Assert.False(sut.UpdateTemplate(null, Actor));
    Assert.True(sut.UpdateTemplate("texto proprio", Actor));
    Assert.Equal("texto proprio", sut.Template);
    Assert.False(sut.UpdateTemplate("texto proprio", Actor));
    Assert.True(sut.UpdateTemplate(string.Empty, Actor));
    Assert.Null(sut.Template);
  }

  /// <summary>A versao NAO muda ao editar o modelo: ela segue o conteudo renderizado.</summary>
  [Fact]
  public void UpdateTemplate_NaoIncrementaVersao()
  {
    var sut = BootstrapDocument.CreateSharedTemplate("AGENTS.md", "a", Actor);

    sut.UpdateTemplate("b", Actor);

    Assert.Equal(SemanticVersion.Initial, sut.Version);
  }

  [Fact]
  public void ApplyRender_PrimeiraVez_GravaConteudoHashEVersaoInformada()
  {
    var sut = BootstrapDocument.CreateForProject(Guid.NewGuid(), "AGENTS.md", Actor);
    var updatedBy = Guid.NewGuid();

    var changed = sut.ApplyRender("# WorkflowAI", "hash-1", "hash-1-core", SemanticVersion.Initial, updatedBy);

    Assert.True(changed);
    Assert.Equal("# WorkflowAI", sut.RenderedContent);
    Assert.Equal("hash-1", sut.ContentHash);
    Assert.Equal(SemanticVersion.Initial, sut.Version);
    Assert.Equal(updatedBy, sut.UpdatedBy);
  }

  /// <summary>Mesmo hash = o catalogo mudou em algo invisivel no arquivo: nada a anunciar.</summary>
  [Fact]
  public void ApplyRender_MesmoHash_NaoMudaNada()
  {
    var sut = BootstrapDocument.CreateForProject(Guid.NewGuid(), "AGENTS.md", Actor);
    sut.ApplyRender("a", "hash-1", "hash-1-core", SemanticVersion.Initial, Actor);

    var changed = sut.ApplyRender("a", "hash-1", "hash-1-core", new SemanticVersion(1, 0, 1), Actor);

    Assert.False(changed);
    Assert.Equal(SemanticVersion.Initial, sut.Version);
  }

  [Fact]
  public void ApplyRender_HashDiferente_AssumeAVersaoInformada()
  {
    var sut = BootstrapDocument.CreateForProject(Guid.NewGuid(), "AGENTS.md", Actor);
    sut.ApplyRender("a", "hash-1", "hash-1-core", SemanticVersion.Initial, Actor);

    var changed = sut.ApplyRender("b", "hash-2", "hash-2-core", new SemanticVersion(1, 0, 1), Actor);

    Assert.True(changed);
    Assert.Equal("1.0.1", sut.Version.ToString());
    Assert.Equal("b", sut.RenderedContent);
  }

  [Fact]
  public void ApplyRender_NoCompartilhado_Falha()
  {
    var sut = BootstrapDocument.CreateSharedTemplate("AGENTS.md", "a", Actor);

    Assert.Throws<DomainException>(() => sut.ApplyRender("a", "h", "h-core", SemanticVersion.Initial, Actor));
  }

  [Fact]
  public void ApplyRender_SemHash_Falha()
  {
    var sut = BootstrapDocument.CreateForProject(Guid.NewGuid(), "AGENTS.md", Actor);

    Assert.Throws<DomainException>(() => sut.ApplyRender("a", " ", " -core", SemanticVersion.Initial, Actor));
  }

  [Fact]
  public void Deactivate_EIdempotente()
  {
    var sut = BootstrapDocument.CreateForProject(Guid.NewGuid(), "AGENTS.md", Actor);

    sut.Deactivate(Actor);
    var first = sut.UpdatedAt;
    sut.Deactivate(Actor);

    Assert.False(sut.IsActive);
    Assert.Equal(first, sut.UpdatedAt);
  }
}
