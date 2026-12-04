using System.Text.Json.Nodes;
using PeopleBudget.Orchestrator.Hooks.Application.Tools;
using PeopleBudget.Orchestrator.Hooks.Application.Tools.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Infrastructure.State;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.Tools;

/// <summary>
/// RIC-237: o estado da execucao ativa e o que TODOS os guardrails de workflow consultam.
/// Ate esta fatia ninguem o escrevia, entao <c>HasActiveExecution</c> era sempre falso e seis
/// hooks decidiam "nao faco nada" em silencio.
/// </summary>
[Collection(ConsoleCaptureCollection.Name)]
public class ActiveExecutionStateTests
{
  /// <summary>Sem usuario logado: o estado fica na raiz, que e o cenario deste teste.</summary>
  private sealed class SemSessao : IUserSessionReader
  {
    public UserSessionResolution Resolve() => new(null, "sem sessao");

    public string? GetValidToken() => null;
  }

  private static TrackActivityTool Tool(IApiClient api, ILocalMirror mirror, IActiveExecutionWriter writer)
    => new(api, mirror, new StubClock(), writer);

  private static IApiClient ApiThatStarts(string executionId)
  {
    var api = Substitute.For<IApiClient>();
    api.Send("POST", "/api/executions", Arg.Any<JsonNode?>(), Arg.Any<bool>(), Arg.Any<int>())
      .Returns(new ApiResponse(200, $"{{\"id\":\"{executionId}\"}}"));
    return api;
  }

  [Fact]
  public void StartActivity_GravaOEstadoComOsIdsReais()
  {
    var writer = new InMemoryActiveExecution();

    Run(() => Tool(ApiThatStarts("exec-1"), new InMemoryMirror(), writer)
      .Run(["start-activity", "--activity-id", "act-1", "--issue", "RIC-237"]));

    Assert.NotNull(writer.State);
    Assert.Equal("RIC-237", writer.State!["issue"]?.GetValue<string>());
    Assert.Equal("RIC-237", writer.State["activityCode"]?.GetValue<string>());
    Assert.Equal("act-1", writer.State["activityId"]?.GetValue<string>());
    Assert.Equal("exec-1", writer.State["executionId"]?.GetValue<string>());
    Assert.False(writer.State["currentStepOpen"]!.GetValue<bool>());
  }

  /// <summary>A sessao do harness assume a ISSUE sem informar Guid de atividade: a API cadastra e
  /// devolve os ids, e o estado da execucao ativa destrava a escrita.</summary>
  [Fact]
  public void StartHarness_AssumeAIssueEGravaOEstado()
  {
    var api = Substitute.For<IApiClient>();
    api.Send("POST", "/api/harness/activities", Arg.Any<JsonNode?>(), Arg.Any<bool>(), Arg.Any<int>())
      .Returns(new ApiResponse(200,
        """{"activityId":"act-9","executionId":"exec-9","issueKey":"DRH-9","title":"Corrigir","created":true,"attachments":2}"""));
    var writer = new InMemoryActiveExecution();

    var exit = Run(() => Tool(api, new InMemoryMirror(), writer).Run(["start-harness", "--issue", "drh-9"]));

    Assert.Equal(0, exit);
    Assert.Equal("exec-9", writer.State!["executionId"]?.GetValue<string>());
    Assert.Equal("DRH-9", writer.State["issue"]?.GetValue<string>());
    api.Received(1).Send("POST", "/api/harness/activities",
      Arg.Is<JsonNode?>(n => n!["issueKey"]!.GetValue<string>() == "DRH-9"), Arg.Any<bool>(), Arg.Any<int>());
  }

  [Fact]
  public void StartHarness_ApiRecusa_NaoDestravaAEscrita()
  {
    var api = Substitute.For<IApiClient>();
    api.Send(default!, default!, default, default, default)
      .ReturnsForAnyArgs(new ApiResponse(400, """{"message":"Execucao do Portal em andamento"}"""));
    var writer = new InMemoryActiveExecution();

    var exit = Run(() => Tool(api, new InMemoryMirror(), writer).Run(["start-harness", "--issue", "DRH-9"]));

    Assert.Equal(1, exit);
    Assert.Null(writer.State);
  }

