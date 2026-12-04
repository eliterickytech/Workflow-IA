using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PeopleBudget.Orchestrator.Web.Extensions;
using PeopleBudget.Orchestrator.Web.Authorization;
using PeopleBudget.Orchestrator.Application.Commands.Users;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Queries.Users;
using PeopleBudget.Orchestrator.Domain.Exceptions;

namespace PeopleBudget.Orchestrator.API.Controllers.Access;

/// <summary>
/// Endpoints para gestao de usuarios: atualizar perfil, trocar senha,
/// admin-reset de senha de outro usuario, e delete (soft permissions
/// baseadas em role/claim).
///
/// Regras de autorizacao (em alto nivel; sem policies elaboradas):
///
///  - Atualizar perfil/desativar/deletar: somente role=admin.
///  - Trocar a propria senha: qualquer usuario autenticado, desde que
///    seja o id no token.
///  - Admin-reset de senha de outro: somente role=admin.
///
/// Validacoes adicionais (no handler):
///  - Senha minima 8 chars.
///  - Bloqueia deletar/desativar ultimo admin ativo.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]
public class UsersController : ControllerBase
{
  private readonly IMediator _mediator;

  public UsersController(IMediator mediator)
  {
    _mediator = mediator;
  }

  /// <summary>
  /// Lista usuarios paginados com filtros opcionais. Legivel por qualquer usuario
  /// autenticado (somente leitura, mesmo padrao dos demais catalogos). As mutacoes
  /// (criar/editar/excluir/liberar/reset) permanecem restritas a admin, e cada um
  /// so altera a propria senha (PUT {id}/password self-only).
  /// </summary>
  [HttpGet]
  public async Task<ActionResult<PagedResult<UserDto>>> List(
    [FromQuery] string? projectId,
    [FromQuery] string? role,
    [FromQuery] bool? isActive,
    [FromQuery] string? search,
    [FromQuery] int page = 1,
    [FromQuery] int pageSize = 20,
    CancellationToken ct = default)
  {
    var result = await _mediator.Send(
      new ListUsersQuery(projectId, role, isActive, search, page, pageSize), ct);
    return Ok(result);
  }

  /// <summary>
  /// Retorna os dados do usuario autenticado (lido do token JWT).
  /// Qualquer usuario autenticado pode chamar.
  /// </summary>
  [RbacArea(RbacMatrix.Areas.SettingsPersonal)]
  [HttpGet("me")]
  public async Task<ActionResult<UserDto>> GetMe(CancellationToken ct)
  {
    var callerId = User.FindFirstValue(ClaimTypes.NameIdentifier)
                   ?? User.FindFirstValue("sub");
    if (string.IsNullOrEmpty(callerId))
      return Unauthorized(new { message = "Token sem identificador de usuario." });

    try
    {
      var dto = await _mediator.Send(new GetUserByIdQuery(callerId, GetProjectId()), ct);
      return Ok(dto);
    }
    catch (UserNotFoundException)
    {
      return Unauthorized(new { message = "Usuario do token nao existe mais." });
    }
  }

  /// <summary>
  /// GET /api/users/me/projects
  /// Lista os projetos que o usuario logado pode acessar + role em cada um.
  /// Lista vazia = user sem permissao em nenhum projeto (cadastrar via user_projects).
  /// Usado pelo orquestrador no modo chat para apresentar a lista de projetos
  /// onde a atividade pode ser iniciada.
  /// </summary>
  [RbacArea(RbacMatrix.Areas.SettingsPersonal)]
  [HttpGet("me/projects")]
  public async Task<ActionResult<IReadOnlyList<UserProjectDto>>> GetMyProjects(CancellationToken ct)
  {
    var callerId = User.FindFirstValue(ClaimTypes.NameIdentifier)
                   ?? User.FindFirstValue("sub");
    if (string.IsNullOrEmpty(callerId) || !Guid.TryParse(callerId, out var userId))
      return Unauthorized(new { message = "Token sem identificador de usuario." });

    var result = await _mediator.Send(
      new PeopleBudget.Orchestrator.Application.Queries.Users.GetMyProjectsQuery(userId), ct);
    return Ok(result);
  }

