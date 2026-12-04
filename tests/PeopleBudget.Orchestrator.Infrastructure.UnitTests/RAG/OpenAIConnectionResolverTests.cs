using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute.ExceptionExtensions;
using PeopleBudget.Orchestrator.Application.Interfaces.Security;
using PeopleBudget.Orchestrator.Application.Models.Security;
using PeopleBudget.Orchestrator.Domain.Aggregates.AiProvider;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using DomainUser = PeopleBudget.Orchestrator.Domain.Aggregates.User.User;
using UserLlmProviderRef = PeopleBudget.Orchestrator.Domain.Aggregates.User.UserLlmProviderRef;
using PeopleBudget.Orchestrator.RAG.Configuration;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.RAG;

// Cobre a resolucao de conexao OpenAI: IsUsableApiKey (validacao pura) e a
// orquestracao de ResolveAsync. A chave NAO vive mais no provider: ela e do
// USUARIO no contexto, CIFRADA no vinculo (projects[].llmProviders[].apiToken),
// casada pelo provider preferido (DefaultLlmProviderId) e decifrada pelo
// ISecretProtector. Repos + protector + context accessor mockados (NSubstitute).
public class OpenAIConnectionResolverTests
{
  private readonly IAiProviderRepository _providerRepo = Substitute.For<IAiProviderRepository>();
  private readonly IUserRepository _userRepo = Substitute.For<IUserRepository>();
  private readonly ISecretProtector _secret = Substitute.For<ISecretProtector>();
  private readonly IOpenAIConnectionContextAccessor _context = new OpenAIConnectionContextAccessor();
  private readonly ILogger<OpenAIConnectionResolver> _logger = Substitute.For<ILogger<OpenAIConnectionResolver>>();

  // Chave "de verdade" que passa em IsUsableApiKey (>=20 chars, prefixo sk-).
  private const string UsableKey = "sk-abcdefghijklmnopqrstuvwxyz";

  private OpenAIConnectionResolver NewResolver(AiSettings? settings = null)
    => new(
      Options.Create(settings ?? new AiSettings()),
      _providerRepo,
      _userRepo,
      _secret,
      _context,
      _logger);

  // ==== IsUsableApiKey (estatico, puro) ====

  [Fact]
  public async Task SelectedProvider_DoesNotBorrowAnotherProvidersKey_ButEmbeddingsStillCanResolve()
  {
    var selected = AiProviderId.CreateNew();
    var user = UserWithEncryptedKey(AiProviderId.CreateNew(), "other-cipher");
    _context.UserIdOrEmail = user.Id.Value.ToString();
    _userRepo.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    _secret.Unprotect("other-cipher").Returns(UsableKey);

    Assert.Null(await NewResolver().ResolveForProviderAsync(selected.Value));
    Assert.NotNull(await NewResolver().ResolveAsync());
  }

  [Theory]
  [InlineData(null, false)]
  [InlineData("", false)]
  [InlineData("   ", false)]
  [InlineData("sk-short", false)]                        // menos de 20 chars
  [InlineData("sk-YOUR_KEY1234567890abc", false)]        // placeholder YOUR_
  [InlineData("sk-CHANGE_ME1234567890abc", false)]       // placeholder CHANGE_ME
  [InlineData("sk-INVALID1234567890abcdef", false)]      // placeholder INVALID
  [InlineData("pk-1234567890abcdefghij", false)]         // prefixo desconhecido
  [InlineData("sk-abcdefghijklmnopqrstuvwxyz", true)]    // ok
  [InlineData("sess-abcdefghijklmnopqrst", true)]        // ok prefixo sess-
  [InlineData("org-abcdefghijklmnopqrstu", true)]        // ok prefixo org-
  [InlineData("sk-ant-abcdefghijklmnopqrstuvwxyz", false)]
  public void IsUsableApiKey_ClassifiesByLengthPlaceholderAndPrefix(string? key, bool expected)
  {
    Assert.Equal(expected, OpenAIConnectionResolver.IsUsableApiKey(key));
  }

  [Fact]
  public void IsUsableApiKey_TrimsBeforeChecking()
  {
    // Espacos ao redor nao invalidam: a chave e normalizada (Trim) antes.
    Assert.True(OpenAIConnectionResolver.IsUsableApiKey($"  {UsableKey}  "));
  }

  // ==== ResolveAsync: caminho do usuario (unica fonte de chave) ====

