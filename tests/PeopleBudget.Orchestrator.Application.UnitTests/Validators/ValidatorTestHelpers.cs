using FluentValidation;
using FluentValidation.Results;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Validators;

// Helpers de assercao para validators FluentValidation SEM depender do
// FluentValidation.TestHelper. Usa apenas o metodo de instancia Validate()
// (parte de IValidator<T>) e inspeciona ValidationResult.Errors por propriedade.
internal static class ValidatorTestHelpers
{
  // Existe alguma falha cujo PropertyName casa exatamente com o nome informado.
  public static bool HasErrorFor(this ValidationResult result, string propertyName)
    => result.Errors.Any(e => e.PropertyName == propertyName);

  // Existe alguma falha cujo PropertyName contem o trecho informado. Util para
  // regras RuleForEach cujo PropertyName carrega indice (ex.: "Request.Steps[0].AgentId").
  public static bool HasErrorContaining(this ValidationResult result, string fragment)
    => result.Errors.Any(e => e.PropertyName.Contains(fragment, StringComparison.Ordinal));
}
