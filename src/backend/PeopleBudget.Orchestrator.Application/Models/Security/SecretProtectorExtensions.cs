using PeopleBudget.Orchestrator.Application.Interfaces.Security;
namespace PeopleBudget.Orchestrator.Application.Models.Security;

public static class SecretProtectorExtensions
{
  /// <summary>Decifra um segredo persistido tolerando o legado: valores gravados
  /// antes da cifra (em claro) nao decifram e sao devolvidos como estao. Novos
  /// segredos sempre entram cifrados pela camada de aplicacao.</summary>
  public static string? UnprotectOrRaw(this ISecretProtector protector, string? value)
  {
    if (string.IsNullOrWhiteSpace(value))
      return value;

    try
    {
      return protector.Unprotect(value);
    }
    catch
    {
      return value;
    }
  }
}
