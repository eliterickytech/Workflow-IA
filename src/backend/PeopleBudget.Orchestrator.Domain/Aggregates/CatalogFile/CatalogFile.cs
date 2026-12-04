using PeopleBudget.Orchestrator.Domain.SeedWork;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.CatalogFile;

/// <summary>
/// Arquivo de conhecimento da base .ai/ sem aggregate dedicado (RIC-191): agents
/// (.agent.md), instructions, guardrails, mcp (.mcp.json), tools e hooks — tanto os
/// compartilhados (.ai/_shared/**, ProjectId == null) quanto os especificos de
/// projeto (.ai/&lt;slug&gt;/**). O <see cref="Content"/> guarda o arquivo INTEIRO e e a
/// fonte do hash/round-trip do sincronizador. Skills, templates, memorias e conteudo
/// de subprojeto continuam nos seus aggregates proprios — esta colecao cobre apenas
/// o que nao tem lar estruturado.
/// </summary>
public class CatalogFile : AggregateRoot<CatalogFileId>, IProjectScoped
{
  /// <summary>Chave unica: caminho relativo a .ai/ com barras normais
  /// (ex.: "_shared/agents/developer.agent.md").</summary>
  public string Name { get; private set; } = default!;

  /// <summary>Nome do arquivo para exibicao (ex.: "developer.agent.md").</summary>
  public string DisplayName { get; private set; } = default!;

  /// <summary>Categoria derivada da pasta de origem: agents, guardrails,
  /// instructions, instructions-agents, mcp, tools, hooks, stack ou config.</summary>
  public string Category { get; private set; } = default!;

  /// <summary>Conteudo canonico: o arquivo inteiro.</summary>
  public string Content { get; private set; } = default!;

  /// <summary>Projeto dono (RIC-87). Null = catalogo compartilhado (_shared/hooks):
  /// read-only para todos exceto o Administrador Global.</summary>
  public Guid? ProjectId { get; private set; }

  /// <summary>FK para <c>catalog_families._id</c> (RIC-199): familia do motor de
  /// sincronizacao dona deste arquivo. Substitui a amarracao implicita por string
  /// (<c>ICatalogSyncFamily.Family</c> x <c>catalog_families.name</c>) no dado
  /// persistido; <c>Category</c> segue sendo apenas a pasta de origem, sem papel de
  /// vinculo. Null = doc anterior ao backfill (M170).</summary>
  public Guid? FamilyId { get; private set; }

  public bool IsActive { get; private set; }
  public DateTime CreatedAt { get; private set; }
  public DateTime UpdatedAt { get; private set; }
  public Guid CreatedBy { get; private set; }
  public Guid? UpdatedBy { get; private set; }

  /// <summary>Proveniencia de sync (RIC-63): amarra este doc ao arquivo .ai/ e
  /// habilita a deteccao de drift por hash. Null = nunca sincronizado.</summary>
  public CatalogProvenance? Provenance { get; private set; }

  private CatalogFile() { }

  public static CatalogFile Create(
    string name,
    string category,
    string content,
    Guid createdBy,
    Guid? projectId = null)
  {
    if (string.IsNullOrWhiteSpace(name))
      throw new ArgumentException("Nome (caminho relativo) do arquivo e obrigatorio.", nameof(name));

    var now = DateTime.UtcNow;
    var trimmed = name.Trim();
    return new CatalogFile
    {
      Id = CatalogFileId.CreateNew(),
      Name = trimmed,
      DisplayName = trimmed[(trimmed.LastIndexOf('/') + 1)..],
      Category = (category ?? string.Empty).Trim(),
      Content = content ?? string.Empty,
      ProjectId = projectId,
      IsActive = true,
      CreatedAt = now,
      UpdatedAt = now,
      CreatedBy = createdBy
    };
  }

  /// <summary>Reimporta o conteudo do arquivo (import arquivo -&gt; DB), preservando
  /// Name (chave) e CreatedAt. Bumpa UpdatedAt.</summary>
  public void ApplySyncedContent(string content, Guid actor)
  {
    Content = content;
    UpdatedBy = actor;
    UpdatedAt = DateTime.UtcNow;
  }

  /// <summary>Registra a proveniencia do ultimo sync (RIC-63). Nao mexe em
  /// UpdatedAt: e metadado de sincronizacao, nao alteracao de conteudo.</summary>
  public void SetProvenance(CatalogProvenance provenance) => Provenance = provenance;

  /// <summary>Define/limpa o projeto dono (RIC-87). Null = compartilhado. Nao mexe
  /// em UpdatedAt: e metadado de escopo, nao alteracao de conteudo.</summary>
  public void AssignProject(Guid? projectId) => ProjectId = projectId;

  /// <summary>Amarra o doc a familia dona (RIC-199). Nao mexe em UpdatedAt: e
  /// metadado de sincronizacao, nao alteracao de conteudo.</summary>
  public void AssignFamily(Guid? familyId) => FamilyId = familyId;

  public void Deactivate(Guid actor)
  {
    IsActive = false;
    UpdatedBy = actor;
    UpdatedAt = DateTime.UtcNow;
  }
}
