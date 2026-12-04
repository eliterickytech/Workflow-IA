namespace PeopleBudget.Orchestrator.Application.Interfaces.Agents;

/// <summary>
/// Resolve um identificador logico de agente (vindo do hook Python no formato
/// snake_case com tier suffix, ex.: "expert_developer_basic") para o
/// <see cref="System.Guid"/> do agente cadastrado na collection `agents`
/// (FK) + o nome canonico (PascalCase, ex.: "ExpertDeveloper").
///
/// Resolucao tolerante:
///   1. Guid valido         -> lookup por _id
///   2. Match exato por name -> Guid + name canonico
///   3. Strip de tier suffix (_basic|_middle|_sdd_simple) + snake_to_pascal
///      -> match case-insensitive por name
///
/// Quando nao resolve, retorna (null, input) — preserva o que o operador
/// passou para nao perder rastreabilidade.
/// </summary>
public interface IAgentResolver
{
  Task<(Guid? AgentId, string AgentName)> ResolveAsync(string input, CancellationToken ct = default);
}
