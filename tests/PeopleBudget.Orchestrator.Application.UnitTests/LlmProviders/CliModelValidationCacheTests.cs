using NSubstitute;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Application.Services;

namespace PeopleBudget.Orchestrator.Application.UnitTests.LlmProviders;

/// <summary>
/// Cobre o cache de validade de modelo: sonda UMA vez por par (o custo da sondagem e um
/// turno da CLI), responde de memoria depois, e nunca sonda dentro do <c>TryGet</c> — o
/// metodo que o preflight usa.
/// </summary>
public class CliModelValidationCacheTests
{
  private readonly ICliModelProbe _probe = Substitute.For<ICliModelProbe>();

  private CliModelValidationCache NewCache() => new(_probe);

  private void ProbeReturns(CliModelValidation validation) =>
    _probe.ProbeAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
      .Returns(Task.FromResult(validation));

  [Fact]
  public async Task GetOrProbe_MesmoPar_SondaUmaVezSo()
  {
    ProbeReturns(CliModelValidation.Rejected("nao disponivel."));
    var cache = NewCache();

    var first = await cache.GetOrProbeAsync("copilot", "gpt-5-mini");
    var second = await cache.GetOrProbeAsync("copilot", "gpt-5-mini");

    Assert.False(first.Accepted);
    Assert.Equal(first, second);
    await _probe.Received(1).ProbeAsync("copilot", "gpt-5-mini", Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task GetOrProbe_MesmoParComCaixaEEspacoDiferentes_SondaUmaVezSo()
  {
    ProbeReturns(CliModelValidation.Valid());
    var cache = NewCache();

    await cache.GetOrProbeAsync("copilot", "gpt-5-mini");
    await cache.GetOrProbeAsync(" COPILOT ", " GPT-5-Mini ");

    await _probe.Received(1).ProbeAsync(
      Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task GetOrProbe_ParesDiferentes_SondaCadaUm()
  {
    ProbeReturns(CliModelValidation.Valid());
    var cache = NewCache();

    await cache.GetOrProbeAsync("copilot", "gpt-5-mini");
    await cache.GetOrProbeAsync("copilot", "claude-opus-5");

    await _probe.Received(2).ProbeAsync(
      Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task GetOrProbe_ChamadasConcorrentes_CompartilhamUmaSondagem()
  {
    var release = new TaskCompletionSource<CliModelValidation>(
      TaskCreationOptions.RunContinuationsAsynchronously);
    _probe.ProbeAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
      .Returns(release.Task);

    var cache = NewCache();
    var first = cache.GetOrProbeAsync("copilot", "gpt-5-mini");
    var second = cache.GetOrProbeAsync("copilot", "gpt-5-mini");

    release.SetResult(CliModelValidation.Rejected("nao disponivel."));
    await Task.WhenAll(first, second);

    await _probe.Received(1).ProbeAsync(
      Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public void TryGet_ParNuncaSondado_DevolveNullSemSondar()
  {
    var cache = NewCache();

    Assert.Null(cache.TryGet("copilot", "gpt-5-mini"));
    _probe.DidNotReceive().ProbeAsync(
      Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task TryGet_ParJaSondado_DevolveOVeredito()
  {
    ProbeReturns(CliModelValidation.Rejected("nao disponivel."));
    var cache = NewCache();

    await cache.GetOrProbeAsync("copilot", "gpt-5-mini");

    Assert.False(cache.TryGet("COPILOT", "gpt-5-mini")!.Accepted);
  }

  [Fact]
  public async Task GetOrProbe_ParVazio_DevolveNaoVerificavelSemSondar()
  {
    var cache = NewCache();

    var validation = await cache.GetOrProbeAsync("copilot", "  ");

    Assert.Null(validation.Accepted);
    await _probe.DidNotReceive().ProbeAsync(
      Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
  }
}
