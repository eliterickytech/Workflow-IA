using PeopleBudget.Orchestrator.Application.Models.Integrations;
namespace PeopleBudget.Orchestrator.Application.Interfaces.Integrations;

/// <summary>Credencial PESSOAL de Jira do usuario logado (RIC-196): a mesma
/// fonte do teste de conexao e dos refinamentos (users.projects[].settings.
/// tracker, PAT cifrado). Null quando nao ha usuario na chamada ou o usuario
/// nao cadastrou tracker Jira — o consumidor cai no fallback (registro MCP
/// jira -> config -> env). Opcional por design: hosts sem usuario (pb-mcp
/// standalone) simplesmente nao registram a implementacao.</summary>
public interface ICallerJiraTrackerCredentials
{
  Task<CallerJiraTrackerCredential?> GetForCurrentUserAsync(CancellationToken ct = default);
}
