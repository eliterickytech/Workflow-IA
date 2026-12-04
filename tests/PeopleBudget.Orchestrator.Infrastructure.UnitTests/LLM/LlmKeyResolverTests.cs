using Microsoft.Extensions.Logging;
using NSubstitute.ExceptionExtensions;
using PeopleBudget.Orchestrator.Application.Interfaces.Security;
using PeopleBudget.Orchestrator.Application.Models.Security;
using PeopleBudget.Orchestrator.Domain.Aggregates.AiProvider;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Infrastructure.LLM;
// Alias de tipos para evitar colisao com os namespaces homonimos (Agent/User).
using AgentAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Agent.Agent;
using AgentLlmConfiguration = PeopleBudget.Orchestrator.Domain.Aggregates.Agent.AgentLlmConfiguration;
using UserAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.User.User;
using UserLlmProviderRef = PeopleBudget.Orchestrator.Domain.Aggregates.User.UserLlmProviderRef;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.LLM;

// Cobre a resolucao de chave/config LLM em 3 tiers:
//  Tier 1 "Agent"     -> override do Agent (chave inline em AgentLlmConfiguration);
//  Tier 2 "UserToken" -> chave do USUARIO para o provider preferido, CIFRADA no
//                        vinculo (projects[].llmProviders[].apiToken), decifrada
//                        pelo ISecretProtector. A chave NAO vive mais no provider;
//  Tier 3 "None"      -> ausencia de chave -> config vazia (ok para backends CLI).
// Repositorio + protector mockados (NSubstitute).
public class LlmKeyResolverTests
{
  [Fact]
  public async Task ExplicitProvider_UsesItsUserTokenAndModelInsteadOfAnotherAgentsInlineKey()
  {
    var agent = NewAgent();
    SetLlmConfig(agent, new AgentLlmConfiguration { ApiKey = "other-provider-key", ModelName = "other-model" });
    var provider = AiProvider.Create("codex", "https://api.openai.com/v1/", false);
    provider.AddModel("gpt-5.3-codex", "Codex");
    _providerRepo.GetByIdAsync(provider.Id, Arg.Any<CancellationToken>()).Returns(provider);
    var user = UserWithEncryptedKey(provider.Id, "cipher-selected");
    _secret.Unprotect("cipher-selected").Returns("selected-key");

    var result = await NewResolver().ResolveAsync(agent, user, provider.Id);

    Assert.Equal("selected-key", result.ApiKey);
    Assert.Equal("gpt-5.3-codex", result.ModelName);
    Assert.Equal("codex", result.ProviderName);
  }

  [Fact]
  public async Task AssignedProvider_ResolvesUserKeyWithoutLegacyInlineConfiguration()
  {
    var provider = AiProvider.Create("codex", null, false);
    var agent = NewAgent();
    agent.SetLlmProvider(provider.Id, AiModelId.CreateNew(), Guid.NewGuid());
    var user = UserWithEncryptedKey(provider.Id, "cipher-assigned");
    _secret.Unprotect("cipher-assigned").Returns("assigned-key");
    _providerRepo.GetByIdAsync(provider.Id, Arg.Any<CancellationToken>()).Returns(provider);
    Assert.Equal("assigned-key", (await NewResolver().ResolveAsync(agent, user)).ApiKey);
  }

  private readonly IAiProviderRepository _providerRepo = Substitute.For<IAiProviderRepository>();
  private readonly ISecretProtector _secret = Substitute.For<ISecretProtector>();
  private readonly ILogger<LlmKeyResolver> _logger = Substitute.For<ILogger<LlmKeyResolver>>();

  private LlmKeyResolver NewResolver() => new(_providerRepo, _secret, _logger);

  // M106: modelo deixou de ser por-agente. Quando nenhum ModelName inline e
  // definido, o resolver cai no default hardcoded "gpt-4o-mini".
  private static AgentAggregate NewAgent()
    => AgentAggregate.Create("Agente", "desc", Guid.NewGuid());

  private static void SetLlmConfig(AgentAggregate agent, AgentLlmConfiguration config)
    => typeof(AgentAggregate).GetProperty(nameof(AgentAggregate.LlmConfiguration))!.SetValue(agent, config);

  private static void SetUserDefaultProvider(UserAggregate user, AiProviderId id)
    => typeof(UserAggregate).GetProperty(nameof(UserAggregate.DefaultLlmProviderId))!.SetValue(user, id);

  // Monta um usuario com um vinculo ativo cujo llmProviders[] tem a FK do provider
  // + o apiToken CIFRADO (ciphertext opaco; o protector mockado o "decifra").
  private static UserAggregate UserWithEncryptedKey(AiProviderId providerId, string ciphertext, string email = "dev@totvs.com.br")
  {
    var user = UserAggregate.CreateLocal(email, "Dev", "hash");
    user.Projects.First().SetLlmProviders(new[] { UserLlmProviderRef.Create(providerId, ciphertext) });
    return user;
  }

  // ==== Tier 1: override do Agent ====

  [Fact]
  public async Task ResolveAsync_Tier1_UsesAgentApiKeyModelAndProviderBaseUrl()
  {
    var agent = NewAgent();
    var providerId = Guid.NewGuid().ToString();
    SetLlmConfig(agent, new AgentLlmConfiguration
    {
      ApiKey = "sk-agent-key",
      ModelName = "modelo-custom",
      LlmProviderId = providerId
    });
    _providerRepo.GetByIdAsync(Arg.Any<AiProviderId>(), Arg.Any<CancellationToken>())
      .Returns(AiProvider.Create("P", "https://base.example", false));

    var config = await NewResolver().ResolveAsync(agent, null);

    Assert.Equal("Agent", config.ResolutionTier);
    Assert.Equal("sk-agent-key", config.ApiKey);
    Assert.Equal("modelo-custom", config.ModelName);
    Assert.Equal("https://base.example", config.ProviderBaseUrl);
  }

