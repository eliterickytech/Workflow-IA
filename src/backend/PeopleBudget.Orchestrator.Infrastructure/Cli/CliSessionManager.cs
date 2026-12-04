using System.Globalization;
using PeopleBudget.Orchestrator.Domain.Catalogs;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Extensions.Logging;
using Porta.Pty;
using PeopleBudget.Orchestrator.Shared.Integrations;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Application.Interfaces.Preflight;
using PeopleBudget.Orchestrator.Application.Models.Preflight;
using Microsoft.Extensions.Options;
using PeopleBudget.Orchestrator.Application.Configuration;
using PeopleBudget.Orchestrator.Shared.Auth;
using PeopleBudget.Orchestrator.Domain.Exceptions;

namespace PeopleBudget.Orchestrator.Infrastructure.Cli;

/// <summary>
/// Gerenciador de sessoes de CLI baseado em PTY real via Porta.Pty
/// (ConPTY no Windows 10+, forkpty em Linux/macOS). Cada sessao spawna
/// cmd.exe/sh hospedando o CLI escolhido. stdin/stdout/stderr passam pelo
/// pseudo-terminal: CLIs detectam TTY e preservam cores/prompts.
///
/// Eventos OnOutput emitem chunks UTF-8 podendo conter sequencias ANSI;
/// xterm.js no frontend renderiza nativamente.
/// </summary>
public sealed class CliSessionManager : ICliSessionManager, IAsyncDisposable
{
  private readonly ConcurrentDictionary<string, CliSession> _sessions = new();
  private readonly ICliExecutableResolver _executables;
  private readonly CliApprovalLaunch _approvalLaunch;
  private readonly CliScriptSessionLaunch _scriptSessionLaunch;
  private readonly CliMcpGatewayLaunch? _mcpGatewayLaunch;
  private readonly ICliSessionUserResolver _sessionUser;
  private readonly IUserToolPaths _userToolPaths;
  private readonly ILogger<CliSessionManager> _logger;
  private readonly CancellationTokenSource _stopAll = new();

  /// <summary>Desconta o consumo ja reportado nas sessoes retomadas; ver <see cref="CliSessionUsageLedger"/>.</summary>
  private readonly CliSessionUsageLedger _usageLedger = new();
  private readonly ConcurrentDictionary<Guid, string> _kiroSessions = new();
  private readonly ConcurrentDictionary<Guid, string> _kiroContextHashes = new();
  private readonly KiroSessionJournal? _kiroJournal;

  /// <summary>Esforco de raciocinio configurado; ver <see cref="CliLauncherOptions.Effort"/>.</summary>
  private readonly string? _effort;

  /// <summary>Teto de voltas por invocacao; ver <see cref="CliLauncherOptions.MaxTurnsPerStep"/>.</summary>
  private readonly int _maxTurnsPerStep;

  public CliSessionManager(
    ICliExecutableResolver executables,
    CliApprovalLaunch approvalLaunch,
    ICliSessionUserResolver sessionUser,
    IUserToolPaths userToolPaths,
    ILogger<CliSessionManager> logger,
    CliScriptSessionLaunch scriptSessionLaunch,
    IOptions<CliLauncherOptions>? launcherOptions = null,
    CliMcpGatewayLaunch? mcpGatewayLaunch = null,
    KiroSessionJournal? kiroJournal = null)
  {
    _kiroJournal = kiroJournal;
    _mcpGatewayLaunch = mcpGatewayLaunch;
    _effort = launcherOptions?.Value.Effort;
    _maxTurnsPerStep = launcherOptions?.Value.MaxTurnsPerStep ?? 0;
    _executables = executables;
    _approvalLaunch = approvalLaunch;
    _sessionUser = sessionUser;
    _userToolPaths = userToolPaths;
    _logger = logger;
    _scriptSessionLaunch = scriptSessionLaunch;
  }

  /// <summary>
  /// Ambiente do processo filho: o do gate de aprovacao mais, quando ha dono conhecido,
  /// <c>PEOPLEBUDGET_SESSION_USER</c> (RIC-136). E assim que o <c>ma-hooks</c> descobre com
  /// qual identidade agir sem adivinhar — sem essa variavel ele cai no ponteiro da sessao
  /// corrente, e sem ponteiro falha pedindo login no Portal.
  ///
  /// <para>Leva tambem QUEM esta agindo (RIC-227, Frente 13): sem isso os guardrails que
  /// rodam dentro da CLI so enxergam o comando, nunca o papel de quem o executa. Vai por
  /// variavel de ambiente, e nao pelo <c>active-execution.json</c>, porque aquele arquivo e
  /// unico por usuario — duas execucoes simultaneas se sobrescreveriam, e execucao
  /// simultanea da mesma atividade ja aconteceu.</para>
  ///
  /// <para>Credencial de integracao nao entra por aqui: o agente fala com Jira, Azure DevOps e
  /// os demais pelas tools do gateway MCP, que usam o cadastro do banco. As variaveis que ja
  /// carregaram credencial (<see cref="IntegrationEnvironment.CredentialVariables"/>) saem com
  /// valor vazio, o que as apaga do ambiente herdado: sem isso um <c>JIRA_API_TOKEN</c> gravado
  /// no Windows de quem roda o orquestrador chegaria ao agente e valeria no lugar do cadastro.</para>
  /// </summary>
  private Dictionary<string, string> BuildEnvironment(
    string cliTool,
    Shared.Hooks.CliExecutionRole? role = null,
    IReadOnlyDictionary<string, string>? scriptSessionEnvironment = null)
  {
    var environment = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    foreach (var name in IntegrationEnvironment.CredentialVariables)
      environment[name] = string.Empty;

    foreach (var pair in _approvalLaunch.EnvironmentFor(cliTool))
      environment[pair.Key] = pair.Value;

    foreach (var pair in CliWorkspaceTrust.EnvironmentFor(cliTool))
      environment[pair.Key] = pair.Value;

    if (_mcpGatewayLaunch is not null)
    {
      foreach (var pair in _mcpGatewayLaunch.EnvironmentFor(cliTool))
        environment[pair.Key] = pair.Value;
    }

    if (role is not null)
    {
      foreach (var pair in role.ToEnvironment())
        environment[pair.Key] = pair.Value;
    }

    if (_sessionUser.Resolve() is { } ownerUserId)
      environment[UserSessionFile.SessionUserEnvVar] = ownerUserId.ToString("D");
    else
      _logger.LogDebug(
        "Spawn de CLI sem dono resolvido: {Var} nao sera injetado e o hook usara a sessao corrente.",
        UserSessionFile.SessionUserEnvVar);

    if (scriptSessionEnvironment is not null)
    {
      foreach (var pair in scriptSessionEnvironment)
        environment[pair.Key] = pair.Value;
    }

    if (cliTool.Equals("kiro", StringComparison.OrdinalIgnoreCase))
      foreach (var pair in KiroLaunchProfile.EnvironmentFor()) environment[pair.Key] = pair.Value;

    environment["Path"] = _userToolPaths.ComposePath(Environment.GetEnvironmentVariable("Path"));

    return environment;
  }

  public event Action<string, string>? OnOutput;
  public event Action<string, int>? OnExit;

  public string Start(string activityId, string cliTool, string prompt, string workingDirectory)
    => StartInternal(Guid.NewGuid().ToString(), activityId, cliTool, prompt, workingDirectory);

  /// <inheritdoc />
  public string StartLogin(string cliTool, string workingDirectory)
    => StartInternal(
      Guid.NewGuid().ToString(),
      activityId: $"login:{cliTool}",
      cliTool,
      prompt: string.Empty,
      workingDirectory,
      launch: LaunchMode.Login);

  /// <inheritdoc />
  public string StartSmoke(string cliTool, string prompt, string workingDirectory)
    => StartInternal(
      Guid.NewGuid().ToString(),
      activityId: $"smoke:{cliTool}",
      cliTool,
      prompt,
      workingDirectory,
      launch: LaunchMode.Smoke);

