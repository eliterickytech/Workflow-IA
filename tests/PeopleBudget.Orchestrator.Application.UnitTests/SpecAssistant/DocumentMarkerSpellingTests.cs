using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Commands.SpecAssistant;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Aggregates.SpecRefinement;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Application.UnitTests.SpecAssistant;

/// <summary>
/// O marcador de documento do pacote SDD aceita as DUAS grafias (RIC-234).
///
/// <para>O template pede <c>&lt;!-- arquivo: X --&gt;</c> e a IA escreve
/// <c>&lt;!-- file: X --&gt;</c>. Levantado em 09/08/2026 contra o banco de
/// desenvolvimento: dos 8 refinamentos tecnicos gravados, **zero** usavam a forma em
/// portugues e todos usavam a inglesa. O efeito era `documents` com os quatro campos
/// nulos — e ninguem percebia, porque nada consumia a separacao ate a materializacao da
/// RIC-233 passar a depender dela.</para>
/// </summary>
public class DocumentMarkerSpellingTests
{
  private readonly ISpecRefinementRepository _refinements = Substitute.For<ISpecRefinementRepository>();
  private readonly IUserRepository _users = Substitute.For<IUserRepository>();
  private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();

  private SaveSpecRefinementCommandHandler Sut() => new(_refinements, _users, _currentUser);

  [Theory]
  [InlineData("<!-- arquivo: tecnico.md -->\n# Tecnico - RIC-234\nConteudo")]
  [InlineData("<!-- file: tecnico.md -->\n# Tecnico - RIC-234\nConteudo")]
  [InlineData("# Refinamento Técnico - RIC-234\nConteudo")]
  public async Task DocumentoUnico_ShouldPreservarConteudoESerMaterializavel(string artifact)
  {
    var documents = await DocumentsOf(artifact);
    Assert.NotNull(documents);
    Assert.Contains("Conteudo", documents.Technical);
    Assert.Equal("tecnico", Assert.Single(documents.AsMap()).Key);
  }

  private async Task<SpecDocuments?> DocumentsOf(string artifact)
  {
    SpecRefinement? saved = null;
    await _refinements.UpsertAsync(Arg.Do<SpecRefinement>(s => saved = s), Arg.Any<CancellationToken>());

    await Sut().Handle(
      new SaveSpecRefinementCommand(
        Id: null, IssueKey: "RIC-234", Mode: ESpecRefinementMode.Technical,
        Artifact: artifact, Conversation: [], Certainty: 100, Ready: true,
        TrackerDescriptionHash: null, UserId: Guid.NewGuid()),
      CancellationToken.None);

    return saved?.Documents;
  }

  /// <summary>Era este o caso real dos 8 refinamentos no banco.</summary>
  [Fact]
  public async Task PacoteComMarcadorEmIngles_ShouldSepararOsDocumentos()
  {
    var documents = await DocumentsOf("""
      <!-- file: spec.md -->
      conteudo da spec
      <!-- file: plan.md -->
      conteudo do plan
      """);

    Assert.NotNull(documents);
    Assert.Contains("conteudo da spec", documents!.Spec);
    Assert.Contains("conteudo do plan", documents.Plan);
  }

  [Fact]
  public async Task PacoteComMarcadorEmPortugues_ShouldContinuarFuncionando()
  {
    var documents = await DocumentsOf("""
      <!-- arquivo: tasks.md -->
      conteudo das tasks
      <!-- arquivo: progress.md -->
      conteudo do progress
      """);

    Assert.NotNull(documents);
    Assert.Contains("conteudo das tasks", documents!.Tasks);
    Assert.Contains("conteudo do progress", documents.Progress);
  }

  [Fact]
  public async Task PacoteMisturandoAsDuasGrafias_ShouldSepararTudo()
  {
    var documents = await DocumentsOf("""
      <!-- file: spec.md -->
      spec em ingles
      <!-- arquivo: plan.md -->
      plan em portugues
      """);

    Assert.NotNull(documents);
    Assert.Contains("spec em ingles", documents!.Spec);
    Assert.Contains("plan em portugues", documents.Plan);
  }

  [Fact]
  public async Task PacoteSemMarcador_ShouldDeixarOsDocumentosVazios()
  {
    var documents = await DocumentsOf("# Documento sem marcador nenhum");

    Assert.True(documents is null || string.IsNullOrWhiteSpace(documents.Spec));
  }
}