  [Fact]
  public async Task ResolveAsync_Tier1_WithoutModelOrProvider_FallsBackToDefaultModelAndNullBaseUrl()
  {
    var agent = NewAgent();
    SetLlmConfig(agent, new AgentLlmConfiguration { ApiKey = "sk-agent-key" }); // sem ModelName/ProviderId

    var config = await NewResolver().ResolveAsync(agent, null);

    Assert.Equal("Agent", config.ResolutionTier);
    Assert.Equal("gpt-4o-mini", config.ModelName);   // default do resolver (M106)
    Assert.Null(config.ProviderBaseUrl);
    await _providerRepo.DidNotReceive().GetByIdAsync(Arg.Any<AiProviderId>(), Arg.Any<CancellationToken>());
  }

  // ==== Tier 2: chave cifrada do usuario ====

  [Fact]
  public async Task ResolveAsync_Tier2_UsesUserEncryptedTokenForAgentTargetProvider()
  {
    var providerId = AiProviderId.CreateNew();
    var agent = NewAgent();
    // Config sem ApiKey (nao dispara Tier 1) mas com LlmProviderId -> targetProviderId.
    SetLlmConfig(agent, new AgentLlmConfiguration { LlmProviderId = providerId.Value.ToString() });
    var user = UserWithEncryptedKey(providerId, "cipher-alvo");
    _secret.Unprotect("cipher-alvo").Returns("sk-alvo");
    _providerRepo.GetByIdAsync(Arg.Any<AiProviderId>(), Arg.Any<CancellationToken>())
      .Returns(AiProvider.Create("Alvo", "https://alvo", false));

    var config = await NewResolver().ResolveAsync(agent, user);

    Assert.Equal("UserToken", config.ResolutionTier);
    Assert.Equal("sk-alvo", config.ApiKey);
    Assert.Equal("gpt-4o-mini", config.ModelName);   // default do resolver (M106)
    Assert.Equal("https://alvo", config.ProviderBaseUrl);
    await _providerRepo.Received(1).GetByIdAsync(Arg.Any<AiProviderId>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task ResolveAsync_Tier2_UsesUserDefaultProviderWhenAgentHasNoTarget()
  {
    var providerId = AiProviderId.CreateNew();
    var agent = NewAgent();
    var user = UserWithEncryptedKey(providerId, "cipher-pref");
    SetUserDefaultProvider(user, providerId); // sem alvo no agente -> cai no default do usuario
    _secret.Unprotect("cipher-pref").Returns("sk-userpref");
    _providerRepo.GetByIdAsync(Arg.Any<AiProviderId>(), Arg.Any<CancellationToken>())
      .Returns(AiProvider.Create("UserPref", null, false));

    var config = await NewResolver().ResolveAsync(agent, user);

    Assert.Equal("UserToken", config.ResolutionTier);
    Assert.Equal("sk-userpref", config.ApiKey);
  }

  // ==== Tier 3: sem chave ====

  [Fact]
  public async Task ResolveAsync_Tier3_WhenNoUserAndNoAgentKey_ReturnsEmptyConfig()
  {
    var agent = NewAgent(); // sem LlmConfiguration; user null -> nenhum alvo

    var config = await NewResolver().ResolveAsync(agent, null);

    Assert.Equal("None", config.ResolutionTier);
    Assert.Equal(string.Empty, config.ApiKey);
    Assert.Equal("gpt-4o-mini", config.ModelName);
    Assert.Null(config.ProviderBaseUrl);
    await _providerRepo.DidNotReceive().GetByIdAsync(Arg.Any<AiProviderId>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task ResolveAsync_Tier3_WhenUserHasNoEncryptedTokenForProvider_ReturnsEmptyConfig()
  {
    var providerId = AiProviderId.CreateNew();
    var agent = NewAgent();
    SetLlmConfig(agent, new AgentLlmConfiguration { LlmProviderId = providerId.Value.ToString() });
    // Usuario ativo, mas o vinculo nao tem apiToken para esse provider.
    var user = UserAggregate.CreateLocal("dev@totvs.com.br", "Dev", "hash");

    var config = await NewResolver().ResolveAsync(agent, user);

    Assert.Equal("None", config.ResolutionTier);
    Assert.Equal(string.Empty, config.ApiKey);
    Assert.Equal("gpt-4o-mini", config.ModelName);
  }

  [Fact]
  public async Task ResolveAsync_Tier3_WhenDecryptFails_ReturnsEmptyConfig()
  {
    var providerId = AiProviderId.CreateNew();
    var agent = NewAgent();
    SetLlmConfig(agent, new AgentLlmConfiguration { LlmProviderId = providerId.Value.ToString() });
    var user = UserWithEncryptedKey(providerId, "cipher-ruim");
    // Decifra falha -> a chave nao e usada -> cai no Tier 3 (config vazia).
    _secret.Unprotect("cipher-ruim").Throws(new InvalidOperationException("boom"));

    var config = await NewResolver().ResolveAsync(agent, user);

    Assert.Equal("None", config.ResolutionTier);
    Assert.Equal(string.Empty, config.ApiKey);
  }
}