  /// <summary>
  /// Variante interna que aceita um sessionId pre-alocado. Usada por
  /// RunToCompletionAsync para EVITAR uma race onde o evento ProcessExited
  /// disparava antes da variavel capturedSessionId ser atribuida — perdendo
  /// o exit e travando o await da TaskCompletionSource pra sempre.
  /// </summary>
  private string StartInternal(string sessionId, string activityId, string cliTool, string prompt, string workingDirectory, int cols = 120, LaunchMode launch = LaunchMode.Workflow, CliConversation? conversation = null, string? model = null, Shared.Hooks.CliExecutionRole? role = null, bool restrictedScriptSession = false, decimal? maxBudgetUsd = null)
  {
    if (!Directory.Exists(workingDirectory))
    {
      _logger.LogWarning("CWD '{Cwd}' nao existe; usando o cwd do processo da API.", workingDirectory);
      workingDirectory = Environment.CurrentDirectory;
    }

    var scriptSession = restrictedScriptSession ? _scriptSessionLaunch.LaunchFor(cliTool) : null;

    var (app, cmdLine, mode) = ResolveSpawnTarget(
      cliTool, prompt, workingDirectory, launch, conversation, model, scriptSession?.Args,
      maxBudgetUsd);

    var options = new PtyOptions
    {
      Name = $"cli-{cliTool}",
      Cols = cols,
      Rows = 30,
      Cwd = workingDirectory,
      App = app,
      CommandLine = cmdLine,
      VerbatimCommandLine = false,
      Environment = BuildEnvironment(cliTool, role, scriptSession?.Environment),
    };

    _logger.LogInformation(
      "Spawning PTY: tool={Tool} mode={Mode} app={App} args=[{Args}] cwd={Cwd}",
      cliTool, mode, app, string.Join(" ", cmdLine), workingDirectory);

    IPtyConnection pty;
    try
    {
      pty = PtyProvider.SpawnAsync(options, _stopAll.Token).GetAwaiter().GetResult();
    }
    catch (Exception ex)
    {
      _logger.LogError(ex,
        "PtyProvider.SpawnAsync FALHOU. tool={Tool} app={App} cwd={Cwd}. " +
        "Verifique o caminho do executavel em appsettings ('Cli:Executables:{Tool}').",
        cliTool, app, workingDirectory, cliTool);
      throw;
    }

    var session = new CliSession(sessionId, activityId, cliTool, pty);

    pty.ProcessExited += (sender, e) =>
    {
      session.MarkExited(e.ExitCode);
      _logger.LogInformation("CLI session {Sid} exited with code {Code}", sessionId, e.ExitCode);
      try { OnExit?.Invoke(sessionId, e.ExitCode); }
      catch (Exception cb) { _logger.LogWarning(cb, "OnExit handler threw for {Sid}", sessionId); }
      _sessions.TryRemove(sessionId, out _);
      try { pty.Dispose(); } catch {}
    };

    _ = Task.Run(() => ReadLoopAsync(sessionId, pty, _stopAll.Token));

    _sessions[sessionId] = session;
    _logger.LogInformation("CLI session {Sid} started (pid={Pid}, tool={Tool})",
      sessionId, pty.Pid, cliTool);
    return sessionId;
  }

  /// <summary>
  /// Resolve o alvo do spawn. O executavel vem do <see cref="ICliExecutableResolver"/> — o
  /// resolvedor UNICO: caminho cadastrado do usuario da sessao, depois o override do
  /// appsettings, depois o PATH.
  ///
  /// Spawna SEMPRE direto via PTY com args separados. O fallback antigo para
  /// <c>cmd.exe /c "claude ..."</c> foi removido: alem da dupla camada de quoting quebrar
  /// prompts com caracteres especiais, ele mascarava falta de configuracao — a CLI morria com
  /// exit 1 e nada indicava que o problema era o caminho nao resolvido (RIC-135).
  ///
  /// CLI nao encontrada agora FALHA dizendo o que fazer, em vez de degradar em silencio.
  /// </summary>
  private (string app, string[] cmdLine, string mode) ResolveSpawnTarget(string cliTool, string prompt, string workingDirectory, LaunchMode launch = LaunchMode.Workflow, CliConversation? conversation = null, string? model = null, IReadOnlyList<string>? scriptSessionArgs = null, decimal? maxBudgetUsd = null)
  {
    var executable = _executables.Resolve(cliTool)
      ?? throw new InvalidOperationException(
        $"CLI '{cliTool}' nao encontrada. Informe o caminho de " +
        $"{CliToolCatalog.DescribeAllowedBinaries(cliTool)} em Configuracao pessoal > Ambiente, " +
        "instale a CLI nesta maquina, ou defina o caminho absoluto em " +
        $"'Cli:Executables:{cliTool}' do appsettings. Nenhuma execucao foi iniciada.");

    var extraArgs = _approvalLaunch.ExtraArgsFor(cliTool, workingDirectory);

    if (scriptSessionArgs is not null)
      extraArgs = [.. extraArgs, .. scriptSessionArgs];

    extraArgs = WithMcpGateway(cliTool, extraArgs, workingDirectory);

    var args = launch switch
    {
      LaunchMode.Login => BuildLoginArgs(cliTool),
      LaunchMode.Smoke => cliTool.Equals("kiro", StringComparison.OrdinalIgnoreCase)
        ? BuildSmokeArgs(cliTool, prompt)[..^1].Concat(extraArgs).Concat(new[] { prompt }).ToArray()
        : BuildSmokeArgs(cliTool, prompt),
      _ when conversation is not null && CanResumeSession(cliTool)
        => BuildResumeArgs(
          cliTool, prompt, conversation, extraArgs, model,
          jsonOutput: launch == LaunchMode.OneShot && CliJsonRunOutput.EmitsJson(cliTool),
          maxBudgetUsd: maxBudgetUsd,
          effort: _effort),
      _ => BuildDirectArgs(
        cliTool, prompt, extraArgs, model,
        jsonOutput: launch == LaunchMode.OneShot && CliJsonRunOutput.EmitsJson(cliTool),
        maxBudgetUsd: maxBudgetUsd,
        effort: _effort),
    };

    if (TryResolveNodeShim(executable.FullPath, out var nodeExe, out var loaderJs, ComposeNodeSearchPath()))
    {
      var nodeArgs = new[] { loaderJs }.Concat(args).ToArray();
      return (nodeExe, nodeArgs, $"NodeShim/{executable.Source}");
    }

    return (executable.FullPath, args, executable.Source.ToString());
  }