  /// <summary>
  /// GET /api/users/me/session-context — tudo que uma sessao de agente precisa saber
  /// para se orientar, em UMA chamada (RIC-236): quem e a pessoa, suas equipes, os
  /// projetos que ela acessa, qual esta ativo, os subprojetos com o caminho local de
  /// cada um e os workflows que ela pode escolher.
  ///
  /// <para>Existe porque o bootstrap dos agentes era estatico — a lista de produtos vivia
  /// hardcoded no <c>AGENTS.md</c> e cada dado a mais custava outro round-trip. Quem
  /// consome e um hook de SessionStart, que roda antes de tudo e nao pode gastar quatro
  /// idas a API.</para>
  /// </summary>
  [RbacArea(RbacMatrix.Areas.SettingsPersonal)]
  [HttpGet("me/session-context")]
  public async Task<ActionResult<SessionContextDto>> GetSessionContext(CancellationToken ct)
    => Ok(await _mediator.Send(new GetSessionContextQuery(), ct));

  /// <summary>
  /// GET /api/users/me/workspace — onde fica, NESTA maquina, o subprojeto PADRAO do
  /// projeto ativo (RIC-219). Cruza o catalogo (qual e o padrao) com o dado pessoal
  /// (o caminho cadastrado), para uma ferramenta local materializar isso e resolver a
  /// raiz do repositorio sem depender de rede depois.
  /// </summary>
  [RbacArea(RbacMatrix.Areas.SettingsPersonal)]
  [HttpGet("me/workspace")]
  public async Task<ActionResult<MyWorkspaceDto>> GetMyWorkspace(CancellationToken ct)
    => Ok(await _mediator.Send(new GetMyWorkspaceQuery(), ct));

  /// <summary>
  /// GET /api/users/me/settings
  /// Configuracao pessoal do usuario logado (wizard de onboarding RIC-17):
  /// caminhos de subprojetos + tracker + repositorio. O PAT NUNCA e retornado em
  /// claro (so "configurado" + 4 ultimos digitos).
  /// </summary>
  [RbacArea(RbacMatrix.Areas.SettingsPersonal)]
  [HttpGet("me/settings")]
  public async Task<ActionResult<UserSettingsDto>> GetMySettings(
    [FromQuery] string? projectId,
    CancellationToken ct)
  {
    var callerId = User.FindFirstValue(ClaimTypes.NameIdentifier)
                   ?? User.FindFirstValue("sub");
    if (string.IsNullOrEmpty(callerId))
      return Unauthorized(new { message = "Token sem identificador de usuario." });

    try
    {
      var dto = await _mediator.Send(new GetMySettingsQuery(callerId, projectId ?? GetProjectId()), ct);
      return Ok(dto);
    }
    catch (UserNotFoundException)
    {
      return Unauthorized(new { message = "Usuario do token nao existe mais." });
    }
  }

  /// <summary>
  /// PUT /api/users/me/settings
  /// Salva a configuracao pessoal do usuario logado. PATs sao criptografados em
  /// repouso; enviar PAT vazio mantem o ja configurado.
  /// </summary>
  [RbacArea(RbacMatrix.Areas.SettingsPersonal)]
  [HttpPut("me/settings")]
  public async Task<ActionResult<UserSettingsDto>> UpdateMySettings(
    [FromBody] UpdateUserSettingsRequest request,
    [FromQuery] string? projectId,
    CancellationToken ct)
  {
    var callerId = User.FindFirstValue(ClaimTypes.NameIdentifier)
                   ?? User.FindFirstValue("sub");
    if (string.IsNullOrEmpty(callerId))
      return Unauthorized(new { message = "Token sem identificador de usuario." });

    try
    {
      var dto = await _mediator.Send(new UpdateMySettingsCommand(callerId, request, projectId ?? GetProjectId()), ct);
      return Ok(dto);
    }
    catch (UserNotFoundException)
    {
      return Unauthorized(new { message = "Usuario do token nao existe mais." });
    }
  }

  /// <summary>
  /// POST /api/users/me/settings/test-connection
  /// Testa a conexao com o tracker/repositorio (nao persiste). PAT vazio no corpo
  /// = usa o ja configurado (decifrado no backend).
  /// </summary>
  [RbacArea(RbacMatrix.Areas.SettingsPersonal)]
  [HttpPost("me/settings/test-connection")]
  public async Task<ActionResult<TestConnectionResult>> TestConnection(
    [FromBody] TestConnectionRequest request,
    [FromQuery] string? projectId,
    CancellationToken ct)
  {
    var callerId = User.FindFirstValue(ClaimTypes.NameIdentifier)
                   ?? User.FindFirstValue("sub");
    if (string.IsNullOrEmpty(callerId))
      return Unauthorized(new { message = "Token sem identificador de usuario." });

    try
    {
      var result = await _mediator.Send(new TestConnectionCommand(callerId, request, projectId ?? GetProjectId()), ct);
      return Ok(result);
    }
    catch (UserNotFoundException)
    {
      return Unauthorized(new { message = "Usuario do token nao existe mais." });
    }
  }

