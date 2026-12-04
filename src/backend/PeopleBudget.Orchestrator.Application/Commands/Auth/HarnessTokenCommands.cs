using MediatR;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Commands.Auth;

/// <summary>Situacao do token do harness de um vinculo. Nunca carrega o token.</summary>
/// <param name="ProjectId">Projeto do vinculo.</param>
/// <param name="Email">Login do vinculo nesse projeto.</param>
/// <param name="HasToken">Ha token emitido e nao revogado.</param>
/// <param name="IssuedAt">Quando foi emitido, se conhecido.</param>
public record HarnessTokenStatusDto(string ProjectId, string Email, bool HasToken, DateTime? IssuedAt);

/// <summary>Le a situacao do token do harness do usuario no projeto do token (RIC-277).</summary>
public record GetHarnessTokenStatusQuery(string UserId, string? ProjectId) : IRequest<HarnessTokenStatusDto>;

/// <summary>Emite (ou reemite) o token do harness do usuario no projeto do token (RIC-277).</summary>
public record GenerateHarnessTokenCommand(string UserId, string? ProjectId) : IRequest<HarnessTokenStatusDto>;

/// <summary>Revoga o token do harness do usuario no projeto do token (RIC-277).</summary>
public record RevokeHarnessTokenCommand(string UserId, string? ProjectId) : IRequest<HarnessTokenStatusDto>;

/// <summary>
/// Handlers do token do harness. O vinculo e sempre o do PROPRIO usuario no projeto do token
/// dele: ninguem gera ou revoga o token de outra pessoa, nem de outro projeto.
/// </summary>
public sealed class HarnessTokenHandlers :
  IRequestHandler<GetHarnessTokenStatusQuery, HarnessTokenStatusDto>,
  IRequestHandler<GenerateHarnessTokenCommand, HarnessTokenStatusDto>,
  IRequestHandler<RevokeHarnessTokenCommand, HarnessTokenStatusDto>
{
  private readonly IUserRepository _userRepository;
  private readonly HarnessTokenIssuer _issuer;
  private readonly Interfaces.Materialization.IHarnessTokenFile? _tokenFile;

  public HarnessTokenHandlers(
    IUserRepository userRepository,
    HarnessTokenIssuer issuer,
    Interfaces.Materialization.IHarnessTokenFile? tokenFile = null)
  {
    _tokenFile = tokenFile;
    _userRepository = userRepository;
    _issuer = issuer;
  }

  public async Task<HarnessTokenStatusDto> Handle(GetHarnessTokenStatusQuery query, CancellationToken ct)
  {
    var (_, membership) = await LoadAsync(query.UserId, query.ProjectId, ct);
    return Status(membership);
  }

  public async Task<HarnessTokenStatusDto> Handle(GenerateHarnessTokenCommand command, CancellationToken ct)
  {
    var (user, membership) = await LoadAsync(command.UserId, command.ProjectId, ct);
    await _issuer.IssueAsync(user, membership, ct);
    await _userRepository.UpdateAsync(user, ct);
    return Status(membership);
  }

  public async Task<HarnessTokenStatusDto> Handle(RevokeHarnessTokenCommand command, CancellationToken ct)
  {
    var (user, membership) = await LoadAsync(command.UserId, command.ProjectId, ct);
    membership.SetApiToken(null);
    await _userRepository.UpdateAsync(user, ct);
    if (_tokenFile is not null)
      await _tokenFile.RemoveAsync(membership.ProjectId.Value, membership.Email, ct);
    return Status(membership);
  }

  /// <summary>
  /// Vinculo do usuario no projeto pedido. Projeto ausente ou sem vinculo e erro: cair no
  /// primeiro vinculo daria a pessoa o token de um projeto que ela nao escolheu.
  /// </summary>
  private async Task<(User User, UserProjectMembership Membership)> LoadAsync(
    string userIdRaw, string? projectIdRaw, CancellationToken ct)
  {
    UserId userId;
    try
    {
      userId = UserId.FromString(userIdRaw);
    }
    catch (FormatException)
    {
      throw new UserNotFoundException(userIdRaw);
    }

    var user = await _userRepository.GetByIdAsync(userId, ct)
      ?? throw new UserNotFoundException(userIdRaw);

    if (!Guid.TryParse(projectIdRaw, out var projectGuid))
      throw new DomainException("O token nao informa o projeto. Entre no Portal pelo projeto em que vai trabalhar.");

    var membership = user.MembershipByProject(new ProjectId(projectGuid))
      ?? throw new DomainException("Voce nao tem vinculo com este projeto.");

    return (user, membership);
  }

  private static HarnessTokenStatusDto Status(UserProjectMembership membership)
    => new(
      membership.ProjectId.Value.ToString(),
      membership.Email,
      !string.IsNullOrWhiteSpace(membership.ApiTokenProtected),
      membership.ApiTokenIssuedAt);
}