  [Fact]
  public async Task ResolveAsync_WhenUserKeyUsable_ReturnsUserConnection()
  {
    var providerId = AiProviderId.CreateNew();
    var user = UserWithEncryptedKey(providerId, "cipher");
    _context.UserIdOrEmail = user.Id.Value.ToString();
    _userRepo.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    // Chave decifrada vem com espacos: o resultado deve estar trimado.
    _secret.Unprotect("cipher").Returns($"  {UsableKey}  ");
    _providerRepo.GetByIdAsync(Arg.Any<AiProviderId>(), Arg.Any<CancellationToken>())
      .Returns(AiProvider.Create("OpenAI", null, isDefault: true));

    var result = await NewResolver().ResolveAsync();

    Assert.NotNull(result);
    Assert.Equal(UsableKey, result!.ApiKey);                 // chave trimada
    Assert.Equal("User:dev@totvs.com.br", result.Source);
    Assert.Equal("gpt-4o-mini", result.ChatModel);           // default de AiSettings
    Assert.Equal("text-embedding-3-large", result.EmbeddingModel);
  }

  [Fact]
  public async Task ResolveAsync_WhenSettingsModelsBlank_FallsBackToDefaults()
  {
    var providerId = AiProviderId.CreateNew();
    var user = UserWithEncryptedKey(providerId, "cipher");
    _context.UserIdOrEmail = user.Id.Value.ToString();
    _userRepo.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    _secret.Unprotect("cipher").Returns(UsableKey);
    // Provider sem models -> ResolveChatModel cai no default embutido.
    _providerRepo.GetByIdAsync(Arg.Any<AiProviderId>(), Arg.Any<CancellationToken>())
      .Returns(AiProvider.Create("OpenAI", null, isDefault: true));
    var settings = new AiSettings { ChatModel = "", EmbeddingModel = "" };

    var result = await NewResolver(settings).ResolveAsync();

    Assert.NotNull(result);
    Assert.Equal("gpt-4o-mini", result!.ChatModel);          // fallback (provider sem models)
    Assert.Equal("text-embedding-3-large", result.EmbeddingModel);
  }

  [Fact]
  public async Task ResolveAsync_WhenNoUserInContext_ReturnsNull()
  {
    _context.UserIdOrEmail = null;

    Assert.Null(await NewResolver().ResolveAsync());
  }

  [Fact]
  public async Task ResolveAsync_WhenUserMissingById_ReturnsNull()
  {
    _context.UserIdOrEmail = Guid.NewGuid().ToString();
    _userRepo.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns((DomainUser?)null);

    Assert.Null(await NewResolver().ResolveAsync());
  }

  [Fact]
  public async Task ResolveAsync_WhenUserInactive_ReturnsNull()
  {
    // Sem membership => AnyActive == false => ignora usuario.
    var user = DomainUser.Create();
    _context.UserIdOrEmail = user.Id.Value.ToString();
    _userRepo.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);