  /// <summary>
  /// GET /api/users/me/mcp-credentials
  /// MCPs ativos no projeto que pedem token do usuario, com a situacao da credencial dele
  /// (sem o token em claro). O cadastro do token segue pelo PUT me/settings.
  /// </summary>
  [RbacArea(RbacMatrix.Areas.SettingsPersonal)]
  [HttpGet("me/mcp-credentials")]
  public async Task<ActionResult<IReadOnlyList<McpCredentialDto>>> GetMyMcpCredentials(
    [FromQuery] string? projectId,
    CancellationToken ct)
  {
    var callerId = User.FindFirstValue(ClaimTypes.NameIdentifier)
                   ?? User.FindFirstValue("sub");
    if (string.IsNullOrEmpty(callerId))
      return Unauthorized(new { message = "Token sem identificador de usuario." });

    try
    {
      return Ok(await _mediator.Send(new GetMyMcpCredentialsQuery(callerId, projectId ?? GetProjectId()), ct));
    }
    catch (UserNotFoundException)
    {
      return Unauthorized(new { message = "Usuario do token nao existe mais." });
    }
  }

  /// <summary>
  /// POST /api/users/me/mcp-credentials/{mcpServerId}/test
  /// Sobe o MCP com o token (o digitado ou, em branco, o do banco) e pede a lista de tools.
  /// Nao persiste nada.
  /// </summary>
  [RbacArea(RbacMatrix.Areas.SettingsPersonal)]
  [HttpPost("me/mcp-credentials/{mcpServerId}/test")]
  public async Task<ActionResult<TestConnectionResult>> TestMyMcpCredential(
    string mcpServerId,
    [FromBody] TestMcpCredentialRequest? request,
    [FromQuery] string? projectId,
    CancellationToken ct)
  {
    var callerId = User.FindFirstValue(ClaimTypes.NameIdentifier)
                   ?? User.FindFirstValue("sub");
    if (string.IsNullOrEmpty(callerId))
      return Unauthorized(new { message = "Token sem identificador de usuario." });

    try
    {
      var command = new TestMyMcpCredentialCommand(
        callerId, mcpServerId, request ?? new TestMcpCredentialRequest(), projectId ?? GetProjectId());
      return Ok(await _mediator.Send(command, ct));
    }
    catch (UserNotFoundException)
    {
      return Unauthorized(new { message = "Usuario do token nao existe mais." });
    }
  }

  /// <summary>
  /// PUT /api/users/me/default-llm-provider
  /// Liga um provider LLM como default do usuario (toggle single-select): ligar um
  /// desliga o anterior. Corpo com providerId null/vazio desliga o default. So
  /// permite ligar um provider ja cadastrado para o usuario (RIC-139).
  /// </summary>
  [RbacArea(RbacMatrix.Areas.SettingsPersonal)]
  [HttpPut("me/default-llm-provider")]
  public async Task<ActionResult<object>> SetDefaultLlmProvider(
    [FromBody] SetDefaultLlmProviderRequest request,
    [FromQuery] string? projectId,
    CancellationToken ct)
  {
    var callerId = User.FindFirstValue(ClaimTypes.NameIdentifier)
                   ?? User.FindFirstValue("sub");
    if (string.IsNullOrEmpty(callerId))
      return Unauthorized(new { message = "Token sem identificador de usuario." });

    try
    {
      var providerId = await _mediator.Send(
        new SetDefaultLlmProviderCommand(callerId, request.ProviderId, projectId ?? GetProjectId()), ct);
      return Ok(new { providerId });
    }
    catch (UserNotFoundException)
    {
      return Unauthorized(new { message = "Usuario do token nao existe mais." });
    }
    catch (DomainException ex)
    {
      return BadRequest(new { message = ex.Message });
    }
  }

