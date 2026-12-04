using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.Activities;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.Interfaces.Services;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Contracts;
using AgentAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Agent.Agent;
using UserAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.User.User;
using WorkflowAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.Workflow;
using WorkflowExecutionAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.WorkflowExecution;

namespace PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Maf;

/// <summary>
/// Estado compartilhado de UMA execucao do grafo MAF: agregados, servicos e a
/// guarda de iteracoes (ciclos sao permitidos no grafo; a guarda impede loop
/// infinito — paridade com MaxGraphIterations do executor legado).
///
/// A guarda daqui e GLOBAL e efemera: o escopo e recriado a cada run, inclusive
/// em cada retomada pos-gate. A contagem POR ARESTA — base da politica de
/// iteracao do loop de qualidade — vive no WorkflowExecution justamente para
/// sobreviver a pausa e retomada. Ver RegisterEdgeTraversal no aggregate.
///
/// Concorrencia (RIC-129): o runner MAF ja executa os ramos de um fan-out em
/// paralelo (Task.WhenAll no superstep). Como todos os ramos compartilham ESTE
/// escopo e o mesmo aggregate, duas guardas moram aqui:
///   - <see cref="GuardStateAsync(System.Func{System.Threading.Tasks.Task},System.Threading.CancellationToken)"/>:
///     serializa "mutar o aggregate + persistir", evitando corrida de List/Dict
///     e enumeracao-durante-mutacao na serializacao do Mongo.
///   - <see cref="AcquireCliSlotAsync"/>: teto de CLIs simultaneas por execucao
///     (1 quando ParallelFanOut=false; N quando true) + teto global por host.
/// </summary>
public sealed class MafStepRunScope : IDisposable
{
  public const int MaxGraphIterations = 100;

  private int _iterations;
  private readonly SemaphoreSlim _stateGate = new(1, 1);
  private readonly SemaphoreSlim _executionCliSlots;
  private readonly ICliConcurrencyLimiter _hostCliLimiter;

  public MafStepRunScope(
    WorkflowAggregate workflow,
    WorkflowExecutionAggregate execution,
    UserAggregate? user,
    string activity,
    string activityContext,
    List<string> projects,
    Func<Domain.ValueObjects.AgentId, CancellationToken, Task<AgentAggregate>> loadAgent,
    ILlmKeyResolver llmKeyResolver,
    IWorkflowStepRuntimeService stepRuntimeService,
    IWorkflowExecutionLifecycleService lifecycleService,
    IWorkflowExecutionRepository executionRepository,
    IExecutionGateRepository gateRepository,
    ILogger logger,
    CancellationToken cancellationToken,
    ICliConcurrencyLimiter hostCliLimiter,
    int maxConcurrentClisPerExecution,
    IActivityImpactSync? activityImpactSync = null,
    Application.Interfaces.Execution.IExecutionProgressStore? progressStore = null)
  {
    ActivityImpactSync = activityImpactSync;
    ProgressStore = progressStore;
    GateRepository = gateRepository;
    Workflow = workflow;
    Execution = execution;
    User = user;
    Activity = activity;
    ActivityContext = activityContext;
    Projects = projects;
    LoadAgent = loadAgent;
    LlmKeyResolver = llmKeyResolver;
    StepRuntimeService = stepRuntimeService;
    LifecycleService = lifecycleService;
    ExecutionRepository = executionRepository;
    Logger = logger;
    CancellationToken = cancellationToken;
    _hostCliLimiter = hostCliLimiter;
    var perExecution = Math.Max(1, maxConcurrentClisPerExecution);
    _executionCliSlots = new SemaphoreSlim(perExecution, perExecution);
  }

  public WorkflowAggregate Workflow { get; }
  public WorkflowExecutionAggregate Execution { get; }
  public UserAggregate? User { get; }
  public string Activity { get; }
  public string ActivityContext { get; }
  public List<string> Projects { get; }
  public Func<Domain.ValueObjects.AgentId, CancellationToken, Task<AgentAggregate>> LoadAgent { get; }
  public ILlmKeyResolver LlmKeyResolver { get; }
  public IWorkflowStepRuntimeService StepRuntimeService { get; }
  public IWorkflowExecutionLifecycleService LifecycleService { get; }
  public IWorkflowExecutionRepository ExecutionRepository { get; }

