using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates;

/// <summary>
/// Teto de gasto da execucao (RIC-233).
///
/// <para><b>Protecao universal.</b> O <c>--max-budget-usd</c> so existe na CLI `claude` e
/// protege dentro de uma invocacao; esta guarda vive no agregado, e conferida entre steps e
/// por isso vale para as quatro CLIs. Sem ela, codex, gemini e copilot ficariam sem teto.</para>
///
/// <para>Motivo: em 09/08/2026 uma execucao consumiu 13.265.663 tokens e US$ 14,32 em 173
/// voltas, e nada no caminho poderia te-la interrompido.</para>
/// </summary>
public class ExecutionBudgetGuardTests
{
  private static WorkflowExecution WithCost(decimal cost)
  {
    var execution = WorkflowExecution.Start(
      new WorkflowId(Guid.NewGuid()), "sprint", "RIC-1 - t", "ctx", ["p"]);

    if (cost > 0)
    {
      execution.AddStepResult(
        new AgentId(Guid.NewGuid()), "ProductOwner", 1, tokensUsed: 1, costUsd: cost, output: "ok");
    }

    return execution;
  }

  [Fact]
  public void AbaixoDoTeto_ShouldPermitirContinuar()
    => Assert.False(WithCost(10m).HasExceededBudget(25m));

  [Fact]
  public void AcimaDoTeto_ShouldInterromper()
    => Assert.True(WithCost(30m).HasExceededBudget(25m));

  /// <summary>No limite exato ja para: gastar exatamente o teto e ter gastado o teto.</summary>
  [Fact]
  public void NoLimiteExato_ShouldInterromper()
    => Assert.True(WithCost(25m).HasExceededBudget(25m));

  /// <summary>Zero desliga. Nao e "teto de zero dolar", que impediria qualquer trabalho — e a
  /// forma de nao ter teto.</summary>
  [Theory]
  [InlineData(0)]
  [InlineData(-1)]
  public void TetoZeroOuNegativo_ShouldDesligarAGuarda(int limit)
    => Assert.False(WithCost(1000m).HasExceededBudget(limit));

  [Fact]
  public void ExecucaoNova_ShouldNuncaEstarAcimaDoTeto()
    => Assert.False(WithCost(0).HasExceededBudget(25m));

  private static WorkflowExecution WithTokens(int tokens)
  {
    var execution = WorkflowExecution.Start(
      new WorkflowId(Guid.NewGuid()), "sprint", "RIC-1 - t", "ctx", ["p"]);

    execution.AddStepResult(
      new AgentId(Guid.NewGuid()), "ProductOwner", 1, tokensUsed: tokens, costUsd: 0m, output: "ok");

    return execution;
  }

  /// <summary>RIC-271: teto em token, o que se esgota nas CLIs de assinatura.</summary>
  [Fact]
  public void Tokens_AbaixoDoTeto_ShouldPermitirContinuar()
    => Assert.False(WithTokens(900).HasExceededTokenBudget(1000));

  [Fact]
  public void Tokens_NoLimiteExato_ShouldInterromper()
    => Assert.True(WithTokens(1000).HasExceededTokenBudget(1000));

  /// <summary>Custo zero nao protege: uma execucao pode esgotar a cota sem registrar dolar
  /// nenhum, e e exatamente o caso que o teto em token existe para pegar.</summary>
  [Fact]
  public void Tokens_AcimaDoTetoComCustoZero_ShouldInterromper()
    => Assert.True(WithTokens(5000).HasExceededTokenBudget(1000));

  [Theory]
  [InlineData(0)]
  [InlineData(-1)]
  public void Tokens_TetoZeroOuNegativo_ShouldDesligarAGuarda(int limit)
    => Assert.False(WithTokens(1_000_000).HasExceededTokenBudget(limit));
}
