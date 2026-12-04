using PeopleBudget.Orchestrator.Domain.SeedWork;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.AiProvider;

public class AiModel : Entity<AiModelId>
{
  public AiProviderId AiProviderId { get; private set; }
  public string Name { get; private set; } = default!;
  public string DisplayName { get; private set; } = default!;
  public List<string> Capabilities { get; private set; } = new();
  public int? MaxTokens { get; private set; }
  public bool IsDefault { get; private set; }

  /// <summary>
  /// Modelo liberado para uso (RIC-215). Desabilitar tira o modelo da escolha sem
  /// apagar historico de custo — documentos anteriores ao campo sao backfillados
  /// como habilitados pela M173, para nao sumirem da lista ao subir a versao.
  /// </summary>
  public bool IsEnabled { get; private set; } = true;

  /// <summary>Preco de input em USD por 1 milhao de tokens (referencia: claude.com/pricing).</summary>
  public decimal? InputCostPer1MUsd { get; private set; }

  /// <summary>Preco de output em USD por 1 milhao de tokens.</summary>
  public decimal? OutputCostPer1MUsd { get; private set; }

  internal AiModel(
    AiModelId id,
    AiProviderId aiProviderId,
    string name,
    string displayName,
    IEnumerable<string>? capabilities,
    int? maxTokens,
    bool isDefault,
    decimal? inputCostPer1MUsd = null,
    decimal? outputCostPer1MUsd = null,
    bool isEnabled = true)
  {
    IsEnabled = isEnabled;
    Id = id;
    AiProviderId = aiProviderId;
    Name = name;
    DisplayName = displayName;
    Capabilities = capabilities?
      .Where(capability => !string.IsNullOrWhiteSpace(capability))
      .Select(capability => capability.Trim())
      .Distinct(StringComparer.OrdinalIgnoreCase)
      .ToList()
      ?? new List<string>();
    MaxTokens = maxTokens;
    IsDefault = isDefault;
    InputCostPer1MUsd = inputCostPer1MUsd;
    OutputCostPer1MUsd = outputCostPer1MUsd;
  }

  private AiModel() { }

  internal void SetDefault(bool isDefault)
  {
    IsDefault = isDefault;
  }

  internal void SetEnabled(bool isEnabled)
  {
    IsEnabled = isEnabled;
  }

  internal void UpdateCatalogData(
    string displayName,
    IEnumerable<string>? capabilities,
    int? maxTokens,
    decimal? inputCostPer1MUsd,
    decimal? outputCostPer1MUsd)
  {
    DisplayName = string.IsNullOrWhiteSpace(displayName) ? Name : displayName.Trim();
    Capabilities = capabilities?
      .Where(capability => !string.IsNullOrWhiteSpace(capability))
      .Select(capability => capability.Trim())
      .Distinct(StringComparer.OrdinalIgnoreCase)
      .ToList()
      ?? new List<string>();
    MaxTokens = maxTokens;
    InputCostPer1MUsd = inputCostPer1MUsd;
    OutputCostPer1MUsd = outputCostPer1MUsd;
  }
}
