using Microsoft.Extensions.Options;
using PeopleBudget.Orchestrator.Infrastructure.Auth;
using PeopleBudget.Orchestrator.Infrastructure.Configuration;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Auth;

// Cobre cada regra de ConfigurablePasswordPolicy (codigos curtos), os toggles
// de RequireX, deny-list, common-password (delega a CommonPasswords) e o
// email-no-password. Usa Options.Create para injetar PasswordPolicyOptions.
public class ConfigurablePasswordPolicyTests
{
  private static ConfigurablePasswordPolicy Build(PasswordPolicyOptions options)
    => new(Options.Create(options));

  // Politica permissiva (so o que o teste ligar e verificado) para isolar regras.
  private static PasswordPolicyOptions Relaxed() => new()
  {
    MinLength = 1,
    RequireDigit = false,
    RequireSpecial = false,
    RequireUpper = false,
    RequireLower = false,
    DenyEmailInPassword = false,
    BlockCommonPasswords = false,
    DenyList = new List<string>(),
  };

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  public void Validate_EmptyPassword_ReturnsEmptyErrorOnly(string? password)
  {
    var result = Build(Relaxed()).Validate(password!);

    Assert.False(result.IsValid);
    Assert.Equal(new[] { "empty" }, result.Errors);
  }

  [Fact]
  public void Validate_TooShort_FlagsTooShort()
  {
    var opt = Relaxed();
    opt.MinLength = 8;

    var result = Build(opt).Validate("abc");

    Assert.False(result.IsValid);
    Assert.Contains("too_short", result.Errors);
  }

  [Fact]
  public void Validate_MissingDigit_FlagsMissingDigit()
  {
    var opt = Relaxed();
    opt.RequireDigit = true;

    var result = Build(opt).Validate("abcdef");

    Assert.Contains("missing_digit", result.Errors);
  }

  [Fact]
  public void Validate_MissingUpper_FlagsMissingUpper()
  {
    var opt = Relaxed();
    opt.RequireUpper = true;

    Assert.Contains("missing_upper", Build(opt).Validate("abcdef").Errors);
  }

  [Fact]
  public void Validate_MissingLower_FlagsMissingLower()
  {
    var opt = Relaxed();
    opt.RequireLower = true;

    Assert.Contains("missing_lower", Build(opt).Validate("ABCDEF").Errors);
  }

  [Fact]
  public void Validate_MissingSpecial_FlagsMissingSpecial()
  {
    var opt = Relaxed();
    opt.RequireSpecial = true;
    opt.SpecialCharsAllowed = "!@#";

    Assert.Contains("missing_special", Build(opt).Validate("abcdef").Errors);
  }

  [Fact]
  public void Validate_WithSpecialChar_DoesNotFlagMissingSpecial()
  {
    var opt = Relaxed();
    opt.RequireSpecial = true;
    opt.SpecialCharsAllowed = "!@#";

    Assert.DoesNotContain("missing_special", Build(opt).Validate("abc!def").Errors);
  }

  [Fact]
  public void Validate_RequireSpecial_WithNullAllowedList_AlwaysFlagsMissingSpecial()
  {
    var opt = Relaxed();
    opt.RequireSpecial = true;
    opt.SpecialCharsAllowed = null!;

    // Sem caracteres especiais permitidos, nenhuma senha satisfaz a regra.
    Assert.Contains("missing_special", Build(opt).Validate("abc!def").Errors);
  }

  [Fact]
  public void Validate_EmailInPassword_FlagsContainsEmail()
  {
    var opt = Relaxed();
    opt.DenyEmailInPassword = true;

    var result = Build(opt).Validate("XXXricardoYYY", "ricardo@totvs.com.br");

    Assert.Contains("contains_email", result.Errors);
  }

  [Fact]
  public void Validate_EmailLocalPartTooShort_DoesNotFlag()
  {
    var opt = Relaxed();
    opt.DenyEmailInPassword = true;

    // Parte local com menos de 3 chars nao dispara a regra.
    var result = Build(opt).Validate("abXYZ", "ab@totvs.com.br");

    Assert.DoesNotContain("contains_email", result.Errors);
  }

  [Fact]
  public void Validate_DenyEmail_WithNullEmail_DoesNotFlag()
  {
    var opt = Relaxed();
    opt.DenyEmailInPassword = true;

    var result = Build(opt).Validate("qualquercoisa");

    Assert.DoesNotContain("contains_email", result.Errors);
  }

  [Fact]
  public void Validate_CommonPassword_FlagsCommonPassword()
  {
    var opt = Relaxed();
    opt.BlockCommonPasswords = true;

    // "password" esta na lista de CommonPasswords (case-insensitive).
    Assert.Contains("common_password", Build(opt).Validate("PassWord").Errors);
  }

  [Fact]
  public void Validate_UncommonPassword_DoesNotFlagCommon()
  {
    var opt = Relaxed();
    opt.BlockCommonPasswords = true;

    Assert.DoesNotContain("common_password", Build(opt).Validate("zXq9-plum-42").Errors);
  }

  [Fact]
  public void Validate_InDenyList_FlagsInDenyList()
  {
    var opt = Relaxed();
    opt.DenyList = new List<string> { "empresa2026", "  ", "" };

    // Comparacao case-insensitive; entradas em branco sao ignoradas.
    Assert.Contains("in_deny_list", Build(opt).Validate("EMPRESA2026").Errors);
  }

  [Fact]
  public void Validate_NotInDenyList_DoesNotFlag()
  {
    var opt = Relaxed();
    opt.DenyList = new List<string> { "empresa2026" };

    Assert.DoesNotContain("in_deny_list", Build(opt).Validate("outra-senha").Errors);
  }

  [Fact]
  public void Validate_StrongPassword_WithDefaultOptions_IsValid()
  {
    // Defaults do POCO: minLength 8, todos os tipos obrigatorios.
    var result = Build(new PasswordPolicyOptions()).Validate("Abcdef1!", "user@totvs.com.br");

    Assert.True(result.IsValid);
    Assert.Empty(result.Errors);
  }

  [Fact]
  public void Validate_WeakPassword_AccumulatesMultipleErrors()
  {
    var result = Build(new PasswordPolicyOptions()).Validate("abc");

    Assert.False(result.IsValid);
    Assert.Contains("too_short", result.Errors);
    Assert.Contains("missing_digit", result.Errors);
    Assert.Contains("missing_upper", result.Errors);
    Assert.Contains("missing_special", result.Errors);
  }
}
