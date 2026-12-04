using PeopleBudget.Orchestrator.Domain.Exceptions;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Exceptions;

public class DomainExceptionsTests
{
  [Fact]
  public void DomainException_KeepsMessage()
  {
    Assert.Equal("boom", new DomainException("boom").Message);
  }

  [Theory]
  [InlineData(typeof(AgentNotFoundException))]
  [InlineData(typeof(SkillNotFoundException))]
  [InlineData(typeof(PromptTemplateNotFoundException))]
  [InlineData(typeof(DuplicateSkillAssignmentException))]
  [InlineData(typeof(InvalidAgentConfigurationException))]
  public void MessageOnlyExceptions_AreDomainExceptions(Type type)
  {
    var ex = (DomainException)Activator.CreateInstance(type, "msg")!;

    Assert.IsAssignableFrom<DomainException>(ex);
    Assert.Equal("msg", ex.Message);
  }

  [Fact]
  public void WorkflowNotFoundException_TypeContextCtor_FormatsMessage()
  {
    var ex = new WorkflowNotFoundException("basic", "development");

    Assert.Contains("basic/development", ex.Message);
  }

  [Fact]
  public void AccountPendingActivationException_ExposesEmail()
  {
    var ex = new AccountPendingActivationException("a@b.com");

    Assert.Equal("a@b.com", ex.Email);
    Assert.Contains("a@b.com", ex.Message);
  }

  [Fact]
  public void DuplicateEmailException_FormatsMessage()
  {
    Assert.Contains("a@b.com", new DuplicateEmailException("a@b.com").Message);
  }

  [Fact]
  public void UserNotFoundException_FormatsMessage()
  {
    Assert.Contains("42", new UserNotFoundException("42").Message);
  }

  [Fact]
  public void WeakPasswordException_IncludesReason()
  {
    Assert.Contains("muito curta", new WeakPasswordException("muito curta").Message);
  }

  [Fact]
  public void InvalidCredentialsException_HasDefaultMessage()
  {
    Assert.Equal("Invalid credentials.", new InvalidCredentialsException().Message);
  }

  [Fact]
  public void CannotDeleteLastAdminException_HasMessage()
  {
    Assert.Contains("last active admin", new CannotDeleteLastAdminException().Message);
  }

  [Fact]
  public void InvalidPasswordSetupTokenException_HasMessage()
  {
    Assert.NotEmpty(new InvalidPasswordSetupTokenException().Message);
  }

  [Fact]
  public void AccountLockedException_ExposesLockedUntil()
  {
    var until = new DateTime(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    var ex = new AccountLockedException(until);

    Assert.Equal(until, ex.LockedUntil);
  }

  [Fact]
  public void RateLimitExceededException_ExposesRetryAfter()
  {
    var ex = new RateLimitExceededException(30);

    Assert.Equal(30, ex.RetryAfterSeconds);
    Assert.Contains("30", ex.Message);
  }
}