  /// <summary>
  /// Retorna dados de um usuario por id.
  /// Acessivel para admin OU para o proprio usuario (id do path = id do token).
  /// </summary>
  [HttpGet("{id}")]
  public async Task<ActionResult<UserDto>> GetById(string id, CancellationToken ct)
  {
    var callerId = User.FindFirstValue(ClaimTypes.NameIdentifier)
                   ?? User.FindFirstValue("sub");
    var isOwner = !string.IsNullOrEmpty(callerId)
                  && string.Equals(callerId, id, StringComparison.OrdinalIgnoreCase);

    if (!IsAdmin() && !isOwner)
      return Forbid();

    try
    {
      var dto = await _mediator.Send(new GetUserByIdQuery(id, GetProjectId()), ct);
      return Ok(dto);
    }
    catch (UserNotFoundException ex) { return NotFound(new { message = ex.Message }); }
  }

  /// <summary>
  /// Atualiza dados de perfil de um usuario (displayName, role, isActive).
  /// Requer role admin.
  /// </summary>
  /// <summary>
  /// Cria um novo usuario local. Apenas admin. Email deve ser unico. O usuario
  /// nasce ATIVO e PENDENTE de liberacao (isPendingRelease=true), SEM senha: ele
  /// define a propria senha via o e-mail de ativacao quando o admin o libera.
  /// </summary>
  [HttpPost]
  public async Task<ActionResult<UserDto>> Create(
    [FromBody] CreateUserRequest request,
    CancellationToken ct)
  {
    if (!IsAdmin())
      return Forbid();

    try
    {
      var dto = await _mediator.Send(new CreateUserCommand(request, GetProjectId()), ct);
      return CreatedAtAction(nameof(GetById), new { id = dto.Id }, dto);
    }
    catch (DomainException ex) { return Conflict(new { message = ex.Message }); }
    catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
  }

  [HttpPut("{id}")]
  public async Task<ActionResult<UserDto>> Update(
    string id,
    [FromBody] UpdateUserRequest request,
    CancellationToken ct)
  {
    if (!IsAdmin())
      return Forbid();

    try
    {
      var (actorId, actorEmail) = GetActor();
      var dto = await _mediator.Send(new UpdateUserCommand(id, request, actorId, actorEmail, GetProjectId()), ct);
      return Ok(dto);
    }
    catch (UserNotFoundException ex) { return NotFound(new { message = ex.Message }); }
    catch (CannotDeleteLastAdminException ex) { return Conflict(new { message = ex.Message }); }
  }

  /// <summary>
  /// Usuario troca a propria senha (informando senha atual).
  /// O id do path DEVE bater com o id do token.
  /// </summary>
  [RbacArea(RbacMatrix.Areas.SettingsPersonal)]
  [HttpPut("{id}/password")]
  public async Task<IActionResult> ChangePassword(
    string id,
    [FromBody] ChangePasswordRequest request,
    CancellationToken ct)
  {
    var callerId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
    if (string.IsNullOrEmpty(callerId) || !string.Equals(callerId, id, StringComparison.OrdinalIgnoreCase))
    {
      return Forbid();
    }

    try
    {
      var (actorId, actorEmail) = GetActor();
      await _mediator.Send(new ChangePasswordCommand(id, request, actorId, actorEmail, GetProjectId()), ct);
      return NoContent();
    }
    catch (InvalidCredentialsException) { return Unauthorized(new { message = "Current password is invalid." }); }
    catch (WeakPasswordException ex) { return BadRequest(new { message = ex.Message }); }
    catch (UserNotFoundException ex) { return NotFound(new { message = ex.Message }); }
  }

  /// <summary>
  /// Admin reseta a senha de outro usuario (sem precisar da senha atual).
  /// Requer role admin.
  /// </summary>
  [HttpPost("{id}/password/admin-reset")]
  public async Task<IActionResult> AdminResetPassword(
    string id,
    [FromBody] AdminResetPasswordRequest request,
    CancellationToken ct)
  {
    if (!IsAdmin())
      return Forbid();

    try
    {
      var (actorId, actorEmail) = GetActor();
      await _mediator.Send(new AdminResetPasswordCommand(id, request, actorId, actorEmail, GetProjectId()), ct);
      return NoContent();
    }
    catch (WeakPasswordException ex) { return BadRequest(new { message = ex.Message }); }
    catch (UserNotFoundException ex) { return NotFound(new { message = ex.Message }); }
  }

  /// <summary>
  /// Desbloqueia uma conta previamente bloqueada por excesso de falhas
  /// de login. Requer role admin. Grava audit account_unlocked.
  /// </summary>
  [HttpPost("{id}/unlock")]
  public async Task<IActionResult> Unlock(string id, CancellationToken ct)
  {
    if (!IsAdmin())
      return Forbid();

    try
    {
      var (actorId, actorEmail) = GetActor();
      await _mediator.Send(new UnlockUserCommand(id, actorId, actorEmail), ct);
      return NoContent();
    }
    catch (UserNotFoundException ex) { return NotFound(new { message = ex.Message }); }
  }

