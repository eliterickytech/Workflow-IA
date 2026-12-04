using PeopleBudget.Orchestrator.Shared.Integrations;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.Tools;

/// <summary>
/// Credencial nao trafega mais por variavel de ambiente. Os nomes que ja carregaram uma servem
/// agora para apaga-los do ambiente herdado pelos processos filhos: se um nome faltar na lista,
/// o valor gravado no Windows de quem roda o orquestrador volta a valer no lugar do cadastro.
/// </summary>
public class IntegrationEnvironmentTests
{
  [Theory]
  [InlineData("JIRA_HOST")]
  [InlineData("JIRA_API_TOKEN")]
  [InlineData("JIRA_USER")]
  [InlineData("JIRA_API_KEY")]
  [InlineData("AZURE_DEVOPS_EXT_PAT")]
  [InlineData("AZURE_DEVOPS_ORG")]
  [InlineData("AZURE_DEVOPS_API_KEY")]
  [InlineData("LINEAR_API_TOKEN")]
  [InlineData("GITHUB_TOKEN")]
  [InlineData("BITBUCKET_TOKEN")]
  public void CredentialVariables_CoverEveryNameThatEverCarriedACredential(string name)
    => Assert.Contains(name, IntegrationEnvironment.CredentialVariables);

  [Fact]
  public void CredentialVariables_IgnoreCase()
    => Assert.Contains("jira_api_token", IntegrationEnvironment.CredentialVariables);

  [Fact]
  public void EveryKnownKindHasVariableNames()
  {
    foreach (var kind in IntegrationEnvironment.Kinds)
      Assert.NotNull(IntegrationEnvironment.For(kind));
  }
}
