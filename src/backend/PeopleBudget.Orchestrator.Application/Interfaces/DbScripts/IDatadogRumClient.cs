using System.Text.Json;

namespace PeopleBudget.Orchestrator.Application.Interfaces.DbScripts;

/// <summary>Leitura RUM pelo mesmo MCP e resolvedor de credenciais pessoais usados pelos agentes.</summary>
public interface IDatadogRumClient
{
  Task EnsureReadyAsync(Guid userId, Guid projectId, CancellationToken ct);
  Task<JsonElement> CallAsync(Guid userId, Guid projectId, string tool,
    Dictionary<string, object> arguments, CancellationToken ct);
}
