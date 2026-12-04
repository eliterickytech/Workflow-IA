using PeopleBudget.Orchestrator.Domain.Aggregates.PromptTemplate;
using PeopleBudget.Orchestrator.Domain.Catalogs;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Runtime.Execution.Routing;

internal static class PromptTemplateFixture
{
  public static PromptTemplate CreateTemplate()
  {
    using var stream = typeof(PromptTemplateFixture).Assembly.GetManifestResourceStream("test-cli-preamble")!;
    using var reader = new StreamReader(stream);
    return PromptTemplate.Create(AgentPromptTemplateNames.CliStepPreamble, reader.ReadToEnd(), Guid.NewGuid());
  }

  public static IPromptTemplateRepository CreateRepository()
  {
    var repository = Substitute.For<IPromptTemplateRepository>();
    repository.GetByNameAsync(AgentPromptTemplateNames.CliStepPreamble, Arg.Any<CancellationToken>()).Returns(CreateTemplate());
    return repository;
  }
}
