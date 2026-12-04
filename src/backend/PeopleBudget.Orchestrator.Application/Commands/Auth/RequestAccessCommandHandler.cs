using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Application.Commands.Auth;

/// <summary>
/// Auto-cadastro publico (tela "Solicitar acesso"). Cria a pessoa + vinculo de
/// projeto ATIVO porem PENDENTE DE LIBERACAO (IsPendingRelease=true) e SEM
/// credenciais — um administrador libera depois e define role/squad. Enquanto
/// pendente/sem senha, o login e recusado (o
/// <see cref="Commands.Auth.LoginCommandHandler"/> ja trata ambos os casos).
/// </summary>
public class RequestAccessCommandHandler : IRequestHandler<RequestAccessCommand, RequestAccessResult>
{
  private readonly IUserRepository _userRepository;
  private readonly IProjectRepository _projectRepository;

  public RequestAccessCommandHandler(
    IUserRepository userRepository,
    IProjectRepository projectRepository)
  {
    _userRepository = userRepository;
    _projectRepository = projectRepository;
  }

  public async Task<RequestAccessResult> Handle(RequestAccessCommand command, CancellationToken ct)
  {
    var req = command.Request;

    var email = (req.Email ?? string.Empty).Trim().ToLowerInvariant();
    var displayName = (req.DisplayName ?? string.Empty).Trim();
    if (string.IsNullOrWhiteSpace(email))
      throw new ArgumentException("E-mail e obrigatorio.", nameof(req.Email));
    if (string.IsNullOrWhiteSpace(displayName))
      throw new ArgumentException("Nome e obrigatorio.", nameof(req.DisplayName));

    var existing = await _userRepository.GetByEmailAsync(email, ct);
    if (existing is not null)
      throw new DuplicateEmailException(email);

    var projects = await _projectRepository.GetAllAsync(ct);
    var project = projects.FirstOrDefault(p => p.IsActive) ?? projects.FirstOrDefault()
      ?? throw new DomainException("Nenhum projeto cadastrado para vincular a solicitacao.");

    var membership = UserProjectMembership.Create(
      project.Id, email, null, null, displayName, isPendingRelease: true);

    var user = User.CreateWithMembership(membership);
    await _userRepository.AddAsync(user, ct);

    return new RequestAccessResult(membership.Email, membership.DisplayName);
  }
}
