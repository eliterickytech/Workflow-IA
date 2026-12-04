using PeopleBudget.Orchestrator.Hooks.Domain;
using PeopleBudget.Orchestrator.Hooks.Domain.Guards;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.Guards;

/// <summary>
/// Guarda de criacao de branch (RIC-227, Frentes 10 e 13).
///
/// Duas perguntas: o NOME bate com a ISSUE ativa, e QUEM esta criando tem esse direito. Ate
/// aqui so a primeira era feita — a atribuicao de skills dizia que apenas o Systems Architect
/// cria branch, mas nada impedia outro agente de rodar o comando na mao. E o nome vinha de
/// tres convencoes conflitantes, a ponto de o guard recusar o nome que o proprio orquestrador
/// gerava e injetava no prompt.
/// </summary>
public class BranchNameRuleTests
{
  private const string Issue = "DRHOPERACAO-617";
  private const string Architect = "SystemsArchitect";

  /// <summary>CT1 — o Arquiteto cria a branch no padrao correto.</summary>
  [Fact]
  public void Evaluate_ArchitectWithIssueName_Allows()
  {
    var decision = BranchNameRule.Evaluate(
      $"git checkout -b {Issue}", Issue, activeAgent: Architect);

    Assert.Equal(EHookAction.Allow, decision.Action);
  }

  /// <summary>CT2 — o padrao antigo <c>{squad}/{ISSUE}</c>, que o WorkspaceResolver gerava e o
  /// prompt injetava, agora e recusado.</summary>
  [Fact]
  public void Evaluate_ArchitectWithSquadPrefix_Blocks()
  {
    var decision = BranchNameRule.Evaluate(
      $"git checkout -b operacoes/{Issue}", Issue, activeAgent: Architect);

    Assert.Equal(EHookAction.Block, decision.Action);
    Assert.Contains(Issue, decision.Message);
  }

  /// <summary>CT3 — o sufixo <c>-dev</c> que a skill registrada no banco descrevia.</summary>
  [Fact]
  public void Evaluate_ArchitectWithDevSuffix_Blocks()
  {
    var decision = BranchNameRule.Evaluate(
      $"git checkout -b {Issue}-dev", Issue, activeAgent: Architect);

    Assert.Equal(EHookAction.Block, decision.Action);
  }

  [Theory]
  [InlineData("feature/DRHOPERACAO-617")]
  [InlineData("DRHOPERACAO-617-fix")]
  [InlineData("drhoperacao-617")]
  public void Evaluate_ArchitectWithVariations_Blocks(string branch)
  {
    var decision = BranchNameRule.Evaluate(
      $"git checkout -b {branch}", Issue, activeAgent: Architect);

    Assert.Equal(EHookAction.Block, decision.Action);
  }

  /// <summary>Implementadores preparam diretamente sua branch, sem outro passo de arquitetura.</summary>
  [Theory]
  [InlineData("ExpertDeveloper")]
  [InlineData("FrontendSpecialist")]
  [InlineData("DevopsEngineer")]
  [InlineData(" frontendSpecialist ")]
  public void Evaluate_ImplementerCreatingBranch_Allows(string agent)
  {
    var decision = BranchNameRule.Evaluate(
      $"git checkout -b {Issue}", Issue, activeAgent: agent);

    Assert.Equal(EHookAction.Allow, decision.Action);
  }

  /// <summary>CT11 — o bloqueio por papel vale para as duas formas do comando.</summary>
  [Theory]
  [InlineData("git switch -c DRHOPERACAO-617")]
  [InlineData("git checkout -b DRHOPERACAO-617")]
  [InlineData("git switch --no-track -c DRHOPERACAO-617 origin/dev")]
  public void Evaluate_ProductOwnerCreatingBranch_BlocksBothCommandForms(string command)
  {
    var decision = BranchNameRule.Evaluate(command, Issue, activeAgent: "ProductOwner");

    Assert.Equal(EHookAction.Block, decision.Action);
  }

