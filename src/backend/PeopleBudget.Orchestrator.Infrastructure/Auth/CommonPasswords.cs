namespace PeopleBudget.Orchestrator.Infrastructure.Auth;

/// <summary>
/// Top ~50 senhas mais comuns (lista hardcoded baseada em dumps publicos
/// agregados — NIST, HIBP top-100 cropped).
///
/// Comparacao eh case-insensitive.
///
/// Para evoluir: substituir por lookup contra HIBP API com k-anonymity
/// (envia 5 chars do SHA-1 e compara o resto localmente). Esta fora do
/// escopo desta iteracao (ver PASSWORD-POLICY-AND-AUDIT-SDD.md secao 7).
/// </summary>
internal static class CommonPasswords
{
  private static readonly HashSet<string> _list = new(StringComparer.OrdinalIgnoreCase)
  {
    "password", "123456", "12345678", "qwerty", "abc123",
    "monkey", "1234567", "letmein", "trustno1", "dragon",
    "baseball", "iloveyou", "master", "sunshine", "ashley",
    "bailey", "passw0rd", "shadow", "123123", "654321",
    "superman", "qazwsx", "michael", "football", "welcome",
    "jesus", "ninja", "mustang", "password1", "password123",
    "admin", "admin123", "root", "toor", "1q2w3e4r",
    "qwerty123", "1qaz2wsx", "zaq12wsx", "qwertyuiop", "asdfghjkl",
    "totvs", "totvs123", "totvs2026", "peoplebudget", "rh2026",
    "senha", "senha123", "mudar123", "trocar", "trocarsenha",
  };

  public static bool IsCommon(string password) =>
    !string.IsNullOrEmpty(password) && _list.Contains(password);
}
