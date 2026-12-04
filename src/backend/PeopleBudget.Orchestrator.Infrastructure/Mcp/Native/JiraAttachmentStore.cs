using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Infrastructure.CatalogSync;

namespace PeopleBudget.Orchestrator.Infrastructure.Mcp.Native;

/// <summary>Onde os anexos baixados do Jira ficam para o agente ler.</summary>
public interface IJiraAttachmentStore
{
  /// <summary>Grava o anexo e devolve o caminho relativo a raiz do repositorio e o absoluto.</summary>
  Task<(string RelativePath, string AbsolutePath)> SaveAsync(
    string issueKey, string attachmentId, string fileName, byte[] content, CancellationToken ct = default);
}

/// <summary>
/// Grava os anexos na pasta da atividade do projeto ativo: <c>data/&lt;slug&gt;/out/&lt;ISSUE&gt;/anexos/</c>,
/// a mesma onde o workflow deixa a entrega da ISSUE. A pasta <c>data/</c> e ignorada pelo git, entao
/// anexo de cliente nao vai para o repositorio. O nome leva o id do anexo na frente, para dois
/// arquivos de mesmo nome na issue nao se sobrescreverem, e e saneado: nome vindo do Jira nunca
/// escolhe o diretorio.
/// </summary>
public sealed class JiraAttachmentStore : IJiraAttachmentStore
{
  private readonly IRepoRootResolver _repoRoot;
  private readonly ICurrentUserService _currentUser;
  private readonly IProjectRepository _projects;

  public JiraAttachmentStore(IRepoRootResolver repoRoot, ICurrentUserService currentUser, IProjectRepository projects)
  {
    _repoRoot = repoRoot;
    _currentUser = currentUser;
    _projects = projects;
  }

  public async Task<(string RelativePath, string AbsolutePath)> SaveAsync(
    string issueKey, string attachmentId, string fileName, byte[] content, CancellationToken ct = default)
  {
    var root = _repoRoot.Resolve()
      ?? throw new DomainException("Raiz do repositorio nao encontrada: nao ha onde gravar os anexos.");
    var projectId = _currentUser.ActiveProjectId
      ?? throw new DomainException("Projeto ativo nao identificado: entre no Portal com um projeto selecionado.");
    var slug = (await _projects.GetByIdAsync(new ProjectId(projectId), ct))?.Slug;
    if (string.IsNullOrWhiteSpace(slug))
      throw new DomainException("O projeto ativo nao tem slug: nao ha onde gravar os anexos.");

    var relative = Path.Combine("data", slug, "out", issueKey, "anexos", $"{attachmentId}-{SafeFileName(fileName)}");
    var absolute = Path.GetFullPath(Path.Combine(root, relative));
    var folder = Path.GetFullPath(Path.Combine(root, "data", slug, "out", issueKey, "anexos"));
    if (!absolute.StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
      throw new DomainException($"Nome de anexo invalido: '{fileName}'.");

    Directory.CreateDirectory(folder);
    await File.WriteAllBytesAsync(absolute, content, ct);
    return (relative.Replace('\\', '/'), absolute);
  }

  /// <summary>So o nome, sem diretorio, sem caractere invalido no Windows e com tamanho contido.</summary>
  internal static string SafeFileName(string fileName)
  {
    var name = (fileName ?? string.Empty).Replace('\\', '/').Split('/').Last();
    var invalid = Path.GetInvalidFileNameChars().Concat(['<', '>', ':', '"', '|', '?', '*']).ToHashSet();
    var clean = new string(name.Select(c => invalid.Contains(c) || char.IsControl(c) ? '_' : c).ToArray()).Trim(' ', '.');
    if (clean.Length == 0)
      clean = "anexo";
    if (clean.Length > 120)
    {
      var extension = Path.GetExtension(clean);
      clean = clean[..(120 - extension.Length)] + extension;
    }
    return clean;
  }
}
