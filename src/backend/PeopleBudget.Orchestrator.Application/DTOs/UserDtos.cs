namespace PeopleBudget.Orchestrator.Application.DTOs;

/// <summary>Funcao do usuario resolvida (id + nome do catalogo roles).</summary>
public record UserRoleRefDto(
  string Id,
  string Name,
  string Code,
  string? Color,
  string? Icon,
  string? Profile = null);

/// <summary>Equipe do usuario resolvida (id + nome do catalogo squads).</summary>
public record UserSquadRefDto(
  string Id,
  string Name,
  string Slug);

public record UserDto(
  string Id,
  string Email,
  string DisplayName,
  IReadOnlyList<UserRoleRefDto> Roles,
  IReadOnlyList<UserSquadRefDto> Squads,
  bool IsActive,
  bool IsPendingRelease,
  DateTime CreatedAt,
  DateTime? LastLoginAt,
  /// <summary>Onboarding incompleto (wizard RIC-17): tracker e/ou repositorio
  /// ainda nao configurados. Sinaliza a pendencia sem travar o login.</summary>
  bool NeedsConfiguration = false,
  /// <summary>Administrador Global (RIC-97): unico perfil que pode alterar o
  /// conteudo compartilhado (templates de agente, blocos com projectId null).</summary>
  bool IsGlobalAdmin = false,
  /// <summary>Ids das LLMs liberadas ao usuario no projeto ativo (RIC-149).</summary>
  IReadOnlyList<string>? LlmProviderIds = null,
  /// <summary>LLM default do usuario (nivel pessoa). Null = nao definida.</summary>
  string? DefaultLlmProviderId = null,
  /// <summary>True quando o perfil canonico resolve para Administrador (RIC-186).
  /// O frontend deriva o modo admin daqui (ou de <see cref="IsGlobalAdmin"/>), sem
  /// comparar codes de role hardcoded.</summary>
  bool IsAdministrator = false,
  /// <summary>Contrato de permissoes servido pela API (RIC-186): areas efetivas do
  /// perfil. <c>null</c> = perfil NAO restrito (ve todas). O frontend deriva menu e
  /// guard de rota daqui — a matriz nao e mais duplicada no cliente.</summary>
  IReadOnlyList<string>? AllowedAreas = null,
  /// <summary>Projeto do vinculo exibido: e o projeto das equipes do usuario. O cadastro mostra
  /// esse projeto e so oferece equipes dele na edicao.</summary>
  string? ProjectId = null);

/// <summary>Cadastro de usuario pelo admin. Nao carrega senha: o usuario nasce
/// pendente de liberacao (IsPendingRelease=true) e define a propria senha via o
/// e-mail de ativacao enviado quando o admin o libera.</summary>
public record CreateUserRequest(
  string Email,
  string DisplayName,
  IReadOnlyList<string>? RoleIds = null,
  IReadOnlyList<string>? SquadIds = null);

/// <summary>Auto-cadastro publico (tela "Solicitar acesso"). Nao carrega senha:
/// a pessoa entra INATIVA e sem credenciais, aguardando ativacao por um admin.
/// So coleta nome + e-mail — squad e role sao atribuidas pelo admin na ativacao.</summary>
public record RequestAccessRequest(
  string Email,
  string DisplayName);

/// <summary>Confirmacao do pedido de acesso — apenas dados nao sensiveis para a
/// tela de sucesso.</summary>
public record RequestAccessResult(
  string Email,
  string DisplayName);

/// <summary>Info do token de primeiro acesso (tela "Definir senha"): mostra para
/// quem e a senha.</summary>
public record PasswordSetupInfoDto(
  string Email,
  string DisplayName);

/// <summary>Definir a senha no primeiro acesso via token recebido por e-mail.</summary>
public record SetPasswordRequest(
  string Token,
  string Password);

public record LoginRequest(
  string Email,
  string Password);

public record GoogleLoginRequest(
  string IdToken);

public record LoginResponse(
  string Token,
  int ExpiresInSeconds,
  UserDto User);

public record UpdateUserRequest(
  string? DisplayName = null,
  bool? IsActive = null,
  /// <summary>Funcoes do usuario. Null = sem alteracao.</summary>
  IReadOnlyList<string>? RoleIds = null,
  /// <summary>Equipes do usuario. Null = sem alteracao.</summary>
  IReadOnlyList<string>? SquadIds = null,
  /// <summary>Gate de liberacao pelo Admin. Null = sem alteracao. Ao mudar de
  /// true -> false (admin "libera" o acesso), dispara o e-mail "defina sua
  /// senha" com o token de setup.</summary>
  bool? IsPendingRelease = null,
  /// <summary>LLMs liberadas ao usuario pelo admin (RIC-149). Null = sem
  /// alteracao; lista substitui o conjunto atual (refs token-less: o usuario
  /// autentica a CLI depois).</summary>
  IReadOnlyList<string>? LlmProviderIds = null,
  /// <summary>LLM default do usuario. Obrigatoria quando ha >=1 LLM liberada e
  /// deve estar entre as liberadas.</summary>
  string? DefaultLlmProviderId = null);

public record ChangePasswordRequest(
  string CurrentPassword,
  string NewPassword);

public record AdminResetPasswordRequest(
  string NewPassword);

public record PagedResult<T>(
  IReadOnlyList<T> Items,
  int Total,
  int Page,
  int PageSize)
{
  public int TotalPages => PageSize <= 0 ? 0 : (int)Math.Ceiling((double)Total / PageSize);
}

/// <summary>Item de `GET /api/users/me/projects` — projeto que o user pode
/// acessar + role nele. Lista vazia = user sem permissao em nenhum projeto.</summary>
public record UserProjectDto(
  string ProjectId,
  string ProjectName,
  string ProjectSlug,
  string Role);

/// <summary>
/// Workspace do usuario no projeto ativo (RIC-219): onde fica, NESTA maquina, o
/// repositorio que centraliza a IA do projeto — o subprojeto marcado como centralizador
/// (RIC-235) e, na falta dele, o subprojeto padrao do catalogo. <c>Path</c> null significa
/// que o usuario ainda nao cadastrou o caminho desse subprojeto em Configuracao pessoal —
/// quem consome deve tratar como "nao materializavel", nao como erro.
/// </summary>
public record MyWorkspaceDto(
  string ProjectId,
  string ProjectName,
  string SubProjectId,
  string SubProjectName,
  string? Path);
