using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Models.Integrations;

namespace PeopleBudget.Orchestrator.Application.Interfaces.Integrations;

/// <summary>Faz um handshake leve e autenticado com o tracker/repositorio para
/// validar as credenciais informadas no wizard (RIC-17). Best-effort: nunca
/// lanca por credencial invalida — retorna <see cref="TestConnectionResult.Ok"/>=false.</summary>
public interface IConnectionTester
{
  Task<TestConnectionResult> TestAsync(ConnectionTestInput input, CancellationToken ct);
}
