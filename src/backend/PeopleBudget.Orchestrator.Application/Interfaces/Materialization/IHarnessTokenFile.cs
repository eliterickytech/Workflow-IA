namespace PeopleBudget.Orchestrator.Application.Interfaces.Materialization;

/// <summary>Materializa a credencial ativa do harness no perfil local do usuario.</summary>
public interface IHarnessTokenFile
{
  Task<string?> WriteAsync(Guid projectId, string login, string protectedToken, CancellationToken ct = default);
  Task<string?> RemoveAsync(Guid projectId, string login, CancellationToken ct = default);
}
