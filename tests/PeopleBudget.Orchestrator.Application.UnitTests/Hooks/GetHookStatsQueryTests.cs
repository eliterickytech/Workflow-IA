using PeopleBudget.Orchestrator.Application.Queries.Hooks;
using PeopleBudget.Orchestrator.Domain.Aggregates.Hooks;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Hooks;

// RIC-51/HOOKS-2: agregacao do painel de efetividade (GetHookStatsQuery).
public class GetHookStatsQueryTests
{
  private readonly IHookEventRepository _repo = Substitute.For<IHookEventRepository>();

  private void StubEvents(params HookEvent[] events)
    => _repo.ListSinceAsync(Arg.Any<DateTime>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
      .Returns(events.ToList());

  private static HookEvent Ev(string hook, string status, int durationMs = 0, string? execution = null)
  {
    var started = DateTime.UtcNow;
    return HookEvent.Create(hook, status, null, null, started, started.AddMilliseconds(durationMs),
      execution, null, null);
  }

  /// <summary>A media por atividade divide os disparos do hook dentro de atividade pelas atividades do
  /// projeto no periodo; evento de sessao livre (sem execucao) nao entra.</summary>
  [Fact]
  public async Task Handle_MediaDeDisparosPorAtividade()
  {
    StubEvents(
      Ev("a", "ok", execution: "e1"), Ev("a", "ok", execution: "e1"), Ev("a", "ok", execution: "E2"),
      Ev("a", "ok"),
      Ev("b", "ok", execution: "e2"), Ev("b", "ok", execution: "e3"));

    var res = await new GetHookStatsQueryHandler(_repo).Handle(new GetHookStatsQuery(30), CancellationToken.None);

    Assert.Equal(3, res.TotalActivities);
    var a = res.Hooks.Single(h => h.HookName == "a");
    Assert.Equal(3, a.ActivityFires);
    Assert.Equal(1, a.PerActivity);
    Assert.Equal(0.67, res.Hooks.Single(h => h.HookName == "b").PerActivity);
  }

  [Fact]
  public async Task Handle_SerieDiaria_UmItemPorDia_HojeNoFim()
  {
    StubEvents(Ev("a", "ok"), Ev("a", "warn"));

    var res = await new GetHookStatsQueryHandler(_repo).Handle(new GetHookStatsQuery(7), CancellationToken.None);

    var daily = res.Hooks.Single().Daily!;
    Assert.Equal(7, daily.Count);
    Assert.Equal(2, daily[^1]);
    Assert.Equal(2, daily.Sum());
  }

  /// <summary>A efetividade e por projeto: a consulta leva o projeto ativo ao repositorio, que so
  /// devolve os eventos dele.</summary>
  [Fact]
  public async Task Handle_FiltraPeloProjetoInformado()
  {
    var project = Guid.NewGuid();
    StubEvents(Ev("a", "ok"));

    await new GetHookStatsQueryHandler(_repo).Handle(new GetHookStatsQuery(30, project), CancellationToken.None);

    await _repo.Received(1).ListSinceAsync(Arg.Any<DateTime>(), project, Arg.Any<CancellationToken>());
  }

  [Fact]
  public void HookEvent_GuardaOProjeto_EVazioViraNulo()
  {
    var project = Guid.NewGuid();

    Assert.Equal(project, HookEvent.Create("a", "ok", null, null, null, null, null, null, null, project).ProjectId);
    Assert.Null(HookEvent.Create("a", "ok", null, null, null, null, null, null, null, Guid.Empty).ProjectId);
  }

  [Fact]
  public async Task Handle_AggregatesPerHook_CountsByStatus()
  {
    StubEvents(
      Ev("a", "ok"), Ev("a", "warn"), Ev("a", "block"),
      Ev("b", "ok"));
    var sut = new GetHookStatsQueryHandler(_repo);

    var res = await sut.Handle(new GetHookStatsQuery(30), CancellationToken.None);

    Assert.Equal(4, res.TotalEvents);
    var a = res.Hooks.Single(h => h.HookName == "a");
    Assert.Equal(3, a.Fires);
    Assert.Equal(1, a.Oks);
    Assert.Equal(1, a.Warns);
    Assert.Equal(1, a.Blocks);
  }

  [Fact]
  public async Task Handle_Ranks_ByBlocksPlusWarns_ThenFires()
  {
    StubEvents(
      Ev("quiet", "ok"), Ev("quiet", "ok"), Ev("quiet", "ok"), // 0 blocks/warns, 3 fires
      Ev("guard", "block"));                                    // 1 block, 1 fire
    var sut = new GetHookStatsQueryHandler(_repo);

    var res = await sut.Handle(new GetHookStatsQuery(30), CancellationToken.None);

    // guard (blocks+warns=1) fica acima de quiet (0), apesar de menos fires.
    Assert.Equal("guard", res.Hooks[0].HookName);
    Assert.Equal("quiet", res.Hooks[1].HookName);
  }

  [Fact]
  public async Task Handle_AveragesDuration()
  {
    StubEvents(Ev("a", "ok", 100), Ev("a", "ok", 200));
    var sut = new GetHookStatsQueryHandler(_repo);

    var res = await sut.Handle(new GetHookStatsQuery(30), CancellationToken.None);

    Assert.Equal(150, res.Hooks.Single().AvgDurationMs);
  }

  [Theory]
  [InlineData(0, 30)]   // <= 0 -> default 30
  [InlineData(-5, 30)]
  [InlineData(7, 7)]
  [InlineData(500, 365)] // clamp em 365
  public async Task Handle_ClampsDays(int input, int expected)
  {
    StubEvents();
    var sut = new GetHookStatsQueryHandler(_repo);

    var res = await sut.Handle(new GetHookStatsQuery(input), CancellationToken.None);

    Assert.Equal(expected, res.Days);
  }

  [Fact]
  public async Task Handle_NoEvents_ReturnsEmpty()
  {
    StubEvents();
    var sut = new GetHookStatsQueryHandler(_repo);

    var res = await sut.Handle(new GetHookStatsQuery(30), CancellationToken.None);

    Assert.Equal(0, res.TotalEvents);
    Assert.Empty(res.Hooks);
  }
}
