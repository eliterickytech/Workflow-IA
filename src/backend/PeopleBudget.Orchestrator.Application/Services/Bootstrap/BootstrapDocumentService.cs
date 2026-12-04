using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Interfaces.Bootstrap;
using PeopleBudget.Orchestrator.Application.Interfaces.Notifications;
using PeopleBudget.Orchestrator.Domain.Aggregates.Bootstrap;
using PeopleBudget.Orchestrator.Domain.Aggregates.Project;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.Specifications;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Shared.Text;

namespace PeopleBudget.Orchestrator.Application.Services.Bootstrap;

/// <inheritdoc cref="IBootstrapDocumentService"/>
public sealed class BootstrapDocumentService : IBootstrapDocumentService
{
  /// <summary>Prefixo da origem do aviso no sino; o sufixo e o id do projeto, porque a mesma
  /// pessoa pode estar defasada em um projeto e em dia em outro.</summary>
  public const string OutdatedSourcePrefix = "bootstrap-outdated:";

  /// <summary>Rota do Portal que materializa os arquivos (tela Sincronizacao do Ambiente).</summary>
  public const string SyncRoute = "/sync";

  private const int MembersPageSize = 500;

  private readonly IBootstrapDocumentRepository _documents;
  private readonly IProjectRepository _projects;
  private readonly IWorkflowRepository _workflows;
  private readonly IAgentRepository _agents;
  private readonly IMcpServerRepository _mcpServers;
  private readonly IUserRepository _users;
  private readonly IBootstrapDocumentRenderer _renderer;
  private readonly INotificationService _notifications;
  private readonly IBootstrapLocalFile _localFile;
  private readonly ILogger<BootstrapDocumentService> _logger;

  public BootstrapDocumentService(
    IBootstrapDocumentRepository documents,
    IProjectRepository projects,
    IWorkflowRepository workflows,
    IAgentRepository agents,
    IMcpServerRepository mcpServers,
    IUserRepository users,
    IBootstrapDocumentRenderer renderer,
    INotificationService notifications,
    IBootstrapLocalFile localFile,
    ILogger<BootstrapDocumentService> logger)
  {
    _documents = documents;
    _projects = projects;
    _workflows = workflows;
    _agents = agents;
    _mcpServers = mcpServers;
    _users = users;
    _renderer = renderer;
    _notifications = notifications;
    _localFile = localFile;
    _logger = logger;
  }

  public static string OutdatedSourceKey(Guid projectId) => OutdatedSourcePrefix + projectId.ToString("D");

  public async Task<IReadOnlyList<BootstrapDocumentDto>> RefreshProjectAsync(Guid projectId, Guid actor, CancellationToken ct = default)
  {
    var project = await _projects.GetByIdAsync(new ProjectId(projectId), ct);
    if (project is null || !project.IsActive)
      return [];

    BootstrapRenderContext? context = null;
    var rendered = new List<BootstrapDocument>();
    var changed = new List<BootstrapDocument>();

    foreach (var templateName in BootstrapDocument.TemplateNames)
    {
      var shared = await _documents.GetSharedTemplateAsync(templateName, ct);
      if (shared is null)
      {
        _logger.LogWarning(
          "Bootstrap: modelo compartilhado de {File} ausente; rode as migrations. Projeto {Project} sem esse arquivo renderizado.",
          templateName, project.Slug);
        continue;
      }

      context ??= await LoadContextAsync(project, ct);
      var (document, didChange) = await RenderAsync(project, templateName, shared, context, actor, ct);
      rendered.Add(document);
      if (didChange)
        changed.Add(document);
    }

    await DeactivateStaleAsync(project, rendered, actor, ct);

    if (changed.Count > 0)
      await NotifyMembersAsync(project, changed, ct);

    return rendered.Select(document => ToDto(document, includeContent: true)).ToList();
  }

