namespace PeopleBudget.Orchestrator.Infrastructure.Configuration;

/// <summary>
/// POCO bindavel da secao "PasswordPolicy" em appsettings/config.
/// Defaults baseline (OWASP-ish):
///   minLength=8, todos os tipos de caractere obrigatorios,
///   block common passwords, deny email no proprio password.
/// Dev pode relaxar via appsettings.Development.json.
/// </summary>
public class PasswordPolicyOptions
{
  public int MinLength { get; set; } = 8;
  public bool RequireDigit { get; set; } = true;
  public bool RequireSpecial { get; set; } = true;
  public bool RequireUpper { get; set; } = true;
  public bool RequireLower { get; set; } = true;
  public bool DenyEmailInPassword { get; set; } = true;
  public bool BlockCommonPasswords { get; set; } = true;
  public string SpecialCharsAllowed { get; set; } = "!@#$%^&*()_+-=[]{}|;:,.<>?";
  public List<string> DenyList { get; set; } = new();
}
