using System.Text;
using PeopleBudget.Orchestrator.Domain.Aggregates.Memory;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.Specifications;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

using PeopleBudget.Orchestrator.Application.Interfaces.CatalogSync;

using PeopleBudget.Orchestrator.Application.Models.CatalogSync;
namespace PeopleBudget.Orchestrator.Infrastructure.CatalogSync;

/// <summary>
/// Familia "memory" (RIC-80/RIC-191): arquivo canonico = data/&lt;slug&gt;/memory/&lt;name&gt;.md
/// (um diretorio por projeto, resolvido pelo Slug); lado DB = Memory.Content (o .md
/// inteiro) com ProjectId estruturado. A direcao da verdade vem de catalog_families
/// (seed: FileToDb — o agente escreve memoria em disco, o banco e projecao).
/// MEMORY.md e excluido (indice, nao memoria) e regenerado a partir do DB apos import.
/// </summary>
public sealed class MemoryCatalogSyncFamily : ICatalogSyncFamily
{
  private const string IndexFileName = "MEMORY.md";
  private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

  private readonly IMemoryRepository _memories;
  private readonly IMemoryIndexWriter _indexWriter;
  private readonly IProjectRepository _projects;
  private IReadOnlyDictionary<string, Guid>? _projectIdBySlug;

  public MemoryCatalogSyncFamily(IMemoryRepository memories, IMemoryIndexWriter indexWriter, IProjectRepository projects)
  {
    _memories = memories;
    _indexWriter = indexWriter;
    _projects = projects;
  }

  public string Family => "memory";

  public async Task<IReadOnlyList<CatalogSyncItem>> ScanAsync(string repoRoot, CatalogSyncScope scope, CatalogSyncActivityContext? activity, CancellationToken ct = default)
  {
    var items = new List<CatalogSyncItem>();
    var all = await _memories.FindAsync(new AllMemoriesSpecification(), ct);
    var matchedIds = new HashSet<Guid>();

    var projects = await _projects.GetAllAsync(ct);
    foreach (var project in projects.Where(p =>
      !string.IsNullOrWhiteSpace(p.Slug) && scope.AllowsProject(p.Id.Value)))
    {
      var memoryRoot = Path.Combine(repoRoot, "data", project.Slug, "memory");
      if (!Directory.Exists(memoryRoot))
        continue;

      foreach (var file in Directory.GetFiles(memoryRoot, "*.md"))
      {
        var fileName = Path.GetFileName(file);
        if (string.Equals(fileName, IndexFileName, StringComparison.OrdinalIgnoreCase))
          continue;

        var name = Path.GetFileNameWithoutExtension(file);
        var fileContent = await File.ReadAllTextAsync(file, ct);
        var db = MatchDb(all, name, project.Id.Value);
        if (db is not null)
          matchedIds.Add(db.Id.Value);

        items.Add(new CatalogSyncItem
        {
          Family = Family,
          Key = $"{project.Slug}/{name}",
          SourcePath = $"data/{project.Slug}/memory/{name}.md",
          FileContent = fileContent,
          DbContent = db?.Content,
          BaselineHash = db?.Provenance?.ContentHash
        });
      }
    }

    var slugByProjectId = projects
      .Where(p => !string.IsNullOrWhiteSpace(p.Slug))
      .ToDictionary(p => p.Id.Value, p => p.Slug);

    foreach (var db in all)
    {
      if (matchedIds.Contains(db.Id.Value))
        continue;
      if (db.ProjectId is Guid owner && !scope.AllowsProject(owner))
        continue;

      var slug = db.ProjectId is Guid project && slugByProjectId.TryGetValue(project, out var found)
        ? found
        : null;

      items.Add(new CatalogSyncItem
      {
        Family = Family,
        Key = slug is null ? db.Name : $"{slug}/{db.Name}",
        SourcePath = CanonicalPathOf(db.Provenance?.SourcePath, slug, db.Name),
        FileContent = null,
        DbContent = db.Content,
        BaselineHash = db.Provenance?.ContentHash
      });
    }

    return items;
  }

