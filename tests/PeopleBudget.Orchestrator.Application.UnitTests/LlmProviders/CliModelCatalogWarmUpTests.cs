using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Interfaces.Notifications;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using AiProviderAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.AiProvider.AiProvider;

namespace PeopleBudget.Orchestrator.Application.UnitTests.LlmProviders;

/// <summary>
/// Cobre o aquecimento do cache no start do worker: sonda o modelo PADRAO de cada provider
/// que mapeia para uma CLI, e ignora quem nao tem CLI ou nao tem modelo — sondar o que a
/// execucao nunca vai usar so gastaria turno de ferramenta.
///
/// <para>Quando a CLI recusa o padrao, os demais modelos habilitados sao sondados (<c>auto</c>
/// na frente) e o primeiro aceito vira o padrao, persistido e avisado no sino; sem candidato
/// aceito, nada muda.</para>
/// </summary>
public class CliModelCatalogWarmUpTests
{
  private readonly IAiProviderRepository _providers = Substitute.For<IAiProviderRepository>();
  private readonly ICliModelValidationCache _cache = Substitute.For<ICliModelValidationCache>();
  private readonly IUserRepository _users = Substitute.For<IUserRepository>();
  private readonly INotificationService _notifications = Substitute.For<INotificationService>();

  public CliModelCatalogWarmUpTests()
  {
    _users.ListAsync(Arg.Any<ProjectId?>(), Arg.Any<RoleId?>(), Arg.Any<bool?>(), Arg.Any<string?>(),
        Arg.Any<int>(), Arg.Any<int>(), Arg.Any<IReadOnlyCollection<Guid>?>(), Arg.Any<CancellationToken>())
      .Returns(((IReadOnlyList<User>)[], 0));
  }

  private CliModelCatalogWarmUp NewWarmUp() =>
    new(_providers, _cache, _users, _notifications, NullLogger<CliModelCatalogWarmUp>.Instance);

  private void Catalog(params AiProviderAggregate[] providers) =>
    _providers.ListActiveAsync(Arg.Any<CancellationToken>())
      .Returns(new List<AiProviderAggregate>(providers));

  private static AiProviderAggregate Provider(string name, params string[] models)
  {
    var provider = AiProviderAggregate.Create(name, baseUrl: null, isDefault: false);
    foreach (var model in models) provider.AddModel(model);
    return provider;
  }

  private void Verdict(string model, CliModelValidation verdict)
    => _cache.GetOrProbeAsync("copilot", model, Arg.Any<CancellationToken>()).Returns(verdict);