  /// <summary>Registro de gates de aprovacao (RIC-209). O MAF passa a CRIAR o gate
  /// ao pausar, para que a pausa do backend e a do harness usem o mesmo mecanismo —
  /// e portanto a mesma tela, com Aprovar/Ajustar/Rejeitar.</summary>
  public IExecutionGateRepository GateRepository { get; }

  /// <summary>Grava no cadastro da atividade o impacto que o Arquiteto declarar (RIC-227).
  /// Opcional: sem ele a execucao ainda aprende os repositorios, mas a decisao nao volta
  /// para a atividade.</summary>
  public IActivityImpactSync? ActivityImpactSync { get; }
  public Application.Interfaces.Execution.IExecutionProgressStore? ProgressStore { get; }

  public ILogger Logger { get; }
  public CancellationToken CancellationToken { get; }

  /// <summary>Incrementa a guarda; false quando o limite foi estourado.</summary>
  public bool TryEnterIteration() => Interlocked.Increment(ref _iterations) <= MaxGraphIterations;

  /// <summary>
  /// Executa a secao critica "mutar o aggregate + persistir" sob a trava de
  /// estado, serializando ramos concorrentes. Cobre a mutacao E o UpdateAsync
  /// juntos: o serializador do Mongo enumera as colecoes do aggregate, entao
  /// nenhuma escrita pode rodar enquanto outro ramo muta a mesma colecao.
  /// </summary>
  public async Task GuardStateAsync(Func<Task> critical, CancellationToken cancellationToken)
  {
    await _stateGate.WaitAsync(cancellationToken).ConfigureAwait(false);
    try { await critical().ConfigureAwait(false); }
    finally { _stateGate.Release(); }
  }

  /// <summary>Variante sincrona: uma mutacao pura do aggregate que devolve um
  /// valor (ex.: contagem de travessia de aresta), tambem serializada.</summary>
  public async Task<T> GuardStateAsync<T>(Func<T> critical, CancellationToken cancellationToken)
  {
    await _stateGate.WaitAsync(cancellationToken).ConfigureAwait(false);
    try { return critical(); }
    finally { _stateGate.Release(); }
  }

  /// <summary>
  /// Adquire uma vaga de CLI: primeiro a vaga POR EXECUCAO (1 se ParallelFanOut
  /// desligado; N se ligado), depois a vaga GLOBAL do host. A ordem e sempre a
  /// mesma (execucao -> host), entao nao ha deadlock entre execucoes. Libere
  /// descartando o retorno (solta host e execucao nessa ordem).
  /// </summary>
  public async Task<IDisposable> AcquireCliSlotAsync(CancellationToken cancellationToken)
  {
    await _executionCliSlots.WaitAsync(cancellationToken).ConfigureAwait(false);
    try
    {
      var hostSlot = await _hostCliLimiter.AcquireAsync(cancellationToken).ConfigureAwait(false);
      return new CliSlot(_executionCliSlots, hostSlot);
    }
    catch
    {
      _executionCliSlots.Release();
      throw;
    }
  }

  /// <summary>Vagas de CLI ainda livres nesta execucao (diagnostico/teste).</summary>
  public int AvailableExecutionCliSlots => _executionCliSlots.CurrentCount;

  public void Dispose()
  {
    _stateGate.Dispose();
    _executionCliSlots.Dispose();
  }

  private sealed class CliSlot : IDisposable
  {
    private SemaphoreSlim? _executionSlots;
    private readonly IDisposable _hostSlot;

    public CliSlot(SemaphoreSlim executionSlots, IDisposable hostSlot)
    {
      _executionSlots = executionSlots;
      _hostSlot = hostSlot;
    }

    public void Dispose()
    {
      _hostSlot.Dispose();
      var execution = Interlocked.Exchange(ref _executionSlots, null);
      execution?.Release();
    }
  }
}
