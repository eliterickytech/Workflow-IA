using PeopleBudget.Orchestrator.Hooks.Domain.Shell;
using PeopleBudget.Orchestrator.Shared.Git;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests;

public class MongoChangeScopeTests
{
  [Theory]
  [InlineData("src/app/repositories/mask.directive.ts", "IMongoCollection", false)]
  [InlineData("src/app/mask.directive.spec.ts", "", false)]
  [InlineData("package.json", "mongodb", false)]
  [InlineData("tests/Repositories/EmployeeRepositoryTests.cs", "IMongoCollection", false)]
  [InlineData("Application/Handlers/MaskHandler.cs", "return label;", false)]
  [InlineData("Application/Queries/MaskQuery.cs", "public record MaskQuery(string Label);", false)]
  [InlineData("Infrastructure/Repositories/EmployeeRepository.cs", "return wrapper.Read();", true)]
  [InlineData("Infrastructure/EmployeeQuery.cs", "return collection.Find(filter);", true)]
  [InlineData("Application/Handler.cs", "return Builders<Employee>.Filter.Eq(x => x.Id, id);", true)]
  public void ClassifiesDataAccessInsteadOfTheNameOfTheAgent(string file, string text, bool required)
    => Assert.Equal(required, MongoChangeScope.RequiresReview(file, null, text));

  [Fact]
  public void DeletingMongoAccessRequiresReview()
    => Assert.True(MongoChangeScope.RequiresReview("Service.cs", "IMongoCollection<Employee> employees;", null));

  [Fact]
  public void ResolvesSuccessiveDirectoryChangesAndGitDirectoryOption()
  {
    var root = Path.GetTempPath();
    var targets = GitCommitTargets.Resolve(["cd \"frontend folder\"", "git -C nested commit -n -m change"], root);
    Assert.Equal(Path.GetFullPath(Path.Combine(root, "frontend folder", "nested")), Assert.Single(targets).Directory);
  }

  [Fact]
  public void GitBashWindowsPathResolvesToTheSameWindowsRepository()
  {
    if (!OperatingSystem.IsWindows()) return;
    var target = GitCommitTargets.Resolve(["cd /c/Projetos/hr-peoplebudget/hr-peoplebudget-ui", "git commit -n -m change"], Path.GetTempPath());
    Assert.Equal(@"C:\Projetos\hr-peoplebudget\hr-peoplebudget-ui", Assert.Single(target).Directory, ignoreCase: true);
  }
}
