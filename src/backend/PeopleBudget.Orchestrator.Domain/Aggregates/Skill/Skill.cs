using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.SeedWork;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.Skill;

public class Skill : AggregateRoot<SkillId>, IProjectScoped
{
  /// <summary>Nome tecnico/slug (ex.: "jira-read"). Chave de referencia.</summary>
  public string Name { get; private set; } = default!;
  /// <summary>Nome de exibicao (ex.: "Jira Read"). Cai no Name se ausente.</summary>
  public string? DisplayName { get; private set; }
  public string Description { get; private set; } = default!;
  public ESkillCategory Category { get; private set; }

  /// <summary>Conteudo/definicao da skill em markdown (SKILL.md): frontmatter +
  /// instrucoes. Editado na tela de detalhe. Substitui o antigo HandlerType
  /// (legado, nao executado).</summary>
  public string? Content { get; private set; }

  private List<SkillParameter> _parameters = new();
  public IReadOnlyCollection<SkillParameter> Parameters => _parameters.AsReadOnly();

  public string? MCPServerName { get; private set; }
  public string? MCPToolName { get; private set; }

  /// <summary>Habilita a auto-invocacao pre-execucao pelo McpContextCollector
  /// (RIC-61 I5 — substitui a heuristica hardcoded por categoria/allowlist;
  /// backfill dos docs existentes na migration M115). Opt-in explicito: skill
  /// nova nasce false.</summary>
  public bool AutoInvoke { get; private set; }

  /// <summary>Declara que a tool MCP da skill nao efetua escrita. Pre-requisito
  /// da auto-invocacao (o estagio de coleta e sempre read-only).</summary>
  public bool IsReadOnly { get; private set; }

  public bool IsActive { get; private set; }

  /// <summary>Requisitos de aplicabilidade (RIC-201): expressoes
  /// <c>namespace:valor</c> (ex.: <c>tracker:jira</c>) que definem para QUAL
  /// configuracao de usuario esta skill serve. Lista vazia = universal. Nao e
  /// readonly: o driver Mongo nao desserializa colecao readonly.</summary>
  public List<string> Requires { get; private set; } = new();

  /// <summary>Projeto dono (RIC-87). Null = catalogo compartilhado (visivel a todos).</summary>
  public Guid? ProjectId { get; private set; }

  /// <summary>Arquivos auxiliares da pasta da skill (RIC-281): templates, referencias, metadados
  /// de harness. Projetados ao lado do SKILL.md em cada projeto. Nao e readonly: o driver Mongo
  /// nao desserializa colecao readonly.</summary>
  public List<SkillAttachment> Attachments { get; private set; } = new();

  public DateTime CreatedAt { get; private set; }
  public Guid CreatedBy { get; private set; }
  /// <summary>Data da ultima alteracao (Update/Deactivate). Nasce igual a CreatedAt.</summary>
  public DateTime UpdatedAt { get; private set; }

  /// <summary>Proveniencia de sync (RIC-63): amarra este doc ao arquivo .ai/ e
  /// habilita a deteccao de drift por hash. Null = nunca sincronizado.</summary>
  public CatalogProvenance? Provenance { get; private set; }

  private Skill() { }

  public static Skill Create(
    string name,
    string description,
    ESkillCategory category,
    Guid createdBy,
    string? content = null,
    string? displayName = null)
  {
    return new Skill
    {
      Id = SkillId.CreateNew(),
      Name = name,
      DisplayName = displayName,
      Description = description,
      Category = category,
      Content = content,
      IsActive = true,
      CreatedAt = DateTime.UtcNow,
      CreatedBy = createdBy,
      UpdatedAt = DateTime.UtcNow
    };
  }

  public void AddParameter(string name, string type, bool required, string? defaultValue = null, string? description = null, string? source = null)
  {
    var parameter = new SkillParameter(name, type, required, defaultValue, description, source);
    _parameters.Add(parameter);
  }

  /// <summary>Configura os metadados de auto-invocacao (RIC-61 I5). A UI do
  /// Portal Admin para edicao e follow-up; ate la o valor vem do backfill M115
  /// ou de seeds.</summary>
  public void ConfigureAutoInvoke(bool autoInvoke, bool isReadOnly)
  {
    AutoInvoke = autoInvoke;
    IsReadOnly = isReadOnly;
    UpdatedAt = DateTime.UtcNow;
  }

  /// <summary>Substitui a lista inteira de parametros (edicao via tela).</summary>
  public void ReplaceParameters(IEnumerable<SkillParameter> parameters)
  {
    _parameters = parameters.ToList();
    UpdatedAt = DateTime.UtcNow;
  }

  public void ConfigureMCP(string serverName, string toolName)
  {
    MCPServerName = serverName;
    MCPToolName = toolName;
  }

  public void Update(string name, string? displayName, string description, ESkillCategory category, string? content, bool isActive)
  {
    Name = name;
    DisplayName = displayName;
    Description = description;
    Category = category;
    Content = content;
    IsActive = isActive;
    UpdatedAt = DateTime.UtcNow;
  }

  public void Deactivate()
  {
    IsActive = false;
    UpdatedAt = DateTime.UtcNow;
  }

  /// <summary>Registra a proveniencia do ultimo sync (RIC-63). Nao mexe em
  /// UpdatedAt: e metadado de sincronizacao, nao alteracao de conteudo.</summary>
  public void SetProvenance(CatalogProvenance provenance)
  {
    Provenance = provenance;
  }

  /// <summary>Atualiza somente o conteudo (SKILL.md) a partir do sincronizador
  /// (RIC-63, import arquivo -> DB), preservando os demais campos. Bumpa UpdatedAt.</summary>
  public void ApplySyncedContent(string content)
  {
    Content = content;
    UpdatedAt = DateTime.UtcNow;
  }

  /// <summary>Substitui os requisitos de aplicabilidade (RIC-201). Lista vazia
  /// torna a skill universal. Expressao invalida lanca DomainException.</summary>
  public void ReplaceRequires(IEnumerable<string>? requires)
  {
    Requires = CapabilityRequirement.Normalize(requires);
    UpdatedAt = DateTime.UtcNow;
  }

  /// <summary>Define/limpa o projeto dono (RIC-87). Null = compartilhado. O aggregate
  /// nao possui UpdatedBy; segue o padrao de auditoria proprio (bump de UpdatedAt).</summary>
  public void AssignProject(Guid? projectId)
  {
    ProjectId = projectId;
    UpdatedAt = DateTime.UtcNow;
  }

  /// <summary>Substitui os anexos (RIC-281). Caminho repetido fica com o ultimo conteudo.</summary>
  public void ReplaceAttachments(IEnumerable<SkillAttachment>? attachments)
  {
    Attachments = (attachments ?? Enumerable.Empty<SkillAttachment>())
      .GroupBy(a => a.Path, StringComparer.OrdinalIgnoreCase)
      .Select(g => g.Last())
      .OrderBy(a => a.Path, StringComparer.Ordinal)
      .ToList();
    UpdatedAt = DateTime.UtcNow;
  }

  /// <summary>Esta skill pertence ao projeto ou ao catalogo compartilhado? E a primeira metade
  /// da visibilidade (RIC-281); a segunda e o <see cref="Requires"/> contra o perfil do projeto.</summary>
  public bool BelongsToOrShared(Guid projectId)
    => ProjectId is null || ProjectId == projectId;
}
