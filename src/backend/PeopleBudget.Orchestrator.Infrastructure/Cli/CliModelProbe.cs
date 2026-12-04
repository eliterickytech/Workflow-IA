using System.Diagnostics;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Application.Interfaces.Preflight;
using PeopleBudget.Orchestrator.Application.Models.Preflight;
namespace PeopleBudget.Orchestrator.Infrastructure.Cli;

/// <summary>
/// Sonda se uma CLI aceita um nome de modelo, rodando a propria ferramenta em modo
/// headless com <c>--model</c> e lendo o que ela responde.
///
/// <para><b>Por que executar a CLI.</b> Nenhuma das quatro ferramentas expoe listagem de
/// modelos (verificado no <c>--help</c> do <c>copilot</c> em 23/08/2026: ha
/// <c>--model</c>, nao ha subcomando de listagem), e o catalogo do banco nao serve de
/// prova — <c>gpt-5-mini</c> estava cadastrado, habilitado e marcado como padrao enquanto
/// a CLI o recusava. So a ferramenta sabe.</para>
///
/// <para><b>Por que so vale para quem recebe a flag.</b> O argumento de modelo e montado
/// por <see cref="CliSessionManager.ModelArgs"/>, e hoje so o <c>copilot</c> o recebe: nas
/// demais o nome do catalogo nunca chega na ferramenta e, portanto, nao pode reprovar
/// execucao nenhuma. Para elas a resposta e <b>nao verificavel</b>, nao "invalido".
/// Amanha, se outra CLI passar a receber a flag, ela entra aqui sozinha — a lista de quem
/// recebe <c>--model</c> continua vivendo num lugar so.</para>
///
/// <para><b>Custo.</b> Modelo recusado nao custa nada: a ferramenta reclama antes de falar
/// com o servidor (medido: exit 1 em ~13-18s, zero credito). Modelo aceito consome um turno
/// minimo (medido: 0,32 credito no <c>copilot</c>). E o preco de nao descobrir o defeito
/// depois do claim, com a execucao inteira ja paga.</para>
/// </summary>
public sealed class CliModelProbe : ICliModelProbe
{
  /// <summary>
  /// Prompt da sondagem: o menor que produz resposta. Nao interessa o conteudo, so se a
  /// ferramenta chegou a aceitar o modelo.
  /// </summary>
  private const string ProbePrompt = "ok";

  /// <summary>
  /// Teto de espera. Nao cabe nos 8s do <see cref="CliReadinessProbe"/>: medido nesta
  /// maquina em 23/08/2026, a recusa de modelo do <c>copilot</c> leva 13-18s e a do
  /// <c>claude</c> ~19s, porque a ferramenta sobe o runtime e consulta o catalogo do
  /// servidor antes de reclamar. Com 8s TODA sondagem viraria timeout, ou seja
  /// "nao verificavel", e a barreira nunca pegaria o defeito. Fica mais folgado que a
  /// medicao e mais curto que o smoke funcional (90s), e nada disso atrasa o worker: o
  /// aquecimento nao e aguardado.
  /// </summary>
  private static readonly TimeSpan ProbeTimeout = TimeSpan.FromSeconds(45);

  /// <summary>
  /// Marcas de recusa DE MODELO nas respostas das CLIs. Exigidas em conjunto com o nome do
  /// modelo no texto para que erro de outra natureza (login vencido, rede, permissao) nao
  /// seja lido como modelo invalido.
  /// </summary>
  private static readonly string[] RejectionMarkers =
  [
    "is not available",
    "is not a model",
    "may not exist",
    "unknown model",
    "invalid model",
    "not supported",
    "does not exist",
  ];

  private readonly ICliExecutableResolver _executables;
  private readonly IUserToolPaths _userToolPaths;
  private readonly ILogger<CliModelProbe> _logger;

  public CliModelProbe(
    ICliExecutableResolver executables,
    IUserToolPaths userToolPaths,
    ILogger<CliModelProbe> logger)
  {
    _executables = executables;
    _userToolPaths = userToolPaths;
    _logger = logger;
  }

