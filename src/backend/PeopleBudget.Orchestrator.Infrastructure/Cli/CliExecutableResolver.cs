using PeopleBudget.Orchestrator.Domain.Catalogs;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Application.Interfaces.Preflight;
using PeopleBudget.Orchestrator.Application.Models.Preflight;
using PeopleBudget.Orchestrator.Application.Configuration;

namespace PeopleBudget.Orchestrator.Infrastructure.Cli;

/// <inheritdoc />
public sealed class CliExecutableResolver : ICliExecutableResolver
{
  private readonly CliLauncherOptions _options;
  private readonly IServiceScopeFactory _scopes;
  private readonly ICliSessionUserResolver _sessionUser;
  private readonly IUserToolPaths _userToolPaths;

  public CliExecutableResolver(
    IOptions<CliLauncherOptions> options,
    IServiceScopeFactory scopes,
    ICliSessionUserResolver sessionUser,
    IUserToolPaths userToolPaths)
  {
    _options = options.Value;
    _scopes = scopes;
    _sessionUser = sessionUser;
    _userToolPaths = userToolPaths;
  }

  /// <inheritdoc />
  public CliExecutable? Resolve(string cliTool) => ResolveAsync(cliTool).GetAwaiter().GetResult();

  /// <inheritdoc />
  public CliExecutable? Resolve(string cliTool, Guid? userId)
    => ResolveAsync(cliTool, userId).GetAwaiter().GetResult();

  public Task<CliExecutable?> ResolveAsync(string cliTool, CancellationToken ct = default)
    => ResolveAsync(cliTool, _sessionUser.Resolve(), ct);

  public async Task<CliExecutable?> ResolveAsync(string cliTool, Guid? userId, CancellationToken ct = default)
  {
    if (string.IsNullOrWhiteSpace(cliTool)) return null;
    var tool = cliTool.Trim();

    if (userId is Guid owner)
    {
      await using var scope = _scopes.CreateAsyncScope();
      var paths = await scope.ServiceProvider.GetRequiredService<IUserCliPathService>()
        .GetAsync(owner, ct, _sessionUser.ResolveProjectId()).ConfigureAwait(false);
      var path = paths.FirstOrDefault(item => item.Tool.Equals(tool, StringComparison.OrdinalIgnoreCase))?.Path;
      if (!Accept(tool, path))
        throw new InvalidOperationException($"CLI '{tool}' indisponivel no host '{Environment.MachineName}' para o usuario '{owner}'. Caminho atual na base: '{path ?? "(nao cadastrado)"}'. Nenhum fallback de maquina foi utilizado.");
      return new CliExecutable(tool, path!.Trim(), ECliExecutableSource.User);
    }

    if (ResolveFromOptions(tool) is { } configured)
      return new CliExecutable(tool, configured, ECliExecutableSource.Configured);

    return ResolveFromPath(tool) is { } found
      ? new CliExecutable(tool, found, ECliExecutableSource.Path)
      : null;
  }

  /// <summary>Override de maquina em <c>Cli:Executables</c>. Passa pelo mesmo filtro de
  /// binarios: o override existe para apontar ONDE a CLI esta, nao para trocar QUAL binario
  /// e usado.</summary>
  private string? ResolveFromOptions(string tool)
    => _options.Executables.TryGetValue(tool, out var configured) && Accept(tool, configured)
      ? configured.Trim()
      : null;

  /// <summary>
  /// Varredura do PATH aumentado (inclui os diretorios de ferramentas per-user do
  /// <see cref="IUserToolPaths"/>, para enxergar um node/npm recem-instalado sem reiniciar).
  ///
  /// <para>O laco externo e o do NOME DO BINARIO e o interno o do diretorio: quem desempata e
  /// a preferencia de binario do <see cref="CliToolCatalog"/>, nunca a ordem do PATH. Era o
  /// inverso disso que fazia o <c>copilot.bat</c> do VS Code vencer o <c>copilot.cmd</c> so
  /// por estar em um diretorio que aparecia antes.</para>
  /// </summary>
  private string? ResolveFromPath(string tool)
  {
    var candidates = CliToolCatalog.BinaryCandidates(tool);
    if (candidates.Count == 0) return null;

    var directories = SearchDirectories();

    foreach (var candidate in candidates)
    {
      foreach (var directory in directories)
      {
        try
        {
          var full = Path.Combine(directory, candidate);
          if (File.Exists(full)) return full;
        }
        catch (ArgumentException)
        {
        }
      }
    }

    return null;
  }

  private IReadOnlyList<string> SearchDirectories()
  {
    var pathVar = _userToolPaths.ComposePath(Environment.GetEnvironmentVariable("PATH"));
    if (string.IsNullOrWhiteSpace(pathVar)) return [];

    return pathVar
      .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
      .ToList();
  }

  /// <summary>Aceita o caminho quando ele existe em disco e o nome do arquivo esta na lista
  /// fechada da ferramenta.</summary>
  private static bool Accept(string tool, string? fullPath)
    => !string.IsNullOrWhiteSpace(fullPath)
       && CliToolCatalog.IsAllowedBinary(tool, fullPath)
       && File.Exists(fullPath.Trim());
}
