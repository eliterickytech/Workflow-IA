using PeopleBudget.Orchestrator.Shared.Hooks;
using PeopleBudget.Orchestrator.Application.Models.Cli;

namespace PeopleBudget.Orchestrator.Application.Interfaces.Cli;

/// <summary>
/// Gerenciador de sessoes de CLI piloto-pelo-Portal. O Hub SignalR publica
/// eventos OnOutput/OnExit e roteia mensagens de input dos clientes para o
/// stdin do processo correspondente.
///
/// Backing atual: PTY real (Porta.Pty / ConPTY no Windows, forkpty em Unix).
/// Os CLIs enxergam um terminal de verdade — preservam cores, prompts
/// interativos e nao caem em modo "no TTY".
/// </summary>
public interface ICliSessionManager
{
  /// <summary>Chunks de stdout/stderr (utf-8, podem conter ANSI escape codes)
  /// — (sessionId, text). xterm.js no front decodifica ANSI nativamente.</summary>
  event Action<string, string>? OnOutput;

  /// <summary>Disparado quando o processo encerra — (sessionId, exitCode).</summary>
  event Action<string, int>? OnExit;

  string Start(string activityId, string cliTool, string prompt, string workingDirectory);

  /// <summary>
  /// Inicia uma sessao de LOGIN da CLI (ex.: <c>claude auth login</c>,
  /// <c>codex login</c>, <c>copilot login</c>). O device-flow — codigo de
  /// pareamento e URL — sai pelos mesmos eventos <see cref="OnOutput"/> /
  /// <see cref="OnExit"/>, entao o Portal exibe no terminal e o usuario conclui
  /// o OAuth no browser. Nenhuma credencial trafega pelo orquestrador: quem
  /// grava o token e a propria CLI, no store do host.
  /// </summary>
  string StartLogin(string cliTool, string workingDirectory);

  /// <summary>
  /// Inicia um SMOKE test da CLI: roda um prompt trivial headless (ex.: "responda
  /// apenas OK") que responde e ENCERRA sozinho. O prompt enviado, a resposta da
  /// LLM e o exit code saem pelos eventos <see cref="OnOutput"/> / <see cref="OnExit"/>,
  /// entao o Portal mostra o ida-e-volta no terminal e conclui se a CLI esta
  /// autenticada/funcional (exit 0 + saida = pronta).
  /// </summary>
  string StartSmoke(string cliTool, string prompt, string workingDirectory);

  bool SendInput(string sessionId, string text);
  bool Stop(string sessionId);

  /// <summary>
  /// Dados da sessao a partir do seu id. Os eventos <see cref="OnOutput"/> /
  /// <see cref="OnExit"/> so carregam o sessionId — quem grava a trilha precisa
  /// saber a que atividade e a que CLI aquele stream pertence. Null se a sessao
  /// nao existe (ou ja foi descartada).
  /// </summary>
  CliSessionInfo? GetSessionInfo(string sessionId);

  /// <summary>Retorna o sessionId da sessao ATIVA mais recente vinculada a
  /// atividade, ou null se nao houver. Permite que a Activity Live Page
  /// "se anexe" ao stream da CLI em curso sem precisar conhecer o sessionId.</summary>
  string? GetActiveSessionForActivity(string activityId);

  /// <summary>Redimensiona o terminal (cols/rows). xterm.js no front envia
  /// quando o container do terminal e redimensionado.</summary>
  bool Resize(string sessionId, int cols, int rows);