  /// <summary>
  /// Argv da EXECUCAO de atividade. Injeta os args de AUTO-APROVACAO da CLI
  /// (<see cref="CliAutoApprovalArgs"/>, RIC-158) — copilot <c>--allow-all-tools</c>, claude
  /// <c>--dangerously-skip-permissions</c>, gemini <c>--approval-mode=yolo</c>, codex
  /// <c>--dangerously-bypass-approvals-and-sandbox</c> — sempre, so na execucao (o login usa
  /// <see cref="BuildLoginArgs"/>). Deduplica contra <paramref name="extraArgs"/> para nao repetir
  /// o flag quando o gate de aprovacao (<c>InjectToolGate</c>) ja o adicionou (ex.: gemini yolo).
  ///
  /// <para>No one-shot com saida estruturada o codex vai por <c>exec --json</c>, o unico modo
  /// headless que emite eventos com consumo; o <c>--json</c> e opcao do <c>exec</c> e vem depois
  /// dele. Fora dele (terminal do Portal) segue o argv historico.</para>
  /// </summary>
  /// <param name="maxBudgetUsd">
  /// Teto de gasto do step (RIC-233). Null desliga.
  ///
  /// <para>Teto de GASTO, nao de voltas: uma volta que le um arquivo pequeno e uma que varre o
  /// repositorio inteiro custam diferente, e o que se quer limitar e a conta. Medido em
  /// 09/08/2026: 173 voltas custaram US$ 14,32 numa unica execucao.</para>
  ///
  /// <para><b>So a CLI `claude` tem esse argumento.</b> Codex, gemini e copilot nao expoem
  /// equivalente, entao para elas o teto simplesmente nao existe — nao e protecao universal, e
  /// quem configurar precisa saber disso. E a mesma CLI que ja reporta <c>num_turns</c>.</para>
  /// </param>
  /// <summary>
  /// Teto de gasto DENTRO de uma invocacao da CLI (RIC-257).
  ///
  /// <para>A guarda entre steps sozinha nao segura: ela confere o acumulado ANTES de chamar o
  /// proximo agente, entao um step que comeca dentro do limite pode estourar quanto quiser. Foi o
  /// que aconteceu na DRHORCAMENTO-9532 — ao entrar no step 5 o acumulado era US$ 17,62 de um
  /// teto de US$ 25, o step gastou US$ 22,80 sozinho e a execucao terminou em US$ 40,42. O limite
  /// efetivo era teto mais o custo do step mais caro, que ninguem sabe de antemao.</para>
  ///
  /// <para><b>So a CLI claude tem este argumento.</b> Para codex, gemini e copilot o teto por
  /// invocacao nao existe e a protecao segue sendo apenas a de entre steps — degradacao
  /// declarada, nao silenciosa.</para>
  ///
  /// <para>Valor ausente, zero ou negativo devolve vazio: nao passar o argumento e o
  /// comportamento historico, e um teto de zero significaria proibir qualquer gasto.</para>
  /// </summary>
  /// <param name="maxBudgetUsd">Orcamento disponivel para esta invocacao, em dolares.</param>
  /// <param name="extraArgs">Argumentos ja montados; se o teto ja vem de la, nao se repete.</param>
  private static string[] BudgetArgs(decimal? maxBudgetUsd, IReadOnlyList<string> extraArgs)
    => maxBudgetUsd is > 0 && !extraArgs.Contains("--max-budget-usd")
      ? ["--max-budget-usd", maxBudgetUsd.Value.ToString(CultureInfo.InvariantCulture)]
      : [];

  /// <summary>
  /// Argumento de esforco de raciocinio, quando a ferramenta aceita e o valor foi configurado.
  ///
  /// <para>Valor invalido NAO vira excecao nem e corrigido em silencio: seria uma configuracao
  /// derrubando execucao por causa de uma palavra digitada errada. O argumento e omitido e a
  /// ferramenta usa o proprio padrao — que e exatamente o comportamento anterior a existir esta
  /// opcao.</para>
  /// </summary>
  /// <param name="cliTool">Ferramenta alvo; so a claude aceita o argumento.</param>
  /// <param name="effort">Valor configurado, ou vazio para nao passar nada.</param>
  /// <param name="extraArgs">Argumentos ja montados; se o esforco ja vem de la, nao se repete.</param>
  internal static string[] EffortArgs(string cliTool, string? effort, IReadOnlyList<string> extraArgs)
  {
    if (!cliTool.Equals("claude", StringComparison.OrdinalIgnoreCase)) return [];
    if (string.IsNullOrWhiteSpace(effort) || extraArgs.Contains("--effort")) return [];

    var valor = effort.Trim().ToLowerInvariant();
    return AllowedEfforts.Contains(valor) ? ["--effort", valor] : [];
  }

  /// <summary>Niveis que a CLI aceita. Fora desta lista o argumento nao vai.</summary>
  private static readonly string[] AllowedEfforts = ["low", "medium", "high", "xhigh", "max"];

  internal static string[] BuildDirectArgs(
    string cliTool,
    string prompt,
    IReadOnlyList<string> extraArgs,
    string? model = null,
    bool jsonOutput = false,
    decimal? maxBudgetUsd = null,
    string? effort = null)
  {
    var approval = CliAutoApprovalArgs.For(cliTool).Where(a => !extraArgs.Contains(a)).ToArray();
    var modelArgs = ModelArgs(cliTool, model);
    var format = jsonOutput ? CliJsonRunOutput.FormatArgs(cliTool) : Array.Empty<string>();
    var budget = BudgetArgs(maxBudgetUsd, extraArgs);
    var effortArgs = EffortArgs(cliTool, effort, extraArgs);

    return cliTool.ToLowerInvariant() switch
    {
      "kiro" => new[] { "chat", "--v3", "--no-interactive", "--trust-workspace" }.Concat(format).Concat(modelArgs).Concat(extraArgs).Concat(approval).Concat(new[] { "--", prompt }).ToArray(),
      "claude"  => new[] { "--print" }.Concat(format).Concat(budget).Concat(effortArgs).Concat(extraArgs).Concat(approval).Concat(new[] { "--", prompt }).ToArray(),
      "codex" when jsonOutput => new[] { "exec" }.Concat(format).Concat(extraArgs).Concat(approval).Concat(new[] { "--", prompt }).ToArray(),
      "codex"   => new[] { "--prompt", prompt }.Concat(extraArgs).Concat(approval).ToArray(),
      "copilot" => modelArgs.Concat(new[] { "--prompt", prompt }).Concat(format).Concat(extraArgs).Concat(approval).ToArray(),
      "gemini"  => new[] { "--prompt", prompt }.Concat(format).Concat(extraArgs).Concat(approval).ToArray(),
      _ => throw new ArgumentException(
        $"CLI tool desconhecida: '{cliTool}'.", nameof(cliTool)),
    };
  }

  /// <summary>
  /// Argumento de modelo por CLI (RIC-215). O modelo vem do CATALOGO do provider no
  /// banco — antes o do copilot estava fixo no codigo, e o valor fixado
  /// (<c>claude-opus-4.8</c>, com ponto) nem casava com o nome semeado
  /// (<c>claude-opus-4-8</c>, com hifen), entao o calculo de custo desse modelo nunca
  /// batia. Sem modelo resolvido, a CLI usa o proprio padrao. Hoje so o copilot
  /// aceita a flag; as demais escolhem o modelo pela configuracao do usuario.
  /// </summary>
  internal static string[] ModelArgs(string cliTool, string? model)
    => !string.IsNullOrWhiteSpace(model)
       && (cliTool.Equals("copilot", StringComparison.OrdinalIgnoreCase) || cliTool.Equals("kiro", StringComparison.OrdinalIgnoreCase))
      ? ["--model", model.Trim()]
      : [];

  /// <summary>
  /// CLIs que sabem retomar uma conversa entre execucoes one-shot COM id imposto por nos.
  /// Verificado no <c>--help</c> das ferramentas instaladas: copilot e claude aceitam
  /// receber o UUID de uma sessao nova, entao o orquestrador gera o id e nunca precisa
  /// captura-lo da saida. codex so retoma por <c>exec resume &lt;id&gt;</c> (id gerado por ele,
  /// exigiria parsear a saida) e gemini nao tem resume headless — ambos seguem com o
  /// prompt completo (RIC-173).
  /// </summary>
  internal static bool CanResumeSession(string cliTool)
    => cliTool.Equals("kiro", StringComparison.OrdinalIgnoreCase)
    || cliTool.Equals("copilot", StringComparison.OrdinalIgnoreCase)
    || cliTool.Equals("claude", StringComparison.OrdinalIgnoreCase);

  /// <inheritdoc />
  public bool SupportsSessionResume(string cliTool) => CanResumeSession(cliTool);

