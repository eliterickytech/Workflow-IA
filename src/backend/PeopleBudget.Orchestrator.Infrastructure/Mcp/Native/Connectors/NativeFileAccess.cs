using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Infrastructure.CatalogSync;

namespace PeopleBudget.Orchestrator.Infrastructure.Mcp.Native.Connectors;

public sealed class NativeFileAccess(IRepoRootResolver root, IUserRepository users, IProjectRepository projects)
{
  public async Task<string> AuthorizeAsync(NativeConnectorSession session, string file, CancellationToken ct)
  {
    if (Uri.TryCreate(file, UriKind.Absolute, out var uri) && uri.IsFile) file = uri.LocalPath;
    var full = Path.GetFullPath(file);
    var user = await users.GetByIdAsync(new UserId(session.UserId), ct);
    var membership = user?.MembershipByProject(new ProjectId(session.ProjectId));
    if (membership is null || !membership.IsActive) throw new DomainException("Usuario sem vinculo ativo com o projeto.");
    var allowed = membership.SubProjectPaths.Where(p => p.IsActive).Select(p => p.Path).Where(p => !string.IsNullOrWhiteSpace(p)).ToList();
    var project = await projects.GetByIdAsync(new ProjectId(session.ProjectId), ct);
    if (root.Resolve() is { } repo && project?.Slug is { } slug)
    {
      allowed.Add(Path.Combine(repo, "data", slug));
      allowed.Add(Path.Combine(repo, ".ai", slug));
    }
    var target = Canonical(full);
    if (!allowed.Any(path => IsUnder(target, Canonical(path)))) throw new DomainException("Arquivo fora dos caminhos autorizados do projeto/usuario.");
    if (!File.Exists(target)) throw new DomainException("Arquivo nao encontrado no executor.");
    if (new FileInfo(target).Length > 25 * 1024 * 1024) throw new DomainException("Arquivo excede 25 MB.");
    return target;
  }
  internal static bool IsUnder(string file, string folder)
    => file.StartsWith(folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar,
      OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
  internal static string Canonical(string path)
  {
    var full = Path.GetFullPath(path); var current = Path.GetPathRoot(full)!;
    foreach (var part in full[current.Length..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
    {
      current = Path.Combine(current, part);
      FileSystemInfo info = Directory.Exists(current) ? new DirectoryInfo(current) : new FileInfo(current);
      if (info.Exists && info.LinkTarget is not null) current = info.ResolveLinkTarget(true)?.FullName ?? current;
    }
    return Path.GetFullPath(current);
  }
}
