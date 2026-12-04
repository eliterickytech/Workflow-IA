using PeopleBudget.Orchestrator.Application.Interfaces.CatalogSync;
using PeopleBudget.Orchestrator.Application.Models.CatalogSync;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Infrastructure.CatalogSync;

/// <summary>
/// Materializa em disco os documentos do refinamento da ISSUE em `data/{slug}/out/{ISSUE}/`
/// (RIC-233).
///
/// <para>O refinamento produz os documentos, guarda no banco e publica no tracker — e
/// eles nunca chegavam ao disco. Quem ia implementar recriava a pasta na mao. Esta
/// familia liga as duas pontas: o conteudo que ja existe em
/// <c>SpecRefinement.Documents</c> vira arquivo quando a atividade comeca.</para>
///
/// <para><b>Direcao `DbToFile`, gatilho `OnActivity`.</b> O gatilho e a decisao mais
/// importante daqui e nao e detalhe de configuracao: um `Apply` reprojeta toda familia
/// marcada como `Always`, entao registrar esta como `Always` faria cada sincronizacao
/// sobrescrever os artefatos de todas as atividades abertas — apagando trabalho em
/// andamento, em silencio, longe da mudanca que causou.</para>
///
/// <para>Ate a RIC-264 o `Apply` acontecia sozinho a cada subida da API, e o estrago
/// chegava sem ninguem ter pedido nada. Hoje so um clique no Portal dispara, o que
/// reduz a frequencia mas NAO muda a regra: o gatilho continua sendo `OnActivity`.</para>
///
/// <para><b>Sem escopo de atividade, nao enumera nada.</b> Uma varredura sem ISSUE
/// alcancaria o acervo inteiro (157 atividades hoje), e a familia so faz sentido
/// materializando UMA.</para>
///
/// <para><b>Nao ha tratamento de conflito, de proposito.</b> Em `DbToFile` o
/// <see cref="CatalogSyncActionPlanner"/> ja devolve `Export` para qualquer drift que
/// nao seja `NewInFile` — inclusive `Conflict`. O banco predomina e sobrescreve edicao
/// local sem aviso: decisao explicita, porque o refinamento e a fonte e o arquivo e
/// projecao.</para>
/// </summary>
public sealed class ActivityOutputsSyncFamily : ICatalogSyncFamily
{
  public const string FamilyName = "activity-outputs";

  /// <summary>
  /// Documentos que cada modo de refinamento materializa.
  ///
  /// O tecnico entrega o quarteto SDD; o de negocio entrega os cenarios e os criterios
  /// de aceite. Nomes casam com o conjunto canonico de
  /// `docs/guias/artefatos-de-atividade.md` — documento fora dessa lista nao vira
  /// arquivo, para a pasta da atividade nao virar despejo do que a IA inventar de
  /// escrever.
  /// </summary>
  private static readonly IReadOnlyDictionary<ESpecRefinementMode, string[]> DocumentsByMode =
    new Dictionary<ESpecRefinementMode, string[]>
    {
      [ESpecRefinementMode.Technical] = ["tecnico", "spec", "plan", "tasks", "progress"],
      [ESpecRefinementMode.Business] = ["requirements-bdd", "acceptance-criteria"]
    };

  private readonly ISpecRefinementRepository _refinements;

  public ActivityOutputsSyncFamily(ISpecRefinementRepository refinements)
    => _refinements = refinements;

  public string Family => FamilyName;

  /// <inheritdoc />
  public async Task<IReadOnlyList<CatalogSyncItem>> ScanAsync(
    string repoRoot,
    CatalogSyncScope scope,
    CatalogSyncActivityContext? activity,
    CancellationToken ct = default)
  {
    if (activity is null || string.IsNullOrWhiteSpace(activity.Issue))
      return [];

    var issue = activity.Issue.Trim().ToUpperInvariant();
    var items = new List<CatalogSyncItem>();

    foreach (var (mode, names) in DocumentsByMode)
    {
      var refinement = await _refinements.GetByIssueAsync(issue, mode, ct);
      if (refinement?.Documents is not { } documents)
        continue;

      var map = documents.AsMap();

      foreach (var name in names)
      {
        if (!map.TryGetValue(name, out var content) || string.IsNullOrWhiteSpace(content))
          continue;

        var relativePath = Path.Combine("data", ProjectSlug(repoRoot), "out", issue, $"{name}.md")
          .Replace('\\', '/');

        items.Add(new CatalogSyncItem
        {
          Family = FamilyName,
          Key = $"{issue}/{name}",
          SourcePath = relativePath,
          DbContent = content,
          FileContent = ReadFileOrNull(repoRoot, relativePath)
        });
      }
    }

    return items;
  }

  /// <inheritdoc />
  /// <remarks>
  /// A familia e somente de projecao: o arquivo NUNCA volta para o banco. Quem edita o
  /// refinamento e a tela, e deixar o disco reescrever o documento transformaria um
  /// ajuste local de implementacao em mudanca de especificacao.
  /// </remarks>
  public Task<bool> ImportAsync(CatalogSyncItem item, string repoRoot, Guid actor, CancellationToken ct = default)
    => Task.FromResult(false);

  /// <inheritdoc />
  public async Task<bool> ExportAsync(CatalogSyncItem item, string repoRoot, Guid actor, CancellationToken ct = default)
  {
    if (string.IsNullOrEmpty(item.DbContent))
      return false;

    var absolute = Path.Combine(repoRoot, item.SourcePath.Replace('/', Path.DirectorySeparatorChar));
    var directory = Path.GetDirectoryName(absolute);
    if (!string.IsNullOrEmpty(directory))
      Directory.CreateDirectory(directory);

    await File.WriteAllTextAsync(absolute, item.DbContent, ct);
    return true;
  }

  /// <inheritdoc />
  public Task<bool> AdoptBaselineAsync(CatalogSyncItem item, Guid actor, CancellationToken ct = default)
    => Task.FromResult(true);

  /// <inheritdoc />
  /// <remarks>
  /// Artefato de atividade nao e removido por sync. O refinamento pode deixar de citar
  /// um documento sem que o trabalho ja feito em cima dele deva sumir do disco.
  /// </remarks>
  public Task<bool> RemoveOrphanAsync(CatalogSyncItem item, string repoRoot, CancellationToken ct = default)
    => Task.FromResult(false);

  /// <summary>Slug do projeto ativo, de `PEOPLEBUDGET_PROJECT_SLUG`; sem a env, o unico
  /// projeto existente hoje.</summary>
  private static string ProjectSlug(string repoRoot)
  {
    var slug = Environment.GetEnvironmentVariable("PEOPLEBUDGET_PROJECT_SLUG");
    return string.IsNullOrWhiteSpace(slug) ? "hr-peoplebudget" : slug.Trim().ToLowerInvariant();
  }

  private static string? ReadFileOrNull(string repoRoot, string relativePath)
  {
    var absolute = Path.Combine(repoRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));
    return File.Exists(absolute) ? File.ReadAllText(absolute) : null;
  }
}
