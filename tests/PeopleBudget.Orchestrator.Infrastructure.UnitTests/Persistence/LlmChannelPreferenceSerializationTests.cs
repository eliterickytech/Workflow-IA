using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Infrastructure.Persistence;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;

public class LlmChannelPreferenceSerializationTests
{
  [Theory]
  [InlineData("api", ELlmChannel.ApiKey)]
  [InlineData("cli", ELlmChannel.Cli)]
  public void MongoRoundtrip_PreservesPreferenceAndBothCredentials(string choice, ELlmChannel expected)
  {
    MongoClassMapRegistration.Register();
    var reference = UserLlmProviderRef.Create(AiProviderId.CreateNew(), "encrypted-key");
    reference.SetReadiness(true, true, null);
    reference.SetPreferredChannel(choice);
    var document = reference.ToBsonDocument();
    Assert.Equal(choice, document["preferredChannel"].AsString);

    var restored = BsonSerializer.Deserialize<UserLlmProviderRef>(document);
    Assert.Equal(expected, restored.ResolveChannel());
    Assert.True(restored.HasApiToken);
    Assert.True(restored.CliReady);

    document.Remove("preferredChannel");
    Assert.Equal(ELlmChannel.ApiKey, BsonSerializer.Deserialize<UserLlmProviderRef>(document).ResolveChannel());
  }

  [Theory]
  [InlineData("api", false, true)]
  [InlineData("cli", true, false)]
  public void UnavailablePreferredChannel_DoesNotUseTheOther(string choice, bool hasKey, bool cliReady)
  {
    var reference = UserLlmProviderRef.Create(AiProviderId.CreateNew(), hasKey ? "encrypted-key" : null);
    reference.SetReadiness(cliReady, cliReady, null);
    reference.SetPreferredChannel(choice);
    Assert.Equal(ELlmChannel.None, reference.ResolveChannel());
  }
}