  /// <summary>
  /// Argv de um turno DENTRO de uma conversa continua. Mesma base do
  /// <see cref="BuildDirectArgs"/> — inclusive os args de auto-aprovacao, sem os quais o
  /// processo headless trava esperando confirmacao — mais o flag de sessao.
  ///
  /// Assimetria entre as duas: no copilot o mesmo <c>--session-id</c> cria a sessao com o
  /// id informado e retoma a existente; no claude sao flags distintos, <c>--session-id</c>
  /// para criar e <c>--resume</c> para retomar (usar o errado falha).
  ///
  /// <c>--silent</c> no copilot deixa so a resposta do agente na saida, sem o rodape de
  /// estatisticas que o parser teria de limpar depois.
  /// </summary>
  /// <param name="jsonOutput">
  /// Pede o envelope JSON da ferramenta, igual ao <see cref="BuildDirectArgs"/>.
  ///
  /// <para>Estava fora daqui enquanto a continuidade so servia a entrevista de refinamento, que
  /// nao le consumo. Com os steps do workflow retomando sessao (RIC-66) a omissao passaria a
  /// custar o que RIC-227/RIC-232 mediram: sem envelope nao ha tokens de cache, custo nem
  /// numero de voltas — justamente os numeros que provam se a retomada economiza.</para>
  /// </param>
  internal static string[] BuildResumeArgs(
    string cliTool,
    string prompt,
    CliConversation conversation,
    IReadOnlyList<string> extraArgs,
    string? model = null,
    bool jsonOutput = false,
    decimal? maxBudgetUsd = null,
    string? effort = null)
  {
    var approval = CliAutoApprovalArgs.For(cliTool).Where(a => !extraArgs.Contains(a)).ToArray();
    var modelArgs = ModelArgs(cliTool, model);
    var format = jsonOutput ? CliJsonRunOutput.FormatArgs(cliTool) : Array.Empty<string>();
    var budget = BudgetArgs(maxBudgetUsd, extraArgs);
    var effortArgs = EffortArgs(cliTool, effort, extraArgs);
    var id = conversation.Id.ToString("D");

    return cliTool.ToLowerInvariant() switch
    {
      "copilot" => new[] { "--session-id", id }
        .Concat(modelArgs)
        .Concat(new[] { "--silent", "--prompt", prompt })
        .Concat(format)
        .Concat(extraArgs)
        .Concat(approval).ToArray(),

      "claude" => new[] { "--print" }
        .Concat(format)
        .Concat(budget)
        .Concat(effortArgs)
        .Concat(extraArgs)
        .Concat(approval)
        .Concat(new[] { conversation.IsNew ? "--session-id" : "--resume", id })
        .Concat(new[] { "--", prompt })
        .ToArray(),

      _ => throw new ArgumentException(
        $"CLI '{cliTool}' nao suporta continuidade de sessao; use BuildDirectArgs.", nameof(cliTool)),
    };
  }

  /// <summary>
  /// Args do comando de LOGIN de cada CLI. Assimetria conhecida: claude usa o
  /// grupo <c>auth</c>; codex e copilot expoem <c>login</c> na raiz; gemini nao
  /// tem subcomando de login — sobe a sessao interativa, que pergunta o metodo
  /// de autenticacao na primeira execucao (<c>/auth</c> troca depois).
  /// </summary>
  internal static string[] BuildLoginArgs(string cliTool) =>
    cliTool.ToLowerInvariant() switch
    {
      "claude"  => new[] { "auth", "login" },
      "codex"   => new[] { "login" },
      "copilot" => new[] { "login" },
      "kiro" => new[] { "login" },
      "gemini"  => Array.Empty<string>(),
      _ => throw new ArgumentException(
        $"CLI tool desconhecida: '{cliTool}'.", nameof(cliTool)),
    };

  /// <summary>
  /// Args de SMOKE (teste de conexao manual pelo Portal): rodam um prompt trivial
  /// headless que RESPONDE e ENCERRA sozinho — o exit code e a saida revelam se a
  /// CLI esta autenticada/funcional. Espelha o <c>BuildSmokeCommand</c> do
  /// <c>CliSmokeTester</c>, porem em argv (sem shell), passando pelo mesmo resolver
  /// de executavel + shim npm do PTY — o usuario ve o ida-e-volta no terminal.
  /// </summary>
  internal static string[] BuildSmokeArgs(string cliTool, string prompt) =>
    cliTool.ToLowerInvariant() switch
    {
      "claude"  => new[] { "-p", prompt },
      "codex"   => new[] { "exec", prompt },
      "copilot" => new[] { "-p", prompt, "--allow-all-tools" },
      "gemini"  => new[] { "-p", prompt },
      "kiro" => new[] { "chat", "--v3", "--no-interactive", "--trust-workspace", prompt },
      _ => throw new ArgumentException(
        $"CLI tool desconhecida: '{cliTool}'.", nameof(cliTool)),
    };

  /// <summary>Modo de lancamento da sessao — decide os argv da CLI: execucao de
  /// atividade (<see cref="Workflow"/>), autenticacao (<see cref="Login"/>) ou
  /// teste de conexao headless (<see cref="Smoke"/>).</summary>
  /// <summary>
  /// <c>OneShot</c> e a execucao headless que o workflow dispara e cujo resultado o
  /// orquestrador consome — a unica que pede envelope JSON, para medir tokens e custo
  /// (RIC-227, Frente 5). <c>Workflow</c> continua sendo o terminal pilotado pelo Portal,
  /// que precisa do texto cru na tela.
  /// </summary>
  private enum LaunchMode { Workflow, Login, Smoke, OneShot }

