using PeopleBudget.Orchestrator.Application.Models.Auth;
namespace PeopleBudget.Orchestrator.Application.Interfaces.Auth;

public interface IPasswordHasher
{
  string Hash(string password);
  bool Verify(string password, string hash);
}