    Assert.Null(await NewResolver().ResolveAsync());
  }

  [Fact]
  public async Task ResolveAsync_WhenUserHasNoDefaultProvider_ReturnsNull()
  {
    // Usuario ativo mas sem provider preferido -> sem chave a resolver.
    var user = DomainUser.CreateLocal("dev@totvs.com.br", "Dev", "hash");
    _context.UserIdOrEmail = user.Id.Value.ToString();
    _userRepo.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);

    Assert.Null(await NewResolver().ResolveAsync());
  }

  [Fact]
  public async Task ResolveAsync_WhenNoEncryptedKeyForDefaultProvider_ReturnsNull()
  {
    // Provider preferido definido, mas o vinculo nao tem apiToken cifrado para ele.
    var user = DomainUser.CreateLocal("dev@totvs.com.br", "Dev", "hash");
    SetDefaultProvider(user, AiProviderId.CreateNew());
    _context.UserIdOrEmail = user.Id.Value.ToString();
    _userRepo.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);

    Assert.Null(await NewResolver().ResolveAsync());
  }

  [Fact]
  public async Task ResolveAsync_WhenDecryptThrows_ReturnsNull()
  {
    var providerId = AiProviderId.CreateNew();
    var user = UserWithEncryptedKey(providerId, "cipher");
    _context.UserIdOrEmail = user.Id.Value.ToString();
    _userRepo.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    _secret.Unprotect("cipher").Throws(new InvalidOperationException("boom"));

    Assert.Null(await NewResolver().ResolveAsync());
  }

  [Fact]
  public async Task ResolveAsync_WhenDecryptedKeyUnusable_ReturnsNull()
  {
    var providerId = AiProviderId.CreateNew();
    var user = UserWithEncryptedKey(providerId, "cipher");
    _context.UserIdOrEmail = user.Id.Value.ToString();
    _userRepo.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    _secret.Unprotect("cipher").Returns("short"); // reprovado por IsUsableApiKey

    Assert.Null(await NewResolver().ResolveAsync());
  }

  [Fact]
  public async Task ResolveAsync_WhenLookupByEmail_ResolvesViaEmail_AndMissingReturnsNull()
  {
    // Nao e Guid -> resolve por email; usuario inexistente -> null.
    _context.UserIdOrEmail = "someone@example.com";
    _userRepo.GetByEmailAsync("someone@example.com", Arg.Any<CancellationToken>())
      .Returns((DomainUser?)null);

    var result = await NewResolver().ResolveAsync();

    Assert.Null(result);
    await _userRepo.Received(1).GetByEmailAsync("someone@example.com", Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task ResolveAsync_WhenUserRepositoryThrows_SwallowsAndReturnsNull()
  {
    _context.UserIdOrEmail = Guid.NewGuid().ToString();
    _userRepo.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>())
      .ThrowsAsync(new InvalidOperationException("boom"));

    Assert.Null(await NewResolver().ResolveAsync());
  }

  // Monta um usuario com um vinculo ativo cujo llmProviders[] tem a FK do provider
  // preferido + o apiToken CIFRADO. Define tambem o DefaultLlmProviderId (setter
  // privado do aggregate) — nao ha metodo de dominio publico para isso.
  [Fact]
  public async Task ResolveAsync_WhenDefaultIsCliWithoutKey_FallsBackToConfiguredOpenAiKey()
  {
    var cliProviderId = AiProviderId.CreateNew();
    var openAiProviderId = AiProviderId.CreateNew();
    var user = DomainUser.CreateLocal("dev@totvs.com.br", "Dev", "hash");
    SetDefaultProvider(user, cliProviderId);
    user.Projects.First().SetLlmProviders(new[]
    {
      UserLlmProviderRef.Create(cliProviderId),
      UserLlmProviderRef.Create(openAiProviderId, "cipher-openai")
    });
    _context.UserIdOrEmail = user.Id.Value.ToString();
    _userRepo.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    _secret.Unprotect("cipher-openai").Returns(UsableKey);
    _providerRepo.GetByIdAsync(Arg.Any<AiProviderId>(), Arg.Any<CancellationToken>())
      .Returns(AiProvider.Create("OpenAI", null, isDefault: false));

    var result = await NewResolver().ResolveAsync();

    Assert.NotNull(result);
    Assert.Equal(UsableKey, result!.ApiKey);
    await _providerRepo.Received(1).GetByIdAsync(openAiProviderId, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task ResolveAsync_WhenMultipleUsableKeys_PrefersDefaultProvider()
  {
    const string defaultKey = "sk-defaultkey1234567890abcdef";
    const string otherKey = "sk-otherkey1234567890abcdefgh";
    var defaultProviderId = AiProviderId.CreateNew();
    var otherProviderId = AiProviderId.CreateNew();
    var user = DomainUser.CreateLocal("dev@totvs.com.br", "Dev", "hash");
    SetDefaultProvider(user, defaultProviderId);
    user.Projects.First().SetLlmProviders(new[]
    {
      UserLlmProviderRef.Create(otherProviderId, "cipher-other"),
      UserLlmProviderRef.Create(defaultProviderId, "cipher-default")
    });
    _context.UserIdOrEmail = user.Id.Value.ToString();
    _userRepo.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    _secret.Unprotect("cipher-default").Returns(defaultKey);
    _secret.Unprotect("cipher-other").Returns(otherKey);
    _providerRepo.GetByIdAsync(Arg.Any<AiProviderId>(), Arg.Any<CancellationToken>())
      .Returns(AiProvider.Create("OpenAI", null, isDefault: true));

    var result = await NewResolver().ResolveAsync();

    Assert.NotNull(result);
    Assert.Equal(defaultKey, result!.ApiKey);
    await _providerRepo.Received(1).GetByIdAsync(defaultProviderId, Arg.Any<CancellationToken>());
  }

  private static DomainUser UserWithEncryptedKey(AiProviderId providerId, string ciphertext, string email = "dev@totvs.com.br")
  {
    var user = DomainUser.CreateLocal(email, "Dev", "hash");
    SetDefaultProvider(user, providerId);
    user.Projects.First().SetLlmProviders(new[] { UserLlmProviderRef.Create(providerId, ciphertext) });
    return user;
  }

  private static void SetDefaultProvider(DomainUser user, AiProviderId id)
    => typeof(DomainUser)
        .GetProperty(nameof(DomainUser.DefaultLlmProviderId))!
        .SetValue(user, id);
}