  public async Task RefreshAffectedAsync(Guid? projectId, Guid actor, CancellationToken ct = default)
  {
    try
    {
      if (projectId is { } single)
      {
        await RefreshProjectAsync(single, actor, ct);
        return;
      }

      foreach (var project in (await _projects.GetAllAsync(ct)).Where(p => p.IsActive))
        await RefreshProjectAsync(project.Id.Value, actor, ct);
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
      _logger.LogWarning(ex,
        "Bootstrap: falha ao re-renderizar os arquivos de bootstrap apos mudanca de catalogo (projeto {Project}).",
        projectId?.ToString() ?? "todos");
    }
  }

  public async Task<IReadOnlyList<BootstrapDocumentDto>> GetForProjectAsync(Guid projectId, CancellationToken ct = default)
    => (await ActiveRenderedAsync(projectId, ct)).Select(document => ToDto(document, includeContent: true)).ToList();

  public async Task<BootstrapTemplateDto?> GetTemplateAsync(string templateName, Guid? projectId, CancellationToken ct = default)
  {
    EnsureKnownTemplate(templateName);

    var shared = await _documents.GetSharedTemplateAsync(templateName, ct);
    if (shared is null)
      return null;

    if (projectId is not { } owner)
      return TemplateDto(templateName, null, shared.Template!, false, shared.UpdatedAt);

    if (IsGeneric(templateName))
      return TemplateDto(templateName, owner.ToString(), shared.Template!, false, shared.UpdatedAt);

    var project = await _projects.GetByIdAsync(new ProjectId(owner), ct);
    var document = project is null
      ? null
      : await _documents.GetByProjectAsync(owner, BootstrapDocument.PathFor(templateName, project.Slug), ct);

    return document?.Template is { } overridden
      ? TemplateDto(templateName, owner.ToString(), overridden, true, document.UpdatedAt)
      : TemplateDto(templateName, owner.ToString(), shared.Template!, false, shared.UpdatedAt);
  }

  public async Task<BootstrapTemplateDto> UpdateTemplateAsync(
    string templateName, Guid? projectId, string? template, Guid actor, CancellationToken ct = default)
  {
    EnsureKnownTemplate(templateName);

    var shared = await _documents.GetSharedTemplateAsync(templateName, ct)
      ?? throw new DomainException($"Modelo compartilhado do {templateName} ausente; rode as migrations.");

    if (projectId is not { } owner)
    {
      EnsurePlaceholders(templateName, template);
      if (shared.UpdateTemplate(template, actor))
        await _documents.UpdateAsync(shared, ct);
      await RefreshAffectedAsync(null, actor, ct);
      return TemplateDto(templateName, null, shared.Template!, false, shared.UpdatedAt);
    }

    if (IsGeneric(templateName))
      throw new DomainException(
        $"O {templateName} e generico, igual para todo projeto, e nao aceita texto proprio de projeto. "
        + $"O que e do projeto vai no modelo do {BootstrapDocument.ProjectFileName}.");

    var project = await _projects.GetByIdAsync(new ProjectId(owner), ct)
      ?? throw new DomainException("Projeto inexistente.");
    var path = BootstrapDocument.PathFor(templateName, project.Slug);

    var document = await _documents.GetByProjectAsync(owner, path, ct);
    if (document is null)
    {
      document = BootstrapDocument.CreateForProject(owner, path, actor);
      document.UpdateTemplate(template, actor);
      await _documents.AddAsync(document, ct);
    }
    else if (document.UpdateTemplate(template, actor))
    {
      await _documents.UpdateAsync(document, ct);
    }

    await RefreshAffectedAsync(owner, actor, ct);
    return (await GetTemplateAsync(templateName, owner, ct))!;
  }

