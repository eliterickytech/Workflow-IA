using System.Text;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.Specifications;

namespace PeopleBudget.Orchestrator.Infrastructure.CatalogSync;

/// <summary>Regenera o indice data/&lt;slug&gt;/memory/MEMORY.md a partir do DB (RIC-80/RIC-191).</summary>
public interface IMemoryIndexWriter
{
  Task RegenerateAsync(string repoRoot, string projectSlug, Guid? projectId, CancellationToken ct = default);
}

/// <summary>
/// Projecao determinista do indice MEMORY.md a partir do DB (RIC-80): header fixo
/// + uma linha por memoria ("- [name](name.md) — description"), ordenada por name.
/// Escopo por projeto (RIC-191): entram as memorias do projeto e as legadas ainda
/// sem ProjectId. O DB e a fonte da verdade; o indice e derivado. Escreve apenas se
/// o conteudo canonico mudou (evita churn em runs sem alteracao).
/// </summary>
public sealed class MemoryIndexWriter : IMemoryIndexWriter
{
  /// <summary>Teto do hook por linha: o harness carrega MEMORY.md inteiro em contexto
  /// e trunca a leitura em ~24KB — com ~140 memorias, hooks longos tornam o fim do
  /// indice invisivel. 100 chars por decisao do operador (RIC-191). Corte em limite
  /// de palavra.</summary>
  private const int MaxHookLength = 100;

  private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

  private readonly IMemoryRepository _memories;
  private readonly ICanonicalContentHasher _hasher;

  public MemoryIndexWriter(IMemoryRepository memories, ICanonicalContentHasher hasher)
  {
    _memories = memories;
    _hasher = hasher;
  }

  public async Task RegenerateAsync(string repoRoot, string projectSlug, Guid? projectId, CancellationToken ct = default)
  {
    var all = (await _memories.FindAsync(new AllMemoriesSpecification(), ct))
      .Where(m => m.ProjectId is null || m.ProjectId == projectId);

    var sb = new StringBuilder();
    sb.Append("# Memory Index\n\n");
    foreach (var memory in all.OrderBy(m => m.Name, StringComparer.OrdinalIgnoreCase))
    {
      var hook = BuildHook(memory.Name, memory.Description);
      sb.Append($"- [{memory.Name}]({memory.Name}.md) — {hook}\n");
    }
    var content = sb.ToString();

    var path = Path.Combine(repoRoot, "data", projectSlug, "memory", "MEMORY.md");
    if (File.Exists(path))
    {
      var existing = await File.ReadAllTextAsync(path, ct);
      if (string.Equals(_hasher.ComputeHash(existing), _hasher.ComputeHash(content), StringComparison.Ordinal))
        return;
    }

    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
    await File.WriteAllTextAsync(path, content, Utf8NoBom, ct);
  }

  private static string BuildHook(string name, string? description)
  {
    var hook = string.IsNullOrWhiteSpace(description) ? name : description!.Trim();
    if (hook.Length <= MaxHookLength)
      return hook;

    var cut = hook[..MaxHookLength];
    var lastSpace = cut.LastIndexOf(' ');
    return lastSpace > 70 ? cut[..lastSpace] : cut;
  }
}
