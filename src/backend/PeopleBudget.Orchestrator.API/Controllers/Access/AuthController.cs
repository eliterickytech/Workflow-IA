using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using PeopleBudget.Orchestrator.Web.Extensions;
using PeopleBudget.Orchestrator.Application.Commands.Auth;
using PeopleBudget.Orchestrator.Application.Queries.Auth;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Web.Configuration;
using PeopleBudget.Orchestrator.Web.Configuration;

namespace PeopleBudget.Orchestrator.API.Controllers.Access;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
  private readonly JwtSettings _settings;
  private readonly IMediator _mediator;

  public AuthController(IOptions<JwtSettings> settings, IMediator mediator)
  {
    _settings = settings.Value;
    _mediator = mediator;
  }

  /// <summary>
  /// Login com usuario + senha cadastrados no banco.
  /// Retorna JWT com expiracao para uso nas APIs subsequentes.
  /// </summary>
  [HttpPost("login")]
  public async Task<ActionResult<LoginResponse>> Login(
    [FromBody] LoginRequest request,
    CancellationToken ct)
  {
    if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password))
      return BadRequest(new { message = "Email and password are required." });

    try
    {
      var response = await _mediator.Send(new LoginCommand(request), ct);
      return Ok(response);
    }
    catch (InvalidCredentialsException)
    {
      return Unauthorized(new { message = "Invalid credentials." });
    }
  }

  /// <summary>
  /// Login com Google Sign-In (ID token). Valida o token, restringe ao dominio
  /// corporativo e emite o mesmo JWT do login local. Contas novas sao provisionadas
  /// inativas (403 PendingActivation) ate um admin ativar.
  /// </summary>
  [HttpPost("google")]
  public async Task<ActionResult<LoginResponse>> Google(
    [FromBody] GoogleLoginRequest request,
    CancellationToken ct)
  {
    if (string.IsNullOrWhiteSpace(request.IdToken))
      return BadRequest(new { message = "idToken is required." });

    try
    {
      var response = await _mediator.Send(new GoogleLoginCommand(request), ct);
      return Ok(response);
    }
    catch (AccountPendingActivationException ex)
    {
      return StatusCode(403, new { type = "PendingActivation", message = ex.Message });
    }
    catch (InvalidCredentialsException)
    {
      return Unauthorized(new { message = "Nao foi possivel validar o login com Google." });
    }
  }

  /// <summary>
  /// Troca o projeto ativo da sessao SEM novo login: re-emite o JWT com o projeto
  /// alvo. So aceita projetos onde o usuario tem vinculo ativo/liberado (o escopo
  /// nunca e ampliado por esta operacao).
  /// </summary>
  [Authorize]
  [HttpPost("switch-area")]
  public async Task<ActionResult<LoginResponse>> SwitchArea(
    [FromBody] SwitchAreaRequest request,
    CancellationToken ct)
  {
    if (request is null || request.ProjectId == Guid.Empty)
      return BadRequest(new { message = "projectId e obrigatorio." });

    if (!Guid.TryParse(User.GetUserId(), out var userId))
      return Unauthorized(new { message = "Usuario nao autenticado." });

    try
    {
      var response = await _mediator.Send(new SwitchAreaCommand(userId, request.ProjectId), ct);
      return Ok(response);
    }
    catch (ProjectAccessDeniedException ex)
    {
      return BadRequest(new { message = ex.Message });
    }
  }

  /// <summary>
  /// Auto-cadastro publico ("Solicitar acesso"). Cria a pessoa como INATIVA
  /// (ativo=false) e sem credenciais, aguardando ativacao por um administrador
  /// (que definira role/squad e a senha). Nao autentica ninguem.
  /// </summary>
  [AllowAnonymous]
  [HttpPost("request-access")]
  public async Task<ActionResult<RequestAccessResult>> RequestAccess(
    [FromBody] RequestAccessRequest request,
    CancellationToken ct)
  {
    if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.DisplayName))
      return BadRequest(new { message = "Nome e e-mail sao obrigatorios." });

    try
    {
      var result = await _mediator.Send(new RequestAccessCommand(request), ct);
      return StatusCode(202, result);
    }
    catch (DuplicateEmailException ex) { return Conflict(new { message = ex.Message }); }
    catch (DomainException ex) { return UnprocessableEntity(new { message = ex.Message }); }
    catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
  }

  /// <summary>
  /// Info do token de primeiro acesso (tela "Definir senha"): para quem e a
  /// senha. Publico. 404 se token invalido/expirado.
  /// </summary>
  [AllowAnonymous]
  [HttpGet("password-setup")]
  public async Task<ActionResult<PasswordSetupInfoDto>> GetPasswordSetupInfo(
    [FromQuery] string token,
    CancellationToken ct)
  {
    try
    {
      var info = await _mediator.Send(new ValidatePasswordSetupTokenQuery(token), ct);
      return Ok(info);
    }
    catch (InvalidPasswordSetupTokenException ex) { return NotFound(new { message = ex.Message }); }
  }

  /// <summary>
  /// Define a senha no primeiro acesso via token do e-mail. Publico. Conclui o
  /// primeiro acesso (grava senha, ativa a conta, limpa o token).
  /// </summary>
  [AllowAnonymous]
  [HttpPost("password-setup")]
  public async Task<ActionResult<PasswordSetupInfoDto>> SetPassword(
    [FromBody] SetPasswordRequest request,
    CancellationToken ct)
  {
    try
    {
      var info = await _mediator.Send(new SetPasswordCommand(request), ct);
      return Ok(info);
    }
    catch (InvalidPasswordSetupTokenException ex) { return NotFound(new { message = ex.Message }); }
    catch (WeakPasswordException ex) { return BadRequest(new { message = ex.Message }); }
  }

  [HttpPost("token")]
  public ActionResult<TokenResponse> GenerateToken([FromBody] TokenRequest request)
  {
    if (string.IsNullOrWhiteSpace(request.ApiKey))
      return BadRequest(new { message = "ApiKey is required." });

    var configuredKey = _settings.Secret;
    if (string.IsNullOrEmpty(configuredKey))
      return StatusCode(503, new { message = "JWT not configured." });

    if (request.ApiKey != configuredKey)
      return Unauthorized(new { message = "Invalid API key." });

    var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(configuredKey));
    var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

    var claims = new[]
    {
      new Claim(ClaimTypes.Name, request.ClientId ?? "orchestrator-client"),
      new Claim(ClaimTypes.Role, "api-user"),
      new Claim("scope", "orchestrator:full")
    };

    var token = new JwtSecurityToken(
      issuer: _settings.Issuer,
      audience: _settings.Audience,
      claims: claims,
      expires: DateTime.UtcNow.AddMinutes(_settings.ExpirationMinutes),
      signingCredentials: credentials);

    return Ok(new TokenResponse(
      new JwtSecurityTokenHandler().WriteToken(token),
      _settings.ExpirationMinutes * 60));
  }
}

public record TokenRequest(string ApiKey, string? ClientId = null);
public record TokenResponse(string AccessToken, int ExpiresIn);
public record SwitchAreaRequest(Guid ProjectId);