  public async Task NotifyIfOutdatedAsync(Guid userId, Guid projectId, CancellationToken ct = default)
  {
    try
    {
      var documents = await GetOrRenderAsync(userId, projectId, ct);
      if (documents.Count == 0)
        return;

      var outdated = new List<(BootstrapDocument Document, bool Missing)>();
      foreach (var document in documents)
      {
        var localHash = await _localFile.ReadContentHashAsync(document.FileName, ct);
        if (!string.Equals(localHash, document.ContentHash, StringComparison.Ordinal))
          outdated.Add((document, localHash is null));
      }

      if (outdated.Count == 0)
      {
        await _notifications.ClearBySourceAsync(OutdatedSourceKey(projectId), userId, ct);
        return;
      }

      var project = await _projects.GetByIdAsync(new ProjectId(projectId), ct);
      await _notifications.UpsertBySourceAsync(
        userId, projectId, OutdatedSourceKey(projectId),
        OutdatedTitle(outdated.Select(o => o.Document).ToList()),
        OutdatedContent(project?.Name ?? projectId.ToString(), outdated),
        ENotificationCategory.Warning, SyncRoute, ct);
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
      _logger.LogWarning(ex, "Bootstrap: falha ao conferir os arquivos de bootstrap locais do usuario {User} no projeto {Project}.", userId, projectId);
    }
  }

  public Task MarkMaterializedAsync(Guid userId, Guid projectId, CancellationToken ct = default)
    => _notifications.ClearBySourceAsync(OutdatedSourceKey(projectId), userId, ct);

  /// <summary>Renderiza UM arquivo do projeto e devolve o documento e se o texto mudou. O
  /// <c>AGENTS.md</c> ignora sobrescrita de projeto: ele e generico, e uma sobrescrita o faria
  /// voltar a falar de um projeto so.</summary>
  private async Task<(BootstrapDocument Document, bool Changed)> RenderAsync(
    Project project, string templateName, BootstrapDocument shared, BootstrapRenderContext context, Guid actor, CancellationToken ct)
  {
    var projectId = project.Id.Value;
    var path = BootstrapDocument.PathFor(templateName, project.Slug);

    var document = await _documents.GetByProjectAsync(projectId, path, ct);
    var created = document is null;
    document ??= BootstrapDocument.CreateForProject(projectId, path, actor);

    var template = IsGeneric(templateName) ? shared.Template! : document.Template ?? shared.Template!;
    var core = _renderer.Render(template, context, stamp: null);
    var coreHash = CanonicalContent.Hash(core);
    var changed = !string.Equals(coreHash, document.CoreHash, StringComparison.Ordinal);

    if (changed)
    {
      var next = document.ContentHash is null ? document.Version : document.Version.Increment();
      var stamp = new BootstrapRenderStamp(next, DateTime.UtcNow, await ResolveAuthorAsync(actor, ct));
      var final = _renderer.Render(template, context, stamp);
      document.ApplyRender(final, CanonicalContent.Hash(final), coreHash, next, actor);
    }

    if (created)
      await _documents.AddAsync(document, ct);
    else if (changed)
      await _documents.UpdateAsync(document, ct);

    if (changed)
      _logger.LogInformation(
        "Bootstrap: {File} do projeto {Project} renderizado na versao {Version}.",
        document.FileName, project.Slug, document.Version);

    return (document, changed);
  }

  /// <summary>
  /// Desativa o documento cujo caminho deixou de ser o do projeto, como o <c>PROJECT.md</c> de um
  /// slug antigo: ativo, a sincronizacao seguiria gravando o arquivo na pasta velha. So mexe nos
  /// arquivos cujo modelo foi renderizado agora; com o modelo ausente, nada se sabe do caminho certo.
  /// </summary>
  private async Task DeactivateStaleAsync(Project project, IReadOnlyList<BootstrapDocument> rendered, Guid actor, CancellationToken ct)
  {
    if (rendered.Count == 0)
      return;

    var expected = rendered.Select(d => d.FileName).ToHashSet(StringComparer.Ordinal);
    var renderedTemplates = rendered.Select(d => TemplateOf(d.FileName)).ToHashSet(StringComparer.Ordinal);

    foreach (var stale in await _documents.ListByProjectAsync(project.Id.Value, ct))
    {
      if (expected.Contains(stale.FileName) || !renderedTemplates.Contains(TemplateOf(stale.FileName)))
        continue;

      stale.Deactivate(actor);
      await _documents.UpdateAsync(stale, ct);
      _logger.LogInformation("Bootstrap: {File} do projeto {Project} desativado; o caminho atual e outro.",
        stale.FileName, project.Slug);
    }
  }

