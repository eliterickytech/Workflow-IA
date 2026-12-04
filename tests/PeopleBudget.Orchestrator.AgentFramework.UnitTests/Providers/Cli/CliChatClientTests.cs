using PeopleBudget.Orchestrator.Domain.Catalogs;
using Microsoft.Extensions.AI;
using PeopleBudget.Orchestrator.AgentFramework.Providers.Cli;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Shared.Hooks;

namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Providers.Cli;

public class CliChatClientTests
{
  private readonly ICliSessionManager _sessions = Substitute.For<ICliSessionManager>();

  [Fact]
  public async Task Kiro_PassesSystemContextToManagedResources_WithoutDuplicatingItInStdin()
  {
    CliAgentResources? observed = null;
    string? stdin = null;
    _sessions.RunToCompletionAsync(Arg.Any<string>(), "kiro", Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
      .Returns(call => { observed = CliProviderLaunchScope.Current?.Resources; stdin = call.ArgAt<string>(2);
        return new CliRunResult("s", 0, "ok", TimeSpan.Zero); });
    var context = new CliAgentResources("PORTAL_ROLE", [new("portal-read", "d", "PROCEDURE", [])], ["read_allowed"]);
    var client = new CliChatClient(_sessions, CliToolCatalog.Kiro, "workspace", "role", preamble: "PORTAL_PREAMBLE", resources: context);
    var options = new ChatOptions { Instructions = "CURRENT_GUARDRAILS" };
    await client.GetResponseAsync([new(ChatRole.System, "SYSTEM_CONTEXT"), new(ChatRole.User, "ACTUAL_TASK")], options);
    Assert.NotNull(observed);
    Assert.Contains("PORTAL_ROLE", observed.Instructions);
    Assert.Contains("PORTAL_PREAMBLE", observed.Instructions);
    Assert.Contains("CURRENT_GUARDRAILS", observed.Instructions);
    Assert.Contains("SYSTEM_CONTEXT", observed.Instructions);
    Assert.Single(observed.Skills);
    Assert.Equal("ACTUAL_TASK", stdin);
    Assert.Equal("CURRENT_GUARDRAILS", options.Instructions);
    Assert.Null(CliProviderLaunchScope.Current);
  }

  /// <summary>ESC do terminal. Constante em vez de literal no fonte: caractere de controle
  /// solto no arquivo e frouxo — some numa normalizacao de encoding sem ninguem notar.</summary>
  private const char Escape = '\u001B';

  [Theory]
  [InlineData(1, "session expired")]
  [InlineData(0, "")]
  public async Task KiroResumeFailure_DoesNotReplayImplementation(int exitCode, string output)
  {
    var store = new FakeConversationStore();
    _sessions.SupportsSessionResume("kiro").Returns(true);
    var client = new CliChatClient(_sessions, CliToolCatalog.Kiro, "workspace", "kiro-test", conversations: store);
    SetupTurnFor(isNew: true, exitCode: 0, output: "first turn");
    SetupTurnFor(isNew: false, exitCode: exitCode, output: output);
    await client.GetResponseAsync([new ChatMessage(ChatRole.User, "task")]);
    await Assert.ThrowsAsync<CliChatException>(() => client.GetResponseAsync([new ChatMessage(ChatRole.User, "continue")]));
    Assert.False(store.Forgotten);
    await _sessions.DidNotReceiveWithAnyArgs().RunToCompletionAsync(default!, default!, default!, default!);
  }

  private CliChatClient CreateClient(
    CliToolDefinition? profile = null,
    string workingDirectory = @"C:\workdir",
    string sessionTag = "tag-1",
    string? preamble = null)
    => new(_sessions, profile ?? CliToolCatalog.Claude, workingDirectory, sessionTag, preamble);

  private void SetupRun(int exitCode = 0, string output = "resposta da cli")
    => _sessions
      .RunToCompletionAsync(
        Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(),
        Arg.Any<CancellationToken>())
      .Returns(new CliRunResult("session-1", exitCode, output, TimeSpan.FromSeconds(1)));

  [Fact]
  public async Task GetResponseAsync_Sucesso_ShouldRetornarTextoDoAssistant()
  {
    SetupRun(output: "  resposta da cli  ");
    var client = CreateClient();

    var response = await client.GetResponseAsync(
      [new ChatMessage(ChatRole.User, "pedido")]);

    Assert.Equal("resposta da cli", response.Text);
    Assert.Equal("session-1", response.ResponseId);
    Assert.Equal("claude", response.ModelId);
  }

  [Fact]
  public async Task GetResponseAsync_ShouldRepassarToolTagCwdEPrompt()
  {
    SetupRun();
    var client = CreateClient(
      CliToolCatalog.Gemini,
      workingDirectory: @"C:\repo",
      sessionTag: "activity-42",
      preamble: "[PREFACE]");

    await client.GetResponseAsync([new ChatMessage(ChatRole.User, "pedido do usuario")]);

    await _sessions.Received(1).RunToCompletionAsync(
      "activity-42",
      "gemini",
      Arg.Is<string>(prompt =>
        prompt.StartsWith("[PREFACE]") && prompt.Contains("pedido do usuario")),
      @"C:\repo",
      Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task GetResponseAsync_ExitCodeDiferenteDeZero_ShouldLancarCliChatException()
  {
    SetupRun(exitCode: 13, output: "erro detalhado da cli");
    var client = CreateClient();

    var exception = await Assert.ThrowsAsync<CliChatException>(() =>
      client.GetResponseAsync([new ChatMessage(ChatRole.User, "pedido")]));

    Assert.Equal("claude", exception.ToolName);
    Assert.Equal(13, exception.ExitCode);
    Assert.Equal("erro detalhado da cli", exception.Output);
  }

  /// <summary>RIC-271: processo encerrado pelo teto de voltas vira excecao PROPRIA, mesmo com
  /// saida parcial — quem decide o retry precisa distinguir de uma falha comum de CLI.</summary>
  [Fact]
  public async Task GetResponseAsync_StoppedAtTurnLimit_ShouldLancarCliTurnLimitException()
  {
    _sessions
      .RunToCompletionAsync(
        Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(),
        Arg.Any<CancellationToken>())
      .Returns(new CliRunResult("session-1", -1, "saida parcial", TimeSpan.FromSeconds(1),
        StoppedAtTurnLimit: 60));
    var client = CreateClient();

    var exception = await Assert.ThrowsAsync<CliTurnLimitException>(() =>
      client.GetResponseAsync([new ChatMessage(ChatRole.User, "pedido")]));

    Assert.Equal(60, exception.Limit);
    Assert.Contains("teto de 60 voltas", exception.Message);
  }

  /// <summary>
  /// A MENSAGEM carrega a causa que a ferramenta escreveu, nao so o codigo (RIC-227, Frente 8).
  /// E a mensagem que vira o motivo da falha da execucao: em 03/08 a causa real
  /// (<c>Model "gpt-4o-mini" is not available</c>) existia na saida capturada e o banco guardou
  /// apenas "exit code 1" — o operador via um numero e tres tentativas identicas.
  /// </summary>
  [Fact]
  public async Task GetResponseAsync_Falha_MensagemCarregaACausaDaCli()
  {
    SetupRun(exitCode: 1, output: "Error: Model \"gpt-4o-mini\" from --model flag is not available.");
    var client = CreateClient();

    var exception = await Assert.ThrowsAsync<CliChatException>(() =>
      client.GetResponseAsync([new ChatMessage(ChatRole.User, "pedido")]));

    Assert.Contains("gpt-4o-mini", exception.Message);
    Assert.Contains("not available", exception.Message);
    Assert.Contains("exit code 1", exception.Message);
  }

  /// <summary>O banner do inicio nao serve de diagnostico: a causa fica no fim.</summary>
  [Fact]
  public async Task GetResponseAsync_Falha_UsaOFimDaSaidaNaoOInicio()
  {
    SetupRun(
      exitCode: 2,
      output: "banner da ferramenta v1.2.3\ncarregando config\nError: credencial expirada");
    var client = CreateClient();

    var exception = await Assert.ThrowsAsync<CliChatException>(() =>
      client.GetResponseAsync([new ChatMessage(ChatRole.User, "p")]));

    Assert.Contains("credencial expirada", exception.Message);
  }

  /// <summary>Escape de terminal nao pode poluir a mensagem de erro.</summary>
  [Fact]
  public async Task GetResponseAsync_Falha_MensagemVemSemEscapeDeTerminal()
  {
    SetupRun(exitCode: 1, output: $"{Escape}[31mError: acesso negado{Escape}[0m");
    var client = CreateClient();

    var exception = await Assert.ThrowsAsync<CliChatException>(() =>
      client.GetResponseAsync([new ChatMessage(ChatRole.User, "p")]));

    Assert.Contains("Error: acesso negado", exception.Message);
    Assert.DoesNotContain(Escape, exception.Message);
  }

  /// <summary>Sem saida, a mensagem diz isso — em vez de sugerir uma causa que nao existe.</summary>
  [Fact]
  public async Task GetResponseAsync_FalhaSemSaida_DizQueNaoHaCausaRegistrada()
  {
    SetupRun(exitCode: 137, output: "   ");
    var client = CreateClient();

    var exception = await Assert.ThrowsAsync<CliChatException>(() =>
      client.GetResponseAsync([new ChatMessage(ChatRole.User, "p")]));

    Assert.Contains("sem saida", exception.Message);
    Assert.Contains("137", exception.Message);
  }

  [Fact]
  public async Task GetStreamingResponseAsync_ShouldEmitirUpdateUnicoComTextoCompleto()
  {
    SetupRun(output: "resposta completa");
    var client = CreateClient();

    var updates = new List<ChatResponseUpdate>();
    await foreach (var update in client.GetStreamingResponseAsync(
      [new ChatMessage(ChatRole.User, "pedido")]))
      updates.Add(update);

    var single = Assert.Single(updates);
    Assert.Equal("resposta completa", single.Text);
  }

  [Fact]
  public void GetService_TipoProprio_ShouldRetornarInstancia()
  {
    var client = CreateClient();

    Assert.Same(client, client.GetService(typeof(CliChatClient)));
    Assert.Same(client, client.GetService(typeof(IChatClient)));
    Assert.Null(client.GetService(typeof(string)));
  }

  private CliChatClient CreateResumableClient(
    ICliConversationStore conversations,
    string sessionTag = "exec-1")
  {
    _sessions.SupportsSessionResume("claude").Returns(true);
    return new CliChatClient(
      _sessions, CliToolCatalog.Claude, @"C:\workdir", sessionTag, preamble: null,
      conversations: conversations);
  }

  private void SetupTurn(int exitCode = 0, string output = "resposta do turno")
    => _sessions
      .RunConversationTurnAsync(
        Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(),
        Arg.Any<CliConversation>(), Arg.Any<CancellationToken>(), Arg.Any<string?>(),
        Arg.Any<CliExecutionRole?>())
      .Returns(new CliRunResult("session-turn", exitCode, output, TimeSpan.FromSeconds(1)));

  /// <summary>
  /// Sem memoria de conversa injetada nada muda: o caminho continua o spawn one-shot. E o que
  /// mantem a rota de API e as ferramentas sem retomada exatamente como estavam.
  /// </summary>
  [Fact]
  public async Task GetResponseAsync_SemConversationStore_ShouldSeguirOneShot()
  {
    SetupRun();
    var client = CreateClient();

    await client.GetResponseAsync([new ChatMessage(ChatRole.User, "pedido")]);

    await _sessions.Received(1).RunToCompletionAsync(
      Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(),
      Arg.Any<CancellationToken>(), Arg.Any<string?>(), Arg.Any<CliExecutionRole?>());
  }

  /// <summary>Ferramenta que nao sabe retomar sessao nao entra na conversa nem com store.</summary>
  [Fact]
  public async Task GetResponseAsync_FerramentaSemResume_ShouldSeguirOneShot()
  {
    SetupRun();
    _sessions.SupportsSessionResume("gemini").Returns(false);
    var client = new CliChatClient(
      _sessions, CliToolCatalog.Gemini, @"C:\workdir", "exec-1",
      conversations: new FakeConversationStore());

    await client.GetResponseAsync([new ChatMessage(ChatRole.User, "pedido")]);

    await _sessions.Received(1).RunToCompletionAsync(
      Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(),
      Arg.Any<CancellationToken>(), Arg.Any<string?>(), Arg.Any<CliExecutionRole?>());
    await _sessions.DidNotReceive().RunConversationTurnAsync(
      Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(),
      Arg.Any<CliConversation>(), Arg.Any<CancellationToken>(), Arg.Any<string?>(),
      Arg.Any<CliExecutionRole?>());
  }

  /// <summary>Primeiro step da execucao ABRE a conversa e manda o prompt inteiro.</summary>
  [Fact]
  public async Task GetResponseAsync_PrimeiroTurno_ShouldAbrirConversaComPromptInteiro()
  {
    SetupTurn();
    var client = CreateResumableClient(new FakeConversationStore());

    var response = await client.GetResponseAsync(
      [new ChatMessage(ChatRole.User, "=== TASK ===\nfazer a coisa")]);

    Assert.Equal("resposta do turno", response.Text);
    await _sessions.Received(1).RunConversationTurnAsync(
      "exec-1", "claude",
      Arg.Is<string>(prompt => prompt.Contains("fazer a coisa")), @"C:\workdir",
      Arg.Is<CliConversation>(c => c.IsNew), Arg.Any<CancellationToken>(), Arg.Any<string?>(),
      Arg.Any<CliExecutionRole?>());
  }

  /// <summary>
  /// Step seguinte RETOMA a conversa e nao reenvia o bloco que ela ja recebeu — e a economia
  /// que a RIC-66 existe para conseguir.
  /// </summary>
  [Fact]
  public async Task GetResponseAsync_SegundoTurno_ShouldOmitirBlocoJaEntregue()
  {
    SetupTurn();
    var client = CreateResumableClient(new FakeConversationStore());
    var shared = new ChatMessage(ChatRole.User, "=== RELEVANT KNOWLEDGE ===\nmuito contexto caro");

    await client.GetResponseAsync([shared]);
    await client.GetResponseAsync(
      [shared, new ChatMessage(ChatRole.User, "=== TASK ===\ntarefa do passo 2")]);

    await _sessions.Received(1).RunConversationTurnAsync(
      "exec-1", "claude",
      Arg.Is<string>(prompt =>
        !prompt.Contains("muito contexto caro")
        && prompt.Contains("RELEVANT KNOWLEDGE")
        && prompt.Contains("ja enviado nesta sessao")
        && prompt.Contains("tarefa do passo 2")),
      @"C:\workdir",
      Arg.Is<CliConversation>(c => !c.IsNew), Arg.Any<CancellationToken>(), Arg.Any<string?>(),
      Arg.Any<CliExecutionRole?>());
  }

  /// <summary>Bloco que MUDOU entre um passo e outro volta por inteiro.</summary>
  [Fact]
  public async Task GetResponseAsync_BlocoAlterado_ShouldSerReenviadoPorInteiro()
  {
    SetupTurn();
    var client = CreateResumableClient(new FakeConversationStore());

    await client.GetResponseAsync(
      [new ChatMessage(ChatRole.User, "=== ARTEFATOS DA ATIVIDADE ===\nspec.md")]);
    await client.GetResponseAsync(
      [new ChatMessage(ChatRole.User, "=== ARTEFATOS DA ATIVIDADE ===\nspec.md, plan.md")]);

    await _sessions.Received(1).RunConversationTurnAsync(
      Arg.Any<string>(), Arg.Any<string>(),
      Arg.Is<string>(prompt => prompt.Contains("spec.md, plan.md")), Arg.Any<string>(),
      Arg.Is<CliConversation>(c => !c.IsNew), Arg.Any<CancellationToken>(), Arg.Any<string?>(),
      Arg.Any<CliExecutionRole?>());
  }

  /// <summary>
  /// Turno que falha nao pode registrar entrega: o bloco que a ferramenta nao chegou a
  /// processar precisa voltar inteiro no turno seguinte.
  /// </summary>
  [Fact]
  public async Task GetResponseAsync_TurnoQueFalhou_ShouldNaoRegistrarEntrega()
  {
    SetupTurn(exitCode: 1, output: "erro");
    var store = new FakeConversationStore();
    var client = CreateResumableClient(store);

    await Assert.ThrowsAsync<CliChatException>(() =>
      client.GetResponseAsync([new ChatMessage(ChatRole.User, "=== TASK ===\ntarefa")]));

    Assert.Empty(store.RecordedParts);
  }

  /// <summary>
  /// Sessao perdida no meio do workflow degrada UMA vez para o prompt completo em vez de matar
  /// o step: o store da ferramenta e local e volatil.
  /// </summary>
  [Fact]
  public async Task GetResponseAsync_RetomadaSemSaida_ShouldCairNoPromptCompleto()
  {
    var store = new FakeConversationStore();
    var client = CreateResumableClient(store);

    SetupTurnFor(isNew: true, exitCode: 0, output: "abertura ok");
    SetupTurnFor(isNew: false, exitCode: 1, output: string.Empty);
    SetupRun(output: "resposta pelo caminho completo");

    var shared = new ChatMessage(ChatRole.User, "=== RELEVANT KNOWLEDGE ===\ncontexto caro");
    await client.GetResponseAsync([shared]);
    var response = await client.GetResponseAsync([shared]);

    Assert.Equal("resposta pelo caminho completo", response.Text);
    Assert.True(store.Forgotten);
    await _sessions.Received(1).RunToCompletionAsync(
      "exec-1", "claude", Arg.Is<string>(prompt => prompt.Contains("contexto caro")), @"C:\workdir",
      Arg.Any<CancellationToken>(), Arg.Any<string?>(), Arg.Any<CliExecutionRole?>());
  }

  /// <summary>
  /// Excecao ao RETOMAR tambem degrada — a sessao pode ter sumido do lado da ferramenta e o
  /// erro chega como falha do processo, nao como exit code.
  /// </summary>
  [Fact]
  public async Task GetResponseAsync_RetomadaQueLanca_ShouldCairNoPromptCompleto()
  {
    var store = new FakeConversationStore();
    var client = CreateResumableClient(store);

    SetupTurnFor(isNew: true, exitCode: 0, output: "abertura ok");
    _sessions.RunConversationTurnAsync(
        Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(),
        Arg.Is<CliConversation>(c => !c.IsNew), Arg.Any<CancellationToken>(), Arg.Any<string?>(),
        Arg.Any<CliExecutionRole?>())
      .Returns<CliRunResult>(_ => throw new InvalidOperationException("sessao inexistente"));
    SetupRun(output: "resposta pelo caminho completo");

    var shared = new ChatMessage(ChatRole.User, "=== WORKSPACE ===\ncwd");
    await client.GetResponseAsync([shared]);
    var response = await client.GetResponseAsync([shared]);

    Assert.Equal("resposta pelo caminho completo", response.Text);
    Assert.True(store.Forgotten);
  }

  /// <summary>
  /// Falha ao ABRIR a conversa e falha de verdade: o prompt ja era o completo, e repeti-lo so
  /// pagaria a conta duas vezes para receber o mesmo erro.
  /// </summary>
  [Fact]
  public async Task GetResponseAsync_FalhaNaAbertura_ShouldLancarSemRepetirOPrompt()
  {
    SetupTurn(exitCode: 7, output: "credencial expirada");
    var store = new FakeConversationStore();
    var client = CreateResumableClient(store);

    var exception = await Assert.ThrowsAsync<CliChatException>(() =>
      client.GetResponseAsync([new ChatMessage(ChatRole.User, "pedido")]));

    Assert.Equal(7, exception.ExitCode);
    Assert.False(store.Forgotten);
    await _sessions.DidNotReceive().RunToCompletionAsync(
      Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(),
      Arg.Any<CancellationToken>(), Arg.Any<string?>(), Arg.Any<CliExecutionRole?>());
  }

  /// <summary>
  /// O consumo MEDIDO continua chegando ao chamador no turno de conversa — e o numero que
  /// prova se a retomada economizou (RIC-227, Frente 5).
  /// </summary>
  [Fact]
  public async Task GetResponseAsync_TurnoDeConversa_ShouldPropagarConsumoMedido()
  {
    var client = CreateResumableClient(new FakeConversationStore());

    _sessions.RunConversationTurnAsync(
        Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(),
        Arg.Any<CliConversation>(), Arg.Any<CancellationToken>(), Arg.Any<string?>(),
        Arg.Any<CliExecutionRole?>())
      .Returns(new CliRunResult(
        "s1", 0, "ok", TimeSpan.Zero,
        new CliUsage(10, 5, 100, 20, 0.42m, Turns: 3, ApiDurationMs: 1234)));

    var response = await client.GetResponseAsync([new ChatMessage(ChatRole.User, "pedido")]);

    Assert.Equal(135, client.LastUsage!.TotalTokens);
    Assert.Equal(3, client.LastUsage.Turns);
    Assert.Equal(130, response.Usage!.InputTokenCount);
  }

  /// <summary>
  /// Abertura com exit 0 e saida vazia devolve o vazio, igual ao spawn one-shot faz hoje. So a
  /// RETOMADA trata saida vazia como sessao perdida — na abertura nao ha sessao anterior para
  /// culpar, e inventar um erro aqui mudaria o comportamento de quem nao usa conversa.
  /// </summary>
  [Fact]
  public async Task GetResponseAsync_AberturaComSaidaVazia_ShouldDevolverVazioSemDegradar()
  {
    SetupTurn(exitCode: 0, output: "   ");
    var store = new FakeConversationStore();
    var client = CreateResumableClient(store);

    var response = await client.GetResponseAsync([new ChatMessage(ChatRole.User, "pedido")]);

    Assert.Equal(string.Empty, response.Text);
    Assert.False(store.Forgotten);
    await _sessions.DidNotReceive().RunToCompletionAsync(
      Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(),
      Arg.Any<CancellationToken>(), Arg.Any<string?>(), Arg.Any<CliExecutionRole?>());
  }

  private void SetupTurnFor(bool isNew, int exitCode, string output)
    => _sessions
      .RunConversationTurnAsync(
        Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(),
        Arg.Is<CliConversation>(c => c.IsNew == isNew), Arg.Any<CancellationToken>(),
        Arg.Any<string?>(), Arg.Any<CliExecutionRole?>())
      .Returns(new CliRunResult("session-turn", exitCode, output, TimeSpan.Zero));

  /// <summary>Store de conversa em memoria com o minimo que o cliente usa.</summary>
  private sealed class FakeConversationStore : ICliConversationStore
  {
    private readonly Dictionary<string, Guid> _conversations = [];
    private readonly Dictionary<Guid, HashSet<string>> _delivered = [];

    public bool Forgotten { get; private set; }

    public IReadOnlyCollection<string> RecordedParts
      => _delivered.Values.SelectMany(parts => parts).ToArray();

    public CliConversation NextTurn(string sessionTag, string cliTool)
    {
      var key = $"{sessionTag}|{cliTool}";
      if (_conversations.TryGetValue(key, out var existing))
        return new CliConversation(existing, IsNew: false);

      var id = Guid.NewGuid();
      _conversations[key] = id;
      return new CliConversation(id, IsNew: true);
    }

    public IReadOnlyCollection<string> DeliveredParts(Guid conversationId)
      => _delivered.TryGetValue(conversationId, out var parts) ? parts.ToArray() : [];

    public void RecordDelivered(Guid conversationId, IReadOnlyCollection<string> parts)
    {
      if (parts.Count == 0)
        return;

      if (!_delivered.TryGetValue(conversationId, out var known))
        _delivered[conversationId] = known = [];

      foreach (var part in parts)
        known.Add(part);
    }

    public void Forget(string sessionTag, string cliTool)
    {
      Forgotten = true;
      if (_conversations.Remove($"{sessionTag}|{cliTool}", out var id))
        _delivered.Remove(id);
    }
  }
}
