using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;

namespace PeopleBudget.Orchestrator.Application.Models.Cli;

/// <summary>Uma LLM LIBERADA a um usuario: o vinculo em
/// <c>users.projects[].llmProviders[]</c> cruzado com o catalogo de providers.</summary>
/// <param name="ProviderId">FK para <c>llm_providers._id</c>.</param>
/// <param name="ProviderName">Nome do provider no catalogo (ex.: <c>github</c>).</param>
/// <param name="CliTool">Ferramenta de CLI correspondente (ex.: <c>copilot</c>); null quando
/// o provider nao mapeia para nenhuma CLI conhecida (provider API-only).</param>
public sealed record LlmGrant(AiProviderId ProviderId, string ProviderName, string? CliTool);
