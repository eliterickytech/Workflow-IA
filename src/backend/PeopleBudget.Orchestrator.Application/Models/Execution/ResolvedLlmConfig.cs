using PeopleBudget.Orchestrator.Domain.Aggregates.Agent;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Application.Interfaces.Execution;

namespace PeopleBudget.Orchestrator.Application.Models.Execution;

/// <param name="ModelIsExplicit">
/// True quando o modelo foi ESCOLHIDO — pelo agente ou pelo catalogo do provider — e false
/// quando e o fallback generico do resolvedor (RIC-227, Frente 8).
///
/// <para>Existe porque o fallback e um modelo de API (<c>gpt-4o-mini</c>) e ele estava sendo
/// repassado como <c>--model</c> para a CLI: o provider copilot tinha catalogo vazio, caiu no
/// fallback e a ferramenta respondeu <c>Model "gpt-4o-mini" is not available</c> em tres
/// tentativas seguidas. Sem escolha deliberada, a CLI deve usar o proprio padrao.</para>
/// </param>
public record ResolvedLlmConfig(
  string ApiKey,
  string ModelName,
  string? ProviderBaseUrl,
  string ResolutionTier,
  string? ProviderName = null,
  bool ModelIsExplicit = true);
