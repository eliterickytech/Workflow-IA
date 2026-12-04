using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.SeedWork;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.Memory;

/// <summary>
/// Memoria do operador (RIC-80): um fato duravel do harness sincronizado de
/// data/memory/&lt;name&gt;.md para a colecao `memories`. O DB e a fonte da verdade; o
/// arquivo e apenas espelho. O <see cref="Content"/> guarda o `.md` INTEIRO
/// (frontmatter + corpo) e e a fonte do hash/round-trip; os campos estruturados
/// (Description/Type/NodeType/OriginSessionId) sao espelho de leitura extraido do
/// frontmatter, nunca reserializados.
/// </summary>
public class Memory : AggregateRoot<MemoryId>, IProjectScoped
{
  /// <summary>Slug/chave unica (= nome do arquivo &lt;name&gt;.md, ex.: "catalog-sync-ric63").</summary>
  public string Name { get; private set; } = default!;

  /// <summary>Resumo de uma linha (frontmatter description). Alimenta o indice MEMORY.md.</summary>
  public string? Description { get; private set; }

  /// <summary>Tipo da memoria (user/feedback/project/reference).</summary>
  public EMemoryType Type { get; private set; }

  /// <summary>node_type do frontmatter (default "memory"). Reservado ao grafo de nodes.</summary>
  public string NodeType { get; private set; } = "memory";

  /// <summary>Sessao de origem (originSessionId do frontmatter). Null se ausente.</summary>
  public string? OriginSessionId { get; private set; }

  /// <summary>Conteudo canonico: o arquivo &lt;name&gt;.md inteiro (frontmatter + corpo).</summary>
  public string Content { get; private set; } = default!;

  /// <summary>Projeto dono (RIC-87). Null = catalogo compartilhado (visivel a todos).</summary>
  public Guid? ProjectId { get; private set; }

  public DateTime CreatedAt { get; private set; }

  /// <summary>Data da ultima alteracao de conteudo (import). Nasce igual a CreatedAt.</summary>
  public DateTime UpdatedAt { get; private set; }

  /// <summary>Proveniencia de sync (RIC-63): baseline three-way por hash. Null = nunca sincronizado.</summary>
  public CatalogProvenance? Provenance { get; private set; }

  private Memory() { }

  public static Memory Create(
    string name,
    string content,
    EMemoryType type,
    string? description = null,
    string? nodeType = null,
    string? originSessionId = null)
  {
    var now = DateTime.UtcNow;
    return new Memory
    {
      Id = MemoryId.CreateNew(),
      Name = name,
      Content = content,
      Type = type,
      Description = description,
      NodeType = string.IsNullOrWhiteSpace(nodeType) ? "memory" : nodeType,
      OriginSessionId = originSessionId,
      CreatedAt = now,
      UpdatedAt = now
    };
  }

  /// <summary>Reimporta conteudo e metadados do arquivo (RIC-80, import arquivo -&gt; DB),
  /// preservando Name (chave) e CreatedAt. Bumpa UpdatedAt.</summary>
  public void ApplySyncedContent(
    string content,
    EMemoryType type,
    string? description,
    string? nodeType,
    string? originSessionId)
  {
    Content = content;
    Type = type;
    Description = description;
    NodeType = string.IsNullOrWhiteSpace(nodeType) ? "memory" : nodeType;
    OriginSessionId = originSessionId;
    UpdatedAt = DateTime.UtcNow;
  }

  /// <summary>Registra a proveniencia do ultimo sync (RIC-63). Nao mexe em UpdatedAt:
  /// e metadado de sincronizacao, nao alteracao de conteudo.</summary>
  public void SetProvenance(CatalogProvenance provenance) => Provenance = provenance;

  /// <summary>Define/limpa o projeto dono (RIC-87). Null = compartilhado. Nao mexe em
  /// UpdatedAt: e metadado de escopo, nao alteracao de conteudo (vide SetProvenance).</summary>
  public void AssignProject(Guid? projectId) => ProjectId = projectId;
}
