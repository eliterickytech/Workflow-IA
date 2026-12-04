using Microsoft.Extensions.Options;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Maf;
using PeopleBudget.Orchestrator.AgentFramework.Configuration;

namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Runtime.Workflow.Maf;

/// <summary>
/// Teto GLOBAL de CLIs por host (RIC-129): garante que, somando todas as
/// execucoes, nunca mais que MaxConcurrentClisPerHost processos rodem juntos.
/// </summary>
public class CliConcurrencyLimiterTests
{
  [Fact]
  public async Task Acquire_NeverExceedsHostCap()
  {
    var limiter = new CliConcurrencyLimiter(Microsoft.Extensions.Options.Options.Create(new MafConcurrencyOptions { MaxConcurrentClisPerHost = 2 }));
    var current = 0;
    var max = 0;

    var tasks = Enumerable.Range(0, 8).Select(async _ =>
    {
      using (await limiter.AcquireAsync(CancellationToken.None))
      {
        var now = Interlocked.Increment(ref current);
        InterlockedMax(ref max, now);
        await Task.Delay(40);
        Interlocked.Decrement(ref current);
      }
    });

    await Task.WhenAll(tasks);

    Assert.True(max <= 2, $"Esperado no maximo 2 CLIs simultaneas, observado {max}.");
    Assert.Equal(2, limiter.AvailableSlots);
  }

  [Fact]
  public void MaxConcurrentClisPerHost_BelowOne_IsClampedToOne()
  {
    var limiter = new CliConcurrencyLimiter(Microsoft.Extensions.Options.Options.Create(new MafConcurrencyOptions { MaxConcurrentClisPerHost = 0 }));
    Assert.Equal(1, limiter.AvailableSlots);
  }

  private static void InterlockedMax(ref int target, int value)
  {
    int current;
    while (value > (current = Volatile.Read(ref target)))
      Interlocked.CompareExchange(ref target, value, current);
  }
}