  public async Task<bool> ImportAsync(CatalogSyncItem item, string repoRoot, Guid actor, CancellationToken ct = default)
  {
    if (item.FileContent is null || item.FileHash is null)
      return false;

    var (slug, name) = SplitKey(item.Key);
    var projectId = slug is null ? null : await ResolveProjectIdAsync(slug, ct);
    var frontmatter = MemoryFrontmatter.Parse(item.FileContent);
    var provenance = new CatalogProvenance(item.SourcePath, item.FileHash, DateTime.UtcNow, ECatalogOrigin.File);
    var existing = await FindByNameAsync(name, projectId, ct);

    if (existing is null)
    {
      var memory = Memory.Create(
        name, item.FileContent, frontmatter.Type,
        frontmatter.Description, frontmatter.NodeType, frontmatter.OriginSessionId);
      memory.AssignProject(projectId);
      memory.SetProvenance(provenance);
      await _memories.AddAsync(memory, ct);
    }
    else
    {
      existing.ApplySyncedContent(
        item.FileContent, frontmatter.Type,
        frontmatter.Description, frontmatter.NodeType, frontmatter.OriginSessionId);
      existing.AssignProject(projectId);
      existing.SetProvenance(provenance);
      await _memories.UpdateAsync(existing, ct);
    }

    if (slug is not null)
      await _indexWriter.RegenerateAsync(repoRoot, slug, projectId, ct);
    return true;
  }

  /// <remarks>
  /// Escrita so acontece dentro de <c>data/&lt;slug&gt;/memory/</c> (RIC-231). Fora dai o
  /// arquivo nao seria indexado pelo MEMORY.md, e — pior — o caminho seria gravado como
  /// proveniencia logo abaixo, tornando permanente um destino errado. Recusar aqui e o que
  /// quebra esse ciclo: memoria sem projeto continua enumerada, visivel e podavel, mas nao
  /// vira arquivo em lugar nenhum.
  /// </remarks>
  public async Task<bool> ExportAsync(CatalogSyncItem item, string repoRoot, Guid actor, CancellationToken ct = default)
  {
    if (item.DbContent is null || item.DbHash is null)
      return false;

    if (SlugFromSourcePath(item.SourcePath) is null)
      return false;

    var abs = Path.Combine(repoRoot, item.SourcePath.Replace('/', Path.DirectorySeparatorChar));
    Directory.CreateDirectory(Path.GetDirectoryName(abs)!);
    await File.WriteAllTextAsync(abs, item.DbContent, Utf8NoBom, ct);

    var (slug, name) = SplitKey(item.Key);
    var projectId = slug is null ? null : await ResolveProjectIdAsync(slug, ct);
    var memory = await FindByNameAsync(name, projectId, ct);
    if (memory is null)
      return true;

    memory.SetProvenance(new CatalogProvenance(item.SourcePath, item.DbHash, DateTime.UtcNow, ECatalogOrigin.Portal));
    await _memories.UpdateAsync(memory, ct);
    return true;
  }