  /// <summary>Modelo de um caminho de documento de projeto, ou o proprio caminho quando nao e de
  /// nenhum modelo conhecido.</summary>
  private static string TemplateOf(string path)
    => path.EndsWith("/" + BootstrapDocument.ProjectFileName, StringComparison.Ordinal)
      ? BootstrapDocument.ProjectFileName
      : path;

  private static bool IsGeneric(string templateName)
    => string.Equals(templateName, BootstrapDocument.AgentsFileName, StringComparison.Ordinal);

  private static void EnsureKnownTemplate(string templateName)
  {
    if (!BootstrapDocument.TemplateNames.Contains(templateName, StringComparer.Ordinal))
      throw new DomainException(
        $"Modelo de bootstrap desconhecido: '{templateName}'. Use {string.Join(" ou ", BootstrapDocument.TemplateNames)}.");
  }

  /// <summary>
  /// Regras do modelo compartilhado. Faltar um marcador obrigatorio faria todo projeto perder uma
  /// lista ou a versao sem nenhum erro — o que o operador viu quando a tela mostrava o texto
  /// antigo, de antes dos marcadores. No <c>AGENTS.md</c>, marcador de projeto e recusado: o
  /// arquivo da raiz e um so para todos os projetos do hub.
  /// </summary>
  private static void EnsurePlaceholders(string templateName, string? template)
  {
    var missing = IBootstrapDocumentRenderer.RequiredPlaceholders[templateName]
      .Where(placeholder => template is null || !template.Contains(placeholder, StringComparison.Ordinal))
      .ToList();
    if (missing.Count > 0)
      throw new DomainException(
        $"O modelo compartilhado do {templateName} precisa manter os marcadores {string.Join(", ", missing)}.");

    if (!IsGeneric(templateName))
      return;

    var forbidden = IBootstrapDocumentRenderer.ProjectPlaceholders
      .Where(placeholder => template!.Contains(placeholder, StringComparison.Ordinal))
      .ToList();
    if (forbidden.Count > 0)
      throw new DomainException(
        $"O {templateName} e generico, igual para todo projeto: tire os marcadores {string.Join(", ", forbidden)}. "
        + $"O que e do projeto vai no modelo do {BootstrapDocument.ProjectFileName}.");
  }

  private static BootstrapTemplateDto TemplateDto(
    string templateName, string? projectId, string template, bool isOverride, DateTime updatedAt) => new(
    projectId,
    templateName,
    template,
    isOverride,
    updatedAt,
    IBootstrapDocumentRenderer.RequiredPlaceholders[templateName],
    IsGeneric(templateName) ? IBootstrapDocumentRenderer.ProjectPlaceholders : []);

  /// <summary>Documentos ativos e ja renderizados do projeto, na ordem dos modelos.</summary>
  private async Task<IReadOnlyList<BootstrapDocument>> ActiveRenderedAsync(Guid projectId, CancellationToken ct)
    => (await _documents.ListByProjectAsync(projectId, ct))
      .Where(document => document.IsActive && document.ContentHash is not null)
      .OrderBy(document => IndexOfTemplate(document.FileName))
      .ToList();

  private static int IndexOfTemplate(string path)
  {
    var index = BootstrapDocument.TemplateNames.ToList().IndexOf(TemplateOf(path));
    return index < 0 ? int.MaxValue : index;
  }

  /// <summary>Documentos que o login confere. Faltando algum arquivo do projeto, renderiza antes
  /// (so banco) para o aviso dizer que falta materializar.</summary>
  private async Task<IReadOnlyList<BootstrapDocument>> GetOrRenderAsync(Guid userId, Guid projectId, CancellationToken ct)
  {
    var existing = await ActiveRenderedAsync(projectId, ct);
    if (existing.Count >= BootstrapDocument.TemplateNames.Count)
      return existing;

    await RefreshProjectAsync(projectId, userId, ct);
    return await ActiveRenderedAsync(projectId, ct);
  }

