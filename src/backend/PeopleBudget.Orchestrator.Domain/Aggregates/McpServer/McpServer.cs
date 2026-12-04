using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.SeedWork;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.McpServer;

public class McpServer : AggregateRoot<McpServerId>, IProjectScoped
{
  private List<McpTool> _tools = new();

  public string Name { get; private set; } = default!;
  public string Transport { get; private set; } = "stdio";
  public string? ServerUrl { get; private set; }
  public string? Command { get; private set; }
  public List<string> Args { get; private set; } = new();
  public Dictionary<string, string> Environment { get; private set; } = new();
  public bool IsActive { get; private set; }
  public IReadOnlyCollection<McpTool> Tools => _tools.AsReadOnly();

  /// <summary>Categoria de catalogo (RIC-189): Shared = utilitario global;
  /// ProjectSpecialist = pensado para instancia/vinculo por projeto. Nao cria
  /// vinculo — o vinculo continua sendo ProjectId (RIC-87).</summary>
  public EMcpServerCategory Category { get; private set; } = EMcpServerCategory.Shared;

  /// <summary>Requisitos de aplicabilidade (RIC-201): expressoes
  /// <c>namespace:valor</c> (ex.: <c>tracker:jira</c>) que definem para QUAL
  /// configuracao de usuario este servidor serve. Lista vazia = universal.
  /// Ortogonal a <see cref="Category"/>: categoria descreve o tipo de cadastro,
  /// requires descreve a aplicabilidade ao perfil.</summary>
  public List<string> Requires { get; private set; } = new();

  /// <summary>Projeto dono do servidor MCP (RIC-87). Null = catalogo compartilhado
  /// (visivel a todos os projetos; composto pelo MAF em qualquer projeto).</summary>
  public Guid? ProjectId { get; private set; }

  /// <summary>Auditoria (RIC-63): antes o McpServer nao tinha. createdBy/updatedBy
  /// = Guid (CSUUID) do usuario (padrao Activity); Guid.Empty ate a UI/sync
  /// preencherem. UpdatedAt bumpa a cada mutacao.</summary>
  public DateTime CreatedAt { get; private set; }
  public Guid CreatedBy { get; private set; }
  public DateTime UpdatedAt { get; private set; }
  public Guid? UpdatedBy { get; private set; }

  /// <summary>Proveniencia de sync (RIC-63): amarra este doc ao arquivo materializado
  /// (MCP config) e habilita a deteccao de drift por hash.
  ///
  /// <para>Este agregado NAO guarda credencial (07/08). Havia um <c>apiKey</c> compartilhado
  /// aqui, e quem nao tivesse credencial propria acabava agindo com a de outra pessoa perante o
  /// servico externo — autoria errada na origem e trilha perdida. Credencial de MCP e do
  /// USUARIO: vive em <c>users.projects[].mcpServers[].apiToken</c>, cifrada.</para>
  /// Null = nunca sincronizado.</summary>
  public CatalogProvenance? Provenance { get; private set; }

  /// <summary>Como o servidor recebe a credencial do usuario. Nulo = sem credencial.</summary>
  public McpServerAuth? Auth { get; private set; }

  /// <summary>O servidor so funciona com token do usuario (ou o fallback declarado).</summary>
  public bool RequiresUserToken => Auth?.Mode == EMcpAuthMode.UserToken;

  private McpServer() { }

  /// <summary>Cria um servidor MCP. <paramref name="isActive"/> false e o caminho
  /// do seed do catalogo (RIC-62): servidores pre-cadastrados nascem desabilitados
  /// e o usuario habilita no Portal.</summary>
  public static McpServer Create(
    string name,
    string transport,
    string? command,
    string? serverUrl = null,
    List<string>? args = null,
    Dictionary<string, string>? environment = null,
    bool isActive = true,
    Guid createdBy = default,
    EMcpServerCategory category = EMcpServerCategory.Shared)
  {
    var now = DateTime.UtcNow;
    return new McpServer
    {
      Id = McpServerId.CreateNew(),
      Name = name.Trim(),
      Transport = string.IsNullOrWhiteSpace(transport) ? "stdio" : transport.Trim(),
      Command = NullIfBlank(command),
      ServerUrl = NullIfBlank(serverUrl),
      Args = args ?? new List<string>(),
      Environment = environment ?? new Dictionary<string, string>(),
      IsActive = isActive,
      Category = category,
      CreatedAt = now,
      CreatedBy = createdBy,
      UpdatedAt = now,
      UpdatedBy = null
    };
  }

