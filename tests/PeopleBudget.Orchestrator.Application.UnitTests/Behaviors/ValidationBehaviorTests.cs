using FluentValidation;
using FluentValidation.Results;
using MediatR;
using PeopleBudget.Orchestrator.Application.Behaviors;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Behaviors;

// Cobre os 3 caminhos do pipeline ValidationBehavior<TRequest,TResponse>:
//  1. sem validators -> chama next;
//  2. validators sem falhas -> chama next;
//  3. validators com falhas -> lanca ValidationException e NAO chama next.
public class ValidationBehaviorTests
{
  // Request de teste (MediatR IRequest) usado como TRequest do behavior.
  public record SampleRequest(string Name) : IRequest<string>;

  private const string NextResult = "resultado-do-handler";

  private static (RequestHandlerDelegate<string> next, Func<bool> wasCalled) BuildNext()
  {
    var called = false;
    RequestHandlerDelegate<string> next = () =>
    {
      called = true;
      return Task.FromResult(NextResult);
    };
    return (next, () => called);
  }

  [Fact]
  public async Task Handle_NoValidators_CallsNext()
  {
    var behavior = new ValidationBehavior<SampleRequest, string>(Array.Empty<IValidator<SampleRequest>>());
    var (next, wasCalled) = BuildNext();

    var result = await behavior.Handle(new SampleRequest("ok"), next, CancellationToken.None);

    Assert.True(wasCalled());
    Assert.Equal(NextResult, result);
  }

  [Fact]
  public async Task Handle_ValidatorsWithoutFailures_CallsNext()
  {
    var validator = Substitute.For<IValidator<SampleRequest>>();
    validator
      .ValidateAsync(Arg.Any<ValidationContext<SampleRequest>>(), Arg.Any<CancellationToken>())
      .Returns(Task.FromResult(new ValidationResult()));

    var behavior = new ValidationBehavior<SampleRequest, string>(new[] { validator });
    var (next, wasCalled) = BuildNext();

    var result = await behavior.Handle(new SampleRequest("ok"), next, CancellationToken.None);

    Assert.True(wasCalled());
    Assert.Equal(NextResult, result);
  }

  [Fact]
  public async Task Handle_ValidatorsWithFailures_ThrowsAndDoesNotCallNext()
  {
    var validator = Substitute.For<IValidator<SampleRequest>>();
    var failures = new[] { new ValidationFailure("Name", "Name e obrigatorio.") };
    validator
      .ValidateAsync(Arg.Any<ValidationContext<SampleRequest>>(), Arg.Any<CancellationToken>())
      .Returns(Task.FromResult(new ValidationResult(failures)));

    var behavior = new ValidationBehavior<SampleRequest, string>(new[] { validator });
    var (next, wasCalled) = BuildNext();

    var ex = await Assert.ThrowsAsync<ValidationException>(
      () => behavior.Handle(new SampleRequest(""), next, CancellationToken.None));

    Assert.False(wasCalled());
    Assert.Contains(ex.Errors, e => e.PropertyName == "Name");
  }

  [Fact]
  public async Task Handle_MultipleValidators_AggregatesFailures()
  {
    var v1 = Substitute.For<IValidator<SampleRequest>>();
    v1.ValidateAsync(Arg.Any<ValidationContext<SampleRequest>>(), Arg.Any<CancellationToken>())
      .Returns(Task.FromResult(new ValidationResult(new[] { new ValidationFailure("Name", "erro 1") })));

    var v2 = Substitute.For<IValidator<SampleRequest>>();
    v2.ValidateAsync(Arg.Any<ValidationContext<SampleRequest>>(), Arg.Any<CancellationToken>())
      .Returns(Task.FromResult(new ValidationResult(new[] { new ValidationFailure("Name", "erro 2") })));

    var behavior = new ValidationBehavior<SampleRequest, string>(new[] { v1, v2 });
    var (next, _) = BuildNext();

    var ex = await Assert.ThrowsAsync<ValidationException>(
      () => behavior.Handle(new SampleRequest(""), next, CancellationToken.None));

    Assert.Equal(2, ex.Errors.Count());
  }
}
