using PeopleBudget.Orchestrator.Domain.SeedWork;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.Domain;

/// <summary>URL atrelada a um <see cref="Domain"/>. Cada elemento carrega o seu
/// proprio _id (CSUUID) e um flag de ativacao individual — uma URL pode ser
/// desligada sem remover o restante do mapeamento do projeto. O valor e sempre
/// normalizado (ver <see cref="Normalize"/>) para o indice unico global de
/// roteamento (urls.url) funcionar de forma deterministica.</summary>
public class DomainUrl : Entity<DomainUrlId>
{
  public string Url { get; private set; } = default!;
  public bool IsActive { get; private set; }

  private DomainUrl() { }

  internal DomainUrl(DomainUrlId id, string url)
  {
    Id = id;
    Url = url;
    IsActive = true;
  }

  internal void Activate() => IsActive = true;
  internal void Deactivate() => IsActive = false;

  /// <summary>Normaliza a URL para comparacao/indexacao: trim, lowercase e
  /// remocao de barra final. Mantem o schema/host como o usuario informou.</summary>
  public static string Normalize(string url)
  {
    if (string.IsNullOrWhiteSpace(url))
      throw new ArgumentException("URL e obrigatoria.", nameof(url));

    var normalized = url.Trim().ToLowerInvariant();
    if (normalized.Length > 1 && normalized.EndsWith('/'))
      normalized = normalized.TrimEnd('/');

    return normalized;
  }
}
