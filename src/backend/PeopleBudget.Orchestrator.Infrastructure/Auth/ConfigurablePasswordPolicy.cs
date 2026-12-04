using Microsoft.Extensions.Options;
using PeopleBudget.Orchestrator.Application.Interfaces.Auth;
using PeopleBudget.Orchestrator.Application.Models.Auth;
using PeopleBudget.Orchestrator.Infrastructure.Configuration;
namespace PeopleBudget.Orchestrator.Infrastructure.Auth;

/// <summary>
/// Implementacao da politica de senha que le regras de IOptions&lt;PasswordPolicyOptions&gt;.
///
/// Retorna lista de regras quebradas com codigos curtos:
///   too_short, missing_digit, missing_special, missing_upper, missing_lower,
///   contains_email, common_password, in_deny_list.
///
/// Esses codigos sao seguros para gravar em audit logs (nao expoem a senha).
/// </summary>
public class ConfigurablePasswordPolicy : IPasswordPolicy
{
  private readonly PasswordPolicyOptions _options;

  public ConfigurablePasswordPolicy(IOptions<PasswordPolicyOptions> options)
  {
    _options = options.Value;
  }

  public PasswordPolicyResult Validate(string password, string? email = null)
  {
    var errors = new List<string>();

    if (string.IsNullOrEmpty(password))
    {
      errors.Add("empty");
      return PasswordPolicyResult.Fail(errors);
    }

    if (password.Length < _options.MinLength)
      errors.Add("too_short");

    if (_options.RequireDigit && !password.Any(char.IsDigit))
      errors.Add("missing_digit");

    if (_options.RequireUpper && !password.Any(char.IsUpper))
      errors.Add("missing_upper");

    if (_options.RequireLower && !password.Any(char.IsLower))
      errors.Add("missing_lower");

    if (_options.RequireSpecial)
    {
      var specials = _options.SpecialCharsAllowed ?? string.Empty;
      if (!password.Any(c => specials.Contains(c)))
        errors.Add("missing_special");
    }

    if (_options.DenyEmailInPassword && !string.IsNullOrEmpty(email))
    {
      var localPart = email.Split('@')[0];
      if (!string.IsNullOrEmpty(localPart)
          && localPart.Length >= 3
          && password.Contains(localPart, StringComparison.OrdinalIgnoreCase))
      {
        errors.Add("contains_email");
      }
    }

    if (_options.BlockCommonPasswords && CommonPasswords.IsCommon(password))
      errors.Add("common_password");

    if (_options.DenyList != null && _options.DenyList.Count > 0)
    {
      foreach (var denied in _options.DenyList)
      {
        if (!string.IsNullOrWhiteSpace(denied)
            && string.Equals(password, denied, StringComparison.OrdinalIgnoreCase))
        {
          errors.Add("in_deny_list");
          break;
        }
      }
    }

    return errors.Count == 0
      ? PasswordPolicyResult.Ok()
      : PasswordPolicyResult.Fail(errors);
  }
}
