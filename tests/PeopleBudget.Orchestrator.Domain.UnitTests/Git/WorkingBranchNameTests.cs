using PeopleBudget.Orchestrator.Shared.Git;
using WorkflowExecutionAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.WorkflowExecution;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Git;

/// <summary>
/// Ponto UNICO do nome da branch (RIC-227, Frente 10).
///
/// A regra vivia em quatro lugares, dois deles se contradizendo: o resolvedor de workspace
/// montava <c>{squad}/{ISSUE}</c>, a skill no banco descrevia <c>{ISSUE}-dev</c>, a skill em
/// arquivo e o guard diziam <c>{ISSUE}</c>. O sistema chegou a bloquear, pelo proprio
/// guardrail, o nome que ele mesmo gerava.
/// </summary>
public class WorkingBranchNameTests
{
  /// <summary>CT15 — o rotulo da atividade e <c>{codigo} - {titulo}</c>; a branch leva so o
  /// codigo. Sanitizar o rotulo inteiro produzia
  /// <c>DRHOPERACAO-617---PADRONIZAR-NOME-DO-PERFIL...</c>.</summary>
  [Theory]
  [InlineData("DRHOPERACAO-617 - Padronizar nome do perfil", "DRHOPERACAO-617")]
  [InlineData("RIC-227 - Modelo A proporcional", "RIC-227")]
  [InlineData("DRHCALCORC-5403 - Script de remocao", "DRHCALCORC-5403")]
  public void For_ActivityLabel_KeepsOnlyTheIssueKey(string label, string expected)
    => Assert.Equal(expected, WorkingBranchName.For(label));

  /// <summary>CT16 — rotulo sem separador e a propria chave; nao quebra.</summary>
  [Fact]
  public void For_LabelWithoutSeparator_UsesWholeLabel()
    => Assert.Equal("DRHOPERACAO-617", WorkingBranchName.For("DRHOPERACAO-617"));

  /// <summary>CT17 — rotulo vazio nao lanca e nao gera branch sem nome; devolve um valor
  /// obviamente generico, para nao mascarar o problema com algo plausivel.</summary>
  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  [InlineData("---")]
  public void For_EmptyLabel_FallsBackToSafeName(string? label)
    => Assert.Equal(WorkingBranchName.Fallback, WorkingBranchName.For(label));

  /// <summary>Caractere invalido em ref do git vira hifen; o codigo sobe para maiuscula como
  /// no tracker.</summary>
  [Theory]
  [InlineData("drhoperacao-617 - titulo", "DRHOPERACAO-617")]
  [InlineData("DRH OPERACAO 617 - t", "DRH-OPERACAO-617")]
  [InlineData("DRH/617 - t", "DRH-617")]
  public void For_SanitizesToValidRef(string label, string expected)
    => Assert.Equal(expected, WorkingBranchName.For(label));

  /// <summary>O squad NAO entra mais no nome. Antes vinha do primeiro projeto do primeiro
  /// squad do usuario — quem pertence a dois via o prefixo mudar conforme a ordem no
  /// documento.</summary>
  [Fact]
  public void For_NeverIncludesSquadPrefix()
  {
    var branch = WorkingBranchName.For("DRHOPERACAO-617 - Padronizar nome");

    Assert.DoesNotContain("/", branch);
    Assert.Equal("DRHOPERACAO-617", branch);
  }

  [Theory]
  [InlineData("DRHOPERACAO-617", "DRHOPERACAO-617", true)]
  [InlineData("operacoes/DRHOPERACAO-617", "DRHOPERACAO-617", false)]
  [InlineData("DRHOPERACAO-617-dev", "DRHOPERACAO-617", false)]
  [InlineData("", "DRHOPERACAO-617", false)]
  [InlineData("DRHOPERACAO-617", "", false)]
  public void Matches_ComparesAgainstTheCanonicalName(string branch, string issue, bool expected)
    => Assert.Equal(expected, WorkingBranchName.Matches(branch, issue));

  /// <summary>
  /// CT19 — teste de contrato entre as duas ex-copias da extracao.
  ///
  /// <c>WorkflowExecution.Issue</c> continua no Domain porque o Domain nao depende de
  /// Contracts (seria inverter a Clean Architecture). Como sao duas implementacoes da mesma
  /// regra, este teste existe para que nao divirjam em silencio.
  /// </summary>
  [Theory]
  [InlineData("DRHOPERACAO-617 - Padronizar nome do perfil")]
  [InlineData("RIC-227 - Modelo A")]
  [InlineData("SEM-SEPARADOR")]
  public void IssueKeyOf_AgreesWithWorkflowExecutionIssue(string label)
  {
    var execution = WorkflowExecutionAggregate.Enqueue(
      new Domain.ValueObjects.WorkflowId(Guid.NewGuid()),
      "S1", label, "ctx", new List<string>());

    Assert.Equal(execution.Issue, WorkingBranchName.IssueKeyOf(label));
  }
}