  /// <summary>
  /// Traduz um shim npm (.cmd/.bat que invoca `node "&lt;dir&gt;/loader.js" %*`) no
  /// par (node.exe, loader.js), permitindo spawn direto via PTY sem passar pelo
  /// cmd.exe. Retorna false para executaveis nativos (.exe) ou quando o arquivo
  /// nao casa o padrao de shim do npm.
  ///
  /// O node.exe e resolvido em tres niveis: primeiro como irmao do shim (layout
  /// nvm4w/portatil, com node ao lado do <c>.cmd</c>); senao varrendo
  /// <paramref name="nodeSearchPath"/> — o PATH aumentado (ferramentas per-user +
  /// PATH do processo), que cobre o node do instalador MSI em Program Files e o node
  /// portatil per-user; e so como ultimo recurso o nome cru <c>node</c>. Resolver
  /// para um caminho concreto evita que o spawn de um nome sem caminho morra com
  /// Win32 193 quando o node nao esta ao lado da CLI (RIC-155).
  /// </summary>
  internal static bool TryResolveNodeShim(string path, out string nodeExe, out string loaderJs, string? nodeSearchPath = null)
  {
    nodeExe = string.Empty;
    loaderJs = string.Empty;

    var ext = Path.GetExtension(path);
    var isBatch = ext.Equals(".cmd", StringComparison.OrdinalIgnoreCase)
               || ext.Equals(".bat", StringComparison.OrdinalIgnoreCase);
    if (!isBatch || !File.Exists(path)) return false;

    var dir = Path.GetDirectoryName(path) ?? string.Empty;
    string content;
    try { content = File.ReadAllText(path); }
    catch { return false; }

    var match = System.Text.RegularExpressions.Regex.Match(
      content, @"%dp0%[\\/]?(?<rel>[^""]+\.js)",
      System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    if (!match.Success) return false;

    var rel = match.Groups["rel"].Value.Replace('/', '\\').TrimStart('\\');
    loaderJs = Path.Combine(dir, rel);
    if (!File.Exists(loaderJs)) return false;

    var siblingNode = Path.Combine(dir, "node.exe");
    nodeExe = File.Exists(siblingNode)
      ? siblingNode
      : ResolveNodeExeFromPath(nodeSearchPath) ?? "node";
    return true;
  }

  /// <summary>Varre um PATH (lista separada por <see cref="Path.PathSeparator"/>)
  /// procurando um <c>node.exe</c> lancavel; devolve o primeiro caminho existente
  /// ou null quando nenhum diretorio o contem.</summary>
  private static string? ResolveNodeExeFromPath(string? searchPath)
  {
    if (string.IsNullOrWhiteSpace(searchPath)) return null;

    foreach (var dir in searchPath.Split(
               Path.PathSeparator,
               StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
    {
      try
      {
        var candidate = Path.Combine(dir, "node.exe");
        if (File.Exists(candidate)) return candidate;
      }
      catch (ArgumentException)
      {
      }
    }

    return null;
  }

  /// <summary>PATH aumentado (ferramentas per-user + PATH do processo) usado para
  /// localizar o node.exe do shim npm quando ele nao esta ao lado do <c>.cmd</c>.</summary>
  private string ComposeNodeSearchPath()
    => _userToolPaths.ComposePath(Environment.GetEnvironmentVariable("Path"));

  private async Task ReadLoopAsync(string sessionId, IPtyConnection pty, CancellationToken ct)
  {
    var decoder = Encoding.UTF8.GetDecoder();
    var byteBuf = new byte[4096];
    var charBuf = new char[8192];
    try
    {
      while (!ct.IsCancellationRequested)
      {
        int n;
        try
        {
          n = await pty.ReaderStream.ReadAsync(byteBuf, 0, byteBuf.Length, ct);
        }
        catch (OperationCanceledException) { break; }
        catch (Exception ex)
        {
          _logger.LogDebug(ex, "ReaderStream ended for session {Sid}", sessionId);
          break;
        }
        if (n <= 0) break;

        int charCount = decoder.GetChars(byteBuf, 0, n, charBuf, 0, false);
        if (charCount == 0) continue;
        var chunk = new string(charBuf, 0, charCount);
        try { OnOutput?.Invoke(sessionId, chunk); }
        catch (Exception cb)
        {
          _logger.LogWarning(cb, "OnOutput handler threw for {Sid}", sessionId);
        }
      }
    }
    catch (Exception ex)
    {
      _logger.LogWarning(ex, "Reader loop crashed for session {Sid}", sessionId);
    }
  }

  public bool SendInput(string sessionId, string text)
  {
    if (!_sessions.TryGetValue(sessionId, out var s)) return false;
    if (s.HasExited) return false;
    try
    {
      var bytes = Encoding.UTF8.GetBytes(text);
      s.Pty.WriterStream.Write(bytes, 0, bytes.Length);
      s.Pty.WriterStream.Flush();
      return true;
    }
    catch (Exception ex)
    {
      _logger.LogWarning(ex, "Failed to write stdin to session {Sid}", sessionId);
      return false;
    }
  }

  public bool Stop(string sessionId)
  {
    if (!_sessions.TryRemove(sessionId, out var s)) return false;
    try { s.Pty.Kill(); }
    catch (Exception ex)
    {
      _logger.LogWarning(ex, "Failed to kill session {Sid}", sessionId);
    }
    try { s.Pty.Dispose(); } catch {}
    return true;
  }

  public bool Resize(string sessionId, int cols, int rows)
  {
    if (!_sessions.TryGetValue(sessionId, out var s)) return false;
    if (s.HasExited) return false;
    if (cols < 1 || rows < 1) return false;
    try
    {
      s.Pty.Resize(cols, rows);
      return true;
    }
    catch (Exception ex)
    {
      _logger.LogDebug(ex, "Resize failed for {Sid}", sessionId);
      return false;
    }
  }

  /// <summary>
  /// Teto pratico do prompt em argv. O Windows corta a linha de comando inteira em 32767
  /// caracteres (Win32 206, ERROR_FILENAME_EXCED_RANGE); a folga cobre o executavel, as
  /// flags e o quoting que acompanham o prompt (RIC-120).
  /// </summary>
  internal const int PromptArgvLimit = 30000;

  /// <summary>
  /// Teto de cada FATIA quando um prompt grande e entregue em partes pela mesma sessao.
  /// Fica abaixo do <see cref="PromptArgvLimit"/> para sobrar espaco ao cabecalho que
  /// numera a parte.
  /// </summary>
  internal const int PromptChunkLimit = 24000;

  /// <summary>
  /// CLIs cuja leitura de prompt por stdin foi VERIFICADA na pratica: claude
  /// (<c>printf ... | claude --print</c>), codex pelo proprio <c>--help</c> do <c>exec</c>
  /// ("If not provided as an argument (or if `-` is used), instructions are read from stdin")
  /// e copilot, medido em 04/08 — <c>copilot --allow-all-tools</c> sem <c>-p</c>, com o prompt
  /// no stdin, respondeu exit 0 para 23.750 caracteres.
  ///
  /// <para>O copilot estava fora desta lista por premissa nao verificada, e o custo apareceu:
  /// tres execucoes seguidas da mesma atividade morreram com "o prompt tem 43.368 caracteres e
  /// a CLI so aceita ate 30.000", sem que houvesse impedimento real (RIC-227, Frente 12).</para>
  ///
  /// <para>gemini segue sem transbordo ate ser medido do mesmo jeito: chutar suporte aqui
  /// quebraria toda execucao de workflow, nao so um turno.</para>
  /// </summary>
  private static bool SupportsStdinPrompt(string cliTool)
    => cliTool.Equals("claude", StringComparison.OrdinalIgnoreCase)
    || cliTool.Equals("codex", StringComparison.OrdinalIgnoreCase)
    || cliTool.Equals("kiro", StringComparison.OrdinalIgnoreCase)
    || cliTool.Equals("copilot", StringComparison.OrdinalIgnoreCase);

  public Task<CliRunResult> RunToCompletionAsync(
    string activityId,
    string cliTool,
    string prompt,
    string workingDirectory,
    CancellationToken ct = default,
    string? model = null,
    Shared.Hooks.CliExecutionRole? role = null,
    bool restrictedScriptSession = false,
    decimal? maxBudgetUsd = null)
    => RunOneShotAsync(
      activityId, cliTool, prompt, workingDirectory, conversation: null, ct, model, role,
      restrictedScriptSession, maxBudgetUsd);

  /// <inheritdoc />
  public Task<CliRunResult> RunConversationTurnAsync(
    string activityId,
    string cliTool,
    string prompt,
    string workingDirectory,
    CliConversation conversation,
    CancellationToken ct = default,
    string? model = null,
    Shared.Hooks.CliExecutionRole? role = null,
    decimal? maxBudgetUsd = null)
    => RunOneShotAsync(
      activityId, cliTool, prompt, workingDirectory,
      CanResumeSession(cliTool) ? conversation : null,
      ct,
      model,
      role,
      maxBudgetUsd: maxBudgetUsd);

  /// <summary>
  /// Execucao one-shot, com ou sem conversa. Concentra a decisao de TRANSPORTE do prompt:
  /// argv enquanto couber, senao stdin, senao fatiado pela sessao. So estoura quando
  /// nenhum dos tres se aplica.
  /// </summary>
  private async Task<CliRunResult> RunOneShotAsync(
    string activityId,
    string cliTool,
    string prompt,
    string workingDirectory,
    CliConversation? conversation,
    CancellationToken ct,
    string? model = null,
    Shared.Hooks.CliExecutionRole? role = null,
    bool restrictedScriptSession = false,
    decimal? maxBudgetUsd = null)
  {
    if (cliTool.Equals("kiro", StringComparison.OrdinalIgnoreCase) && restrictedScriptSession)
      throw new DomainException("Sessao restrita de scripts de banco ainda nao homologada para Kiro. Nenhuma ferramenta de banco ou shell foi liberada; selecione uma CLI compativel.");

    if (cliTool.Equals("kiro", StringComparison.OrdinalIgnoreCase))
      return await RunViaStdinAsync(cliTool, prompt, workingDirectory, conversation, ct, role, maxBudgetUsd, model);

    if (prompt.Length > PromptArgvLimit)
    {
      if (SupportsStdinPrompt(cliTool))
        return await RunViaStdinAsync(
          cliTool, prompt, workingDirectory, conversation, ct, role, maxBudgetUsd);

      if (conversation is not null && CanResumeSession(cliTool))
        return await RunInChunksAsync(
          activityId, cliTool, prompt, workingDirectory, conversation, ct, model, role);

      throw new DomainException(
        $"O prompt tem {prompt.Length:N0} caracteres e a CLI '{cliTool}' so aceita ate " +
        $"{PromptArgvLimit:N0} na linha de comando. Ela nao tem leitura por stdin validada nem " +
        "continuidade de sessao, entao nao ha por onde entregar o restante. " +
        "Saidas: escolher outro provider para este workflow (claude e codex recebem por stdin; " +
        "copilot recebe em partes), reduzir o contexto do step, ou validar o transporte desta CLI " +
        "(RIC-173). O caminho do executavel nao tem relacao com esta falha.");
    }

    var startedAt = DateTime.UtcNow;
    var output = new StringBuilder();
    var tcs = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);

    var sessionId = Guid.NewGuid().ToString();
    var turnGuard = new CliTurnGuard(cliTool, _maxTurnsPerStep);
    var progress = Application.Services.ExecutionProgressScope.Current;
    var progressObserver = new CliProgressObserver(progress, cliTool);
    progress?.SetPhase("StartingCli");

    void OnLocalOutput(string sid, string chunk)
    {
      if (sid != sessionId) return;
      progressObserver.Observe(chunk);
      bool tripped;
      lock (output)
      {
        output.Append(chunk);
        tripped = turnGuard.Observe(chunk);
      }

      if (!tripped) return;

      _logger.LogWarning(
        "CLI {Tool} passou do teto de {Limit} voltas na sessao {Sid}; encerrando o processo (RIC-271).",
        cliTool, _maxTurnsPerStep, sessionId);
      _ = Task.Run(() => { try { Stop(sessionId); } catch { } });
    }
    void OnLocalExit(string sid, int code)
    {
      if (sid != sessionId) return;
      tcs.TrySetResult(code);
    }

    OnOutput += OnLocalOutput;
    OnExit += OnLocalExit;

    try
    {
      StartInternal(sessionId, activityId, cliTool, prompt, workingDirectory, cols: 4000, launch: LaunchMode.OneShot, conversation: conversation, model: model, role: role, restrictedScriptSession: restrictedScriptSession, maxBudgetUsd: maxBudgetUsd);
      progress?.CliStarted();

      using var reg = ct.Register(() =>
      {
        try { Stop(sessionId); } catch {}
        tcs.TrySetCanceled(ct);
      });

      var exitCode = await tcs.Task.ConfigureAwait(false);
      var duration = DateTime.UtcNow - startedAt;
      string text;
      lock (output) { text = output.ToString(); }

      var (result, usage) = ReadRunOutput(cliTool, text, conversation);

      return new CliRunResult(sessionId, exitCode, result, duration, usage, turnGuard.StoppedAtLimit);
    }
    finally
    {
      OnOutput -= OnLocalOutput;
      OnExit -= OnLocalExit;
    }
  }

  public string? GetActiveSessionForActivity(string activityId)
  {
    if (string.IsNullOrWhiteSpace(activityId)) return null;
    return _sessions.Values
      .Where(s => string.Equals(s.ActivityId, activityId, StringComparison.Ordinal) && !s.HasExited)
      .OrderByDescending(s => s.StartedAt)
      .FirstOrDefault()?.Id;
  }

  public async ValueTask DisposeAsync()
  {
    _stopAll.Cancel();
    foreach (var sid in _sessions.Keys.ToList())
      Stop(sid);
    await Task.CompletedTask;
  }

  /// <inheritdoc />
  public CliSessionInfo? GetSessionInfo(string sessionId)
    => _sessions.TryGetValue(sessionId, out var session)
      ? new CliSessionInfo(session.Id, session.ActivityId, session.CliTool, session.StartedAt)
      : null;

  /// <summary>
  /// Caminho de TRANSBORDO para CLI sem stdin (copilot): o prompt e entregue em PARTES
  /// numeradas pela MESMA sessao, e so a ultima pede a resposta. Cada parte cabe em argv,
  /// e a continuidade da sessao — a mesma que sustenta o turno incremental — garante que
  /// o modelo veja o conteudo inteiro.
  ///
  /// O resultado devolvido e o da ULTIMA parte: as anteriores respondem apenas OK.
  /// </summary>
  private async Task<CliRunResult> RunInChunksAsync(
    string activityId,
    string cliTool,
    string prompt,
    string workingDirectory,
    CliConversation conversation,
    CancellationToken ct,
    string? model = null,
    Shared.Hooks.CliExecutionRole? role = null)
  {
    var chunks = SplitPrompt(prompt, PromptChunkLimit);

    _logger.LogInformation(
      "CLI turno FATIADO: tool={Tool} sessao={Session} partes={Parts} promptLen={Len}",
      cliTool, conversation.Id, chunks.Count, prompt.Length);

    var current = conversation;
    CliRunResult? last = null;

    for (var i = 0; i < chunks.Count; i++)
    {
      var isLast = i == chunks.Count - 1;
      var header = isLast
        ? $"PARTE {i + 1} de {chunks.Count} (ULTIMA). Terminado este trecho, responda a " +
          "solicitacao completa seguindo exatamente o formato de saida definido nas partes anteriores."
        : $"PARTE {i + 1} de {chunks.Count}. Guarde este trecho e responda apenas OK: a " +
          "solicitacao so termina na ultima parte.";

      last = await RunOneShotAsync(
        activityId, cliTool, $"[{header}]{Environment.NewLine}{Environment.NewLine}{chunks[i]}",
        workingDirectory, current, ct, model, role);

      current = current with { IsNew = false };
    }

    return last!;
  }

  /// <summary>
  /// Corta o prompt em pedacos de ate <paramref name="limit"/> caracteres respeitando a
  /// quebra de linha — partir uma linha de SDD ou uma fala da PO ao meio entregaria texto
  /// truncado ao modelo. Linha isolada maior que o teto e o unico caso cortado no bruto.
  /// </summary>
  internal static IReadOnlyList<string> SplitPrompt(string prompt, int limit)
  {
    ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);

    var chunks = new List<string>();
    var current = new StringBuilder();

    void Flush()
    {
      if (current.Length == 0) return;
      chunks.Add(current.ToString().TrimEnd('\r', '\n'));
      current.Clear();
    }

    foreach (var line in prompt.Split('\n'))
    {
      var piece = line;

      while (piece.Length >= limit)
      {
        Flush();
        chunks.Add(piece[..limit]);
        piece = piece[limit..];
      }

      if (current.Length + piece.Length + 1 > limit) Flush();
      current.Append(piece).Append('\n');
    }

    Flush();
    return chunks.Count > 0 ? chunks : new List<string> { prompt };
  }

  /// <summary>
  /// Caminho de TRANSBORDO: prompt grande demais para argv vai por stdin, num processo
  /// comum em vez do PTY. So e usado acima de <see cref="PromptArgvLimit"/>, entao tudo
  /// que ja funcionava continua no PTY e seguindo pelo stream ao vivo — a troca vale
  /// exatamente onde antes estourava Win32 206 (RIC-120).
  ///
  /// Nao ha perda de interatividade: este caminho serve chamadas one-shot
  /// (<c>--print</c>), que nao leem do teclado.
  /// </summary>
  private async Task<CliRunResult> RunViaStdinAsync(
    string cliTool, string prompt, string workingDirectory, CliConversation? conversation, CancellationToken ct,
    Shared.Hooks.CliExecutionRole? role = null,
    decimal? maxBudgetUsd = null,
    string? model = null)
  {
    var startedAt = DateTime.UtcNow;
    var sessionId = Guid.NewGuid().ToString();

    var progress = Application.Services.ExecutionProgressScope.Current;
    var progressObserver = new CliProgressObserver(progress, cliTool);
    progress?.SetPhase("StartingCli");

    if (!Directory.Exists(workingDirectory))
    {
      if (cliTool.Equals("kiro", StringComparison.OrdinalIgnoreCase))
        throw new InvalidOperationException("Checkout Kiro ausente neste executor. Configure o repositorio no host selecionado; nao usar o diretorio de outro host ou o diretorio corrente como substituto.");
      workingDirectory = Environment.CurrentDirectory;
    }

    var (app, args) = await ResolveStdinSpawnTargetAsync(cliTool, workingDirectory, conversation, maxBudgetUsd, ct);
    string? kiroContextHash = null;
    CliDurableSession? durableState = null;
    if (cliTool.Equals("kiro", StringComparison.OrdinalIgnoreCase))
    {
      var instructions = CliProviderLaunchScope.Current?.Resources?.Instructions ?? string.Empty;
      progress?.SetCliTelemetry(new("kiro", "V3", model, CliExecutionTargetScope.Current?.Channel ?? "Local", Environment.MachineName));
      var prepared = CliProviderLaunchScope.Current?.PreparedContext;
      kiroContextHash = prepared?.Fingerprint
        ?? Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(instructions)));
      if (_kiroJournal is not null && CliProviderLaunchScope.Current is { } launch)
      {
        durableState = await _kiroJournal.OpenAsync(launch.SessionTag, workingDirectory, ct);
        durableState = await _kiroJournal.BeginAsync(durableState, prompt, model, kiroContextHash, ct, progress?.Snapshot.RunId ?? sessionId);
        if (durableState is { Status: "Completed", Result: { } cached })
        {
          progress?.SetCliTelemetry(new("kiro", "V3", model, durableState.Channel, durableState.Executor, cached.ProviderSessionId, cached.ProviderCredits));
          return cached;
        }
        if (durableState.ExternalSessionId is { } persistedId && conversation is not null)
        {
          _kiroSessions[conversation.Id] = persistedId;
          if (durableState.ContextFingerprint is { } savedHash) _kiroContextHashes[conversation.Id] = savedHash;
        }
      }
      args = args.Concat(ModelArgs(cliTool, model)).ToArray();
      if (conversation is { IsNew: false })
      {
        if (!_kiroSessions.TryGetValue(conversation.Id, out var externalId))
          throw new InvalidOperationException("Sessao Kiro nao encontrada neste Worker. Retomada requer decisao humana; desenvolvimento nao foi repetido.");
        args = args.Concat(new[] { "--resume-id", externalId }).ToArray();
        if (!_kiroContextHashes.TryGetValue(conversation.Id, out var previous) || previous != kiroContextHash)
          prompt = $"=== ATUALIZACAO DO CONTEXTO DO PORTAL ===\nEstas instrucoes e recursos substituem os anteriores desta etapa. Preserve a atividade e a sessao; nao repita trabalho concluido.\n{instructions}\n\n{prepared?.ResourceManifest}\n=== CONTINUACAO DA ETAPA ===\n{prompt}";
      }
      _logger.LogInformation("Kiro contexto da etapa: hash={Hash} skills={Skills} ferramentasMcp={ToolCount}",
        kiroContextHash, string.Join(",", CliProviderLaunchScope.Current?.Resources?.Skills.Select(skill => skill.Name) ?? []),
        CliProviderLaunchScope.Current?.Resources?.AllowedTools?.Count);
    }

