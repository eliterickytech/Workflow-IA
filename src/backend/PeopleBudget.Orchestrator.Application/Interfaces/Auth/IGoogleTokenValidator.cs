using PeopleBudget.Orchestrator.Application.Models.Auth;
namespace PeopleBudget.Orchestrator.Application.Interfaces.Auth;

public interface IGoogleTokenValidator
{
  Task<GoogleUserInfo?> ValidateAsync(string idToken, CancellationToken ct = default);
}