  /// <inheritdoc />
  public async Task<CliModelValidation> ProbeAsync(
    string cliTool, string model, CancellationToken ct = default)
  {
    var tool = (cliTool ?? string.Empty).Trim().ToLowerInvariant();
    var wanted = (model ?? string.Empty).Trim();

    if (tool.Length == 0 || wanted.Length == 0)
      return CliModelValidation.Unknown("CLI ou modelo nao informado.");

    var modelArgs = CliSessionManager.ModelArgs(tool, wanted);
    if (modelArgs.Length == 0)
      return CliModelValidation.Unknown(
        $"O orquestrador nao repassa '--model' para a CLI '{tool}': o nome do catalogo nunca "
        + "chega na ferramenta, entao nao ha o que validar.");

    var executable = await _executables.ResolveAsync(tool, ct);
    if (executable is null)
      return CliModelValidation.Unknown(
        $"CLI '{tool}' nao resolvida nesta maquina; sem binario nao da pra perguntar.");

    var smoke = CliSessionManager.BuildSmokeArgs(tool, ProbePrompt);
    var args = tool == "kiro"
      ? smoke[..^1].Concat(modelArgs).Concat(smoke[^1..]).ToArray()
      : modelArgs.Concat(smoke).ToArray();

    try
    {
      return await RunAsync(executable, args, wanted, ct);
    }
    catch (Exception ex)
    {
      _logger.LogWarning(
        ex, "Falha ao sondar o modelo '{Model}' na CLI '{Tool}'.", wanted, tool);
      return CliModelValidation.Unknown(
        $"Falha ao sondar o modelo '{wanted}' na CLI '{tool}': {ex.Message}");
    }
  }

  /// <summary>
  /// Roda a ferramenta e traduz a saida. Exit 0 e aceite; exit diferente de zero so vira
  /// recusa quando o texto acusa o modelo — qualquer outra falha e <b>nao verificavel</b>,
  /// senao uma CLI deslogada faria todo modelo parecer invalido.
  /// </summary>
  private async Task<CliModelValidation> RunAsync(
    CliExecutable executable, string[] args, string model, CancellationToken ct)
  {
    var psi = new ProcessStartInfo(executable.FullPath)
    {
      RedirectStandardInput = true,
      RedirectStandardOutput = true,
      RedirectStandardError = true,
      UseShellExecute = false,
      CreateNoWindow = true,
    };
    foreach (var argument in args) psi.ArgumentList.Add(argument);
    psi.Environment["Path"] = _userToolPaths.ComposePath(Environment.GetEnvironmentVariable("PATH"));

    using var process = Process.Start(psi);
    if (process is null)
      return CliModelValidation.Unknown(
        $"Nao foi possivel iniciar '{executable.Tool}' para sondar o modelo '{model}'.");

    process.StandardInput.Close();

    var stdOutTask = process.StandardOutput.ReadToEndAsync(ct);
    var stdErrTask = process.StandardError.ReadToEndAsync(ct);

    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
    timeout.CancelAfter(ProbeTimeout);

    try
    {
      await process.WaitForExitAsync(timeout.Token);
    }
    catch (OperationCanceledException)
    {
      TryKill(process);
      return CliModelValidation.Unknown(
        $"Timeout ao sondar o modelo '{model}' em '{executable.Tool}'.");
    }

    var output = string.Concat(await stdOutTask, Environment.NewLine, await stdErrTask);

    if (process.ExitCode == 0)
      return CliModelValidation.Valid($"'{executable.Tool} --model {model}' respondeu.");

    return IsModelRejection(output, model)
      ? CliModelValidation.Rejected(Summarize(output))
      : CliModelValidation.Unknown(
          $"'{executable.Tool} --model {model}' saiu com exit {process.ExitCode} por motivo "
          + $"nao relacionado ao modelo: {Summarize(output)}");
  }

  /// <summary>
  /// True quando a saida acusa ESTE modelo. As duas condicoes sao necessarias: sem o nome
  /// do modelo, um "not supported" vindo de uma ferramenta ou de um MCP seria lido como
  /// recusa de modelo.
  /// </summary>
  internal static bool IsModelRejection(string? output, string model)
  {
    if (string.IsNullOrWhiteSpace(output) || string.IsNullOrWhiteSpace(model)) return false;

    return output.Contains(model.Trim(), StringComparison.OrdinalIgnoreCase)
      && RejectionMarkers.Any(marker => output.Contains(marker, StringComparison.OrdinalIgnoreCase));
  }

  /// <summary>Primeira linha util da saida — e a que a CLI usa para dizer o que houve, e a
  /// unica que cabe numa mensagem de erro para o operador.</summary>
  internal static string Summarize(string? output)
  {
    var line = (output ?? string.Empty)
      .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
      .FirstOrDefault(candidate => candidate.Length > 0);

    if (string.IsNullOrWhiteSpace(line)) return "a CLI nao explicou o motivo.";
    return line.Length <= 300 ? line : string.Concat(line.AsSpan(0, 300), "...");
  }

  private static void TryKill(Process process)
  {
    try { process.Kill(entireProcessTree: true); }
    catch (Exception) { }
  }
}