  /// <summary>Alem de adotar o baseline, faz backfill do ProjectId (RIC-191): um doc
  /// legado convergido em conteudo (Unchanged) nunca passa pelo Import, entao o
  /// escopo por projeto e carimbado aqui quando ausente.
  ///
  /// <para>A guarda de baseline que as outras sete familias tem faltava aqui, para nao pular
  /// o backfill — e o preco eram DUAS leituras por item em toda passada, mesmo sem nada a
  /// fazer. Ela e segura porque so curto-circuita depois de uma adocao bem-sucedida: doc
  /// legado, que nunca foi adotado, tem <c>BaselineHash</c> nulo e continua entrando no
  /// backfill. Medido em 16/08/2026 (RIC-239): o backfill da RIC-191 esta concluido (nenhuma
  /// memoria sem projectId) e o Apply gastava ~7.860 idas ao banco, das quais 354 eram
  /// estas.</para></summary>
  public async Task<bool> AdoptBaselineAsync(CatalogSyncItem item, Guid actor, CancellationToken ct = default)
  {
    var adotado = item.FileHash ?? item.DbHash;
    if (adotado is not null && string.Equals(adotado, item.BaselineHash, StringComparison.Ordinal))
      return false;

    var (slug, name) = SplitKey(item.Key);
    var projectId = slug is null ? null : await ResolveProjectIdAsync(slug, ct);
    var memory = await FindByNameAsync(name, projectId, ct);
    if (memory is null)
      return false;

    var changed = false;
    if (memory.ProjectId is null && projectId is not null)
    {
      memory.AssignProject(projectId);
      changed = true;
    }

    var hash = item.FileHash ?? item.DbHash;
    if (hash is not null && !string.Equals(hash, item.BaselineHash, StringComparison.Ordinal))
    {
      memory.SetProvenance(new CatalogProvenance(item.SourcePath, hash, DateTime.UtcNow, ECatalogOrigin.File));
      changed = true;
    }

    if (!changed)
      return false;

    await _memories.UpdateAsync(memory, ct);
    return true;
  }

  /// <remarks>
  /// O orfao so-DB e resolvido pelo par (nome, projeto) da propria Key, nunca so pelo nome:
  /// nome de memoria e unico POR PROJETO, entao a busca sem escopo devolvia o primeiro
  /// homonimo que aparecesse e podia apagar a memoria de outro projeto — perda silenciosa de
  /// conteudo, no unico ponto desta familia que deleta.
  ///
  /// <para>O dono sai da KEY, nao da proveniencia: o scan so poe slug na key do orfao quando o
  /// doc tem projeto, entao key sem slug significa doc SEM projeto — e ler o slug do
  /// <c>sourcePath</c> nesse caso procuraria um dono que o documento nao tem. A proveniencia
  /// segue valendo para saber qual <c>MEMORY.md</c> regenerar, que e outra pergunta. Slug que
  /// nao resolve projeto interrompe a remocao: sem dono estabelecido, nao se apaga.</para>
  /// </remarks>
  public async Task<bool> RemoveOrphanAsync(CatalogSyncItem item, string repoRoot, CancellationToken ct = default)
  {
    if (item.DbContent is not null && item.FileContent is null)
    {
      var (keySlug, name) = SplitKey(item.Key);
      var ownerId = keySlug is null ? null : await ResolveProjectIdAsync(keySlug, ct);
      if (keySlug is not null && ownerId is null)
        return false;

      var memory = await FindOrphanAsync(name, ownerId, ct);
      if (memory is null)
        return false;
      await _memories.DeleteAsync(memory.Id, ct);

      var slug = keySlug ?? SlugFromSourcePath(item.SourcePath);
      if (slug is not null)
        await _indexWriter.RegenerateAsync(repoRoot, slug, await ResolveProjectIdAsync(slug, ct), ct);
      return true;
    }

    if (item.FileContent is not null && item.DbContent is null)
    {
      var abs = Path.Combine(repoRoot, item.SourcePath.Replace('/', Path.DirectorySeparatorChar));
      if (File.Exists(abs))
        File.Delete(abs);
      return true;
    }

    return false;
  }

  /// <summary>
  /// Caminho do arquivo do orfao so-DB: a proveniencia gravada quando ela ja e canonica; o
  /// diretorio do projeto quando o slug e resolvivel; e, so quando nao ha projeto, o caminho
  /// legado sem slug — que serve de identificador, nunca de destino
  /// (o <see cref="ExportAsync"/> recusa escrever nele).
  ///
  /// <para>Ignorar proveniencia fora do formato e o que impede o erro de se perpetuar
  /// (RIC-231). Uma versao anterior inventava <c>data/memory/&lt;name&gt;.md</c> para o orfao,
  /// o export gravava esse caminho de volta como proveniencia, e a partir dai a memoria era
  /// reexportada para fora do diretorio do projeto em toda execucao — num lugar que o proprio
  /// <see cref="SlugFromSourcePath"/> nao reconhece e que o <c>MEMORY.md</c> nunca indexa.
  /// Vinte memorias ficaram assim, dezessete delas duplicando em conteudo divergente o arquivo
  /// que ja existia no lugar certo.</para>
  /// </summary>
  private static string CanonicalPathOf(string? storedPath, string? slug, string name)
  {
    if (storedPath is not null && SlugFromSourcePath(storedPath) is not null)
      return storedPath;

    return slug is null ? $"data/memory/{name}.md" : $"data/{slug}/memory/{name}.md";
  }

