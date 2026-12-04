using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Application.Models.Cli;

namespace PeopleBudget.Orchestrator.Application.Interfaces.Cli;

/// <summary>
/// Resolve o nome da tool CLI (claude/codex/gemini/copilot) a partir do Id do
/// provider cadastrado. O <b>Id e o contrato</b> entre as camadas (API, SignalR,
/// frontend); o nome da tool e detalhe interno do runtime CLI. Evita que texto
/// de provider atravesse fronteira e quebre por divergencia de nome
/// (ex.: provider "anthropic" x tool "claude").
/// </summary>
public interface ICliToolResolver
{
  /// <summary>Nome da tool CLI do provider informado, ou <c>null</c> quando o
  /// provider nao mapeia para nenhuma CLI conhecida (ex.: provider so de API).</summary>
  Task<string?> ResolveToolNameAsync(AiProviderId providerId, CancellationToken ct = default);
}
