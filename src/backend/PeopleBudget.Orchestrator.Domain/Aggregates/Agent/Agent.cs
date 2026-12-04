using PeopleBudget.Orchestrator.Domain.Events;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.SeedWork;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.Agent;

public class Agent : AggregateRoot<AgentId>, IProjectScoped
{
  public string Name { get; private set; } = default!;
  /// <summary>Rotulo amigavel exibido na tela (cai no Name se ausente).</summary>
  public string DisplayName { get; private set; } = default!;
  public string Description { get; private set; } = default!;

  public SemanticVersion Version { get; private set; } = default!;
  public bool IsActive { get; private set; }

  /// <summary>Projeto dono do agente (RIC-87). Null = catalogo compartilhado
  /// (building block visivel a todos os projetos; o MAF compoe em qualquer
  /// projeto). Com valor = exclusivo daquele projeto. Skills/prompts herdam este
  /// projeto (nao tem ProjectId proprio).</summary>
  public Guid? ProjectId { get; private set; }

  public AgentLlmConfiguration? LlmConfiguration { get; private set; }

  public AiProviderId? LlmProviderId { get; private set; }
  public AiModelId? LlmProviderModelId { get; private set; }

  private List<AgentInstruction> _instructions = new();
  public IReadOnlyCollection<AgentInstruction> Instructions => _instructions.AsReadOnly();

  /// <summary>FORMA do prompt que este agente adota (RIC-213). Null = caminho
  /// antigo (prompt montado do texto renderizado em <see cref="Instructions"/>),
  /// o que permite migrar um agente por vez.</summary>
  public PromptFormId? PromptFormId { get; private set; }

  /// <summary>DADOS do agente por secao da forma (`papel`, `objetivo`,
  /// `tarefa`...). Nao e readonly: o driver Mongo nao desserializa colecao
  /// readonly.</summary>
  public Dictionary<string, string> SectionData { get; private set; } = new();

  /// <summary>Palavras-chave de RAG (RIC-211): eram injetadas no prompt como se
  /// fossem instrucao (secao `#busca`); viraram metadado.</summary>
  public string? SearchKeywords { get; private set; }

  /// <summary>
  /// FORMA alternativa, usada quando o refinamento tecnico da atividade JA EXISTE e alcanca
  /// o limiar de aderencia (RIC-233). Null = o agente nao tem caminho curto e sempre usa
  /// <see cref="PromptFormId"/>, o que permite migrar um papel por vez.
  ///
  /// <para>Existe porque o prompt mandava refazer o que ele mesmo informava estar pronto: na
  /// execucao de 09/08/2026 o SystemsArchitect gastou 57 voltas e 5,18 milhoes de tokens
  /// reescrevendo um refinamento publicado com 100% de entendimento e zero pendencias. O que
  /// ele de fato entregou — e o que os steps seguintes consomem — foram tres campos de
  /// roteamento.</para>
  /// </summary>
  public PromptFormId? PromptFormIdWhenRefined { get; private set; }

  /// <summary>
  /// Subprojeto em que este agente trabalha — o nome cadastrado, ex.: <c>UI</c>,
  /// <c>Management</c> (RIC-234). Nulo mantem o comportamento atual: o repositorio da execucao.
  ///
  /// <para>Existe porque uma atividade fullstack abre dois ramos e os dois herdavam o MESMO
  /// workspace. Medido em 09/08/2026: o prompt do <c>FrontendSpecialist</c> trazia
  /// <c>RepositoryPath</c> do `hr-peoplebudget-management`, um indice com 24 arquivos `.cs` e
  /// zero `.ts`, e conhecimento de RAG sobre `Startup.cs` — para quem ia editar
  /// `jobs.component.html`. Ele gastou 29 comandos apontando para fora do diretorio em que o
  /// orquestrador o colocou.</para>
  ///
  /// <para>E o agente que sabe disso, nao o step: o mesmo papel atende o mesmo subprojeto em
  /// qualquer workflow, e amarrar ao step exigiria repetir a informacao em cada grafo.</para>
  /// </summary>
  public string? SubProjectScope { get; private set; }

  /// <summary>Define (ou limpa, com null) o subprojeto do agente (RIC-234).</summary>
  public void AssignSubProjectScope(string? subProjectName)
  {
    SubProjectScope = string.IsNullOrWhiteSpace(subProjectName) ? null : subProjectName.Trim();
    UpdatedAt = DateTime.UtcNow;
  }

  /// <summary>Adota uma forma e define os dados por secao (RIC-213).</summary>
  public void AdoptPromptForm(PromptFormId formId, IDictionary<string, string> sectionData)
  {
    PromptFormId = formId;
    SectionData = new Dictionary<string, string>(sectionData, StringComparer.OrdinalIgnoreCase);
    UpdatedAt = DateTime.UtcNow;
  }

  /// <summary>Define (ou limpa, com null) a forma do caminho curto (RIC-233). Os dados por
  /// secao sao os mesmos: muda a ESTRUTURA do prompt, nao quem o agente e.</summary>
  public void AdoptShortPathForm(PromptFormId? formId)
  {
    PromptFormIdWhenRefined = formId;
    UpdatedAt = DateTime.UtcNow;
  }

