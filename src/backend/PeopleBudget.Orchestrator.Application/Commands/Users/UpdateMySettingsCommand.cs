using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Application.Commands.Users;

/// <summary>Atualiza a configuracao pessoal (settings) do usuario logado no
/// projeto do token (wizard de onboarding RIC-17).</summary>
public record UpdateMySettingsCommand(
  string UserId,
  UpdateUserSettingsRequest Request,
  string? ProjectId = null) : IRequest<UserSettingsDto>;