  [Fact]
  public async Task WarmUp_ProviderComCli_SondaOModeloPadrao_EOsDemaisQuandoRecusado()
  {
    Catalog(Provider("copilot", "gpt-5-mini", "claude-opus-5"));
    _cache.GetOrProbeAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
      .Returns(CliModelValidation.Rejected("nao disponivel."));

    var probed = await NewWarmUp().WarmUpAsync();

    Assert.Equal(2, probed);
    await _cache.Received(1).GetOrProbeAsync("copilot", "gpt-5-mini", Arg.Any<CancellationToken>());
    await _cache.Received(1).GetOrProbeAsync("copilot", "claude-opus-5", Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task WarmUp_ProviderQueNaoMapeiaParaCli_NaoSonda()
  {
    Catalog(Provider("azure-openai", "gpt-4o-mini"));

    var probed = await NewWarmUp().WarmUpAsync();

    Assert.Equal(0, probed);
    await _cache.DidNotReceive().GetOrProbeAsync(
      Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task WarmUp_ProviderSemModelo_NaoSonda()
  {
    Catalog(Provider("copilot"));

    var probed = await NewWarmUp().WarmUpAsync();

    Assert.Equal(0, probed);
    await _cache.DidNotReceive().GetOrProbeAsync(
      Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task WarmUp_ProviderPorAlias_ResolveACliCorreta()
  {
    Catalog(Provider("anthropic", "claude-fable-5"));
    _cache.GetOrProbeAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
      .Returns(CliModelValidation.Unknown("nao verificavel."));

    var probed = await NewWarmUp().WarmUpAsync();

    Assert.Equal(1, probed);
    await _cache.Received(1).GetOrProbeAsync(
      "claude", "claude-fable-5", Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task PadraoAceito_NaoMexeNoCatalogo()
  {
    var provider = Provider("copilot", "gpt-5.4", "auto");
    Catalog(provider);
    Verdict("gpt-5.4", CliModelValidation.Valid());

    var probed = await NewWarmUp().WarmUpAsync();

    Assert.Equal(1, probed);
    Assert.Equal("gpt-5.4", provider.DefaultModel!.Name);
    await _providers.DidNotReceive().UpdateAsync(Arg.Any<AiProviderAggregate>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task PadraoRecusado_PromoveAutoAntesDosOutros_EPersiste()
  {
    var provider = Provider("copilot", "gpt-5.4", "claude-sonnet-4.5", "auto");
    Catalog(provider);
    Verdict("gpt-5.4", CliModelValidation.Rejected("not available"));
    Verdict("auto", CliModelValidation.Valid());
    Verdict("claude-sonnet-4.5", CliModelValidation.Valid());

    var probed = await NewWarmUp().WarmUpAsync();

    Assert.Equal(2, probed);
    Assert.Equal("auto", provider.DefaultModel!.Name);
    await _providers.Received(1).UpdateAsync(provider, Arg.Any<CancellationToken>());
    await _cache.DidNotReceive().GetOrProbeAsync("copilot", "claude-sonnet-4.5", Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task PadraoRecusado_SemAuto_PromoveOPrimeiroAceito()
  {
    var provider = Provider("copilot", "gpt-5.4", "gpt-5.5", "claude-sonnet-4.5");
    Catalog(provider);
    Verdict("gpt-5.4", CliModelValidation.Rejected("not available"));
    Verdict("claude-sonnet-4.5", CliModelValidation.Rejected("not available"));
    Verdict("gpt-5.5", CliModelValidation.Valid());

    await NewWarmUp().WarmUpAsync();

    Assert.Equal("gpt-5.5", provider.DefaultModel!.Name);
    await _providers.Received(1).UpdateAsync(provider, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task TodosRecusados_MantemOPadrao_ESemNotificacao()
  {
    var provider = Provider("copilot", "gpt-5.4", "auto");
    Catalog(provider);
    Verdict("gpt-5.4", CliModelValidation.Rejected("not available"));
    Verdict("auto", CliModelValidation.Rejected("not available"));

    var probed = await NewWarmUp().WarmUpAsync();

    Assert.Equal(2, probed);
    Assert.Equal("gpt-5.4", provider.DefaultModel!.Name);
    await _providers.DidNotReceive().UpdateAsync(Arg.Any<AiProviderAggregate>(), Arg.Any<CancellationToken>());
    await _notifications.DidNotReceiveWithAnyArgs()
      .UpsertBySourceAsync(default, default, default!, default!, default!, default);
  }

  [Fact]
  public async Task CandidatoNaoVerificavel_NaoEPromovido()
  {
    var provider = Provider("copilot", "gpt-5.4", "auto");
    Catalog(provider);
    Verdict("gpt-5.4", CliModelValidation.Rejected("not available"));
    Verdict("auto", CliModelValidation.Unknown("timeout"));

    await NewWarmUp().WarmUpAsync();

    Assert.Equal("gpt-5.4", provider.DefaultModel!.Name);
  }

  /// <summary>Provider compartilhado nao tem projeto: o aviso vai para cada usuario ativo no
  /// seu primeiro projeto ativo, com a rota da tela de provedores.</summary>
  [Fact]
  public async Task PadraoTrocado_AvisaUsuariosNoSino_ComRotaDosProvedores()
  {
    var provider = Provider("copilot", "gpt-5.4", "auto");
    var projectId = Guid.NewGuid();
    var user = User.CreateWithMembership(UserProjectMembership.Create(
      new ProjectId(projectId), "ana@x.com", null, null, "Ana"));
    Catalog(provider);
    _users.ListAsync(null, Arg.Any<RoleId?>(), true, Arg.Any<string?>(), 1, Arg.Any<int>(),
        Arg.Any<IReadOnlyCollection<Guid>?>(), Arg.Any<CancellationToken>())
      .Returns(((IReadOnlyList<User>)[user], 1));
    Verdict("gpt-5.4", CliModelValidation.Rejected("not available"));
    Verdict("auto", CliModelValidation.Valid());

    await NewWarmUp().WarmUpAsync();

    await _notifications.Received(1).UpsertBySourceAsync(
      user.Id.Value, projectId,
      CliModelCatalogWarmUp.DefaultChangedSourcePrefix + provider.Id.Value.ToString("D"),
      Arg.Is<string>(t => t.Contains("'auto'")),
      Arg.Is<string>(c => c.Contains("gpt-5.4")),
      ENotificationCategory.Warning,
      CliModelCatalogWarmUp.ProvidersRoute,
      Arg.Any<CancellationToken>());
  }
}
