using PeopleBudget.Orchestrator.Hooks.Domain.Coverage;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.Coverage;

/// <summary>Leitura deterministica do tecnico.md e regras puras do gate de cobertura.</summary>
public class TechnicalPlanTests
{
  /// <summary>Recorte real do tecnico.md da DRHOPERACAO-1011 (formato do template).</summary>
  private const string Doc1011 = """
    # Tecnico - DRHOPERACAO-1011: Erro ao recalcular a BR

    ## Onde alterar
    - **hr-peoplebudget-management** - `PeopleBudget.Management.Application/Commands/Portal/ReferenceBase/StartReferenceBaseCalculationCommandHandler.cs`
      - No ramo `else`, aplicar `ChangeStartDate(compositonMonths.Min())`
    - **hr-peoplebudget-management** - `PeopleBudget.Management.UnitTests/Application`
      - Testes do handler

    ## Tarefas
    - **T01** - Atualizar as datas do ciclo no `StartReferenceBaseCalculationCommandHandler`. Aceite: `GET /budget-cycle?referenceBaseId=` retorna o novo intervalo.
    - **T02** - Validar ponta a ponta a inclusao de meses (depende de T01).
    - **T04** - Testes unitarios do handler. Aceite: suite verde em `PeopleBudget.Management.UnitTests`.

    ## Testes
    """;

  [Fact]
  public void LeTarefasRepositoriosEArquivosNoFormatoDoTemplate()
  {
    var plan = TechnicalPlan.Parse(Doc1011);

    Assert.Equal(["hr-peoplebudget-management"], plan.Repos);
    Assert.Equal(["T01", "T02", "T04"], plan.Tasks.Select(t => t.Id));

    var t01 = plan.Tasks[0];
    Assert.Equal("StartReferenceBaseCalculationCommandHandler.cs", Assert.Single(t01.Files).DisplayName);
    Assert.Equal("hr-peoplebudget-management", Assert.Single(t01.Repos));

    Assert.False(plan.Tasks[1].IsCheckable);
    Assert.Equal("PeopleBudget.Management.UnitTests/Application", Assert.Single(plan.Tasks[2].Files).Path);
  }

  [Fact]
  public void DocumentoLegadoSemSecoes_PlanoVazio()
  {
    var plan = TechnicalPlan.Parse("# X\n\n## Arquivos\n- src/a.ts\n");

    Assert.Empty(plan.Tasks);
  }

  [Theory]
  [InlineData("src/app/a.component.ts", "src/app/a.component.ts", true)]
  [InlineData("a.component.ts", "src/app/a.component.ts", true)]
  [InlineData("PeopleBudget.Management.UnitTests/Application", "PeopleBudget.Management.UnitTests/Application/HandlerTests.cs", true)]
  [InlineData("b.component.ts", "src/app/a.component.ts", false)]
  public void CasamentoDoArquivoCitadoComODiff(string cited, string changed, bool expected)
    => Assert.Equal(expected, CoverageRule.Matches(cited, changed));

  [Theory]
  [InlineData("hr-peoplebudget-ui", EDeliveryRole.Frontend)]
  [InlineData("hr-peoplebudget-ui-test", EDeliveryRole.Frontend)]
  [InlineData("hr-peoplebudget-management", EDeliveryRole.Backend)]
  [InlineData("hr-peoplebudget-worker-formulator", EDeliveryRole.Backend)]
  public void PapelInferidoPeloNomeDoRepositorio(string repo, EDeliveryRole expected)
    => Assert.Equal(expected, DeliveryRoleRule.Infer(repo));

  [Fact]
  public void RepositorioDeclaradoNaoAplicavel_NaoGeraPendencia()
  {
    var plan = TechnicalPlan.Parse(Doc1011);
    var changes = new Dictionary<string, RepoChanges>(StringComparer.OrdinalIgnoreCase)
    {
      ["hr-peoplebudget-management"] = new(true, []),
    };
    var registry = NotApplicableRegistry.Parse(
      "- hr-peoplebudget-management: não aplicável - a correção foi para o worker nesta mesma sprint");

    Assert.Empty(CoverageRule.Evaluate(plan, changes, registry));
    Assert.Equal(2, CoverageRule.Evaluate(plan, changes, NotApplicableRegistry.Empty).Count);
  }
}