  /// <summary>
  /// Deleta um usuario. Requer role admin.
  /// Bloqueia se for o ultimo admin ativo.
  /// </summary>
  [HttpDelete("{id}")]
  public async Task<IActionResult> Delete(string id, CancellationToken ct)
  {
    if (!IsAdmin())
      return Forbid();

    try
    {
      var (actorId, actorEmail) = GetActor();
      await _mediator.Send(new DeleteUserCommand(id, actorId, actorEmail, GetProjectId()), ct);
      return NoContent();
    }
    catch (UserNotFoundException ex) { return NotFound(new { message = ex.Message }); }
    catch (CannotDeleteLastAdminException ex) { return Conflict(new { message = ex.Message }); }
  }

  private bool IsAdmin() => User.IsAdmin();

  /// <summary>Projeto (tenant) da sessao atual, vindo do token. Escopa a gestao de usuarios.</summary>
  /// <summary>
  /// GET /api/users/me/harness-token — situacao do token do harness no projeto do login
  /// (RIC-277). Nunca devolve o token.
  ///
  /// <para>Exige o JWT do login mesmo com o bypass de desenvolvimento: o token e da PESSOA, e o
  /// bypass autentica todo mundo como o mesmo usuario ficticio, sem vinculo com projeto.</para>
  /// </summary>
  [Authorize(AuthenticationSchemes = McpGatewayAuthorization.JwtScheme)]
  [HttpGet("me/harness-token")]
  public Task<ActionResult<Application.Commands.Auth.HarnessTokenStatusDto>> GetHarnessToken(CancellationToken ct)
    => HarnessTokenAsync((userId, projectId) => new Application.Commands.Auth.GetHarnessTokenStatusQuery(userId, projectId), ct);

  /// <summary>
  /// POST /api/users/me/harness-token — gera (ou regera) o token do harness no projeto do login
  /// (RIC-277). A sincronizacao do ambiente o grava cifrado no perfil local do usuario,
  /// de onde os hooks e a ponte MCP o leem.
  /// </summary>
  [Authorize(AuthenticationSchemes = McpGatewayAuthorization.JwtScheme)]
  [HttpPost("me/harness-token")]
  public Task<ActionResult<Application.Commands.Auth.HarnessTokenStatusDto>> GenerateHarnessToken(CancellationToken ct)
    => HarnessTokenAsync((userId, projectId) => new Application.Commands.Auth.GenerateHarnessTokenCommand(userId, projectId), ct);

  /// <summary>DELETE /api/users/me/harness-token — revoga o token do harness no projeto do login (RIC-277).</summary>
  [Authorize(AuthenticationSchemes = McpGatewayAuthorization.JwtScheme)]
  [HttpDelete("me/harness-token")]
  public Task<ActionResult<Application.Commands.Auth.HarnessTokenStatusDto>> RevokeHarnessToken(CancellationToken ct)
    => HarnessTokenAsync((userId, projectId) => new Application.Commands.Auth.RevokeHarnessTokenCommand(userId, projectId), ct);

  private async Task<ActionResult<Application.Commands.Auth.HarnessTokenStatusDto>> HarnessTokenAsync(
    Func<string, string?, IRequest<Application.Commands.Auth.HarnessTokenStatusDto>> build,
    CancellationToken ct)
  {
    var callerId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
    if (string.IsNullOrEmpty(callerId))
      return Unauthorized(new { message = "Entre no Portal com o seu usuario para gerar o token do harness." });

    try
    {
      return Ok(await _mediator.Send(build(callerId, GetProjectId()), ct));
    }
    catch (UserNotFoundException)
    {
      return Unauthorized(new { message = "Usuario do token nao existe mais." });
    }
  }

  private string? GetProjectId() => User.GetProjectId();

  private (string ActorId, string ActorEmail) GetActor()
  {
    var id = User.FindFirstValue(ClaimTypes.NameIdentifier)
             ?? User.FindFirstValue("sub")
             ?? "unknown";
    var email = User.FindFirstValue(ClaimTypes.Email)
                ?? User.FindFirstValue("email")
                ?? "unknown";
    return (id, email);
  }
}
