using PeopleBudget.Orchestrator.Domain.Catalogs;
using System.Diagnostics;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
namespace PeopleBudget.Orchestrator.Infrastructure.Cli;

/// <summary>
/// Probe de prontidao das CLIs no host. Estrategia POR CLI (nao ha comando
/// unico) — ver memoria de projeto "cli-providers-auth-flow":
/// <list type="bullet">
///   <item>claude  -> <c>claude auth status</c> (tem subcomando)</item>
///   <item>codex   -> <c>codex login status</c> (tem subcomando)</item>
///   <item>copilot -> SEM subcomando: env COPILOT_GITHUB_TOKEN &gt; GH_TOKEN &gt; GITHUB_TOKEN</item>
///   <item>gemini  -> SEM subcomando: ~/.gemini/oauth_creds.json ou GEMINI_API_KEY</item>
/// </list>
/// "Instalado" e checado pelo <see cref="ICliExecutableResolver"/> (sem executar nada),
/// evitando falso-negativo de flag nao suportada. O subcomando de status roda pelo CAMINHO
/// ABSOLUTO devolvido pelo resolver — nunca pelo nome curto, que deixaria o SO re-resolver
/// e possivelmente escolher outro binario.
/// </summary>
public sealed class CliReadinessProbe : ICliReadinessProbe
{
  private static readonly TimeSpan ProbeTimeout = TimeSpan.FromSeconds(8);

  private readonly ICliExecutableResolver _executables;
  private readonly ILogger<CliReadinessProbe> _logger;

  public CliReadinessProbe(ICliExecutableResolver executables, ILogger<CliReadinessProbe> logger)
  {
    _executables = executables;
    _logger = logger;
  }

  /// <inheritdoc />
  public async Task<CliReadiness> ProbeAsync(string cliTool, CancellationToken ct = default)
  {
    var tool = (cliTool ?? string.Empty).Trim().ToLowerInvariant();
    if (tool.Length == 0)
      return new CliReadiness(false, false, "CLI nao informada.");

    CliExecutable? executable;
    try { executable = await _executables.ResolveAsync(tool, ct); }
    catch (InvalidOperationException ex) { return new CliReadiness(false, false, ex.Message); }
    if (executable is null)
      return new CliReadiness(false, false, NotFoundDetail(tool));

    var readiness = tool switch
    {
      "claude" => await ProbeByCommandAsync(executable, ["auth", "status"], ct),
      "codex" => await ProbeByCommandAsync(executable, ["login", "status"], ct),
      "kiro" => await ProbeByCommandAsync(executable, ["whoami"], ct),
      "copilot" => ProbeCopilotByEnv(),
      "gemini" => ProbeGeminiByCredentialsOrEnv(),
      _ => new CliReadiness(true, null, $"Sem estrategia de verificacao de auth para '{tool}'."),
    };

    return readiness with { ResolvedPath = executable.FullPath };
  }

  /// <summary>Mensagem acionavel de CLI ausente: para as CLIs de LLM diz QUAL binario e
  /// esperado, ja que a lista e fechada.</summary>
  private static string NotFoundDetail(string tool)
  {
    var allowed = CliToolCatalog.DescribeAllowedBinaries(tool);
    return allowed.Length == 0
      ? $"CLI '{tool}' nao encontrada no PATH desta maquina."
      : $"CLI '{tool}' nao encontrada: informe o caminho de {allowed} em "
        + "Configuracao pessoal > Ambiente, ou instale a CLI nesta maquina.";
  }

  /// <summary>CLIs que expoem status: exit code 0 significa autenticado.</summary>
  private async Task<CliReadiness> ProbeByCommandAsync(
    CliExecutable executable, string[] args, CancellationToken ct)
  {
    try
    {
      var psi = new ProcessStartInfo(executable.FullPath)
      {
        RedirectStandardOutput = true,
        RedirectStandardError = true,
        UseShellExecute = false,
        CreateNoWindow = true,
      };
      foreach (var a in args) psi.ArgumentList.Add(a);

      using var process = Process.Start(psi);
      if (process is null)
        return new CliReadiness(true, null, $"Nao foi possivel executar '{executable.Tool} {string.Join(' ', args)}'.");

      using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
      timeout.CancelAfter(ProbeTimeout);

      try
      {
        await process.WaitForExitAsync(timeout.Token);
      }
      catch (OperationCanceledException)
      {
        TryKill(process);
        return new CliReadiness(true, null, $"Timeout ao consultar status de '{executable.Tool}'.");
      }

      var authenticated = process.ExitCode == 0;
      return new CliReadiness(
        true,
        authenticated,
        authenticated ? (executable.Tool == "kiro" ? "Sessao local Kiro autenticada; ela tem precedencia sobre a chave de automacao cadastrada." : null)
          : $"'{executable.Tool} {string.Join(' ', args)}' retornou exit {process.ExitCode}.");
    }
    catch (Exception ex)
    {
      _logger.LogWarning(ex, "Falha no probe de auth da CLI '{Tool}'.", executable.Tool);
      return new CliReadiness(true, null, $"Falha ao consultar status de '{executable.Tool}': {ex.Message}");
    }
  }

  /// <summary>Copilot nao tem status no CLI e o <c>copilot login</c> guarda o
  /// token no <b>credential store do Windows</b> — fora do nosso alcance. Env
  /// presente =&gt; pronto; env ausente =&gt; <b>nao verificavel</b> (null), NUNCA
  /// false: o usuario pode estar logado pelo credential store.</summary>
  private static CliReadiness ProbeCopilotByEnv()
  {
    string[] vars = ["COPILOT_GITHUB_TOKEN", "GH_TOKEN", "GITHUB_TOKEN"];
    var found = vars.FirstOrDefault(v => !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(v)));

    if (found is null)
      return new CliReadiness(
        true, null,
        "Copilot nao expoe status no CLI e nao ha token em env "
        + "(COPILOT_GITHUB_TOKEN/GH_TOKEN/GITHUB_TOKEN). Pode estar logado pelo credential "
        + "store ('copilot login') — nao verificavel daqui.");

    return new CliReadiness(true, true, $"Token presente em {found}.");
  }

  /// <summary>Gemini nao tem status no CLI: credencial OAuth em
  /// ~/.gemini/oauth_creds.json, ou modo API key via GEMINI_API_KEY.</summary>
  private static CliReadiness ProbeGeminiByCredentialsOrEnv()
  {
    if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("GEMINI_API_KEY")))
      return new CliReadiness(true, true, "GEMINI_API_KEY presente.");

    var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    var creds = Path.Combine(home, ".gemini", "oauth_creds.json");

    return File.Exists(creds)
      ? new CliReadiness(true, true, "Credencial OAuth encontrada (~/.gemini/oauth_creds.json).")
      : new CliReadiness(
          true, false,
          "Gemini sem credencial: rode 'gemini' e escolha o metodo de auth (ou defina GEMINI_API_KEY).");
  }

  private static void TryKill(Process process)
  {
    try { process.Kill(entireProcessTree: true); }
    catch (Exception) { }
  }
}
