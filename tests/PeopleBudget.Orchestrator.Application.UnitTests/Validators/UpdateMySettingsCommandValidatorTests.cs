using PeopleBudget.Orchestrator.Application.Commands.Users;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Validators.Users;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Validators;

public class UpdateMySettingsCommandValidatorTests
{
  private static UpdateMySettingsCommand Command(UpdateUserSettingsRequest request)
    => new(Guid.NewGuid().ToString(), request);

  [Fact]
  public void EmptyRequest_Passes()
  {
    // Todas as secoes null => nenhuma regra condicional dispara.
    var validator = new UpdateMySettingsCommandValidator();

    var result = validator.Validate(Command(new UpdateUserSettingsRequest()));

    Assert.True(result.IsValid);
  }

  [Fact]
  public void FullyPopulatedRequest_Passes()
  {
    var validator = new UpdateMySettingsCommandValidator();
    var request = new UpdateUserSettingsRequest(
      SubProjectPaths: new List<SubProjectPathInput> { new("Worker", "C:/repos/worker") },
      Tracker: new TrackerSettingsInput("jira", "ricardo", "https://jira", "org", "proj", "pat"),
      Repository: new RepositorySettingsInput("github", "ricardo", "https://github", "org", "pat"));

    var result = validator.Validate(Command(request));

    Assert.True(result.IsValid);
  }

  [Fact]
  public void TrackerWithEmptyProvider_Fails()
  {
    var validator = new UpdateMySettingsCommandValidator();
    var request = new UpdateUserSettingsRequest(Tracker: new TrackerSettingsInput("", "ricardo"));

    var result = validator.Validate(Command(request));

    Assert.False(result.IsValid);
    Assert.True(result.HasErrorFor("Request.Tracker.Provider"));
  }

  [Fact]
  public void TrackerWithEmptyUser_Fails()
  {
    var validator = new UpdateMySettingsCommandValidator();
    var request = new UpdateUserSettingsRequest(Tracker: new TrackerSettingsInput("jira", ""));

    var result = validator.Validate(Command(request));

    Assert.False(result.IsValid);
    Assert.True(result.HasErrorFor("Request.Tracker.User"));
  }

  [Fact]
  public void TrackerWithUserTooLong_Fails()
  {
    var validator = new UpdateMySettingsCommandValidator();
    var request = new UpdateUserSettingsRequest(Tracker: new TrackerSettingsInput("jira", new string('u', 201)));

    var result = validator.Validate(Command(request));

    Assert.False(result.IsValid);
    Assert.True(result.HasErrorFor("Request.Tracker.User"));
  }

  [Fact]
  public void RepositoryWithEmptyProvider_Fails()
  {
    var validator = new UpdateMySettingsCommandValidator();
    var request = new UpdateUserSettingsRequest(Repository: new RepositorySettingsInput("", "ricardo"));

    var result = validator.Validate(Command(request));

    Assert.False(result.IsValid);
    Assert.True(result.HasErrorFor("Request.Repository.Provider"));
  }

  [Fact]
  public void RepositoryWithEmptyUser_Fails()
  {
    var validator = new UpdateMySettingsCommandValidator();
    var request = new UpdateUserSettingsRequest(Repository: new RepositorySettingsInput("github", ""));

    var result = validator.Validate(Command(request));

    Assert.False(result.IsValid);
    Assert.True(result.HasErrorFor("Request.Repository.User"));
  }

  [Fact]
  public void SubProjectPathWithBlankFields_Fails()
  {
    var validator = new UpdateMySettingsCommandValidator();
    var request = new UpdateUserSettingsRequest(
      SubProjectPaths: new List<SubProjectPathInput> { new("", "  ") });

    var result = validator.Validate(Command(request));

    Assert.False(result.IsValid);
    Assert.True(result.HasErrorContaining("SubProjectPaths"));
  }

  [Fact]
  public void EmptySubProjectPathList_Passes()
  {
    // Lista vazia (substitui a atual) e valida: RuleForEach nao itera.
    var validator = new UpdateMySettingsCommandValidator();
    var request = new UpdateUserSettingsRequest(SubProjectPaths: new List<SubProjectPathInput>());

    var result = validator.Validate(Command(request));

    Assert.True(result.IsValid);
  }
}
