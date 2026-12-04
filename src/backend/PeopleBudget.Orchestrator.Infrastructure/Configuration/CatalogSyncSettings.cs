namespace PeopleBudget.Orchestrator.Infrastructure.Configuration;

/// <summary>
/// Configuracao do sincronizador de catalogos .ai/ &lt;-&gt; Mongo (RIC-63). Secao
/// "CatalogSync" do appsettings. Quando o repo (.ai/) nao e resolvivel, a feature
/// degrada para no-op — a API nao pode quebrar por causa disso (ex.: exe em
/// Production, fora do checkout).
/// </summary>
public class CatalogSyncSettings
{
  public const string SectionName = "CatalogSync";

  /// <summary>Liga/desliga o sincronizador. Default true.</summary>
  public bool Enabled { get; set; } = true;

  /// <summary>Raiz do repo (contendo .ai/). Se vazio, resolve por walk-up a
  /// partir do CWD e do BaseDirectory.</summary>
  public string? RepoRoot { get; set; }
}