  /// <summary>Spawna a CLI, acumula TODO o stdout/stderr internamente e
  /// resolve a Task quando o processo encerra. Os eventos OnOutput
  /// continuam disparando em paralelo — a live page segue recebendo o
  /// stream byte-a-byte como nas demais sessoes.
  ///
  /// Usado pelos backends de execucao de step (ClaudeCli, etc) para rodar
  /// um agente como processo one-shot sem perder a observabilidade.</summary>
  /// <param name="model">Modelo do CATALOGO do provider (RIC-215). Null deixa a CLI
  /// usar o proprio padrao; ferramenta que nao aceita escolha de modelo ignora.</param>
  /// <param name="role">Papel em execucao (RIC-227, Frente 13): vai para o ambiente do
  /// processo filho para que os guardrails saibam QUEM esta agindo, nao so o que foi pedido.
  /// Null mantem o comportamento anterior.</param>
  /// <param name="restrictedScriptSession">Sessao SCRIPT do modo `Base de dados`
  /// (RIC-229): recebe as tools de banco do <c>orchestrator</c> E a trava que impede executar o
  /// script que ela mesma gerou. Os dois andam juntos — dar as tools sem restringir o
  /// shell daria ao modelo o contexto para escrever o `update` e o meio de roda-lo.
  /// Ferramenta que nao sabe restringir roda sem as tools, nunca sem a trava.</param>
  /// <param name="maxBudgetUsd">
  /// Teto de gasto desta invocacao, em dolares — normalmente o que RESTA do orcamento da
  /// execucao. A guarda entre steps confere o acumulado antes de chamar o agente, entao sem
  /// este limite um step que comeca dentro do teto pode estoura-lo sozinho (RIC-257). Null
  /// mantem o comportamento historico, sem teto por invocacao. So a CLI claude honra o
  /// argumento; para as outras a protecao segue sendo apenas a de entre steps.
  /// </param>
  Task<CliRunResult> RunToCompletionAsync(
    string activityId,
    string cliTool,
    string prompt,
    string workingDirectory,
    CancellationToken ct = default,
    string? model = null,
    CliExecutionRole? role = null,
    bool restrictedScriptSession = false,
    decimal? maxBudgetUsd = null);

  /// <summary>
  /// Roda um turno DENTRO de uma conversa continua da CLI. Igual ao
  /// <see cref="RunToCompletionAsync"/>, porem amarrando a execucao a
  /// <paramref name="conversation"/>: a CLI recupera sozinha o historico e o chamador manda
  /// so a fala nova.
  ///
  /// So faz sentido quando <see cref="SupportsSessionResume"/> e true para a ferramenta —
  /// caso contrario use <see cref="RunToCompletionAsync"/> com o prompt completo.
  /// </summary>
  /// <param name="role">
  /// Papel em execucao, igual ao do <see cref="RunToCompletionAsync"/>. Um turno de conversa
  /// nao e menos uma execucao de agente que um spawn solto: os guardrails do processo filho
  /// leem esta variavel para saber QUEM esta agindo, e omiti-la aqui deixaria os steps que
  /// retomam sessao (RIC-66) rodando sem a identificacao que os demais tem.
  /// </param>
  /// <param name="maxBudgetUsd">
  /// Teto de gasto desta invocacao, em dolares — normalmente o que RESTA do orcamento da
  /// execucao. A guarda entre steps confere o acumulado antes de chamar o agente, entao sem
  /// este limite um step que comeca dentro do teto pode estoura-lo sozinho (RIC-257). Null
  /// mantem o comportamento historico, sem teto por invocacao. So a CLI claude honra o
  /// argumento; para as outras a protecao segue sendo apenas a de entre steps.
  /// </param>
  Task<CliRunResult> RunConversationTurnAsync(
    string activityId,
    string cliTool,
    string prompt,
    string workingDirectory,
    CliConversation conversation,
    CancellationToken ct = default,
    string? model = null,
    CliExecutionRole? role = null,
    decimal? maxBudgetUsd = null);

  /// <summary>
  /// A ferramenta sabe retomar uma conversa entre execucoes one-shot? Quem decide se o
  /// turno vai incremental ou completo consulta isto — chutar o suporte quebraria o
  /// refinamento inteiro, nao so um turno.
  /// </summary>
  bool SupportsSessionResume(string cliTool);
}
