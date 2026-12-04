using NSubstitute;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using AiProviderAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.AiProvider.AiProvider;

namespace PeopleBudget.Orchestrator.Application.UnitTests.LlmProviders;

/// <summary>
/// Cobre a metade NOVA da barreira de preflight: o modelo padrao do provider so reprova
/// quando a CLI o recusou com todas as letras. Reproduz o defeito de producao — provider
/// instalado e autenticado, modelo cadastrado e padrao, e mesmo assim
/// <c>Model "gpt-5-mini" from --model flag is not available</c> depois do claim.
/// </summary>
public class LlmProviderModelPreflightTests
{
  private void AddApiKey(AiProviderId providerId)
  {
    var user = Domain.Aggregates.User.User.CreateLocal("dev@example.com", "Dev", "hash");
    user.Projects.First().SetLlmProviders([Domain.Aggregates.User.UserLlmProviderRef.Create(providerId, "encrypted")]);
    _currentUser.UserId.Returns(user.Id.Value);
    _users.GetByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);
  }

  [Fact]
  public async Task ExplicitApi_DoesNotRequireCliOrCliModelValidation()
  {
    var provider = Wire();
    AddApiKey(provider.Id);
    _probe.ProbeAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(new CliReadiness(false, false, "ausente"));
    _models.TryGet(CliTool, ModelName).Returns(CliModelValidation.Rejected("modelo de CLI recusado"));
    await NewService().EnsureUsableAsync(provider.Id, routeMode: "api");
    _models.DidNotReceive().TryGet(Arg.Any<string>(), Arg.Any<string>());
  }

  [Fact]
  public async Task ExplicitApi_WithOnlyCli_RejectsBeforeQueueing()
  {
    var provider = Wire();
    await Assert.ThrowsAsync<DomainException>(() => NewService().EnsureUsableAsync(provider.Id, routeMode: "api"));
  }

  [Fact]
  public async Task ExplicitCli_WithOnlyToken_RejectsBeforeQueueing()
  {
    var provider = Wire();
    AddApiKey(provider.Id);
    _probe.ProbeAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(new CliReadiness(true, false, "sessao expirada"));
    await Assert.ThrowsAsync<DomainException>(() => NewService().EnsureUsableAsync(provider.Id, routeMode: "cli"));
  }

  [Fact]
  public async Task InvalidRoute_IsRejected()
  {
    var provider = Wire();
    await Assert.ThrowsAsync<DomainException>(() => NewService().EnsureUsableAsync(provider.Id, routeMode: "invalid"));
  }

  private const string CliTool = "copilot";
  private const string ModelName = "gpt-5-mini";

  private readonly IAiProviderRepository _providers = Substitute.For<IAiProviderRepository>();
  private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();
  private readonly IUserRepository _users = Substitute.For<IUserRepository>();
  private readonly ICliToolResolver _cliTools = Substitute.For<ICliToolResolver>();
  private readonly ICliReadinessProbe _probe = Substitute.For<ICliReadinessProbe>();
  private readonly ICliModelValidationCache _models = Substitute.For<ICliModelValidationCache>();

  private LlmProviderReadinessService NewService() =>
    new(_providers, _currentUser, _users, _cliTools, _probe, _models);

  [Fact]
  public async Task KiroLocalReadinessDoesNotEnableRemoteWorkerOrInferenceApi()
  {
    var provider = Wire();
    _cliTools.ResolveToolNameAsync(Arg.Any<AiProviderId>(), Arg.Any<CancellationToken>()).Returns("kiro");
    var readiness = await NewService().GetAsync(provider.Id);
    Assert.NotNull(readiness!.ExecutionChannels);
    Assert.True(readiness.ExecutionChannels.Single(channel => channel.Channel == "Local").Ready);
    Assert.All(readiness.ExecutionChannels.Where(channel => channel.Channel != "Local"), channel => {
      Assert.False(channel.Ready);
      Assert.False(channel.Configured);
      Assert.Null(channel.Executor);
    });
    Assert.False(readiness.ApiKeyReady);
  }

  /// <summary>Cenario padrao: CLI instalada e autenticada (a barreira antiga passa) com o
  /// modelo do defeito eleito padrao do provider.</summary>
  private AiProviderAggregate Wire()
  {
    var provider = AiProviderAggregate.Create(CliTool, baseUrl: null, isDefault: true);
    provider.AddModel(ModelName, "GPT-5 mini");

    _providers.GetByIdAsync(Arg.Any<AiProviderId>(), Arg.Any<CancellationToken>()).Returns(provider);
    _currentUser.UserId.Returns((Guid?)null);
    _cliTools.ResolveToolNameAsync(Arg.Any<AiProviderId>(), Arg.Any<CancellationToken>())
      .Returns(CliTool);
    _probe.ProbeAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
      .Returns(new CliReadiness(true, true, null));

    return provider;
  }

  [Fact]
  public async Task EnsureUsable_ModeloAceitoPelaCli_NaoBloqueia()
  {
    var provider = Wire();
    _models.TryGet(CliTool, ModelName).Returns(CliModelValidation.Valid("respondeu."));

    await NewService().EnsureUsableAsync(provider.Id);
  }

  [Fact]
  public async Task EnsureUsable_ModeloRecusadoPelaCli_BloqueiaNomeandoModeloEProvider()
  {
    var provider = Wire();
    _models.TryGet(CliTool, ModelName).Returns(
      CliModelValidation.Rejected(
        $"Error: Model \"{ModelName}\" from --model flag is not available."));

    var error = await Assert.ThrowsAsync<DomainException>(
      () => NewService().EnsureUsableAsync(provider.Id));

    Assert.Contains(ModelName, error.Message);
    Assert.Contains(CliTool, error.Message);
    Assert.Contains("recusado", error.Message);
  }

  [Fact]
  public async Task EnsureUsable_ModeloNaoVerificavel_NaoBloqueia()
  {
    var provider = Wire();
    _models.TryGet(CliTool, ModelName).Returns(
      CliModelValidation.Unknown("Timeout ao sondar o modelo."));

    await NewService().EnsureUsableAsync(provider.Id);
  }

  [Fact]
  public async Task EnsureUsable_ParAusenteDoCache_NaoBloqueia()
  {
    var provider = Wire();
    _models.TryGet(Arg.Any<string>(), Arg.Any<string>()).Returns((CliModelValidation?)null);

    await NewService().EnsureUsableAsync(provider.Id);
  }

  [Fact]
  public async Task EnsureUsable_ProviderSemModeloPadrao_NaoConsultaCache()
  {
    var provider = AiProviderAggregate.Create(CliTool, baseUrl: null, isDefault: true);

    _providers.GetByIdAsync(Arg.Any<AiProviderId>(), Arg.Any<CancellationToken>()).Returns(provider);
    _currentUser.UserId.Returns((Guid?)null);
    _cliTools.ResolveToolNameAsync(Arg.Any<AiProviderId>(), Arg.Any<CancellationToken>())
      .Returns(CliTool);
    _probe.ProbeAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
      .Returns(new CliReadiness(true, true, null));

    await NewService().EnsureUsableAsync(provider.Id);

    _models.DidNotReceive().TryGet(Arg.Any<string>(), Arg.Any<string>());
  }

  [Fact]
  public async Task EnsureUsable_CliNaoAutenticada_ContinuaBloqueandoAntesDoModelo()
  {
    var provider = Wire();
    _probe.ProbeAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
      .Returns(new CliReadiness(true, false, "sessao expirada."));

    var error = await Assert.ThrowsAsync<DomainException>(
      () => NewService().EnsureUsableAsync(provider.Id));

    Assert.Contains("nao esta pronto para executar", error.Message);
    _models.DidNotReceive().TryGet(Arg.Any<string>(), Arg.Any<string>());
  }
}
