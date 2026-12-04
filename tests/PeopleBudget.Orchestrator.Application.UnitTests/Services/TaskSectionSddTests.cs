using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Services;

/// <summary>
/// Quando o SDD existe, o `TASK` manda LER os arquivos em vez de recopiar a descricao da issue
/// (RIC-234, item 5).
///
/// <para>O `Context` carregava a descricao inteira do tracker: 27.469 caracteres, 49,7% do
/// prompt na execucao de 09/08/2026, e a unica secao grande sem teto. Com o SDD publicado, esse
/// texto e a versao NAO refinada do que `spec.md` e `plan.md` ja dizem melhor.</para>
/// </summary>
public class TaskSectionSddTests
{
  private const string Sdd = @"C:\repo\data\hr-peoplebudget\out\DRHOPERACAO-53";
  private static readonly string Longo = new('x', 5000);

  private static ExecutionWorkspaceInfo Workspace()
    => new("root", "src", @"C:\repo\ui", "DRH-1", "art", "logs");

  [Fact]
  public void SemSdd_ShouldMandarOContextoInteiro()
  {
    var section = PromptSections.BuildTaskSection("DRH-1", Longo, ["UI"], Workspace());

    Assert.Contains(Longo, section);
  }

  [Fact]
  public void ComSdd_ShouldResumirOContextoEApontarOsArquivos()
  {
    var section = PromptSections.BuildTaskSection("DRH-1", Longo, ["UI"], Workspace(), Sdd);

    Assert.DoesNotContain(Longo, section);
    Assert.Contains(Sdd, section);
    Assert.Contains("spec.md", section);
    Assert.Contains("plan.md", section);
  }

  /// <summary>
  /// Resumo, nao omissao: sem nenhum contexto o agente abriria os arquivos so para descobrir do
  /// que a atividade trata — e leitura de arquivo custa uma volta inteira.
  /// </summary>
  [Fact]
  public void ComSdd_ShouldManterOInicioDaDescricao()
  {
    var section = PromptSections.BuildTaskSection(
      "DRH-1", "Restringir edicao de vagas integradas. " + Longo, ["UI"], Workspace(), Sdd);

    Assert.Contains("Restringir edicao de vagas integradas", section);
  }

  /// <summary>Contexto curto cabe inteiro — truncar 200 caracteres nao economiza nada e ainda
  /// perde informacao.</summary>
  [Fact]
  public void ComSddEContextoCurto_ShouldManterOTextoTodo()
  {
    var section = PromptSections.BuildTaskSection("DRH-1", "descricao curta", ["UI"], Workspace(), Sdd);

    Assert.Contains("descricao curta", section);
  }
}
