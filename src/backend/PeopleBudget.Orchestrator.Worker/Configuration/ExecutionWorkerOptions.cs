namespace PeopleBudget.Orchestrator.Worker.Configuration;

/// <summary>
/// Worker de execucao (RIC-119). Secao <c>ExecutionWorker</c> do appsettings.
/// Os valores certos so aparecem com uso real, entao nada aqui e constante no codigo.
/// </summary>
public class ExecutionWorkerOptions
{
  public const string SectionName = "ExecutionWorker";

  /// <summary>Desliga o laco sem precisar remover o servico.</summary>
  public bool Enabled { get; set; } = true;

  /// <summary>
  /// Execucoes conduzidas ao mesmo tempo por esta instancia. Default baixo porque cada execucao
  /// spawna processo de CLI — memoria, CPU e limite de uso do provider. Acima do limite a
  /// execucao **espera na fila**, nunca falha.
  /// </summary>
  public int MaxConcurrent { get; set; } = 2;

  /// <summary>
  /// Intervalo da varredura da fila. Com o worker fora do processo da API, nao ha como o disparo
  /// acorda-lo em memoria; alguns segundos de latencia sao irrelevantes num workflow que dura
  /// minutos ou horas.
  /// </summary>
  public int PollIntervalSeconds { get; set; } = 5;

  /// <summary>Frequencia do sinal de vida enquanto a execucao roda.</summary>
  public int HeartbeatSeconds { get; set; } = 30;

  /// <summary>
  /// Silencio maximo antes de a posse ser considerada vencida. Precisa de FOLGA sobre o
  /// heartbeat: apertado demais, uma execucao viva perderia a posse e seria readotada em voo.
  /// </summary>
  public int ClaimTimeoutSeconds { get; set; } = 300;

  /// <summary>
  /// Encerrar, no boot, execucoes cuja posse venceu. Desligar deixa orfa pendurada — existe
  /// apenas como valvula de diagnostico.
  /// </summary>
  public bool ReadoptOrphansOnStartup { get; set; } = true;

  /// <summary>
  /// Perguntar as CLIs, no boot, se elas aceitam o modelo padrao de cada provider ativo, para
  /// que o preflight possa recusar modelo invalido ANTES do claim. Cada sondagem spawna a
  /// ferramenta uma vez; desligar apenas devolve o comportamento antigo — o nome do modelo so
  /// e exercitado quando a execucao ja esta em andamento.
  /// </summary>
  public bool ValidateModelsOnStartup { get; set; } = true;
}