  /// <summary>
  /// Qual forma vale para esta execucao. Sem forma curta cadastrada, ou sem refinamento
  /// aproveitavel, devolve a de sempre — o caminho completo e o padrao seguro.
  /// </summary>
  public PromptFormId? ResolvePromptForm(bool refinementAllowsShortPath)
    => refinementAllowsShortPath && PromptFormIdWhenRefined is not null
      ? PromptFormIdWhenRefined
      : PromptFormId;

  private List<AgentSkill> _skills = new();
  public IReadOnlyCollection<AgentSkill> Skills => _skills.AsReadOnly();

  private List<AgentTool> _tools = new();
  public IReadOnlyCollection<AgentTool> Tools => _tools.AsReadOnly();

  private List<AgentId> _subAgentIds = new();
  public IReadOnlyCollection<AgentId> SubAgentIds => _subAgentIds.AsReadOnly();

  /// <summary>Artefatos de saida declarados (RIC-73): era config.json -> agent_outputs.
  /// O agente e dono do proprio contrato de saida.</summary>
  private List<AgentOutput> _outputs = new();
  public IReadOnlyCollection<AgentOutput> Outputs => _outputs.AsReadOnly();

  /// <summary>Campos estruturados que o agente deve emitir junto da saida
  /// textual, consumidos pelo roteamento por condicao. Nao confundir com
  /// <see cref="Outputs"/>, que declara arquivos.</summary>
  private List<AgentFieldSpec> _fields = new();
  public IReadOnlyCollection<AgentFieldSpec> Fields => _fields.AsReadOnly();

  /// <summary>Escopos de conhecimento (RIC-73): era config.json -> knowledge.by_agent.
  /// Ex.: "business_rules", "activity_outputs".</summary>
  private List<string> _knowledgeScopes = new();
  public IReadOnlyCollection<string> KnowledgeScopes => _knowledgeScopes.AsReadOnly();

  public DateTime CreatedAt { get; private set; }
  public DateTime? UpdatedAt { get; private set; }
  public Guid CreatedBy { get; private set; }
  public Guid? UpdatedBy { get; private set; }

  private Agent() { }

  public static Agent Create(
    string name,
    string description,
    Guid createdBy,
    string? displayName = null)
  {
    var trimmedName = name.Trim();
    var agent = new Agent
    {
      Id = AgentId.CreateNew(),
      Name = trimmedName,
      DisplayName = string.IsNullOrWhiteSpace(displayName) ? trimmedName : displayName.Trim(),
      Description = description,
      Version = SemanticVersion.Initial,
      IsActive = true,
      CreatedAt = DateTime.UtcNow,
      CreatedBy = createdBy
    };

    agent.AddDomainEvent(new AgentCreatedEvent(agent.Id));
    return agent;
  }

  public void AddInstruction(string category, string content, int order, Guid? projectId = null)
  {
    var instruction = new AgentInstruction(
      AgentInstructionId.CreateNew(),
      Id,
      category,
      content,
      order,
      projectId);

    _instructions.Add(instruction);
    IncrementVersion();
  }

  public void AssignSkill(SkillId skillId, Guid? projectId = null)
  {
    if (_skills.Any(s => s.SkillId == skillId))
      throw new DuplicateSkillAssignmentException(
        $"Skill {skillId.Value} already assigned to agent {Name}.");

    var agentSkill = new AgentSkill(AgentSkillId.CreateNew(), skillId, projectId);
    _skills.Add(agentSkill);

    AddDomainEvent(new SkillAssignedToAgentEvent(Id, skillId));
    IncrementVersion();
  }

  public AgentTool AssignTool(ToolId toolId, Guid? projectId = null)
  {
    if (toolId is null)
      throw new ArgumentNullException(nameof(toolId), "toolId e obrigatorio.");
    if (_tools.Any(t => t.ToolId == toolId))
      throw new DuplicateSkillAssignmentException(
        $"Tool '{toolId.Value}' ja atribuida ao agente {Name}.");

    var tool = new AgentTool(AgentToolId.CreateNew(), toolId, projectId);
    _tools.Add(tool);
    IncrementVersion();
    return tool;
  }

  public void RemoveTool(AgentToolId toolId)
  {
    var existing = _tools.FirstOrDefault(t => t.Id == toolId)
      ?? throw new InvalidAgentConfigurationException(
        $"Tool '{toolId.Value}' nao encontrada no agente {Name}.");
    _tools.Remove(existing);
    IncrementVersion();
  }

  public void RemoveInstruction(AgentInstructionId instructionId)
  {
    var existing = _instructions.FirstOrDefault(i => i.Id == instructionId)
      ?? throw new InvalidAgentConfigurationException(
        $"Instrucao '{instructionId.Value}' nao encontrada no agente {Name}.");
    _instructions.Remove(existing);
    IncrementVersion();
  }

  public void RemoveSkill(AgentSkillId agentSkillId)
  {
    var existing = _skills.FirstOrDefault(s => s.Id == agentSkillId)
      ?? throw new InvalidAgentConfigurationException(
        $"Skill '{agentSkillId.Value}' nao encontrada no agente {Name}.");
    _skills.Remove(existing);
    IncrementVersion();
  }