  /// <summary>
  /// Sem execucao no portal nao pode haver execucao ativa no disco: o arquivo AUTORIZA
  /// trabalho, e autorizar com base em nada e pior que bloquear — destrava os guardrails e
  /// mente para o portal ao mesmo tempo.
  /// </summary>
  [Fact]
  public void StartActivity_ComApiForaNaoGravaEstado()
  {
    var api = Substitute.For<IApiClient>();
    api.Send(default!, default!, default, default, default)
      .ReturnsForAnyArgs(new ApiResponse(0, null, "network"));
    var writer = new InMemoryActiveExecution();

    var exit = Run(() => Tool(api, new InMemoryMirror(), writer)
      .Run(["start-activity", "--activity-id", "act-1", "--issue", "RIC-237"]));

    Assert.Equal(1, exit);
    Assert.Null(writer.State);
  }

  [Fact]
  public void EndActivity_RemoveOEstado()
  {
    var (api, mirror, writer) = Started();
    api.Send("PUT", "/api/executions/exec-1/complete", Arg.Any<JsonNode?>(), Arg.Any<bool>(), Arg.Any<int>())
      .Returns(new ApiResponse(200, "{}"));

    Run(() => Tool(api, mirror, writer)
      .Run(["end-activity", "--issue", "RIC-237", "--status", "completed"]));

    Assert.Null(writer.State);
  }

  /// <summary>
  /// RIC-260: encerrada a atividade, o espelho local tambem sai. O historico dela passa a
  /// viver na API, e o rastro em disco deixa de ter dono.
  /// </summary>
  [Fact]
  public void EndActivity_ApagaTambemOEspelhoLocal()
  {
    var (api, mirror, writer) = Started();
    api.Send("PUT", "/api/executions/exec-1/complete", Arg.Any<JsonNode?>(), Arg.Any<bool>(), Arg.Any<int>())
      .Returns(new ApiResponse(200, "{}"));

    Run(() => Tool(api, mirror, writer)
      .Run(["end-activity", "--issue", "RIC-237", "--status", "completed"]));

    Assert.False(((InMemoryMirror)mirror).Has("RIC-237"));
  }

  /// <summary>
  /// Com a API fora, o espelho FICA. A mensagem promete "espelho local salvo", e apagar aqui
  /// destruiria o unico registro de uma atividade que nao chegou a ser encerrada no servidor.
  /// </summary>
  [Fact]
  public void EndActivity_ComApiFora_PreservaOEspelhoLocal()
  {
    var (api, mirror, writer) = Started();
    api.Send("PUT", Arg.Any<string>(), Arg.Any<JsonNode?>(), Arg.Any<bool>(), Arg.Any<int>())
      .Returns(new ApiResponse(500, null, "boom"));

    Run(() => Tool(api, mirror, writer)
      .Run(["end-activity", "--issue", "RIC-237", "--status", "failed"]));

    Assert.True(((InMemoryMirror)mirror).Has("RIC-237"));
  }

  /// <summary>Fim declarado pelo operador encerra a autorizacao mesmo se a API recusar o
  /// registro: guardrail que continua aberto por causa de requisicao falha e o pior dos dois
  /// mundos.</summary>
  [Fact]
  public void EndActivity_ComApiForaAindaRemoveOEstado()
  {
    var (api, mirror, writer) = Started();
    api.Send("PUT", Arg.Any<string>(), Arg.Any<JsonNode?>(), Arg.Any<bool>(), Arg.Any<int>())
      .Returns(new ApiResponse(500, null, "boom"));

    var exit = Run(() => Tool(api, mirror, writer)
      .Run(["end-activity", "--issue", "RIC-237", "--status", "failed"]));

    Assert.Equal(1, exit);
    Assert.Null(writer.State);
  }