  /// <summary>Atualiza a configuracao. category null preserva a categoria atual.</summary>
  public void Update(
    string name,
    string transport,
    string? serverUrl,
    string? command,
    List<string>? args,
    Dictionary<string, string>? environment,
    EMcpServerCategory? category = null)
  {
    Name = name.Trim();
    Transport = string.IsNullOrWhiteSpace(transport) ? "stdio" : transport.Trim();
    ServerUrl = NullIfBlank(serverUrl);
    Command = NullIfBlank(command);
    Args = args ?? new List<string>();
    Environment = environment ?? new Dictionary<string, string>();
    if (category.HasValue)
      Category = category.Value;
    UpdatedAt = DateTime.UtcNow;
  }

  public void Activate()
  {
    IsActive = true;
    UpdatedAt = DateTime.UtcNow;
  }

  public void Deactivate()
  {
    IsActive = false;
    UpdatedAt = DateTime.UtcNow;
  }

  /// <summary>Substitui os requisitos de aplicabilidade (RIC-201). Lista vazia
  /// torna o servidor universal. Expressao invalida lanca DomainException.</summary>
  public void ReplaceRequires(IEnumerable<string>? requires)
  {
    Requires = CapabilityRequirement.Normalize(requires);
    UpdatedAt = DateTime.UtcNow;
  }

  /// <summary>Define/limpa o projeto dono do servidor MCP (RIC-87). Null = compartilhado.</summary>
  public void AssignProject(Guid? projectId, Guid updatedBy)
  {
    ProjectId = projectId;
    UpdatedAt = DateTime.UtcNow;
    if (updatedBy != default) UpdatedBy = updatedBy;
  }

  public McpTool AddTool(string name, string? description, bool isEnabled = true)
  {
    if (string.IsNullOrWhiteSpace(name))
      throw new DomainException("Nome da tool e obrigatorio.");
    var trimmed = name.Trim();
    if (_tools.Any(t => string.Equals(t.Name, trimmed, StringComparison.OrdinalIgnoreCase)))
      throw new DomainException($"Tool '{trimmed}' ja existe no servidor '{Name}'.");

    var tool = new McpTool(McpToolId.CreateNew(), Id, trimmed, (description ?? string.Empty).Trim(), isEnabled);
    _tools.Add(tool);
    UpdatedAt = DateTime.UtcNow;
    return tool;
  }

  public void RemoveTool(McpToolId toolId)
  {
    var tool = _tools.FirstOrDefault(t => t.Id == toolId);
    if (tool is not null)
    {
      _tools.Remove(tool);
      UpdatedAt = DateTime.UtcNow;
    }
  }

  /// <summary>Marca uma atualizacao com o autor (RIC-63): usado pelo sync/portal
  /// para registrar quem escreveu. Guid.Empty preserva o UpdatedBy atual.</summary>
  public void MarkUpdated(Guid updatedBy)
  {
    UpdatedAt = DateTime.UtcNow;
    if (updatedBy != default)
      UpdatedBy = updatedBy;
  }

  /// <summary>Registra a proveniencia do ultimo sync (RIC-63): metadado de
  /// sincronizacao, nao alteracao de conteudo.</summary>
  public void SetProvenance(CatalogProvenance provenance)
  {
    Provenance = provenance;
  }

  /// <summary>Define como o servidor recebe a credencial do usuario. Nulo = sem credencial.</summary>
  public void SetAuth(McpServerAuth? auth)
  {
    Auth = auth is null || auth.Mode == EMcpAuthMode.None ? null : auth;
    UpdatedAt = DateTime.UtcNow;
  }

  /// <summary>Reconcilia uma tool anunciada pelo servidor no handshake de
  /// ativacao: nova entra habilitada; existente tem so a descricao atualizada
  /// (preserva o IsEnabled escolhido pelo usuario). Tools que sumiram do anuncio
  /// NAO sao removidas — o usuario decide no Portal.</summary>
  public McpTool UpsertDiscoveredTool(string name, string? description)
  {
    var trimmed = (name ?? string.Empty).Trim();
    var existing = _tools.FirstOrDefault(t =>
      string.Equals(t.Name, trimmed, StringComparison.OrdinalIgnoreCase));

    if (existing is null)
      return AddTool(trimmed, description);

    if (!string.IsNullOrWhiteSpace(description))
      existing.UpdateDescription(description.Trim());

    return existing;
  }

  public McpTool SetToolEnabled(McpToolId toolId, bool enabled)
  {
    var tool = _tools.FirstOrDefault(t => t.Id == toolId)
      ?? throw new DomainException($"Tool '{toolId.Value}' nao existe no servidor '{Name}'.");

    tool.SetEnabled(enabled);
    return tool;
  }

  /// <summary>True apenas quando a tool esta CADASTRADA neste servidor e foi
  /// explicitamente desabilitada. Tool desconhecida retorna false (permitida) —
  /// skills mapeadas por nome podem preceder o cadastro da tool.</summary>
  public bool IsToolDisabled(string toolName)
    => _tools.Any(t =>
      string.Equals(t.Name, toolName, StringComparison.OrdinalIgnoreCase) && !t.IsEnabled);

  private static string? NullIfBlank(string? value)
    => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
