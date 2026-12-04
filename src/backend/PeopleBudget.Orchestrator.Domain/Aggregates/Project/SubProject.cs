using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.SeedWork;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.Project;

/// <summary>Subprojeto — entidade-FILHA do aggregate <see cref="Project"/>, embutida
/// em `projects.subProjects[]`. Nao e mais aggregate root nem tem collection propria.
///
/// O subdoc NAO grava `projectId` (o pai e o proprio projeto) nem `slug`. A propriedade
/// <see cref="ProjectId"/> e TRANSIENTE (nao-persistida): o aggregate Project a preenche
/// ao adicionar/atualizar e a fachada de leitura ao hidratar — serve so para os leitores
/// que ainda precisam do id do pai (DTO, resolvers).</summary>
public class SubProject : Entity<SubProjectId>
{
  public string Name { get; private set; } = default!;
  public string? DisplayName { get; private set; }
  public string Description { get; private set; } = default!;
  public TechnologyId? TechnologyId { get; private set; }
  public string? RepoPath { get; private set; }
  public bool IsActive { get; private set; }

  /// <summary>
  /// Subprojeto assumido do projeto (RIC-218). E dele que sai o caminho quando nada
  /// e escolhido explicitamente — por exemplo, para localizar a raiz do repositorio
  /// na maquina do usuario. A regra de "exatamente um por projeto" vive no aggregate
  /// <c>Project</c>, unico lugar que enxerga o conjunto.
  /// </summary>
  public bool IsDefault { get; private set; }

  /// <summary>Chave da pasta `.ai/hr-peoplebudget/stack/&lt;StackKey&gt;` usada pelo sync de
  /// instrucoes/diagramas (RIC-83, D-02). Null = subprojeto fora do sync.</summary>
  public string? StackKey { get; private set; }

  /// <summary>Nome do template de PR (referencia ao template no banco) usado por este
  /// repo (RIC-160). Substitui projects.prTemplates[repo] do config.json. Null = padrao.</summary>
  public string? PrTemplateName { get; private set; }

  /// <summary>Projeto pai (TRANSIENTE, nao persistido). Preenchido por
  /// <see cref="AttachProject"/>.</summary>
  public ProjectId? ProjectId { get; private set; }

  private List<SubProjectInstruction> _instructions = new();
  public IReadOnlyCollection<SubProjectInstruction> Instructions => _instructions.AsReadOnly();

  private List<SubProjectDiagram> _diagrams = new();
  public IReadOnlyCollection<SubProjectDiagram> Diagrams => _diagrams.AsReadOnly();

  public DateTime CreatedAt { get; private set; }
  public DateTime? UpdatedAt { get; private set; }
  public Guid CreatedBy { get; private set; }
  public Guid? UpdatedBy { get; private set; }

  private SubProject() { }

  public static SubProject Create(
    string name,
    string? displayName,
    string description,
    TechnologyId? technologyId,
    string? repoPath,
    Guid createdBy)
  {
    return new SubProject
    {
      Id = SubProjectId.CreateNew(),
      Name = name,
      DisplayName = string.IsNullOrWhiteSpace(displayName) ? name : displayName.Trim(),
      Description = description,
      TechnologyId = technologyId,
      RepoPath = NormalizeRepoPath(repoPath),
      IsActive = true,
      CreatedAt = DateTime.UtcNow,
      CreatedBy = createdBy
    };
  }

  /// <summary>Preenche o id do projeto pai (transiente). Chamado pelo aggregate
  /// Project e pela fachada de leitura.</summary>
  public void AttachProject(ProjectId projectId) => ProjectId = projectId;

  internal void SetDefault(bool isDefault) => IsDefault = isDefault;

  /// <summary>Define o template de PR deste repo (RIC-160). Null/vazio limpa.
  /// Substitui projects.prTemplates[repo] do config.json.</summary>
  public void SetPrTemplateName(string? prTemplateName)
  {
    PrTemplateName = string.IsNullOrWhiteSpace(prTemplateName) ? null : prTemplateName.Trim();
    UpdatedAt = DateTime.UtcNow;
  }

  public void AddInstruction(string category, string title, string content, int order)
  {
    var instruction = new SubProjectInstruction(
      SubProjectInstructionId.CreateNew(),
      Id,
      category,
      title,
      content,
      order);

    _instructions.Add(instruction);
    UpdatedAt = DateTime.UtcNow;
  }

  public void UpdateInstruction(SubProjectInstructionId instructionId, string category, string title, string content, int order)
  {
    var instruction = _instructions.FirstOrDefault(i => i.Id == instructionId)
      ?? throw new DomainException($"Instruction '{instructionId.Value}' not found in subproject '{Id.Value}'.");

    instruction.Update(category, title, content, order);
    UpdatedAt = DateTime.UtcNow;
  }

  public void RemoveInstruction(SubProjectInstructionId instructionId)
  {
    var instruction = _instructions.FirstOrDefault(i => i.Id == instructionId)
      ?? throw new DomainException($"Instruction '{instructionId.Value}' not found in subproject '{Id.Value}'.");

    _instructions.Remove(instruction);
    UpdatedAt = DateTime.UtcNow;
  }

