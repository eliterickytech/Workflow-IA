using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Infrastructure.LLM;
using DomainUser = PeopleBudget.Orchestrator.Domain.Aggregates.User.User;
using UserLlmProviderRef = PeopleBudget.Orchestrator.Domain.Aggregates.User.UserLlmProviderRef;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.LLM;

/// <summary>
/// Cobre o roteamento por canal do ChannelAwarePromptCompletion: ApiKey -> IChatClient;
/// Cli -> CLI do provider default (nao "claude" fixo); None -> sem geracao; e o degrade
/// de ApiKey para CLI quando nenhum IChatClient e resolvido.
/// </summary>
public class ChannelAwarePromptCompletionTests
{
  private readonly IUserRepository _users = Substitute.For<IUserRepository>();
  private readonly ICliSessionManager _sessions = Substitute.For<ICliSessionManager>();
  private readonly ICliToolResolver _cliTools = Substitute.For<ICliToolResolver>();
  private readonly IRagChatClientFactory _chatFactory = Substitute.For<IRagChatClientFactory>();
  private readonly ILogger<ChannelAwarePromptCompletion> _logger =
    Substitute.For<ILogger<ChannelAwarePromptCompletion>>();

  private ChannelAwarePromptCompletion Sut() =>
    new(_users, _sessions, _cliTools, _chatFactory, _logger);

  private static DomainUser UserWithDefault(AiProviderId providerId, string? apiToken, bool? authenticated)
  {
    var user = DomainUser.CreateLocal("dev@totvs.com.br", "Dev", "hash");
    var reference = UserLlmProviderRef.Create(providerId, apiToken);
    if (authenticated is not null)
      reference.SetReadiness(installed: true, authenticated: authenticated, detail: null);
    user.Projects.First().SetLlmProviders(new[] { reference });
    user.SetDefaultLlmProvider(providerId);
    return user;
  }

