using PeopleBudget.Orchestrator.Application.Interfaces.Auth;
namespace PeopleBudget.Orchestrator.Application.Models.Auth;

public record PasswordPolicyResult(bool IsValid, IReadOnlyList<string> Errors)
{
  public static PasswordPolicyResult Ok() => new(true, Array.Empty<string>());
  public static PasswordPolicyResult Fail(IReadOnlyList<string> errors) => new(false, errors);

  /// <summary>
  /// Codigos curtos das regras quebradas, para gravar em audit logs sem expor a senha.
  /// Ex.: "missing_special,missing_digit,too_short".
  /// </summary>
  public string FailedRulesCsv() => string.Join(",", Errors);
}