  /// <summary>Reordena as instrucoes atribuindo <see cref="SubProjectInstruction.Order"/>
  /// pela posicao de cada id em <paramref name="orderedIds"/>. Ids nao encontrados
  /// abortam a operacao com <see cref="DomainException"/>.</summary>
  public void ReorderInstructions(IReadOnlyList<SubProjectInstructionId> orderedIds)
  {
    for (var i = 0; i < orderedIds.Count; i++)
    {
      var id = orderedIds[i];
      var instruction = _instructions.FirstOrDefault(x => x.Id == id)
        ?? throw new DomainException($"Instruction '{id.Value}' not found in subproject '{Id.Value}'.");

      instruction.SetOrder(i);
    }

    UpdatedAt = DateTime.UtcNow;
  }

  public void AddDiagram(string name, string content, string format)
  {
    var diagram = new SubProjectDiagram(
      SubProjectDiagramId.CreateNew(),
      Id,
      name,
      content,
      format);

    _diagrams.Add(diagram);
    UpdatedAt = DateTime.UtcNow;
  }

  public void UpdateDiagram(SubProjectDiagramId diagramId, string name, string content, string format)
  {
    var diagram = _diagrams.FirstOrDefault(d => d.Id == diagramId)
      ?? throw new DomainException($"Diagram '{diagramId.Value}' not found in subproject '{Id.Value}'.");

    diagram.Update(name, content, format);
    UpdatedAt = DateTime.UtcNow;
  }

  public void RemoveDiagram(SubProjectDiagramId diagramId)
  {
    var diagram = _diagrams.FirstOrDefault(d => d.Id == diagramId)
      ?? throw new DomainException($"Diagram '{diagramId.Value}' not found in subproject '{Id.Value}'.");

    _diagrams.Remove(diagram);
    UpdatedAt = DateTime.UtcNow;
  }


  /// <summary>Define a chave da pasta em `.ai/hr-peoplebudget/stack` (D-02). Vazio/branco = fora do sync.</summary>
  public void SetStackKey(string? stackKey)
  {
    StackKey = string.IsNullOrWhiteSpace(stackKey) ? null : stackKey.Trim();
    UpdatedAt = DateTime.UtcNow;
  }

  /// <summary>Import (arquivo -> DB): atualiza conteudo da instrucao + proveniencia.</summary>
  public void ApplyInstructionSync(SubProjectInstructionId instructionId, string content, CatalogProvenance provenance)
  {
    var instruction = _instructions.FirstOrDefault(i => i.Id == instructionId)
      ?? throw new DomainException($"Instruction '{instructionId.Value}' not found in subproject '{Id.Value}'.");
    instruction.ApplySyncedContent(content, provenance);
    UpdatedAt = DateTime.UtcNow;
  }

  /// <summary>Export/adocao de baseline: registra a proveniencia da instrucao sem mexer no conteudo.</summary>
  public void SetInstructionProvenance(SubProjectInstructionId instructionId, CatalogProvenance provenance)
  {
    var instruction = _instructions.FirstOrDefault(i => i.Id == instructionId)
      ?? throw new DomainException($"Instruction '{instructionId.Value}' not found in subproject '{Id.Value}'.");
    instruction.SetProvenance(provenance);
  }

  /// <summary>Import (arquivo -> DB): atualiza conteudo do diagrama + proveniencia.</summary>
  public void ApplyDiagramSync(SubProjectDiagramId diagramId, string content, CatalogProvenance provenance)
  {
    var diagram = _diagrams.FirstOrDefault(d => d.Id == diagramId)
      ?? throw new DomainException($"Diagram '{diagramId.Value}' not found in subproject '{Id.Value}'.");
    diagram.ApplySyncedContent(content, provenance);
    UpdatedAt = DateTime.UtcNow;
  }

  /// <summary>Export/adocao de baseline: registra a proveniencia do diagrama sem mexer no conteudo.</summary>
  public void SetDiagramProvenance(SubProjectDiagramId diagramId, CatalogProvenance provenance)
  {
    var diagram = _diagrams.FirstOrDefault(d => d.Id == diagramId)
      ?? throw new DomainException($"Diagram '{diagramId.Value}' not found in subproject '{Id.Value}'.");
    diagram.SetProvenance(provenance);
  }

  public void Deactivate()
  {
    IsActive = false;
    UpdatedAt = DateTime.UtcNow;
  }

  public void Update(
    string name,
    string? displayName,
    string description,
    TechnologyId? technologyId,
    string? repoPath,
    Guid updatedBy)
  {
    Name = name;
    DisplayName = string.IsNullOrWhiteSpace(displayName) ? name : displayName.Trim();
    Description = description;
    TechnologyId = technologyId;
    RepoPath = NormalizeRepoPath(repoPath);
    UpdatedBy = updatedBy;
    UpdatedAt = DateTime.UtcNow;
  }

  /// <summary>
  /// Rejeita caminho absoluto de maquina em <see cref="RepoPath"/> (RIC-109): o dado e
  /// compartilhado e o layout de disco varia por colaborador. Use relativo/juncao
  /// (<c>../hr-peoplebudget/hr-peoplebudget-ui</c>). A
  /// localizacao fisica por maquina vive em config pessoal, nao aqui.
  /// </summary>
  private static string? NormalizeRepoPath(string? repoPath)
  {
    var trimmed = string.IsNullOrWhiteSpace(repoPath) ? null : repoPath.Trim();
    if (SharedPathPolicy.IsAbsoluteMachinePath(trimmed))
      throw new DomainException(
        $"RepoPath nao pode ser caminho absoluto de maquina ('{trimmed}'). Use caminho relativo " +
        "ou juncao (ex.: ../hr-peoplebudget/hr-peoplebudget-ui). " +
        "Localizacao fisica por maquina vive em Configuracao pessoal, nao no dado compartilhado.");
    return trimmed;
  }
}
