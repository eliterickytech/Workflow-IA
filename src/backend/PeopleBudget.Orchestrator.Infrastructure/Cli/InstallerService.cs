using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.Preflight;
using PeopleBudget.Orchestrator.Application.Models.Preflight;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Infrastructure.Cli;

/// <summary>
/// Instala um pre-requisito user-scoped (sem admin): resolve os placeholders de path
/// do comando do catalogo, cria o diretorio de destino, executa via
/// <see cref="IShellCommandRunner"/> (que ja injeta o PATH aumentado, para o npm
/// enxergar um node recem-instalado) e persiste os diretorios no PATH do usuario.
/// </summary>
public sealed class InstallerService : IInstallerService
{
  private static readonly TimeSpan InstallTimeout = TimeSpan.FromMinutes(5);
  private const int MaxDetailLength = 600;

  private readonly IPrerequisiteRepository _prerequisites;
  private readonly IShellCommandRunner _shell;
  private readonly IUserToolPaths _userToolPaths;
  private readonly ILogger<InstallerService> _logger;

  public InstallerService(
    IPrerequisiteRepository prerequisites,
    IShellCommandRunner shell,
    IUserToolPaths userToolPaths,
    ILogger<InstallerService> logger)
  {
    _prerequisites = prerequisites;
    _shell = shell;
    _userToolPaths = userToolPaths;
    _logger = logger;
  }

  public async Task<InstallResultDto> InstallAsync(string prerequisiteKey, CancellationToken ct = default)
  {
    var prereq = await _prerequisites.GetByKeyAsync(prerequisiteKey, ct);
    if (prereq is null)
      return new InstallResultDto(prerequisiteKey, false, $"Pre-requisito '{prerequisiteKey}' nao encontrado no catalogo.");

    if (string.IsNullOrWhiteSpace(prereq.InstallCommand))
      return new InstallResultDto(prerequisiteKey, false, $"Pre-requisito '{prerequisiteKey}' nao tem comando de instalacao.");

    var installDir = ResolvePlaceholders(prereq.InstallDir);
    if (!string.IsNullOrWhiteSpace(installDir))
    {
      try
      {
        Directory.CreateDirectory(installDir);
      }
      catch (Exception ex)
      {
        return new InstallResultDto(prerequisiteKey, false, $"Falha ao criar '{installDir}': {ex.Message}");
      }
    }

    var command = ResolvePlaceholders(prereq.InstallCommand, installDir)!;

    ShellCommandResult result;
    try
    {
      result = await _shell.RunAsync(command, InstallTimeout, ct);
    }
    catch (Exception ex)
    {
      _logger.LogWarning(ex, "Falha ao instalar pre-requisito '{Key}'.", prerequisiteKey);
      return new InstallResultDto(prerequisiteKey, false, $"Falha ao instalar '{prerequisiteKey}': {ex.Message}");
    }

    if (result.Succeeded)
    {
      _userToolPaths.EnsurePersistedOnUserPath();
      _logger.LogInformation("Pre-requisito '{Key}' instalado (user-scoped).", prerequisiteKey);
      return new InstallResultDto(prerequisiteKey, true, null);
    }

    return new InstallResultDto(prerequisiteKey, false, Truncate(result.Combined));
  }

  private static string? ResolvePlaceholders(string? value, string? installDir = null)
  {
    if (string.IsNullOrWhiteSpace(value)) return value;

    var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    var installerDir = AppContext.BaseDirectory.TrimEnd('\\');

    var resolved = value
      .Replace("{LocalAppData}", localAppData)
      .Replace("{InstallerDir}", installerDir);

    if (installDir is not null)
      resolved = resolved.Replace("{InstallDir}", installDir);

    return resolved;
  }

  private static string? Truncate(string? text)
  {
    if (string.IsNullOrWhiteSpace(text)) return null;
    var trimmed = text.Trim();
    return trimmed.Length <= MaxDetailLength ? trimmed : trimmed[..MaxDetailLength] + "...";
  }
}