  private void WireUser(DomainUser user)
    => _users.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);

  private void WireCli(string tool, string output)
  {
    _cliTools.ResolveToolNameAsync(Arg.Any<AiProviderId>(), Arg.Any<CancellationToken>()).Returns(tool);
    _sessions.RunToCompletionAsync(
        Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
      .Returns(new CliRunResult("sid", 0, output, TimeSpan.Zero));
  }

  [Fact]
  public async Task CompleteAsync_ChannelCli_RunsDefaultProviderCli()
  {
    var providerId = AiProviderId.CreateNew();
    var user = UserWithDefault(providerId, apiToken: null, authenticated: true);
    WireUser(user);
    WireCli("codex", "saida-cli");

    var result = await Sut().CompleteAsync("knowledge-qa", "cwd", "prompt", user.Id.Value.ToString());

    Assert.Equal(ELlmChannel.Cli, result.Channel);
    Assert.Equal("saida-cli", result.Output);
    await _sessions.Received(1).RunToCompletionAsync(
      "knowledge-qa", "codex", "prompt", "cwd", Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task CompleteAsync_ChannelApiKey_UsesChatClient()
  {
    var providerId = AiProviderId.CreateNew();
    var user = UserWithDefault(providerId, apiToken: "cipher", authenticated: null);
    WireUser(user);
    _chatFactory.ResolveAsync(Arg.Any<CancellationToken>()).Returns(new FakeChatClient("resposta-api"));

    var result = await Sut().CompleteAsync("knowledge-qa", "cwd", "prompt", user.Id.Value.ToString());

    Assert.Equal(ELlmChannel.ApiKey, result.Channel);
    Assert.Equal("resposta-api", result.Output);
    await _sessions.DidNotReceive().RunToCompletionAsync(
      Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task CompleteAsync_ChannelApiKey_NoChatClient_FallsBackToCli()
  {
    var providerId = AiProviderId.CreateNew();
    var user = UserWithDefault(providerId, apiToken: "cipher", authenticated: null);
    WireUser(user);
    _chatFactory.ResolveAsync(Arg.Any<CancellationToken>()).Returns((IChatClient?)null);
    WireCli("claude", "saida-cli");

    var result = await Sut().CompleteAsync("knowledge-qa", "cwd", "prompt", user.Id.Value.ToString());

    Assert.Equal(ELlmChannel.Cli, result.Channel);
    Assert.Equal("saida-cli", result.Output);
  }

  [Fact]
  public async Task CompleteAsync_ChannelNone_ReturnsNoneWithoutGenerating()
  {
    var providerId = AiProviderId.CreateNew();
    var user = UserWithDefault(providerId, apiToken: null, authenticated: false);
    WireUser(user);

    var result = await Sut().CompleteAsync("knowledge-qa", "cwd", "prompt", user.Id.Value.ToString());

    Assert.Equal(ELlmChannel.None, result.Channel);
    Assert.Null(result.Output);
    await _sessions.DidNotReceive().RunToCompletionAsync(
      Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    await _chatFactory.DidNotReceive().ResolveAsync(Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task CompleteAsync_NoUser_ReturnsNone()
  {
    var result = await Sut().CompleteAsync("knowledge-qa", "cwd", "prompt", null);

    Assert.Equal(ELlmChannel.None, result.Channel);
    Assert.Null(result.Output);
  }

  private void WireResumableCli(string tool)
  {
    _cliTools.ResolveToolNameAsync(Arg.Any<AiProviderId>(), Arg.Any<CancellationToken>()).Returns(tool);
    _sessions.SupportsSessionResume(tool).Returns(true);
  }

  [Fact]
  public async Task CompleteAsync_WithLiveSession_SendsOnlyTheContinuation()
  {
    var providerId = AiProviderId.CreateNew();
    var user = UserWithDefault(providerId, apiToken: null, authenticated: true);
    WireUser(user);
    WireResumableCli("copilot");

    var session = Guid.NewGuid();
    _sessions.RunConversationTurnAsync(
        Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(),
        Arg.Any<CliConversation>(), Arg.Any<CancellationToken>())
      .Returns(new CliRunResult("sid", 0, "resposta-incremental", TimeSpan.Zero));

    var result = await Sut().CompleteAsync(
      "spec-assistant", "cwd",
      new PromptTurn("prompt-gigante-de-abertura", "so-a-fala-nova", session, "copilot"),
      user.Id.Value.ToString());

    Assert.Equal(ELlmChannel.Cli, result.Channel);
    Assert.Equal(session, result.CliSessionId);
    Assert.Equal("copilot", result.CliTool);
    await _sessions.Received(1).RunConversationTurnAsync(
      "spec-assistant", "copilot", "so-a-fala-nova", "cwd",
      Arg.Is<CliConversation>(c => c.Id == session && !c.IsNew), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task CompleteAsync_SessionFromAnotherTool_StartsOver()
  {
    var providerId = AiProviderId.CreateNew();
    var user = UserWithDefault(providerId, apiToken: null, authenticated: true);
    WireUser(user);
    WireResumableCli("copilot");
    _sessions.RunConversationTurnAsync(
        Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(),
        Arg.Any<CliConversation>(), Arg.Any<CancellationToken>())
      .Returns(new CliRunResult("sid", 0, "resposta", TimeSpan.Zero));

    var result = await Sut().CompleteAsync(
      "spec-assistant", "cwd",
      new PromptTurn("abertura", "continuacao", Guid.NewGuid(), "claude"),
      user.Id.Value.ToString());

    Assert.Equal("copilot", result.CliTool);
    await _sessions.Received(1).RunConversationTurnAsync(
      "spec-assistant", "copilot", "abertura", "cwd",
      Arg.Is<CliConversation>(c => c.IsNew), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task CompleteAsync_LostSession_FallsBackToTheFullPrompt()
  {
    var providerId = AiProviderId.CreateNew();
    var user = UserWithDefault(providerId, apiToken: null, authenticated: true);
    WireUser(user);
    WireResumableCli("copilot");

    var session = Guid.NewGuid();
    _sessions.RunConversationTurnAsync(
        Arg.Any<string>(), Arg.Any<string>(), "continuacao", Arg.Any<string>(),
        Arg.Any<CliConversation>(), Arg.Any<CancellationToken>())
      .Returns(new CliRunResult("sid", 1, string.Empty, TimeSpan.Zero));
    _sessions.RunConversationTurnAsync(
        Arg.Any<string>(), Arg.Any<string>(), "abertura", Arg.Any<string>(),
        Arg.Any<CliConversation>(), Arg.Any<CancellationToken>())
      .Returns(new CliRunResult("sid", 0, "resposta-completa", TimeSpan.Zero));

    var result = await Sut().CompleteAsync(
      "spec-assistant", "cwd",
      new PromptTurn("abertura", "continuacao", session, "copilot"),
      user.Id.Value.ToString());

    Assert.Equal("resposta-completa", result.Output);
    Assert.NotEqual(session, result.CliSessionId);
    await _sessions.Received(1).RunConversationTurnAsync(
      "spec-assistant", "copilot", "abertura", "cwd",
      Arg.Is<CliConversation>(c => c.IsNew), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task CompleteAsync_ToolWithoutResume_KeepsTheOneShotPath()
  {
    var providerId = AiProviderId.CreateNew();
    var user = UserWithDefault(providerId, apiToken: null, authenticated: true);
    WireUser(user);
    WireCli("codex", "saida-cli");

    var result = await Sut().CompleteAsync(
      "spec-assistant", "cwd",
      new PromptTurn("abertura", "continuacao", Guid.NewGuid(), "codex"),
      user.Id.Value.ToString());

    Assert.Equal("saida-cli", result.Output);
    Assert.Null(result.CliSessionId);
    await _sessions.Received(1).RunToCompletionAsync(
      "spec-assistant", "codex", "abertura", "cwd", Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task ExplicitCli_KeepsTokenButNeverCallsApi_RecordsActualChannel()
  {
    var id = AiProviderId.CreateNew();
    var user = UserWithDefault(id, "cipher", true);
    user.DefaultLlmProviderRef!.SetPreferredChannel("cli");
    WireUser(user);
    WireCli("codex", "resposta-cli");
    var sut = Sut();

    var result = await sut.CompleteAsync("knowledge-qa", "cwd", "prompt", user.Id.Value.ToString());

    Assert.Equal(ELlmChannel.Cli, result.Channel);
    Assert.Equal(new[] { ELlmChannel.Cli }, sut.UsedChannels);
    Assert.Equal("cipher", user.DefaultLlmProviderRef.ApiTokenEncrypted);
    await _chatFactory.DidNotReceive().ResolveAsync(Arg.Any<CancellationToken>());
    await _chatFactory.DidNotReceive().ResolveForProviderAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
  }

  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  public async Task ExplicitApi_UsesOnlySelectedProvider_AndNeverFallsBack(bool success)
  {
    var id = AiProviderId.CreateNew();
    var user = UserWithDefault(id, "cipher", true);
    user.DefaultLlmProviderRef!.SetPreferredChannel("api");
    WireUser(user);
    WireCli("codex", "nao-deve-rodar");
    _chatFactory.ResolveForProviderAsync(id.Value, Arg.Any<CancellationToken>())
      .Returns(success ? new FakeChatClient("resposta-api") : (IChatClient?)null);
    var sut = Sut();

    if (success)
    {
      var result = await sut.CompleteAsync("knowledge-qa", "cwd", "prompt", user.Id.Value.ToString());
      Assert.Equal(ELlmChannel.ApiKey, result.Channel);
      Assert.Equal(new[] { ELlmChannel.ApiKey }, sut.UsedChannels);
    }
    else
      await Assert.ThrowsAsync<PeopleBudget.Orchestrator.Domain.Exceptions.DomainException>(() =>
        sut.CompleteAsync("knowledge-qa", "cwd", "prompt", user.Id.Value.ToString()));

    await _sessions.DidNotReceive().RunToCompletionAsync(
      Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    await _chatFactory.DidNotReceive().ResolveAsync(Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task ExplicitApi_RestrictedMode_DoesNotSwitchToCli()
  {
    var user = UserWithDefault(AiProviderId.CreateNew(), "cipher", true);
    user.DefaultLlmProviderRef!.SetPreferredChannel("api");
    WireUser(user);
    await Assert.ThrowsAsync<PeopleBudget.Orchestrator.Domain.Exceptions.DomainException>(() =>
      Sut().CompleteAsync("database", "cwd", "prompt", user.Id.Value.ToString(), restrictedScriptSession: true));
    await _cliTools.DidNotReceive().ResolveToolNameAsync(Arg.Any<AiProviderId>(), Arg.Any<CancellationToken>());
  }


  private sealed class FakeChatClient : IChatClient
  {
    private readonly string _text;
    public FakeChatClient(string text) => _text = text;

    public Task<ChatResponse> GetResponseAsync(
      IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
      => Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, _text)));

    public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
      IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
      => throw new NotSupportedException();

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public void Dispose() { }
  }
}
