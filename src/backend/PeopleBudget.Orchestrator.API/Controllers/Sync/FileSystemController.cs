using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.API.Controllers.Sync;

/// <summary>
/// Navegador de pastas read-only para o seletor de "Pasta fisica" do PortalAdmin.
/// O backend roda localmente; expomos apenas a LISTAGEM de diretorios de qualquer
/// ponto da maquina — o usuario pode ter os repositorios em qualquer lugar ou unidade.
/// O topo navegavel e a lista de unidades de disco ("Este computador"); a pasta de
/// instrucoes (ou `FileBrowser:RootPath`) so define onde o seletor ABRE por padrao,
/// nao um limite. Nenhuma leitura/escrita de arquivos.
/// </summary>
[Authorize]
[ApiController]
[Route("api/[controller]")]
public class FileSystemController : ControllerBase
{
  /// <summary>Sentinela da raiz virtual "Este computador" (lista de unidades de disco).</summary>
  public const string DrivesToken = "::drives::";

  private static readonly HashSet<string> Ignored =
    new(StringComparer.OrdinalIgnoreCase) { "node_modules", "bin", "obj", ".git", ".vs", ".idea" };

  private readonly IConfiguration _config;

  public FileSystemController(IConfiguration config) => _config = config;

  [HttpGet("browse")]
  public ActionResult<DirectoryListingDto> Browse([FromQuery] string? path = null)
  {
    var instructionsRoot = ResolveInstructionsRoot();

    if (string.Equals(path, DrivesToken, StringComparison.Ordinal))
      return Ok(BuildDrivesListing());

    string target;
    try
    {
      target = string.IsNullOrWhiteSpace(path)
        ? ResolveDefaultStart(instructionsRoot)
        : Path.GetFullPath(path);
    }
    catch
    {
      return BadRequest(new { message = "Caminho invalido." });
    }

    if (!Directory.Exists(target))
      return NotFound(new { message = $"Pasta nao encontrada: {target}" });

    List<DirectoryEntryDto> entries;
    try
    {
      entries = Directory.GetDirectories(target)
        .Where(d => !IsHidden(d))
        .OrderBy(d => Path.GetFileName(d), StringComparer.OrdinalIgnoreCase)
        .Select(d => new DirectoryEntryDto(Path.GetFileName(d), d, ToRelative(instructionsRoot, d)))
        .ToList();
    }
    catch (UnauthorizedAccessException)
    {
      return StatusCode(StatusCodes.Status403Forbidden, new { message = "Sem permissao para ler esta pasta." });
    }

    var parent = Directory.GetParent(target)?.FullName ?? DrivesToken;

    return Ok(new DirectoryListingDto(
      DrivesToken,
      target,
      ToRelative(instructionsRoot, target),
      parent,
      entries));
  }

  private static DirectoryListingDto BuildDrivesListing()
  {
    var entries = DriveInfo.GetDrives()
      .Where(d => d.IsReady)
      .Select(d => d.RootDirectory.FullName)
      .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
      .Select(p => new DirectoryEntryDto(p, p, p))
      .ToList();

    return new DirectoryListingDto(DrivesToken, DrivesToken, DrivesToken, null, entries);
  }

  private string ResolveInstructionsRoot()
  {
    var configured = _config["Cli:WorkingDirectory"];
    if (!string.IsNullOrWhiteSpace(configured) && Directory.Exists(configured))
      return Path.GetFullPath(configured);
    return Directory.GetCurrentDirectory();
  }

  /// <summary>
  /// Pasta onde o seletor ABRE por padrao (conveniencia); NAO e um limite — dela o
  /// usuario navega livremente para cima, para baixo e entre unidades de disco.
  /// </summary>
  private string ResolveDefaultStart(string instructionsRoot)
  {
    var configured = _config["FileBrowser:RootPath"];
    if (!string.IsNullOrWhiteSpace(configured) && Directory.Exists(configured))
      return Path.GetFullPath(configured);
    var parent = Directory.GetParent(instructionsRoot)?.FullName;
    return parent != null && Directory.Exists(parent) ? parent : instructionsRoot;
  }

  private static string ToRelative(string baseRoot, string target)
  {
    var rel = Path.GetRelativePath(baseRoot, target).Replace('\\', '/');
    return rel;
  }

  private static bool IsHidden(string dir)
  {
    var name = Path.GetFileName(dir);
    if (string.IsNullOrEmpty(name) || name.StartsWith('.') || Ignored.Contains(name))
      return true;
    try
    {
      return (new DirectoryInfo(dir).Attributes & FileAttributes.Hidden) != 0;
    }
    catch
    {
      return false;
    }
  }
}
