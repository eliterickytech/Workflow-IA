using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.ValueObjects;

/// <summary>RIC-201: parse do requisito e semantica de label selector do matcher
/// (OR dentro do namespace, AND entre namespaces, vazio = universal, requisito
/// ilegivel = nao aplicavel).</summary>
public class CapabilityMatcherTests
{
  private static UserCapabilityProfile Profile(params string[] capabilities)
    => UserCapabilityProfile.FromCapabilities(capabilities);

  [Theory]
  [InlineData("tracker:jira", "tracker", "jira")]
  [InlineData("  TRACKER : JIRA  ", "tracker", "jira")]
  [InlineData("repository:azuredevops", "repository", "azuredevops")]
  public void TryParse_ValidExpression_NormalizesToLowercase(string raw, string ns, string value)
  {
    Assert.True(CapabilityRequirement.TryParse(raw, out var requirement));
    Assert.Equal(ns, requirement!.Namespace);
    Assert.Equal(value, requirement.Value);
    Assert.Equal($"{ns}:{value}", requirement.ToString());
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  [InlineData("semseparador")]
  [InlineData(":valor")]
  [InlineData("namespace:")]
  public void TryParse_InvalidExpression_ReturnsFalse(string? raw)
  {
    Assert.False(CapabilityRequirement.TryParse(raw, out var requirement));
    Assert.Null(requirement);
  }

  [Fact]
  public void Parse_InvalidExpression_ThrowsDomainException()
  {
    Assert.Throws<DomainException>(() => CapabilityRequirement.Parse("semseparador"));
  }

  [Fact]
  public void Normalize_DeduplicatesAndOrders()
  {
    var normalized = CapabilityRequirement.Normalize(
      new[] { "tracker:JIRA", "repository:github", "tracker:jira", "  " });

    Assert.Equal(new[] { "repository:github", "tracker:jira" }, normalized);
  }

  [Fact]
  public void EmptyRequires_IsUniversal()
  {
    Assert.True(CapabilityMatcher.IsApplicable(Array.Empty<string>(), UserCapabilityProfile.Empty));
    Assert.True(CapabilityMatcher.IsApplicable(null, Profile("tracker:jira")));
  }

  [Fact]
  public void SameNamespace_IsAlternative()
  {
    var requires = new[] { "tracker:jira", "tracker:azuredevops" };

    Assert.True(CapabilityMatcher.IsApplicable(requires, Profile("tracker:azuredevops")));
    Assert.True(CapabilityMatcher.IsApplicable(requires, Profile("tracker:jira")));
    Assert.False(CapabilityMatcher.IsApplicable(requires, Profile("tracker:linear")));
  }

  [Fact]
  public void DistinctNamespaces_AreAllRequired()
  {
    var requires = new[] { "tracker:jira", "repository:github" };

    Assert.True(CapabilityMatcher.IsApplicable(requires, Profile("tracker:jira", "repository:github")));
    Assert.False(CapabilityMatcher.IsApplicable(requires, Profile("tracker:jira", "repository:bitbucket")));
    Assert.False(CapabilityMatcher.IsApplicable(requires, Profile("tracker:jira")));
  }

  [Fact]
  public void UnknownNamespace_IsNotSatisfied()
  {
    Assert.False(CapabilityMatcher.IsApplicable(new[] { "tracke:jira" }, Profile("tracker:jira")));
  }

  [Fact]
  public void MalformedRequirement_IsNotApplicable()
  {
    Assert.False(CapabilityMatcher.IsApplicable(new[] { "tracker" }, Profile("tracker:jira")));
  }

  [Fact]
  public void EmptyProfile_SatisfiesOnlyUniversal()
  {
    Assert.True(CapabilityMatcher.IsApplicable(Array.Empty<string>(), UserCapabilityProfile.Empty));
    Assert.False(CapabilityMatcher.IsApplicable(new[] { "tracker:jira" }, UserCapabilityProfile.Empty));
  }

  [Fact]
  public void ValuesOf_ProjectsNamespaceWithoutPrefix()
  {
    var profile = Profile("harness:claude", "harness:copilot", "tracker:jira");

    var harnesses = profile.ValuesOf("harness").OrderBy(value => value).ToList();

    Assert.Equal(new[] { "claude", "copilot" }, harnesses);
  }
}