  public void AddSubAgent(AgentId subAgentId)
  {
    if (subAgentId == Id)
      throw new InvalidAgentConfigurationException(
        "Agent cannot be sub-agent of itself.");

    if (_subAgentIds.Contains(subAgentId))
      throw new DuplicateSkillAssignmentException(
        $"Sub-agent {subAgentId.Value} already assigned.");

    _subAgentIds.Add(subAgentId);
    IncrementVersion();
  }

  public void Deactivate()
  {
    IsActive = false;
    IncrementVersion();
  }

  /// <summary>Projecao de RUNTIME (RIC-97, modelo overlay) — nunca persistir o
  /// agente apos chamar. Remove blocos (instructions/skills/tools) de OUTROS
  /// projetos, mantendo os compartilhados (ProjectId == null) e os do projeto da
  /// execucao corrente. Nao incrementa versao.</summary>
  public void ScopeToProject(Guid? executionProjectId)
  {
    _instructions.RemoveAll(i => i.ProjectId is not null && i.ProjectId != executionProjectId);
    _skills.RemoveAll(s => s.ProjectId is not null && s.ProjectId != executionProjectId);
    _tools.RemoveAll(t => t.ProjectId is not null && t.ProjectId != executionProjectId);
  }

  /// <summary>Define/limpa o projeto dono do agente (RIC-87). Null = compartilhado.</summary>
  public void AssignProject(Guid? projectId, Guid updatedBy)
  {
    ProjectId = projectId;
    UpdatedBy = updatedBy;
    IncrementVersion();
  }

  /// <summary>Vincula o agente a um provider + modelo LLM concretos (FKs). Usar
  /// quando o admin escolhe explicitamente em qual CLI rodar este agente
  /// (Step 3 — multi-provider runner). O runner resolve os nomes pelo id.</summary>
  public void SetLlmProvider(
    AiProviderId providerId,
    AiModelId modelId,
    Guid updatedBy)
  {
    LlmProviderId = providerId;
    LlmProviderModelId = modelId;
    UpdatedBy = updatedBy;
    IncrementVersion();
  }

  public void Update(string name, string description, Guid updatedBy, string? displayName = null)
  {
    Name = name.Trim();
    DisplayName = string.IsNullOrWhiteSpace(displayName) ? Name : displayName.Trim();
    Description = description;
    UpdatedBy = updatedBy;
    IncrementVersion();
  }

  /// <summary>Substitui os artefatos de saida declarados (RIC-73). Era agent_outputs.</summary>
  public void ReplaceOutputs(IEnumerable<AgentOutput> outputs, Guid updatedBy)
  {
    _outputs = outputs?.ToList() ?? new List<AgentOutput>();
    UpdatedBy = updatedBy;
    IncrementVersion();
  }

  /// <summary>
  /// Outputs aplicaveis a uma variante de workflow (RIC-101). Variante nula/vazia
  /// devolve todos. Um output sem variantes declaradas vale para qualquer variante.
  /// </summary>
  public IReadOnlyList<AgentOutput> OutputsForVariant(string? variant)
    => _outputs.Where(o => o.AppliesTo(variant)).ToList();

  /// <summary>Substitui o contrato de campos estruturados. Nomes sao
  /// normalizados (trim) e deduplicados sem diferenciar caixa, porque a rota
  /// consulta o campo pelo nome.</summary>
  public void ReplaceFields(IEnumerable<AgentFieldSpec> fields, Guid updatedBy)
  {
    _fields = fields?
      .Where(field => !string.IsNullOrWhiteSpace(field.Name))
      .Select(field => field with
      {
        Name = field.Name.Trim(),
        AllowedValues = field.AllowedValues?
          .Where(value => !string.IsNullOrWhiteSpace(value))
          .Select(value => value.Trim())
          .Distinct(StringComparer.OrdinalIgnoreCase)
          .ToList() ?? new List<string>()
      })
      .GroupBy(field => field.Name, StringComparer.OrdinalIgnoreCase)
      .Select(group => group.Last())
      .ToList() ?? new List<AgentFieldSpec>();

    UpdatedBy = updatedBy;
    IncrementVersion();
  }

  /// <summary>Substitui os escopos de conhecimento (RIC-73). Era knowledge.by_agent.</summary>
  public void ReplaceKnowledgeScopes(IEnumerable<string> scopes, Guid updatedBy)
  {
    _knowledgeScopes = scopes?
      .Where(s => !string.IsNullOrWhiteSpace(s))
      .Select(s => s.Trim())
      .Distinct(StringComparer.OrdinalIgnoreCase)
      .ToList() ?? new List<string>();
    UpdatedBy = updatedBy;
    IncrementVersion();
  }

  private void IncrementVersion()
  {
    Version = Version.Increment();
    UpdatedAt = DateTime.UtcNow;
  }
}

public class AgentLlmConfiguration
{
  public string? LlmProviderId { get; set; }
  public string? ApiKey { get; set; }
  public string? ModelName { get; set; }
}