  /// <summary>
  /// Home injetada, NUNCA por variavel de ambiente: <c>GetFolderPath(UserProfile)</c> ignora
  /// <c>USERPROFILE</c> no Windows, e um teste que tentasse redirecionar por ali apagaria o
  /// estado real de quem o executasse — inclusive no meio de uma atividade em andamento.
  ///
  /// <para>A SESSAO tambem e injetada, pela mesma razao. Desde que o estado passou a ser
  /// segregado por usuario, o caminho depende de quem esta logado: sem dublê, este teste leria
  /// a sessao real da maquina e passaria a escrever em <c>users/{id}/</c> na maquina de quem
  /// tem login e na raiz na de quem nao tem. Um teste cujo resultado depende de quem o executa
  /// nao esta verificando o codigo.</para>
  /// </summary>
  [Fact]
  public void Adaptador_EscrevePatchEApagaNoDisco()
  {
    var home = NewHome();
    try
    {
      var path = Path.Combine(home, "active-execution.json");
      var adapter = new PeopleBudgetHomeState(new SemSessao(), home);

      adapter.Write(new ActiveExecutionSnapshot("RIC-237", "act-1", "exec-1", "2026-08-16T21:00:00Z"));
      Assert.True(File.Exists(path));
      Assert.True(adapter.HasActiveExecution);

      adapter.Patch("currentStepOrder", JsonValue.Create(3.5m));
      var reread = JsonNode.Parse(File.ReadAllText(path)) as JsonObject;
      Assert.Equal("exec-1", reread!["executionId"]?.GetValue<string>());
      Assert.Equal(3.5m, reread["currentStepOrder"]?.GetValue<decimal>());

      adapter.Clear();
      Assert.False(File.Exists(path));
      Assert.False(adapter.HasActiveExecution);
      adapter.Clear();
    }
    finally
    {
      Drop(home);
    }
  }

  [Fact]
  public void Adaptador_PatchSemEstadoNaoCriaArquivo()
  {
    var home = NewHome();
    try
    {
      new PeopleBudgetHomeState(homeDirectory: home).Patch("currentStepOpen", JsonValue.Create(true));

      Assert.False(File.Exists(Path.Combine(home, "active-execution.json")));
    }
    finally
    {
      Drop(home);
    }
  }

  /// <summary>As flags de dedupe dos lembretes de Stop nao podem morrer numa transicao de step.</summary>
  [Fact]
  public void Adaptador_PatchPreservaFlagsDeDedupe()
  {
    var home = NewHome();
    try
    {
      var adapter = new PeopleBudgetHomeState(homeDirectory: home);
      adapter.Write(new ActiveExecutionSnapshot("RIC-237", "act-1", "exec-1", "2026-08-16T21:00:00Z"));
      adapter.SetFlag("memoryRemindedForStep", "1.0");

      adapter.Patch("currentStepOpen", JsonValue.Create(true));

      Assert.Equal("1.0", adapter.GetFlag("memoryRemindedForStep"));
      Assert.True(adapter.CurrentStepOpen);
    }
    finally
    {
      Drop(home);
    }
  }

  private static string NewHome()
    => Path.Combine(Path.GetTempPath(), $"pb-ric237-{Guid.NewGuid():N}");

  private static void Drop(string home)
  {
    try { Directory.Delete(home, recursive: true); } catch (Exception) { }
  }

  private static (IApiClient Api, ILocalMirror Mirror, InMemoryActiveExecution Writer) Started()
  {
    var api = ApiThatStarts("exec-1");
    var mirror = new InMemoryMirror();
    var writer = new InMemoryActiveExecution();
    Run(() => Tool(api, mirror, writer)
      .Run(["start-activity", "--activity-id", "act-1", "--issue", "RIC-237"]));
    return (api, mirror, writer);
  }

  private static int Run(Func<int> action)
  {
    var original = Console.Out;
    Console.SetOut(new StringWriter());
    try { return action(); }
    finally { Console.SetOut(original); }
  }

  private sealed class StubClock : IClock
  {
    public DateTimeOffset UtcNow => new(2026, 8, 16, 21, 0, 0, TimeSpan.Zero);
    public void Sleep(TimeSpan duration) { }
  }
}
