using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Aggregates.AiProvider;

namespace PeopleBudget.Orchestrator.Application.Mappings;

/// <summary>Projecao do catalogo de provedores LLM, incluindo os modelos (RIC-215).</summary>
public static class LlmProviderMappings
{
  public static LlmProviderDto ToDto(this AiProvider provider) => new(
    provider.Id.Value.ToString(),
    provider.Name,
    string.IsNullOrWhiteSpace(provider.DisplayName) ? provider.Name : provider.DisplayName!,
    provider.Icon,
    provider.Color,
    provider.Models.Select(ToDto).ToList());

  public static LlmModelDto ToDto(this AiModel model) => new(
    model.Id.Value.ToString(),
    model.Name,
    model.DisplayName,
    model.IsEnabled,
    model.IsDefault,
    model.MaxTokens,
    model.InputCostPer1MUsd,
    model.OutputCostPer1MUsd);
}
