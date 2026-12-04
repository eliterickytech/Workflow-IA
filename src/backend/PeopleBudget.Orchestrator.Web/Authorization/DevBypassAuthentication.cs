using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PeopleBudget.Orchestrator.Application.Authorization;

namespace PeopleBudget.Orchestrator.Web.Authorization;

/// <summary>
/// Configuracao do bypass de autenticacao para DESENVOLVIMENTO (RIC-266).
///
/// <para>Vive em <c>Web</c> porque os DOIS hosts a usam: a API principal e a
/// <c>RAG.Api</c>. Duas copias divergiriam, e o dia em que uma fosse desligada e a
/// outra nao, metade das telas pararia sem explicacao aparente.</para>
///
/// <para>Enquanto ligado, a API aceita qualquer requisicao como se viesse do usuario descrito
/// aqui. Os <c>[Authorize]</c> dos controllers continuam onde estao: o que muda e o esquema que
/// responde por eles. Isso e deliberado — desligar o bypass e mudar UMA chave, e nao desfazer
/// edicao espalhada por dezenas de arquivos.</para>
///
/// <para><b>A identidade importa.</b> Os endpoints nao so exigem token: eles LEEM quem e o
/// usuario para resolver escopo de projeto, perfil de acesso e autoria de registro. Apontar isto
/// para o admin canonico nao e neutro — ja quebrou a criacao de atividade antes, porque o usuario
/// da sessao do Portal nao e o admin. Para exercitar um fluxo real, preencha
/// <see cref="UserId"/> com o id de um usuario de verdade.</para>
/// </summary>
/// <remarks>
/// Vizinho disto, e pela mesma razao: a validacao de token nos dois hosts usa
/// <c>RequireExpirationTime = false</c> (RIC-267). O default do .NET recusa token sem claim
/// <c>exp</c> mesmo com <c>ValidateLifetime</c> ligado, e a credencial que o hook e o chat leem do
/// perfil local e PERPETUA por decisao: eles rodam fora de qualquer sessao e nao teriam a
/// quem pedir renovacao. Token COM <c>exp</c> — o da sessao do Portal — continua sendo validado e
/// expirando na hora certa.
/// </remarks>
public sealed class DevAuthOptions
{
  public const string SectionName = "DevAuth";

  /// <summary>Liga o bypass. Default <c>false</c>: quem quiser precisa pedir.</summary>
  public bool Enabled { get; set; }

  /// <summary>Id do usuario personificado (claim NameIdentifier). Vazio = Guid vazio, que
  /// resolve escopo nenhum — util so para endpoint que nao depende de usuario.</summary>
  public string UserId { get; set; } = string.Empty;

  public string Email { get; set; } = "dev@local";

  public string DisplayName { get; set; } = "Desenvolvimento";

  public string Role { get; set; } = "Administrador";

  /// <summary>Projeto ativo. Vazio = sem projeto, e todo endpoint por projeto devolve vazio.</summary>
  public string ProjectId { get; set; } = string.Empty;

  /// <summary>Administrador Global enxerga todos os projetos e todas as areas.</summary>
  public bool GlobalAdmin { get; set; } = true;

  /// <summary>Perfil de acesso (RBAC). Vazio com <see cref="GlobalAdmin"/> ligado ja libera tudo.</summary>
  public string Profile { get; set; } = string.Empty;
}

/// <summary>
/// Esquema que autentica TODA requisicao como o usuario de <see cref="DevAuthOptions"/>.
///
/// <para>Existe para tirar o Bearer do caminho enquanto o fluxo de token e retrabalhado. Nao ha
/// validacao, nao ha expiracao e nao ha assinatura: qualquer um que alcance a porta da API entra
/// como esse usuario. Por isso o registro so acontece fora de Production, e a subida grita no
/// log — bypass silencioso e como nao ter autenticacao e nao saber.</para>
/// </summary>
public sealed class DevBypassAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
  public const string SchemeName = "DevBypass";

  private readonly DevAuthOptions _dev;

  public DevBypassAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IOptions<DevAuthOptions> dev)
    : base(options, logger, encoder)
  {
    _dev = dev.Value;
  }

  protected override Task<AuthenticateResult> HandleAuthenticateAsync()
  {
    var claims = new List<Claim>
    {
      new(ClaimTypes.NameIdentifier, _dev.UserId),
      new(ClaimTypes.Email, _dev.Email),
      new(ClaimTypes.Name, _dev.DisplayName),
      new(ClaimTypes.Role, _dev.Role),
      new("scope", "orchestrator:full")
    };

    if (!string.IsNullOrWhiteSpace(_dev.ProjectId))
      claims.Add(new Claim("projectId", _dev.ProjectId));

    if (_dev.GlobalAdmin)
      claims.Add(new Claim("globalAdmin", "true"));

    if (!string.IsNullOrWhiteSpace(_dev.Profile))
      claims.Add(new Claim(ProfileResolver.ProfileClaimType, _dev.Profile));

    var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, SchemeName));
    return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, SchemeName)));
  }
}

/// <summary>
/// Esquema padrao quando o bypass esta ligado (RIC-277): quem manda Bearer entra com a propria
/// identidade; quem nao manda entra como o usuario ficticio do bypass.
///
/// <para>Com o bypass puro, o login do Portal era inutil: a API ignorava o token e respondia
/// <c>/api/users/me</c> como o usuario ficticio, que nao tem id. O Portal recebia 401, apagava o
/// token e voltava para a tela de login - um laco sem saida para quem queria entrar com o proprio
/// usuario (e so com ele se gera o token do harness).</para>
///
/// <para>Token invalido com Bearer presente falha como falharia sem bypass: cair no usuario
/// ficticio esconderia um token errado atras de um acesso que parece funcionar.</para>
/// </summary>
public static class DevAuthSchemeSelector
{
  public const string SchemeName = "DevBypassOrBearer";

  /// <summary>Escolhe o esquema da requisicao: JwtBearer se ha token, senao o bypass.</summary>
  /// <param name="context">Requisicao.</param>
  /// <param name="bearerScheme">Nome do esquema JwtBearer.</param>
  public static string Select(Microsoft.AspNetCore.Http.HttpContext context, string bearerScheme)
  {
    var authorization = context.Request.Headers.Authorization.ToString();
    var hasBearer = authorization.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
      && authorization.Length > "Bearer ".Length;
    var hasQueryToken = !string.IsNullOrEmpty(context.Request.Query["access_token"]);

    return hasBearer || hasQueryToken ? bearerScheme : DevBypassAuthenticationHandler.SchemeName;
  }
}
