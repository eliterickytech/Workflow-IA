using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Commands.LlmProviders;

/// <summary>
/// Substitui o catalogo de modelos de um provider pelo estado enviado pela tela
/// (RIC-215). E uma operacao de CONJUNTO — e nao um enable/disable por vez — porque
/// a regra "exatamente um padrao" so pode ser avaliada com a lista inteira: trocar o
/// padrao e desabilitar o antigo, item a item, passaria por estados invalidos.
/// </summary>
public record SetLlmProviderModelsCommand(
  string ProviderId,
  IReadOnlyList<LlmModelInput> Models) : IRequest<LlmProviderDto>;

public class SetLlmProviderModelsCommandHandler
  : IRequestHandler<SetLlmProviderModelsCommand, LlmProviderDto>
{
  private readonly IAiProviderRepository _providers;

  public SetLlmProviderModelsCommandHandler(IAiProviderRepository providers)
  {
    _providers = providers;
  }

  public async Task<LlmProviderDto> Handle(SetLlmProviderModelsCommand cmd, CancellationToken ct)
  {
    if (!Guid.TryParse(cmd.ProviderId, out var providerGuid))
      throw new DomainException($"Id de provider invalido: '{cmd.ProviderId}'.");

    var provider = await _providers.GetByIdAsync(new AiProviderId(providerGuid), ct)
      ?? throw new DomainException($"Provider '{cmd.ProviderId}' nao encontrado.");

    var desired = cmd.Models ?? [];
    var named = desired
      .Where(model => !string.IsNullOrWhiteSpace(model.Name))
      .ToList();

    var duplicated = named
      .GroupBy(model => model.Name.Trim(), StringComparer.OrdinalIgnoreCase)
      .FirstOrDefault(group => group.Count() > 1);
    if (duplicated is not null)
      throw new DomainException($"O modelo '{duplicated.Key}' aparece mais de uma vez na lista.");

    if (named.Any(model => model.IsEnabled) && !named.Any(model => model.IsEnabled && model.IsDefault))
      throw new DomainException(
        "Escolha qual modelo habilitado sera o padrao: o provider precisa de exatamente um.");

    if (named.Count(model => model.IsEnabled && model.IsDefault) > 1)
      throw new DomainException("Apenas um modelo pode ser o padrao.");

    foreach (var existing in provider.Models.ToList())
      provider.RemoveModel(existing.Id);

    foreach (var model in named)
      provider.AddModel(
        model.Name,
        model.DisplayName,
        capabilities: null,
        model.MaxTokens,
        model.InputCostPer1MUsd,
        model.OutputCostPer1MUsd,
        model.IsEnabled);

    var chosen = named.FirstOrDefault(model => model.IsEnabled && model.IsDefault);
    if (chosen is not null)
    {
      var target = provider.Models.First(model =>
        string.Equals(model.Name, chosen.Name.Trim(), StringComparison.OrdinalIgnoreCase));
      provider.SetDefaultModel(target.Id);
    }

    await _providers.UpdateAsync(provider, ct);
    return provider.ToDto();
  }
}
