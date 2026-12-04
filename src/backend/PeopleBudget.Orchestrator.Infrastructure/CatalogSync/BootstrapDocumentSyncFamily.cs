using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using PeopleBudget.Orchestrator.Application.Interfaces.Bootstrap;
using PeopleBudget.Orchestrator.Application.Models.CatalogSync;
using PeopleBudget.Orchestrator.Domain.Aggregates.Bootstrap;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Infrastructure.CatalogSync;

/// <summary>
/// Familia <c>bootstrap</c>: materializa os arquivos de bootstrap renderizados do projeto do
/// ESCOPO — o <c>AGENTS.md</c> generico na raiz e o <c>.ai/&lt;slug&gt;/PROJECT.md</c> na area do
/// projeto. Direcao DbToFile sem baseline — como a <c>mcp-config</c>, o lado banco e o texto ja
/// renderizado, e o arquivo e copia descartavel. A familia <c>catalog-files</c> deixa o
/// <c>PROJECT.md</c> de fora da varredura dela: o dono e esta.
///
/// <para>A varredura RE-RENDERIZA o documento do projeto antes de compara-lo com o disco. O texto
/// guardado no banco e um cache: se o modelo mudou por migration ou o catalogo mudou sem passar
/// pelos handlers que avisam o servico, o cache esta velho, e exportar cache velho e entregar ao
/// usuario um AGENTS.md com versao antiga e sem os marcadores do modelo novo. O refresh e
/// idempotente (so grava quando o nucleo renderizado muda), entao custa uma renderizacao.</para>
///
/// <para>O escopo de sistema (sem projeto) nao produz item nenhum, e nada roda sem clique: a
/// familia so e acionada pela Sincronizacao do Ambiente ou pelo botao DbToFile da tela de
/// catalogos. Import e no-op: o arquivo nunca volta para o banco. Orfao nunca e removido: apagar
/// o AGENTS.md de alguem porque o projeto perdeu o documento seria pior do que deixa-lo velho.</para>
/// </summary>
public sealed class BootstrapDocumentSyncFamily : ICatalogSyncFamily
{
  public const string FamilyName = "bootstrap";

  private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

  private readonly IBootstrapDocumentRepository _documents;
  private readonly IBootstrapDocumentService? _bootstrap;
  private readonly ILogger<BootstrapDocumentSyncFamily> _logger;

  /// <param name="documents">Documentos renderizados por projeto.</param>
  /// <param name="bootstrap">Servico que re-renderiza o documento antes da varredura. Nulo so em
  /// teste: a familia entao exporta o texto que esta no banco.</param>
  /// <param name="logger">Log; nulo usa o logger vazio.</param>
  public BootstrapDocumentSyncFamily(
    IBootstrapDocumentRepository documents,
    IBootstrapDocumentService? bootstrap = null,
    ILogger<BootstrapDocumentSyncFamily>? logger = null)
  {
    _documents = documents;
    _bootstrap = bootstrap;
    _logger = logger ?? NullLogger<BootstrapDocumentSyncFamily>.Instance;
  }

  public string Family => FamilyName;

  public async Task<IReadOnlyList<CatalogSyncItem>> ScanAsync(
    string repoRoot, CatalogSyncScope scope, CatalogSyncActivityContext? activity, CancellationToken ct = default)
  {
    if (scope.ProjectId == Guid.Empty)
      return Array.Empty<CatalogSyncItem>();

    if (!scope.ReadOnly) await RefreshAsync(scope, ct);

    var documents = (await _documents.ListByProjectAsync(scope.ProjectId, ct))
      .Where(d => d.ContentHash is not null)
      .ToList();

    if (documents.Count == 0)
      return Array.Empty<CatalogSyncItem>();

    var items = new List<CatalogSyncItem>(documents.Count);
    foreach (var document in documents)
    {
      var absolute = AbsolutePath(repoRoot, document.FileName);
      var fileContent = File.Exists(absolute) ? await File.ReadAllTextAsync(absolute, ct) : null;

      items.Add(new CatalogSyncItem
      {
        Family = Family,
        Key = document.FileName,
        SourcePath = document.FileName,
        FileContent = fileContent,
        DbContent = document.RenderedContent,
        BaselineHash = null
      });
    }

    return items;
  }

  /// <summary>Falha no refresh nao derruba a varredura: o texto do banco, mesmo velho, ainda e
  /// melhor do que arquivo nenhum.</summary>
  private async Task RefreshAsync(CatalogSyncScope scope, CancellationToken ct)
  {
    if (_bootstrap is null)
      return;

    try
    {
      await _bootstrap.RefreshProjectAsync(scope.ProjectId, scope.UserId, ct);
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
      _logger.LogWarning(ex,
        "Bootstrap: falha ao re-renderizar os arquivos de bootstrap do projeto {Project} antes da varredura; exportando o texto do banco.",
        scope.ProjectId);
    }
  }

  public Task<bool> ImportAsync(CatalogSyncItem item, string repoRoot, Guid actor, CancellationToken ct = default)
    => Task.FromResult(false);

  public async Task<bool> ExportAsync(CatalogSyncItem item, string repoRoot, Guid actor, CancellationToken ct = default)
  {
    if (string.IsNullOrEmpty(item.DbContent))
      return false;

    var absolute = AbsolutePath(repoRoot, item.SourcePath);
    Directory.CreateDirectory(Path.GetDirectoryName(absolute)!);
    await File.WriteAllTextAsync(absolute, item.DbContent, Utf8NoBom, ct);
    return true;
  }

  public Task<bool> AdoptBaselineAsync(CatalogSyncItem item, Guid actor, CancellationToken ct = default)
    => Task.FromResult(false);

  public Task<bool> RemoveOrphanAsync(CatalogSyncItem item, string repoRoot, CancellationToken ct = default)
    => Task.FromResult(false);

  private static string AbsolutePath(string repoRoot, string relative)
    => Path.Combine(repoRoot, relative.Replace('/', Path.DirectorySeparatorChar));
}