    var psi = new ProcessStartInfo
    {
      FileName = app,
      WorkingDirectory = workingDirectory,
      RedirectStandardInput = true,
      RedirectStandardOutput = true,
      RedirectStandardError = true,
      UseShellExecute = false,
      CreateNoWindow = true,
      StandardInputEncoding = new UTF8Encoding(false),
      StandardOutputEncoding = new UTF8Encoding(false),
      StandardErrorEncoding = new UTF8Encoding(false),
    };

    foreach (var arg in args) psi.ArgumentList.Add(arg);
    foreach (var pair in BuildEnvironment(cliTool, role))
    {
      if (pair.Value.Length == 0)
        psi.Environment.Remove(pair.Key);
      else
        psi.Environment[pair.Key] = pair.Value;
    }

    _logger.LogInformation(
      "CLI one-shot via stdin: tool={Tool} app={App} args=[{Args}] promptLen={Len} cwd={Cwd}",
      cliTool, app, string.Join(" ", args), prompt.Length, workingDirectory);

    using var process = new Process { StartInfo = psi };
    var turnGuard = new CliTurnGuard(cliTool, _maxTurnsPerStep);

    void OnLocalOutput(string sid, string chunk)
    {
      if (sid != sessionId) return;
      bool tripped;
      lock (turnGuard) { tripped = turnGuard.Observe(chunk); }
      if (!tripped) return;

      _logger.LogWarning(
        "CLI {Tool} passou do teto de {Limit} voltas na sessao {Sid}; encerrando o processo (RIC-271).",
        cliTool, _maxTurnsPerStep, sessionId);
      try { process.Kill(entireProcessTree: true); } catch { }
    }

