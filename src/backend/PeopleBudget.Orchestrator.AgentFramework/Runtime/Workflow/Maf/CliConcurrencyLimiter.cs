using Microsoft.Extensions.Options;
using PeopleBudget.Orchestrator.AgentFramework.Configuration;

namespace PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Maf;

/// <summary>
/// Teto GLOBAL de processos de CLI simultaneos no host (RIC-129), compartilhado
/// por todas as execucoes. Singleton: e a unica barreira que impede que N
/// execucoes concorrentes, cada uma com seus ramos, saturem a maquina ou
/// disputem a credencial da CLI (auth por host, RIC-117).
/// </summary>
public interface ICliConcurrencyLimiter
{
  /// <summary>Numero de vagas de CLI ainda livres no host (diagnostico/teste).</summary>
  int AvailableSlots { get; }

  /// <summary>Espera uma vaga de CLI no host. Libere descartando o retorno.</summary>
  Task<IDisposable> AcquireAsync(CancellationToken cancellationToken);
}

/// <inheritdoc />
public sealed class CliConcurrencyLimiter : ICliConcurrencyLimiter, IDisposable
{
  private readonly SemaphoreSlim _slots;

  public CliConcurrencyLimiter(IOptions<MafConcurrencyOptions> options)
  {
    var max = Math.Max(1, options.Value.MaxConcurrentClisPerHost);
    _slots = new SemaphoreSlim(max, max);
  }

  public int AvailableSlots => _slots.CurrentCount;

  public async Task<IDisposable> AcquireAsync(CancellationToken cancellationToken)
  {
    await _slots.WaitAsync(cancellationToken).ConfigureAwait(false);
    return new Slot(_slots);
  }

  public void Dispose() => _slots.Dispose();

  private sealed class Slot : IDisposable
  {
    private SemaphoreSlim? _owner;
    public Slot(SemaphoreSlim owner) => _owner = owner;

    public void Dispose()
    {
      var owner = Interlocked.Exchange(ref _owner, null);
      owner?.Release();
    }
  }
}
