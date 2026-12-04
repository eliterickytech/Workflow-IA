using PeopleBudget.Orchestrator.Application.Interfaces.Auth;
namespace PeopleBudget.Orchestrator.Application.Models.Auth;

public record GoogleUserInfo(string GoogleId, string Email, string Name);