    OnOutput += OnLocalOutput;
    try
    {
      process.Start();
      progress?.CliStarted();

      var stdout = durableState is null
        ? PumpAsync(process.StandardOutput, sessionId, ct, progressObserver.Observe)
        : PumpDurableKiroAsync();
      var stderr = PumpAsync(process.StandardError, sessionId, ct, _ => progress?.ObserveOutput());

      await process.StandardInput.WriteAsync(prompt.AsMemory(), ct);
      process.StandardInput.Close();

      await process.WaitForExitAsync(ct);

      var text = await stdout;
      var errorText = await stderr;
      if (!string.IsNullOrWhiteSpace(errorText)) text += errorText;

      var (result, usage) = ReadRunOutput(cliTool, text, conversation);
      var exitCode = process.ExitCode;
      var isKiro = cliTool.Equals("kiro", StringComparison.OrdinalIgnoreCase);
      var kiro = isKiro ? KiroRunOutput.Read(text) : null;
      if (isKiro)
      {
        progress?.SetCliTelemetry(new("kiro", "V3", model, CliExecutionTargetScope.Current?.Channel ?? "Local", Environment.MachineName,
          kiro?.SessionId, kiro?.Credits));
        if (kiro?.SessionId is { } externalId && conversation is not null)
          _kiroSessions[conversation.Id] = externalId;
        if (kiro?.Succeeded == true && exitCode == 0 && conversation is not null && kiroContextHash is not null)
          _kiroContextHashes[conversation.Id] = kiroContextHash;
        if (kiro?.Succeeded != true && exitCode == 0) exitCode = 1;
        if (kiro is null) result = "Kiro nao retornou o contrato JSONL esperado.";
      }
      OnExit?.Invoke(sessionId, exitCode);
      var completed = new CliRunResult(sessionId, exitCode, result, DateTime.UtcNow - startedAt,
        usage, turnGuard.StoppedAtLimit, kiro?.SessionId, kiro?.Credits);
      if (durableState is not null)
        durableState = await _kiroJournal!.SaveAsync(durableState with {
          Status = exitCode == 0 ? "Completed" : "Failed", Result = completed,
          ExternalSessionId = kiro?.SessionId ?? durableState.ExternalSessionId,
          ContextFingerprint = exitCode == 0 ? kiroContextHash : durableState.ContextFingerprint
        }, ct);
      return completed;
    }
    finally
    {
      try { if (!process.HasExited) process.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
      OnOutput -= OnLocalOutput;
      if (durableState is { Status: "Starting" or "Running" })
      {
        using var saveTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(3));
        try { await _kiroJournal!.SaveAsync(durableState with { Status = "Uncertain" }, saveTimeout.Token); }
        catch (Exception ex) { _logger.LogWarning(ex, "Estado Kiro requer reconciliacao; nenhum reinicio automatico autorizado."); }
      }
    }

