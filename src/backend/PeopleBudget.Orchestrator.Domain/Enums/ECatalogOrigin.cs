namespace PeopleBudget.Orchestrator.Domain.Enums;

/// <summary>
/// Origem da ultima escrita conhecida de um item de catalogo sincronizavel
/// (RIC-63). Usado pela proveniencia de sync para decidir direcao e conflito.
/// </summary>
public enum ECatalogOrigin
{
  /// <summary>Importado de um arquivo .ai/ pelo sincronizador.</summary>
  File = 0,

  /// <summary>Editado no Portal Admin (DB).</summary>
  Portal = 1,

  /// <summary>Semeado por migration.</summary>
  Seed = 2
}