  /// <summary>Key de item = "&lt;slug&gt;/&lt;name&gt;", com ou sem arquivo. O orfao so-DB
  /// tambem carrega o slug: sem ele, <see cref="SplitKey"/> devolvia projeto nulo e o
  /// <see cref="ExportAsync"/> resolvia a memoria so pelo nome, podendo carimbar
  /// proveniencia no registro de outro projeto.</summary>
  private static (string? Slug, string Name) SplitKey(string key)
  {
    var slash = key.IndexOf('/');
    return slash < 0 ? (null, key) : (key[..slash], key[(slash + 1)..]);
  }

  private static string? SlugFromSourcePath(string sourcePath)
  {
    var segments = sourcePath.Replace('\\', '/').Split('/');
    return segments.Length >= 4 && string.Equals(segments[0], "data", StringComparison.OrdinalIgnoreCase)
      && string.Equals(segments[2], "memory", StringComparison.OrdinalIgnoreCase)
      ? segments[1]
      : null;
  }

  private static Memory? MatchDb(IReadOnlyList<Memory> all, string name, Guid projectId)
  {
    var candidates = all.Where(m => string.Equals(m.Name, name, StringComparison.OrdinalIgnoreCase)).ToList();
    return candidates.FirstOrDefault(m => m.ProjectId == projectId)
      ?? candidates.FirstOrDefault(m => m.ProjectId is null);
  }

  /// <summary>
  /// Resolucao EXATA para a remocao do orfao: casa o dono pedido e nada mais.
  ///
  /// <para>Diferente do <see cref="FindByNameAsync"/>, nao cai para a memoria sem projeto
  /// quando a do projeto nao existe. Aquele fallback serve para ADOTAR um doc legado; aqui ele
  /// converteria "nao achei o que remover" em "removi outra coisa". O item so chega neste
  /// metodo porque o scan viu um doc no banco, entao o casamento exato e o esperado — e nao
  /// achar e resposta legitima (false), nao motivo para procurar um substituto.</para>
  /// </summary>
  private async Task<Memory?> FindOrphanAsync(string name, Guid? projectId, CancellationToken ct)
  {
    var all = await _memories.FindAsync(new AllMemoriesSpecification(), ct);
    return all.FirstOrDefault(m =>
      string.Equals(m.Name, name, StringComparison.OrdinalIgnoreCase) && m.ProjectId == projectId);
  }

  private async Task<Memory?> FindByNameAsync(string name, Guid? projectId, CancellationToken ct)
  {
    var all = await _memories.FindAsync(new AllMemoriesSpecification(), ct);
    var candidates = all.Where(m => string.Equals(m.Name, name, StringComparison.OrdinalIgnoreCase)).ToList();
    if (projectId is not null)
      return candidates.FirstOrDefault(m => m.ProjectId == projectId)
        ?? candidates.FirstOrDefault(m => m.ProjectId is null);
    return candidates.FirstOrDefault();
  }

  private async Task<Guid?> ResolveProjectIdAsync(string slug, CancellationToken ct)
  {
    if (_projectIdBySlug is null)
    {
      var projects = await _projects.GetAllAsync(ct);
      _projectIdBySlug = projects
        .Where(p => !string.IsNullOrWhiteSpace(p.Slug))
        .GroupBy(p => p.Slug, StringComparer.OrdinalIgnoreCase)
        .ToDictionary(g => g.Key, g => g.First().Id.Value, StringComparer.OrdinalIgnoreCase);
    }

    return _projectIdBySlug.TryGetValue(slug, out var id) ? id : null;
  }
}
