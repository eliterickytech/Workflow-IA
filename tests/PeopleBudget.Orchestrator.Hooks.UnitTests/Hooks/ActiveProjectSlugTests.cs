using PeopleBudget.Orchestrator.Hooks.Application;
using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Application.Hooks;
using PeopleBudget.Orchestrator.Hooks.Domain;
using PeopleBudget.Orchestrator.Hooks.Infrastructure.State;
using PeopleBudget.Orchestrator.Hooks.Application.Tools.Abstractions;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.Hooks;

/// <summary>
/// RIC-246: o slug resolve <c>data/{slug}/out</c>, <c>data/{slug}/memory</c> e
/// <c>.ai/{slug}</c>. Antes desta fatia ele vinha de um default COMPILADO, entao trabalho
/// do orquestrador nascia nas pastas do produto mesmo com a sessao logada no projeto certo
/// — foi assim que oito atividades RIC foram parar no projeto errado (RIC-245).
/// </summary>
public class ActiveProjectSlugTests
{
  private sealed class RecordingStore : IActiveProjectStore
  {
    public string? SavedSlug { get; private set; }
    public string? SavedProjectId { get; private set; }
    public int Calls { get; private set; }
    public string? CurrentSlug => SavedSlug;

    public void Save(string slug, string? projectId)
    {
      SavedSlug = slug;
      SavedProjectId = projectId;
      Calls++;
    }
  }

  private static SessionContextResult ContextWith(SessionProject? active)
    => SessionContextResult.Ok(new SessionContext(
      "Ricardo", "r@totvs.com.br", string.Empty, [], [], active, [], []));

  [Fact]
  public void SessionStart_GravaOProjetoAtivo()
  {
    var api = Substitute.For<IOrchestratorApi>();
    api.GetSessionContext().Returns(ContextWith(
      new SessionProject("1939395f", "WorkflowAI", "workflowai", "Desenvolvedor", true)));
    var store = new RecordingStore();

    new SessionContextHook(api, Templates(), store).Execute(new HookPayload());

    Assert.Equal("workflowai", store.SavedSlug);
    Assert.Equal("1939395f", store.SavedProjectId);
  }

  /// <summary>Sem projeto ativo nao ha o que gravar — e gravar vazio apagaria o slug bom da
  /// sessao anterior, devolvendo o sistema ao default compilado.</summary>
  [Fact]
  public void SemProjetoAtivo_NaoGravaNada()
  {
    var api = Substitute.For<IOrchestratorApi>();
    api.GetSessionContext().Returns(ContextWith(null));
    var store = new RecordingStore();

    new SessionContextHook(api, Templates(), store).Execute(new HookPayload());

    Assert.Equal(0, store.Calls);
  }

  [Fact]
  public void ContextoIndisponivel_NaoGravaNada()
  {
    var api = Substitute.For<IOrchestratorApi>();
    api.GetSessionContext().Returns(SessionContextResult.Failed(ESessionContextFailure.ApiUnreachable));
    var store = new RecordingStore();

    var decision = new SessionContextHook(api, Templates(), store).Execute(new HookPayload());

    Assert.Equal(0, store.Calls);
    Assert.Equal(EHookAction.Context, decision.Action);
  }

  [Fact]
  public void Store_GravaELeOSlugNoDisco()
  {
    var home = Path.Combine(Path.GetTempPath(), $"pb-ric246-{Guid.NewGuid():N}");
    try
    {
      var sessoes = new SessaoFixa();
      var state = new PeopleBudgetHomeState(sessoes, home);
      Assert.Null(state.CurrentSlug);

      state.Save("WorkflowAI", "1939395f");

      Assert.Equal("workflowai", new PeopleBudgetHomeState(sessoes, home).CurrentSlug);
    }
    finally
    {
      try { Directory.Delete(home, recursive: true); } catch (Exception) { }
    }
  }

  [Fact]
  public void Store_SlugVazioNaoApagaOAnterior()
  {
    var home = Path.Combine(Path.GetTempPath(), $"pb-ric246-{Guid.NewGuid():N}");
    try
    {
      var state = new PeopleBudgetHomeState(homeDirectory: home);
      state.Save("workflowai", "1939395f");

      state.Save("   ", null);

      Assert.Equal("workflowai", state.CurrentSlug);
    }
    finally
    {
      try { Directory.Delete(home, recursive: true); } catch (Exception) { }
    }
  }

  private static IMessageTemplates Templates()
  {
    var templates = Substitute.For<IMessageTemplates>();
    return templates;
  }

  /// <summary>
  /// Sessao fixa para o teste.
  ///
  /// <para>Desde que o estado passou a ser segregado por usuario, o caminho depende de quem
  /// esta logado. Sem dublê, este teste leria a sessao REAL da maquina: passaria onde ha login
  /// e falharia onde nao ha — resultado que muda conforme quem executa nao verifica codigo.</para>
  /// </summary>
  private sealed class SessaoFixa : IUserSessionReader
  {
    private static readonly Guid Usuario = Guid.Parse("11111111-1111-4111-8111-111111111111");

    public UserSessionResolution Resolve()
      => new(new UserSession(Usuario, "token", DateTimeOffset.UtcNow.AddHours(1), "u@x", "p"), "ok");

    public string? GetValidToken() => "token";
  }
}
