using Microsoft.Extensions.AI;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow;
using PeopleBudget.Orchestrator.Application.Models.Cli;

namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Runtime.Workflow;

/// <summary>
/// Rota API do Portal: o consumo vem do <c>UsageDetails</c> que o provedor devolve (OpenAI, Azure
/// OpenAI e compativeis). A estimativa por tamanho de texto so entra quando o provedor nao informa,
/// e ai fica marcada.
/// </summary>
public class LlmUsageEstimatorTests
{
  [Fact]
  public void FromProvider_SeparaOCacheDaEntrada()
  {
    var usage = LlmUsageEstimator.FromProvider(new UsageDetails
    {
      InputTokenCount = 1_200,
      CachedInputTokenCount = 1_000,
      OutputTokenCount = 80,
      TotalTokenCount = 1_280,
    })!;

    Assert.Equal(200, usage.InputTokens);
    Assert.Equal(1_000, usage.CacheReadTokens);
    Assert.Equal(80, usage.OutputTokens);
    Assert.Equal(1_280, usage.TotalTokens);
    Assert.Equal(1_280, LlmUsageEstimator.TokensOf(usage, "prompt", "saida"));
  }

  [Fact]
  public void FromProvider_SoTotal_DerivaOResto()
  {
    var usage = LlmUsageEstimator.FromProvider(new UsageDetails { TotalTokenCount = 500, OutputTokenCount = 50 })!;

    Assert.Equal(500, usage.TotalTokens);
  }

  [Fact]
  public void FromProvider_SemContagem_Nulo_CaiNaEstimativaMarcada()
  {
    Assert.Null(LlmUsageEstimator.FromProvider(null));
    Assert.Null(LlmUsageEstimator.FromProvider(new UsageDetails()));

    var detail = LlmUsageEstimator.Detail(null, "api:openai");
    Assert.True(detail.Estimated);
    Assert.False(detail.NotMeasured);
  }

  [Fact]
  public void Sum_UmaVoltaSemMedicao_TornaOTotalNaoMedido()
  {
    var a = new CliUsage(1, 2, 3, 4, 0m, Turns: 1);
    Assert.Equal(20, LlmUsageEstimator.Sum(a, a)!.TotalTokens);
    Assert.Null(LlmUsageEstimator.Sum(a, null));
  }
}
