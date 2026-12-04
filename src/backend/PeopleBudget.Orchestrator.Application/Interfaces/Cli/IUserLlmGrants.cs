using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Application.Models.Cli;

namespace PeopleBudget.Orchestrator.Application.Interfaces.Cli;

/// <summary>
/// Fonte unica das LLMs LIBERADAS a um usuario. A concessao vive em
/// <c>users.projects[].llmProviders[]</c> e e escrita pelo admin na tela de Usuarios
/// (RIC-149) ou pelo proprio usuario em Configuracao pessoal — NUNCA por um probe ou por uma
/// varredura de maquina.
///
/// <para>Existe porque a regra estava replicada e furada: a tela de Provedores criava o
/// vinculo sozinha ao sondar, e a descoberta de caminhos sondava as 4 CLIs para qualquer
/// usuario. Quem precisa saber "quais LLMs esta pessoa pode usar" pergunta aqui.</para>
/// </summary>
public interface IUserLlmGrants
{
  /// <summary>LLMs liberadas ao usuario informado, no escopo do projeto.</summary>
  Task<IReadOnlyList<LlmGrant>> ForUserAsync(
    Guid userId, Guid? projectId, CancellationToken ct = default);

  /// <summary>LLMs liberadas ao usuario autenticado. Vazio quando nao ha usuario.</summary>
  Task<IReadOnlyList<LlmGrant>> ForCurrentUserAsync(
    Guid? projectId, CancellationToken ct = default);

  /// <summary>Nomes das CLIs liberadas ao usuario autenticado (ex.: <c>copilot</c>).
  /// Atalho para filtros por ferramenta.</summary>
  Task<IReadOnlySet<string>> CliToolsForCurrentUserAsync(
    Guid? projectId, CancellationToken ct = default);
}
