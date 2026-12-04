namespace PeopleBudget.Orchestrator.Application.DTOs;

public record ToolDto(
  string Id,
  string Name,
  string DisplayName,
  string Content,
  string CreatedBy,
  string? UpdatedBy,
  bool IsActive,
  DateTime CreatedAt,
  DateTime UpdatedAt)
{
  /// <summary>Projeto dono (RIC-87). Null = catalogo compartilhado.</summary>
  public Guid? ProjectId { get; init; }

  /// <summary>Escrita permitida ao usuario da sessao (RIC-191, CatalogWritePolicy).
  /// Carimbado pelas queries; o frontend liga/desliga Editar/Salvar por ele.</summary>
  public bool CanEdit { get; init; } = true;

  /// <summary>Quando a tool e usada. Vazio = nao cadastrado.</summary>
  public string WhenToUse { get; init; } = string.Empty;

  /// <summary>Exemplo concreto de uso. Vazio = nao cadastrado.</summary>
  public string Example { get; init; } = string.Empty;

  /// <summary>Servidor MCP que serve a tool: e o grupo da tela de Tools. Null = nenhum servidor
  /// cadastrado anuncia a tool. Carimbado pela listagem.</summary>
  public string? ServerName { get; init; }

  /// <summary>Quem usa a tool, tirado do cadastro (agentes, skills e workflows). Carimbado pela
  /// listagem; null fora dela.</summary>
  public ToolUsageDto? UsedBy { get; init; }
}

/// <summary>Quem usa a tool: agentes que a recebem (vinculo direto ou por skill), skills que a
/// ligam ou citam e workflows que tem um desses agentes em algum step.</summary>
public record ToolUsageDto(
  IReadOnlyList<ToolAgentUsageDto> Agents,
  IReadOnlyList<ToolSkillUsageDto> Skills,
  IReadOnlyList<ToolWorkflowUsageDto> Workflows)
{
  public static ToolUsageDto Empty { get; } = new([], [], []);
}

/// <summary>Agente que usa a tool. <paramref name="Direct"/> = atribuida em <c>agents.tools</c>;
/// <paramref name="ViaSkills"/> = nomes das skills do agente que levam a tool.</summary>
public record ToolAgentUsageDto(
  string Id,
  string Name,
  string DisplayName,
  bool Direct,
  IReadOnlyList<string> ViaSkills);

/// <summary>Skill que leva a tool. <paramref name="Link"/>: <c>mcp</c> = a skill aponta para a
/// tool no vinculo MCP; <c>mention</c> = a skill cita a tool na descricao ou no conteudo.</summary>
public record ToolSkillUsageDto(
  string Id,
  string Name,
  string DisplayName,
  string Link);

/// <summary>Workflow com step de um agente que usa a tool.</summary>
public record ToolWorkflowUsageDto(
  string Id,
  string Name,
  IReadOnlyList<string> Agents);

public record CreateToolRequest(
  string Name,
  string? DisplayName,
  string? Content,
  string? WhenToUse = null,
  string? Example = null);

public record UpdateToolRequest(
  string Name,
  string? DisplayName,
  string? Content,
  string? WhenToUse = null,
  string? Example = null);

/// <summary>Quem invocou a tool de fato, na janela recente: chamadas que passaram pelo gateway MCP
/// da API e ficaram na auditoria (<c>mcp tool call</c>). Meramente informativo. A auditoria guarda
/// o usuario dono da sessao, nao o agente nem a sessao do harness.</summary>
public record ToolInvokersDto(
  string ToolId,
  string ToolName,
  string? ServerName,
  int WindowDays,
  int TotalCalls,
  bool Truncated,
  IReadOnlyList<ToolInvokerDto> Invokers)
{
  /// <summary>De onde saiu a contagem: a trilha de auditoria do gateway MCP.</summary>
  public string Source { get; init; } = "audit:mcp tool call";
}

/// <summary>Um usuario que invocou a tool: quantas chamadas, quantas falharam, a ultima e quais
/// tools do gateway (<c>{servidor}__{tool}</c>) ele chamou, que numa familia podem ser varias.</summary>
public record ToolInvokerDto(
  string ActorUserId,
  string ActorEmail,
  int Calls,
  int Failures,
  DateTime LastCallAt,
  IReadOnlyList<string> GatewayTools);
