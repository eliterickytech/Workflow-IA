using PeopleBudget.Orchestrator.Application.Commands.LlmProviders;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using ProviderAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.AiProvider.AiProvider;

namespace PeopleBudget.Orchestrator.Application.UnitTests.LlmProviders;

/// <summary>
/// RIC-215: a tela envia o CONJUNTO de modelos, e nao um enable/disable por vez —
/// so com a lista inteira da para validar "exatamente um padrao" sem passar por
/// estados invalidos no meio da edicao.
/// </summary>
public class SetLlmProviderModelsCommandHandlerTests
{
  private readonly IAiProviderRepository _providers = Substitute.For<IAiProviderRepository>();

  private ProviderAggregate HaveProvider()
  {
    var provider = ProviderAggregate.Create("anthropic", null, isDefault: true);
    _providers.GetByIdAsync(Arg.Any<AiProviderId>(), Arg.Any<CancellationToken>()).Returns(provider);
    return provider;
  }

  private SetLlmProviderModelsCommandHandler NewHandler() => new(_providers);

  private static SetLlmProviderModelsCommand Command(ProviderAggregate provider, params LlmModelInput[] models)
    => new(provider.Id.Value.ToString(), models);

  [Fact]
  public async Task ReplacesCatalogAndElectsTheChosenDefault()
  {
    var provider = HaveProvider();

    var dto = await NewHandler().Handle(
      Command(provider,
        new LlmModelInput("claude-opus-4-8", "Claude Opus 4.8"),
        new LlmModelInput("claude-sonnet-4-5", "Claude Sonnet 4.5", IsDefault: true)),
      CancellationToken.None);

    Assert.Equal(2, dto.Models.Count);
    var chosen = Assert.Single(dto.Models, m => m.IsDefault);
    Assert.Equal("claude-sonnet-4-5", chosen.Name);
    await _providers.Received(1).UpdateAsync(provider, Arg.Any<CancellationToken>());
  }

  /// <summary>A regra que o operador pediu: nao da para salvar sem padrao.</summary>
  [Fact]
  public async Task EnabledModelsWithoutDefault_IsRejected()
  {
    var provider = HaveProvider();

    var ex = await Assert.ThrowsAsync<DomainException>(() => NewHandler().Handle(
      Command(provider, new LlmModelInput("claude-opus-4-8")), CancellationToken.None));

    Assert.Contains("padrao", ex.Message);
    await _providers.DidNotReceiveWithAnyArgs().UpdateAsync(default!, default);
  }

  [Fact]
  public async Task TwoDefaults_IsRejected()
  {
    var provider = HaveProvider();

    var ex = await Assert.ThrowsAsync<DomainException>(() => NewHandler().Handle(
      Command(provider,
        new LlmModelInput("a", IsDefault: true),
        new LlmModelInput("b", IsDefault: true)),
      CancellationToken.None));

    Assert.Contains("Apenas um", ex.Message);
  }

  [Fact]
  public async Task DuplicatedName_IsRejected()
  {
    var provider = HaveProvider();

    var ex = await Assert.ThrowsAsync<DomainException>(() => NewHandler().Handle(
      Command(provider,
        new LlmModelInput("claude-opus-4-8", IsDefault: true),
        new LlmModelInput("CLAUDE-OPUS-4-8")),
      CancellationToken.None));

    Assert.Contains("mais de uma vez", ex.Message);
  }

  /// <summary>Modelo desabilitado nao entra na conta do padrao: da para deixar um
  /// modelo cadastrado e fora de uso sem quebrar a regra.</summary>
  [Fact]
  public async Task DisabledModelsAreKeptButDoNotCountAsDefault()
  {
    var provider = HaveProvider();

    var dto = await NewHandler().Handle(
      Command(provider,
        new LlmModelInput("claude-opus-4-8", IsDefault: true),
        new LlmModelInput("claude-haiku-4-5", IsEnabled: false)),
      CancellationToken.None);

    Assert.Equal(2, dto.Models.Count);
    Assert.Single(dto.Models, m => m.IsDefault);
    var haiku = Assert.Single(dto.Models, m => m.Name == "claude-haiku-4-5");
    Assert.False(haiku.IsEnabled);
    Assert.False(haiku.IsDefault);
  }

  [Fact]
  public async Task EmptyList_ClearsTheCatalog()
  {
    var provider = HaveProvider();
    provider.AddModel("claude-opus-4-8");

    var dto = await NewHandler().Handle(Command(provider), CancellationToken.None);

    Assert.Empty(dto.Models);
  }

  [Fact]
  public async Task UnknownProvider_IsRejected()
  {
    _providers.GetByIdAsync(Arg.Any<AiProviderId>(), Arg.Any<CancellationToken>())
      .Returns((ProviderAggregate?)null);

    await Assert.ThrowsAsync<DomainException>(() => NewHandler().Handle(
      new SetLlmProviderModelsCommand(Guid.NewGuid().ToString(), []), CancellationToken.None));
  }
}