  /// <summary>O bloqueio explica a responsabilidade sem exigir uma etapa ausente do plano.</summary>
  [Fact]
  public void Evaluate_RoleBlock_TellsHowToProceed()
  {
    var decision = BranchNameRule.Evaluate(
      $"git checkout -b {Issue}", Issue, activeAgent: "ProductOwner");

    Assert.Contains("implementador prepara ou reutiliza", decision.Message);
    Assert.DoesNotContain("na etapa de arquitetura", decision.Message);
  }

  [Theory]
  [InlineData("git switch --no-track -c DRHOPERACAO-617 origin/dev", EHookAction.Allow)]
  [InlineData("git switch --no-track -c OUTRA-1 origin/dev", EHookAction.Block)]
  public void Evaluate_NoTrackCreationChecksIssueName(string command, EHookAction expected)
  {
    Assert.Equal(expected, BranchNameRule.Evaluate(command, Issue, activeAgent: "ExpertDeveloper").Action);
  }

  /// <summary>CT13 — entrar numa branch existente nao e cria-la: segue liberado para todos.</summary>
  [Theory]
  [InlineData("ExpertDeveloper")]
  [InlineData("ProductOwner")]
  [InlineData(null)]
  public void Evaluate_CheckoutWithoutCreating_Allows(string? agent)
  {
    var decision = BranchNameRule.Evaluate(
      $"git checkout {Issue}", Issue, activeAgent: agent);

    Assert.Equal(EHookAction.Allow, decision.Action);
  }

  /// <summary>CT14 — fora de execucao o guard nao opina.</summary>
  [Fact]
  public void Evaluate_WithoutActiveIssue_Allows()
  {
    var decision = BranchNameRule.Evaluate("git checkout -b qualquer-coisa", string.Empty);

    Assert.Equal(EHookAction.Allow, decision.Action);
  }

  /// <summary>
  /// Sem agente conhecido, so o NOME e cobrado. E o caminho de quem roda por fora do fluxo
  /// (sessao livre do operador, harness antigo): endurecer aqui transformaria o guard em
  /// obstaculo para trabalho legitimo, e guard que atrapalha acaba desligado.
  /// </summary>
  [Fact]
  public void Evaluate_WithoutKnownAgent_ChecksOnlyTheName()
  {
    var allowed = BranchNameRule.Evaluate($"git checkout -b {Issue}", Issue);
    var blocked = BranchNameRule.Evaluate("git checkout -b outra-coisa", Issue);

    Assert.Equal(EHookAction.Allow, allowed.Action);
    Assert.Equal(EHookAction.Block, blocked.Action);
  }

  [Fact]
  public void Evaluate_CommandWithoutBranchCreation_Allows()
  {
    var decision = BranchNameRule.Evaluate("git status", Issue, activeAgent: "ExpertDeveloper");

    Assert.Equal(EHookAction.Allow, decision.Action);
  }

  /// <summary>Nome entre aspas e o mesmo nome — a skill escreve <c>git checkout -b "{ISSUE}"</c>.</summary>
  [Theory]
  [InlineData("\"DRHOPERACAO-617\"")]
  [InlineData("'DRHOPERACAO-617'")]
  public void Evaluate_QuotedBranchName_Allows(string branch)
  {
    var decision = BranchNameRule.Evaluate(
      $"git checkout -b {branch}", Issue, activeAgent: Architect);

    Assert.Equal(EHookAction.Allow, decision.Action);
  }

  /// <summary>O papel e comparado sem depender de caixa: quem preenche o cadastro e humano.</summary>
  [Theory]
  [InlineData("systemsarchitect")]
  [InlineData("SYSTEMSARCHITECT")]
  [InlineData("  SystemsArchitect  ")]
  public void Evaluate_ArchitectNameVariations_StillRecognized(string agent)
  {
    var decision = BranchNameRule.Evaluate(
      $"git checkout -b {Issue}", Issue, activeAgent: agent);

    Assert.Equal(EHookAction.Allow, decision.Action);
  }
}
