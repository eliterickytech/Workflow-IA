using PeopleBudget.Orchestrator.Hooks.Application;
using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Application.Hooks;
using PeopleBudget.Orchestrator.Hooks.Domain;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.Hooks;

/// <summary>
/// RIC-180: aviso de binario ma-hooks defasado. O caso real que motivou o hook foi
/// um binario 4 dias mais antigo que o codigo, rodando um gate que lia uma fonte de
/// dados ja aposentada.
/// </summary>
public class CheckHooksBuildHookTests
{
  private readonly IHooksBuild _build = Substitute.For<IHooksBuild>();
  private readonly IMessageTemplates _templates = new RepositoryMessageTemplates();

  private CheckHooksBuildHook Hook() => new(_build, _templates);

  private static HookPayload Payload() => new(HookEventName: "SessionStart");

  private static readonly DateTime Binary = new(2026, 7, 22, 13, 43, 0, DateTimeKind.Utc);

  [Fact]
  public void SourceNewerThanBinary_WarnsToRepublish()
  {
    _build.BinaryUtc.Returns(Binary);
    _build.NewestSourceUtc.Returns(Binary.AddDays(4));

    var decision = Hook().Execute(Payload());

    Assert.Equal(EHookAction.Context, decision.Action);
    Assert.Contains("DEFASADO", decision.Message);
    Assert.Contains("2026-07-22 13:43", decision.Message);
    Assert.Contains("2026-07-26 13:43", decision.Message);
    Assert.Contains("publish", decision.Message);
    Assert.Equal("SessionStart", decision.EventName);
  }

  [Fact]
  public void BinaryNewerThanSource_Allows()
  {
    _build.BinaryUtc.Returns(Binary);
    _build.NewestSourceUtc.Returns(Binary.AddHours(-2));

    Assert.Equal(EHookAction.Allow, Hook().Execute(Payload()).Action);
  }

  /// <summary>Folga de 5 min: build recem-rodado enquanto a sessao sobe nao alarma.</summary>
  [Fact]
  public void SourceWithinTolerance_Allows()
  {
    _build.BinaryUtc.Returns(Binary);
    _build.NewestSourceUtc.Returns(Binary.AddMinutes(3));

    Assert.Equal(EHookAction.Allow, Hook().Execute(Payload()).Action);
  }

  /// <summary>Binario fora do repo (sem fontes): silencio, nunca falso positivo.</summary>
  [Theory]
  [InlineData(true, false)]
  [InlineData(false, true)]
  [InlineData(false, false)]
  public void MissingStamps_Allow(bool hasBinary, bool hasSource)
  {
    _build.BinaryUtc.Returns(hasBinary ? Binary : null);
    _build.NewestSourceUtc.Returns(hasSource ? Binary.AddDays(4) : null);

    Assert.Equal(EHookAction.Allow, Hook().Execute(Payload()).Action);
  }
}