  /// <summary>Autor da versao: quem alterou o catalogo ou o modelo. Sem usuario (carga inicial,
  /// servico) e "Sistema".</summary>
  private async Task<string> ResolveAuthorAsync(Guid actor, CancellationToken ct)
  {
    if (actor == Guid.Empty)
      return "Sistema";

    try
    {
      var user = await _users.GetByIdAsync(new UserId(actor), ct);
      return string.IsNullOrWhiteSpace(user?.PrimaryDisplayName) ? "Sistema" : user!.PrimaryDisplayName;
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
      _logger.LogWarning(ex, "Bootstrap: falha ao resolver o autor {Actor}; usando 'Sistema'.", actor);
      return "Sistema";
    }
  }

  /// <summary>Catalogo que o projeto enxerga: o proprio mais o compartilhado (<c>ProjectId</c> nulo),
  /// a mesma regra de visibilidade do contexto de sessao e do gateway MCP.</summary>
  private async Task<BootstrapRenderContext> LoadContextAsync(Project project, CancellationToken ct)
  {
    var projectId = project.Id.Value;

    var workflows = (await _workflows.FindAsync(new ActiveWorkflowSpecification(), ct))
      .Where(w => (w.ProjectId is null || w.ProjectId == projectId) && !w.IsHarness)
      .ToList();

    var agents = (await _agents.FindAsync(new ActiveAgentSpecification(), ct))
      .Where(a => a.ProjectId is null || a.ProjectId == projectId)
      .ToList();

    var mcpServers = (await _mcpServers.GetAllAsync(ct))
      .Where(s => s.ProjectId is null || s.ProjectId == projectId)
      .ToList();

    return new BootstrapRenderContext(project, workflows, agents, mcpServers);
  }

  /// <summary>Versao nova = todo membro ativo do projeto esta defasado por definicao: o disco de
  /// ninguem pode ter um texto que acabou de nascer no banco. Um aviso por projeto, citando
  /// todos os arquivos que mudaram.</summary>
  private async Task NotifyMembersAsync(Project project, IReadOnlyList<BootstrapDocument> changed, CancellationToken ct)
  {
    var projectId = project.Id.Value;
    var (users, total) = await _users.ListAsync(
      new ProjectId(projectId), null, isActive: true, null, 1, MembersPageSize, ct: ct);
    if (total > MembersPageSize)
      _logger.LogWarning("Bootstrap: {Total} membros no projeto {Project}; avisando so os primeiros {Page}.",
        total, project.Slug, MembersPageSize);

    var files = changed.Select(document => (document, false)).ToList();
    foreach (var user in users)
    {
      var member = user.Projects.Any(m => m.IsActive && m.ProjectId.Value == projectId);
      if (!member)
        continue;

      await _notifications.UpsertBySourceAsync(
        user.Id.Value, projectId, OutdatedSourceKey(projectId),
        OutdatedTitle(changed),
        OutdatedContent(project.Name, files),
        ENotificationCategory.Warning, SyncRoute, ct);
    }
  }

  private static string OutdatedTitle(IReadOnlyList<BootstrapDocument> documents)
    => documents.Count == 1
      ? $"{documents[0].FileName} desatualizado nesta maquina"
      : "Arquivos de bootstrap desatualizados nesta maquina";

  private static string OutdatedContent(string projectName, IReadOnlyList<(BootstrapDocument Document, bool Missing)> files)
  {
    var parts = files.Select(file => file.Missing
      ? $"o {file.Document.FileName} (versao {file.Document.Version}) ainda nao foi materializado"
      : $"o banco esta na versao {file.Document.Version} do {file.Document.FileName} e o arquivo em disco difere");

    return $"Projeto {projectName}: {string.Join("; ", parts)}. "
      + "Rode a Sincronizacao do Ambiente; o arquivo local sera sobrescrito pelo banco.";
  }

  private static BootstrapDocumentDto ToDto(BootstrapDocument document, bool includeContent) => new(
    document.Id.Value.ToString(),
    document.ProjectId?.ToString() ?? string.Empty,
    document.FileName,
    document.Version.ToString(),
    document.ContentHash,
    includeContent ? document.RenderedContent : null,
    document.UpdatedAt);
}
