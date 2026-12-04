using PeopleBudget.Orchestrator.Application.Models.Security;
namespace PeopleBudget.Orchestrator.Application.Interfaces.Security;

/// <summary>
/// Cifra/decifra segredos (PATs de tracker/repositorio) em repouso. A
/// implementacao usa ASP.NET Core Data Protection (chave gerenciada localmente).
///
/// REGRA (HARD): o texto cifrado NUNCA e retornado ao cliente; o valor em claro
/// so existe em transito (PUT do wizard) e no ponto de uso (publicacao no tracker
/// / operacoes git via CLI). A publicacao da RIC-16 consome este mesmo protector
/// para decifrar o PAT no momento de chamar o tracker.
/// </summary>
public interface ISecretProtector
{
  /// <summary>Cifra um segredo em claro; retorna o texto protegido para persistir.</summary>
  string Protect(string plaintext);

  /// <summary>Decifra um segredo protegido; retorna o valor em claro para uso.</summary>
  string Unprotect(string ciphertext);
}
