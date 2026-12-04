using PeopleBudget.Orchestrator.Application.Authorization;
using PeopleBudget.Orchestrator.Application.Interfaces.Auth;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Application.Interfaces.Security;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Application.Commands.Auth;

/// <summary>
/// Emite o token do harness de UM vinculo (pessoa x projeto) e o guarda cifrado nele (RIC-277).
///
/// <para>E o token que o harness aberto a mao usa: a sincronizacao o grava no perfil local do usuario,
/// onde os hooks, o <c>track_activity</c> e a ponte MCP o consultam. Carrega o projeto do vinculo, entao cada
/// sessao do harness enxerga so o projeto do token.</para>
///
/// <para>Uma fonte so para as tres pontas que emitem: login por senha, login pelo Google e o
/// botao "Token do harness" do Portal. Ate a RIC-277 so o login por senha emitia, e o login pelo
/// Google deixava a pessoa sem token nenhum.</para>
///
/// <para>Sem validade (<c>neverExpires</c>) de proposito: a pessoa gera uma vez e esquece. O
/// controle e a revogacao, pelo botao ou pela troca de senha, que ja apaga o token.</para>
/// </summary>
public sealed class HarnessTokenIssuer
{
  private readonly IJwtTokenService _jwtTokenService;
  private readonly ISecretProtector _secretProtector;
  private readonly IRoleRepository _roleRepository;
  private readonly Interfaces.Materialization.IHarnessTokenFile? _tokenFile;

  public HarnessTokenIssuer(
    IJwtTokenService jwtTokenService,
    ISecretProtector secretProtector,
    IRoleRepository roleRepository,
    Interfaces.Materialization.IHarnessTokenFile? tokenFile = null)
  {
    _tokenFile = tokenFile;
    _jwtTokenService = jwtTokenService;
    _secretProtector = secretProtector;
    _roleRepository = roleRepository;
  }

  /// <summary>Emite, grava no vinculo e no perfil local. Quem chama persiste o usuario.</summary>
  /// <param name="user">Dono do vinculo.</param>
  /// <param name="membership">Vinculo com o projeto.</param>
  /// <param name="ct">Cancelamento.</param>
  public async Task IssueAsync(User user, UserProjectMembership membership, CancellationToken ct)
  {
    var roleMap = (await _roleRepository.ListAsync(null, ct)).ToDictionary(r => r.Id.Value);
    var profile = ProfileResolver.Resolve(membership.RoleIds.Select(id =>
      roleMap.TryGetValue(id.Value, out var role) ? ProfileResolver.ProfileOf(role) : null));
    var isGlobalAdmin = user.ComputeIsGlobalAdmin(roleMap);
    var isAdmin = profile == ERbacProfile.Administrator;

    var raw = _jwtTokenService.GenerateToken(
      user.Id.Value.ToString(),
      membership.Email,
      membership.DisplayName,
      (isAdmin || isGlobalAdmin) ? "admin" : "user",
      membership.ProjectId.Value.ToString(),
      isGlobalAdmin,
      profile is null ? null : ProfileResolver.ToCode(profile.Value),
      neverExpires: true);
    membership.SetApiToken(_secretProtector.Protect(raw), HarnessTokenHash.Of(raw));

    if (_tokenFile is not null && membership.ApiTokenProtected is { } token)
      await _tokenFile.WriteAsync(membership.ProjectId.Value, membership.Email, token, ct);
  }
}