    async Task<string> PumpDurableKiroAsync()
    {
      var full = new StringBuilder();
      while (await process.StandardOutput.ReadLineAsync(ct) is { } line)
      {
        var chunk = line + "\n";
        full.Append(chunk);
        OnOutput?.Invoke(sessionId, chunk);
        progressObserver.Observe(chunk);
        var observed = KiroRunOutput.Read(line);
        if (observed?.SessionId is { } nativeId && durableState!.ExternalSessionId != nativeId)
        {
          durableState = await _kiroJournal!.SaveAsync(durableState with { ExternalSessionId = nativeId, Status = "Running" }, ct);
          progress?.SetCliTelemetry(new("kiro", "V3", model, durableState.Channel, durableState.Executor, nativeId));
        }
      }
      return full.ToString();
    }
  }

  /// <summary>
  /// Texto e consumo da invocacao one-shot. Ferramenta sem saida estruturada devolve o texto cru e
  /// consumo nulo. Consumo que a CLI reporta como total da sessao (copilot) vira o desta invocacao
  /// pelo <see cref="CliSessionUsageLedger"/>.
  /// </summary>
  private (string Text, CliUsage? Usage) ReadRunOutput(string cliTool, string text, CliConversation? conversation)
  {
    if (!CliJsonRunOutput.EmitsJson(cliTool))
      return (text, null);

    var parsed = CliJsonRunOutput.ParseRun(text);
    return (parsed.Text, _usageLedger.Measure(conversation, parsed.Usage, parsed.UsageIsSessionTotal));
  }

  /// <summary>
  /// Publica a saida do processo one-shot enquanto ela chega, em vez de so no fim
  /// (RIC-227, Frente 2). A mecanica vive em <see cref="CliOutputPump"/>, que e exercitavel
  /// sem spawn de processo.
  /// </summary>
  private Task<string> PumpAsync(StreamReader reader, string sessionId, CancellationToken ct, Action<string>? observe = null)
    => CliOutputPump.PumpAsync(
      reader,
      chunk => { observe?.Invoke(chunk); OnOutput?.Invoke(sessionId, chunk); },
      ex => _logger.LogWarning(ex, "OnOutput handler threw for {Sid}", sessionId),
      ct);

  /// <summary>
  /// Alvo de spawn do caminho stdin: mesmas flags do modo direto, porem SEM o prompt em
  /// argv (a CLI le da entrada padrao). Shim npm continua resolvido para (node, loader).
  ///
  /// O executavel passa pela MESMA resolucao do PTY, o <see cref="ICliExecutableResolver"/>.
  /// Nao ha fallback para o nome curto: deixar o SO re-resolver o nome era o que permitia um
  /// homonimo de outro produto ser lancado no lugar da CLI cadastrada.
  /// </summary>
  /// <summary>
  /// Soma aos argumentos a entrega do gateway MCP e o desligamento dos demais servidores. A
  /// sessao Base de dados ja traz a propria config; nela nada e repetido.
  /// </summary>
  /// <param name="cliTool">Ferramenta de linha de comando alvo.</param>
  /// <param name="extraArgs">Argumentos ja montados.</param>
  private IReadOnlyList<string> WithMcpGateway(string cliTool, IReadOnlyList<string> extraArgs, string workingDirectory)
  {
    extraArgs = WithConsultationInstructions(cliTool, extraArgs);
    return cliTool.Equals("kiro", StringComparison.OrdinalIgnoreCase)
      ? [.. extraArgs, .. KiroLaunchProfile.Prepare(_mcpGatewayLaunch?.GatewayConfigPath(), _approvalLaunch.KiroHooks(workingDirectory), workingDirectory)]
      : _mcpGatewayLaunch is null || extraArgs.Contains("--mcp-config")
      ? extraArgs
      : [.. extraArgs, .. _mcpGatewayLaunch.ArgsFor(cliTool)];
  }

  /// <summary>Entrega o contexto interno no nivel developer do Codex sem alterar o bootstrap em disco.</summary>
  internal static IReadOnlyList<string> WithConsultationInstructions(string cliTool, IReadOnlyList<string> extraArgs)
  {
    var scope = CliProviderLaunchScope.Current;
    if (!cliTool.Equals("codex", StringComparison.OrdinalIgnoreCase)
      || scope?.SessionTag != "knowledge-qa" || scope.Tool != cliTool
      || string.IsNullOrWhiteSpace(scope.Resources?.Instructions))
      return extraArgs;
    return [.. extraArgs, "-c", "developer_instructions=" + System.Text.Json.JsonSerializer.Serialize(scope.Resources.Instructions)];
  }

  private async Task<(string app, string[] args)> ResolveStdinSpawnTargetAsync(
    string cliTool, string workingDirectory, CliConversation? conversation, decimal? maxBudgetUsd, CancellationToken ct)
  {
    var fullPath = (await _executables.ResolveAsync(cliTool, ct))?.FullPath
      ?? throw new InvalidOperationException(
        $"CLI '{cliTool}' nao encontrada. Informe o caminho de " +
        $"{CliToolCatalog.DescribeAllowedBinaries(cliTool)} em Configuracao pessoal > Ambiente. " +
        "Nenhuma execucao foi iniciada.");

    var args = BuildStdinArgs(
      cliTool,
      conversation,
      WithMcpGateway(cliTool, _approvalLaunch.ExtraArgsFor(cliTool, workingDirectory), workingDirectory),
      jsonOutput: CliJsonRunOutput.EmitsJson(cliTool),
      maxBudgetUsd: maxBudgetUsd);

    if (TryResolveNodeShim(fullPath, out var nodeExe, out var loaderJs, ComposeNodeSearchPath()))
      return (nodeExe, new[] { loaderJs }.Concat(args).ToArray());

    return (fullPath, args);
  }

  /// <summary>
  /// Argv do caminho stdin, por ferramenta. Carrega os args de AUTO-APROVACAO igual ao
  /// <see cref="BuildDirectArgs"/> — sem eles o processo headless fica esperando uma
  /// confirmacao que ninguem vai dar, e o transbordo troca um erro claro por um travamento.
  ///
  /// Havendo conversa, o flag de sessao entra aqui tambem: no claude um prompt gigante
  /// segue por stdin SEM perder a continuidade.
  ///
  /// <para>O teto de gasto da invocacao tambem (RIC-271). Ate entao este caminho nao o levava, e
  /// ele e justamente o dos prompts grandes demais para a linha de comando — os de maior
  /// janela, que sao os que mais custam por volta.</para>
  /// </summary>
  internal static string[] BuildStdinArgs(
    string cliTool, CliConversation? conversation, IReadOnlyList<string> extraArgs,
    bool jsonOutput = false, decimal? maxBudgetUsd = null)
  {
    var approval = CliAutoApprovalArgs.For(cliTool).Where(a => !extraArgs.Contains(a)).ToArray();
    var format = jsonOutput ? CliJsonRunOutput.FormatArgs(cliTool) : Array.Empty<string>();

    return cliTool.ToLowerInvariant() switch
    {
      "claude" => new[] { "--print" }
        .Concat(format)
        .Concat(BudgetArgs(maxBudgetUsd, extraArgs))
        .Concat(extraArgs)
        .Concat(approval)
        .Concat(conversation is null
          ? Array.Empty<string>()
          : new[] { conversation.IsNew ? "--session-id" : "--resume", conversation.Id.ToString("D") })
        .ToArray(),

      "kiro" => new[] { "chat", "--v3", "--no-interactive", "--trust-workspace" }.Concat(format).Concat(extraArgs).Concat(approval).ToArray(),

      "codex" => new[] { "exec" }.Concat(format).Concat(extraArgs).Concat(approval).Concat(new[] { "-" }).ToArray(),

      "copilot" => format
        .Concat(extraArgs)
        .Concat(approval)
        .Concat(conversation is null
          ? Array.Empty<string>()
          : new[] { conversation.IsNew ? "--session-id" : "--resume", conversation.Id.ToString("D") })
        .ToArray(),

      _ => throw new ArgumentException(
        $"CLI '{cliTool}' nao tem leitura de prompt por stdin validada.", nameof(cliTool)),
    };
  }

  private sealed class CliSession
  {
    public CliSession(string id, string activityId, string cliTool, IPtyConnection pty)
    {
      Id = id;
      ActivityId = activityId;
      CliTool = cliTool;
      Pty = pty;
      StartedAt = DateTime.UtcNow;
    }
    public string Id { get; }
    public string ActivityId { get; }
    public string CliTool { get; }
    public IPtyConnection Pty { get; }
    public DateTime StartedAt { get; }
    public bool HasExited { get; private set; }
    public int? ExitCode { get; private set; }
    public void MarkExited(int code) { HasExited = true; ExitCode = code; }
  }
}
