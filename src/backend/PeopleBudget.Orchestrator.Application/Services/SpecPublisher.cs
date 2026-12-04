using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using PeopleBudget.Orchestrator.Application.Interfaces.Integrations;
using PeopleBudget.Orchestrator.Application.Models.Integrations;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;
using PeopleBudget.Orchestrator.Domain.Aggregates.SpecRefinement;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Services;

/// <summary>
/// Publishes an issue refinement to the user's Jira tracker.
/// The issue description is always the composition "Refinamento de Negócio"
/// followed by "Refinamento Técnico": publishing one mode never replaces the
/// other. The business document goes into the description in full. The
/// technical package goes to the tracker only as its summary (the
/// <c>tracker.md</c> document: where to change, tasks and the DEV test plan),
/// in a single comment updated in place on republication, with a pointer to
/// the full package; the description keeps only a short index. The lean
/// package (M032) has no <c>tracker.md</c>: the summary is composed from its
/// spec, plan and tasks. A legacy package without either is still published as one comment per
/// file (Jira limits description and each comment to 32,767 characters). Versioning
/// is semver: certainty 100 bumps major, partial bumps minor. The revision
/// history and the publication footer are system-generated from the real
/// publication records.
/// </summary>
public sealed partial class SpecPublisher : ISpecPublisher
{
  private const int MaxJiraCommentChars = 31500;
  private const int LegacyTechnicalSectionThreshold = 4000;

  /// <summary>Comment key of the technical summary (the <c>tracker.md</c> document).</summary>
  internal const string TrackerSummaryKey = "tracker";

  /// <summary>Comment title of the technical summary in the tracker.</summary>
  internal const string TrackerSummaryLabel = "resumo";

  private readonly ISpecRefinementRepository _refinements;
  private readonly IJiraIssueWriter _jira;
  private readonly IUserRepository _users;

  public SpecPublisher(
    ISpecRefinementRepository refinements, IJiraIssueWriter jira, IUserRepository users)
  {
    _refinements = refinements;
    _jira = jira;
    _users = users;
  }

  /// <summary>
  /// Matches SDD file markers including the trailing newline, for removal.
  ///
  /// <para>Both spellings are accepted on purpose. The template asks for
  /// <c>&lt;!-- arquivo: X --&gt;</c>, but the AI writes <c>&lt;!-- file: X --&gt;</c>:
  /// as of 2026-08-09, none of the 8 technical refinements in the database use the
  /// Portuguese form and all use the English one. Matching only the template spelling
  /// silently fell back to publishing the whole package as a single document.</para>
  /// </summary>
  [GeneratedRegex(@"(?i)<!--\s*(?:arquivo|file):\s*.+?\s*-->\s*\n?")]
  private static partial Regex FileMarkerRegex();

  /// <summary>Matches SDD file markers capturing the file name, for splitting the
  /// package. Accepts both spellings — see <see cref="FileMarkerRegex"/>.</summary>
  [GeneratedRegex(@"(?i)<!--\s*(?:arquivo|file):\s*(.+?)\s*-->")]
  private static partial Regex DocumentMarkerRegex();

  /// <summary>
  /// Matches a "Historico de Revisoes" section written by the AI in legacy
  /// drafts (it used to invent 1.0/1.1 counters). Removed so the system can
  /// append the real history built from publication records.
  /// </summary>
  [GeneratedRegex(
    @"\n{0,2}^#{1,3}[ \t]*\S{0,4}[ \t]*Hist[oó]rico de Revis[oõ]es[ \t]*\r?\n(?:(?!^#{1,3}[ \t]).*(\r?\n|$))*",
    RegexOptions.Multiline | RegexOptions.IgnoreCase)]
  private static partial Regex AiRevisionHistoryRegex();

  /// <summary>
  /// Matches a publication footer written by the AI in legacy drafts (with
  /// template tokens or invented author/version values). Removed so the
  /// system can append the official footer with the logged-in user and the
  /// real version.
  /// </summary>
  [GeneratedRegex(
    @"\n+(-{3,}[ \t]*\n+)?[^\n]*efetuou a publica\S+ da especifica\S+[^\n]*\n+[^\n]*pend\S+\(s\) em aberto[^\n]*(\n+(-{3,}[ \t]*\n+)?[^\n]*da especifica\S+\.?[ \t]*)?\s*$",
    RegexOptions.IgnoreCase)]
  private static partial Regex LegacyFooterRegex();

  /// <summary>
  /// Publishes the refinement to the issue tracker, enforcing the certainty
  /// gates (below 50 rejects; below 100 requires <paramref name="acceptPartial"/>),
  /// bumping the semver, composing the description with the other mode's
  /// section and recording the publication.
  /// </summary>
  /// <param name="refinementId">Identifier of the refinement to publish.</param>
  /// <param name="userId">Logged-in user id (tracker credentials + footer author).</param>
  /// <param name="acceptPartial">User consent for publishing below 100% certainty.</param>
  /// <param name="ct">Cancellation token.</param>
  /// <returns>Outcome with the published version and tracker URL, or the failure reason.</returns>
  public async Task<SpecPublishOutcome> PublishAsync(
    Guid refinementId, string userId, bool acceptPartial, CancellationToken ct = default)
  {
    var spec = await _refinements.GetByIdAsync(refinementId, ct);
    if (spec is null)
      return new SpecPublishOutcome(false, "Refinamento nao encontrado.", null, null, 0);
    if (string.IsNullOrWhiteSpace(spec.IssueKey))
      return new SpecPublishOutcome(false, "Vincule uma ISSUE do tracker antes de publicar.", null, null, 0);
    if (string.IsNullOrWhiteSpace(spec.Artifact))
      return new SpecPublishOutcome(false, "Nao ha especificacao para publicar.", null, null, 0);

    if (spec.Certainty < 50)
      return new SpecPublishOutcome(false,
        "A especificacao ainda tem muitos pontos de atencao (certeza abaixo de 50%) — nao e possivel publicar.", null, null, 0);
    if (spec.Certainty < 100 && !acceptPartial)
      return new SpecPublishOutcome(false,
        "Publicacao parcial exige o consentimento do usuario.", null, null, 0);

    var userGuid = Guid.TryParse(userId, out var parsed) ? parsed : Guid.Empty;
    var userName = await ResolveUserNameAsync(userId, ct);
    var pendingCount = CountPending(spec.Artifact);
    var nextVersion = BumpVersion(spec.Version, spec.Certainty);
    var revisionHistoryMd = BuildRevisionHistoryMarkdown(
      spec.Publications, nextVersion, userName, spec.Certainty, pendingCount);

    string ownSectionWiki;
    if (spec.Mode == ESpecRefinementMode.Technical)
    {
      var comments = BuildTechnicalComments(spec.Artifact, spec.IssueKey!, revisionHistoryMd);
      var commentsError = await PublishTechnicalDocumentCommentsAsync(spec, userId, nextVersion, comments, ct);
      if (commentsError is not null)
        return new SpecPublishOutcome(false, commentsError, null, null, pendingCount);

      ownSectionWiki = BuildTechnicalIndexWiki(
        nextVersion, userName, spec.Certainty, pendingCount, summaryOnly: comments.Any(c => c.IsSummary));
    }
    else
    {
      var markdown = RenderForPublish(spec, userName, pendingCount, nextVersion, revisionHistoryMd);
      ownSectionWiki = JiraWikiMarkup.Convert(markdown);
    }

    var otherMode = spec.Mode == ESpecRefinementMode.Business
      ? ESpecRefinementMode.Technical
      : ESpecRefinementMode.Business;
    var other = await _refinements.GetByIssueAsync(spec.IssueKey!, otherMode, ct);
    var otherSectionWiki = other is { Status: ESpecRefinementStatus.Published, Artifact.Length: > 0 }
      ? other.TrackerDescription ?? await RenderLegacySectionAsync(other, ct)
      : null;

    if (otherMode == ESpecRefinementMode.Technical
        && otherSectionWiki is { Length: > LegacyTechnicalSectionThreshold })
    {
      otherSectionWiki = $"v{other!.Version} da especificação técnica publicada anteriormente — " +
        "republique o Refinamento Técnico para mover os documentos para os comentários da issue.";
    }

    var full = ComposeDescription(
      businessSection: spec.Mode == ESpecRefinementMode.Business ? ownSectionWiki : otherSectionWiki,
      technicalSection: spec.Mode == ESpecRefinementMode.Technical ? ownSectionWiki : otherSectionWiki);

    var result = await _jira.UpdateDescriptionAsync(userId, spec.IssueKey!, full, ct);
    if (!result.Ok)
      return new SpecPublishOutcome(false, result.Message ?? "Falha ao publicar.", null, null, pendingCount);

    var fullHash = Sha256(full);
    var now = DateTime.UtcNow;

    spec.Version = nextVersion;
    spec.Status = ESpecRefinementStatus.Published;
    spec.UpdatedBy = userGuid;
    spec.TrackerDescription = ownSectionWiki;
    spec.TrackerDescriptionHash = fullHash;
    spec.TrackerSyncedAt = now;
    spec.Publications.Add(new SpecPublication
    {
      Version = nextVersion,
      PublishedAt = now,
      PublishedBy = userGuid,
      PublishedByName = userName,
      Certainty = spec.Certainty,
      PendingCount = pendingCount,
      TrackerUrl = result.IssueUrl,
    });
    await _refinements.UpsertAsync(spec, ct);

    if (otherSectionWiki is not null && other is not null)
    {
      other.TrackerDescription ??= otherSectionWiki;
      other.TrackerDescriptionHash = fullHash;
      other.TrackerSyncedAt = now;
      await _refinements.UpsertAsync(other, ct);
    }

    return new SpecPublishOutcome(true, null, nextVersion.ToString(), result.IssueUrl, pendingCount);
  }

  /// <summary>
  /// Computes the next semver: certainty 100 bumps major and resets minor;
  /// a partial publication bumps minor. Patch is reserved for manual fixes.
  /// </summary>
  internal static SpecVersion BumpVersion(SpecVersion current, int certainty)
    => certainty >= 100
      ? new SpecVersion { Major = current.Major + 1, Minor = 0, Patch = 0 }
      : new SpecVersion { Major = current.Major, Minor = current.Minor + 1, Patch = 0 };

  /// <summary>A comment the technical publication writes in the tracker.</summary>
  /// <param name="Key">Stable comment-id key (tracker, or spec/plan/tasks/progress in a legacy package).</param>
  /// <param name="Label">Name shown in the comment title.</param>
  /// <param name="Markdown">Comment body, before wiki conversion.</param>
  internal sealed record TechnicalComment(string Key, string Label, string Markdown)
  {
    public bool IsSummary => Key == TrackerSummaryKey;
  }

  /// <summary>
  /// Decides what the technical publication writes in the tracker.
  ///
  /// <para>With a <c>tracker.md</c> document, only that summary is published, followed by a
  /// pointer to the full package and the system revision history: the tracker never receives
  /// the package itself, which lives in the Portal and in the activity folder. A lean package
  /// (no <c>tracker.md</c>, plan.md with "Onde alterar") gets the summary composed by
  /// <see cref="ComposeLeanSummary"/>. Otherwise (a package refined before the summary
  /// existed), each document becomes its own comment, as
  /// before, and the revision history goes into progress.md.</para>
  /// </summary>
  /// <param name="artifact">Raw technical artifact with its file markers.</param>
  /// <param name="issueKey">Issue key, used in the pointer to the full package.</param>
  /// <param name="revisionHistoryMd">System revision-history section.</param>
  /// <returns>The comments to write, in order.</returns>
  internal static IReadOnlyList<TechnicalComment> BuildTechnicalComments(
    string artifact, string issueKey, string revisionHistoryMd)
  {
    var documents = SplitDocuments(artifact);
    var technical = documents.FirstOrDefault(d => DocumentKey(d.Name) == "tecnico");
    if (technical.Name is not null)
      return [new TechnicalComment(TrackerSummaryKey, TrackerSummaryLabel,
        AiRevisionHistoryRegex().Replace(technical.Content, "\n").TrimEnd()
        + "\n\n**Documento tecnico:** `tecnico.md`, no Portal e na pasta da atividade."
        + "\n\n" + revisionHistoryMd)];
    var summary = documents.FirstOrDefault(d => DocumentKey(d.Name) == TrackerSummaryKey);
    var summaryContent = summary.Name is not null ? summary.Content : ComposeLeanSummary(documents, issueKey);
    if (summaryContent is not null)
    {
      var markdown = AiRevisionHistoryRegex().Replace(summaryContent, "\n").TrimEnd()
        + "\n\n" + BuildPackagePointer(issueKey)
        + "\n\n" + revisionHistoryMd;
      return [new TechnicalComment(TrackerSummaryKey, TrackerSummaryLabel, markdown)];
    }

    return documents
      .Select(document =>
      {
        var key = DocumentKey(document.Name);
        var markdown = AiRevisionHistoryRegex().Replace(document.Content, "\n");
        if (key == "progress")
          markdown = markdown.TrimEnd() + "\n\n" + revisionHistoryMd;
        return new TechnicalComment(key, document.Name, markdown);
      })
      .ToList();
  }

  /// <summary>"## Onde alterar" in plan.md: only the lean package (template v3, M032) has it.</summary>
  [GeneratedRegex(@"(?im)^##[ \t]*Onde alterar\b")]
  private static partial Regex LeanPlanHeadingRegex();

  /// <summary>Start of a level-2 section ("## X"), for cutting a document into sections.</summary>
  [GeneratedRegex(@"(?m)^(?=##[ \t])")]
  private static partial Regex SectionStartRegex();

  /// <summary>Title of spec.md ("# Spec - ISSUE: Titulo"), capturing "ISSUE: Titulo".</summary>
  [GeneratedRegex(@"(?m)^#[ \t]+Spec[ \t]*-[ \t]*(.+?)[ \t]*$")]
  private static partial Regex SpecTitleRegex();

  /// <summary>
  /// Builds the tracker summary of a lean package from its own sections.
  ///
  /// <para>The lean package (template v3, M032) has no <c>tracker.md</c>: its spec, plan and
  /// tasks are already the summary (overview, where to change, tasks and DEV test plan), and
  /// asking the model to write them twice doubled the output of every turn. The summary is the
  /// level-2 sections of spec, plan and tasks, in that order, without the document titles and
  /// without the Definition Of Done; progress.md stays out.</para>
  /// </summary>
  /// <param name="documents">Documents split from the artifact.</param>
  /// <param name="issueKey">Issue key, used when spec.md has no title.</param>
  /// <returns>The summary markdown, or null when the package is not lean (legacy).</returns>
  internal static string? ComposeLeanSummary(IReadOnlyList<(string Name, string Content)> documents, string issueKey)
  {
    string? Find(string key) => documents
      .Where(d => DocumentKey(d.Name) == key)
      .Select(d => d.Content)
      .FirstOrDefault();

    var plan = Find("plan");
    if (plan is null || !LeanPlanHeadingRegex().IsMatch(plan))
      return null;

    var spec = Find("spec");
    var titleMatch = spec is null ? null : SpecTitleRegex().Match(spec);
    var title = titleMatch is { Success: true } ? titleMatch.Groups[1].Value : null;

    var sections = new[] { spec, plan, Find("tasks") }
      .Where(doc => !string.IsNullOrWhiteSpace(doc))
      .SelectMany(doc => SectionStartRegex().Split(doc!).Skip(1))
      .Select(section => section.Trim())
      .Where(section => section.Length > 0
        && !section.StartsWith("## Definition Of Done", StringComparison.OrdinalIgnoreCase));

    return $"# Refinamento Tecnico - {title ?? issueKey}\n\n" + string.Join("\n\n", sections);
  }

  /// <summary>Where the full package lives, appended to the summary published in the tracker.</summary>
  internal static string BuildPackagePointer(string issueKey)
    => "**Pacote completo** (spec.md, plan.md, tasks.md e progress.md): no Portal, no Refinamento de ISSUE " +
       $"{issueKey}, e na pasta da atividade (`data/<projeto>/out/{issueKey}/`) quando ela e iniciada. " +
       "O tracker recebe so este resumo.";

  /// <summary>
  /// Writes the technical comments, updating the stored comment ids in place so
  /// republication never accumulates comments. When the summary is published, the
  /// per-document comments of an earlier publication are replaced by a short notice:
  /// otherwise the full package would stay in the tracker.
  /// </summary>
  /// <returns>An error message, or null when every comment succeeded.</returns>
  private async Task<string?> PublishTechnicalDocumentCommentsAsync(
    SpecRefinement spec, string userId, SpecVersion version, IReadOnlyList<TechnicalComment> comments, CancellationToken ct)
  {
    var commentIds = spec.TrackerCommentIds ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    var createdNew = false;

    foreach (var comment in comments)
    {
      var wiki = $"h1. Refinamento Técnico — {comment.Label} (v{version})\n\n" + JiraWikiMarkup.Convert(comment.Markdown);
      if (wiki.Length > MaxJiraCommentChars)
        wiki = wiki[..MaxJiraCommentChars] + "\n\n_(conteúdo truncado — limite de comentário do Jira)_";

      JiraCommentResult result;
      if (commentIds.TryGetValue(comment.Key, out var existingId))
      {
        result = await _jira.UpdateCommentAsync(userId, spec.IssueKey!, existingId, wiki, ct);
        if (!result.Ok && result.CommentId is null)
          result = await _jira.AddCommentAsync(userId, spec.IssueKey!, wiki, ct);
      }
      else
      {
        result = await _jira.AddCommentAsync(userId, spec.IssueKey!, wiki, ct);
      }

      if (!result.Ok)
      {
        if (createdNew)
        {
          spec.TrackerCommentIds = commentIds;
          await _refinements.UpsertAsync(spec, ct);
        }
        return result.Message ?? $"Falha ao publicar o comentário de {comment.Label}.";
      }

      if (result.CommentId is not null
          && (!commentIds.TryGetValue(comment.Key, out var current) || current != result.CommentId))
      {
        commentIds[comment.Key] = result.CommentId;
        createdNew = true;
      }
    }

    if (comments.Any(c => c.IsSummary))
      await RetireLegacyDocumentCommentsAsync(spec, userId, version, commentIds, ct);

    spec.TrackerCommentIds = commentIds;
    return null;
  }

  /// <summary>
  /// Replaces the per-document comments of an earlier publication with a short notice
  /// pointing to the summary, and forgets their ids. Best effort: a comment that can no
  /// longer be edited is just forgotten, it does not fail the publication.
  /// </summary>
  private async Task RetireLegacyDocumentCommentsAsync(
    SpecRefinement spec, string userId, SpecVersion version, Dictionary<string, string> commentIds, CancellationToken ct)
  {
    foreach (var (key, commentId) in commentIds.Where(entry => entry.Key != TrackerSummaryKey).ToList())
    {
      await _jira.UpdateCommentAsync(userId, spec.IssueKey!, commentId, BuildRetiredDocumentNotice(key, version), ct);
      commentIds.Remove(key);
    }
  }

  /// <summary>Text that replaces a per-document comment once the summary is published.</summary>
  internal static string BuildRetiredDocumentNotice(string key, SpecVersion version)
    => $"h1. Refinamento Técnico — {key}.md\n\n" +
       $"A partir da v{version}, o tracker recebe só o *Refinamento Técnico — {TrackerSummaryLabel}*. " +
       "O documento completo continua no Portal e na pasta da atividade.";

  /// <summary>Builds the short technical section shown in the description (index + footer).</summary>
  /// <param name="summaryOnly">True when the tracker received only the summary (tracker.md).</param>
  internal static string BuildTechnicalIndexWiki(
    SpecVersion version, string userName, int certainty, int pendingCount, bool summaryOnly = false)
    => (summaryOnly
         ? $"v{version} do refinamento técnico: resumo no comentário *Refinamento Técnico — {TrackerSummaryLabel}*; " +
           "o refinamento completo fica no Portal e na pasta da atividade.\n\n"
         : $"v{version} da especificação técnica publicada nos comentários da issue: " +
           "*spec.md*, *plan.md*, *tasks.md* e *progress.md*.\n\n") +
       $"{userName} efetuou a publicação da especificação com {certainty}% de entendimento da IA.\n" +
       $"{pendingCount} pendência(s) em aberto";

  /// <summary>Joins the business and technical sections (business first) with h1 headers.</summary>
  internal static string ComposeDescription(string? businessSection, string? technicalSection)
  {
    var parts = new List<string>(2);
    if (businessSection is not null) parts.Add("h1. Refinamento de Negócio\n\n" + businessSection);
    if (technicalSection is not null) parts.Add("h1. Refinamento Técnico\n\n" + technicalSection);
    return string.Join("\n\n----\n\n", parts);
  }

  /// <summary>Splits an SDD package by its "&lt;!-- arquivo: X --&gt;" markers.</summary>
  /// <param name="artifact">Raw technical artifact.</param>
  /// <returns>One (file name, content) pair per document; a single pair when there are no markers.</returns>
  internal static IReadOnlyList<(string Name, string Content)> SplitDocuments(string artifact)
  {
    var matches = DocumentMarkerRegex().Matches(artifact);
    if (matches.Count == 0)
    {
      var technical = Regex.IsMatch(artifact, @"(?im)^#\s+(?:Refinamento\s+)?T[eé]cnico\b");
      return new[] { (technical ? "tecnico.md" : "especificacao.md", artifact.Trim()) };
    }

    var documents = new List<(string, string)>(matches.Count);
    for (var i = 0; i < matches.Count; i++)
    {
      var start = matches[i].Index + matches[i].Length;
      var end = i + 1 < matches.Count ? matches[i + 1].Index : artifact.Length;
      documents.Add((matches[i].Groups[1].Value.Trim(), artifact[start..end].Trim()));
    }
    return documents;
  }

  /// <summary>Normalizes a file name to its stable comment-id key (tracker/spec/plan/tasks/progress).</summary>
  internal static string DocumentKey(string name)
  {
    var normalized = name.ToLowerInvariant();
    if (normalized is "tecnico.md" or "tecnico") return "tecnico";
    if (normalized.Contains("tracker")) return TrackerSummaryKey;
    if (normalized.Contains("plan")) return "plan";
    if (normalized.Contains("task")) return "tasks";
    if (normalized.Contains("progress")) return "progress";
    if (normalized.Contains("spec")) return "spec";
    return normalized;
  }

  /// <summary>
  /// Rebuilds the wiki section of a refinement published before section
  /// storage existed (TrackerDescription null), using its last publication data.
  /// </summary>
  private async Task<string> RenderLegacySectionAsync(SpecRefinement refinement, CancellationToken ct)
  {
    var lastPublication = refinement.Publications.Count > 0 ? refinement.Publications[^1] : null;
    var userName = lastPublication is not null
      ? await ResolveUserNameAsync(lastPublication.PublishedBy.ToString(), ct)
      : "usuario";
    var pending = lastPublication?.PendingCount ?? CountPending(refinement.Artifact);
    return JiraWikiMarkup.Convert(RenderForPublish(refinement, userName, pending, refinement.Version));
  }

  /// <summary>Resolves the display name of a user (falls back to e-mail, then "usuario").</summary>
  private async Task<string> ResolveUserNameAsync(string userId, CancellationToken ct)
  {
    var user = await _users.GetByIdAsync(UserId.FromString(userId), ct);
    return user is { PrimaryDisplayName.Length: > 0 } ? user.PrimaryDisplayName
      : user is { PrimaryEmail.Length: > 0 } ? user.PrimaryEmail
      : "usuario";
  }

  /// <summary>
  /// Builds the revision history table with the REAL semver of each
  /// publication — the single source of version numbers, matching the version
  /// chip in the screen. One row per past publication plus the current one.
  /// </summary>
  /// <param name="past">Publications already recorded.</param>
  /// <param name="next">Version being published now.</param>
  /// <param name="userName">Author of the current publication.</param>
  /// <param name="certainty">AI certainty of the current publication (0-100).</param>
  /// <param name="pendingCount">Open pending items of the current publication.</param>
  /// <returns>Markdown section with the history table (dates in dd/MM/yyyy).</returns>
  internal static string BuildRevisionHistoryMarkdown(
    IReadOnlyList<SpecPublication> past, SpecVersion next, string userName, int certainty, int pendingCount)
  {
    var sb = new StringBuilder();
    sb.AppendLine("## 📜 Histórico de Revisões");
    sb.AppendLine();
    sb.AppendLine("| Versão | Data | Autor | Descrição |");
    sb.AppendLine("|---|---|---|---|");

    var rows = past
      .Select(p => (p.Version, p.PublishedAt, Author: p.PublishedByName ?? "usuário", p.Certainty, p.PendingCount))
      .Append((next, DateTime.UtcNow, Author: userName, certainty, pendingCount))
      .ToList();

    for (var i = 0; i < rows.Count; i++)
    {
      var (version, at, author, cert, pending) = rows[i];
      var description = (i == 0 ? "Criação inicial da especificação" : "Atualização da especificação")
        + $" ({cert}% de entendimento · {pending} pendência(s))";
      sb.AppendLine($"| v{version} | {at.ToLocalTime():dd/MM/yyyy} | {author} | {description} |");
    }
    return sb.ToString().TrimEnd();
  }

  /// <summary>
  /// Produces the final markdown for publication: strips file markers and any
  /// AI-written footer or revision history, appends the system revision
  /// history when provided, fills legacy template tokens and appends the
  /// official footer when no token was present.
  /// </summary>
  /// <param name="spec">Refinement whose artifact is being rendered.</param>
  /// <param name="userName">Display name of the publishing user.</param>
  /// <param name="pendingCount">Open pending items counted in the artifact.</param>
  /// <param name="version">Version being published.</param>
  /// <param name="revisionHistoryMd">System revision-history section, when available.</param>
  /// <returns>Markdown ready for wiki conversion.</returns>
  internal static string RenderForPublish(
    SpecRefinement spec, string userName, int pendingCount, SpecVersion version, string? revisionHistoryMd = null)
  {
    var md = FileMarkerRegex().Replace(spec.Artifact, "\n----\n");
    md = LegacyFooterRegex().Replace(md, "");
    md = AiRevisionHistoryRegex().Replace(md, "\n");
    if (revisionHistoryMd is not null)
      md = md.TrimEnd() + "\n\n" + revisionHistoryMd;

    var replacements = new (string Token, string Value)[]
    {
      ("{usuário}", userName),
      ("{usuario}", userName),
      ("{porcentagem de entendimento da IA}", $"{spec.Certainty}%"),
      ("{quantidade de pendentes em aberto}", pendingCount.ToString()),
      ("{versão}", $"v{version}"),
      ("{versao}", $"v{version}"),
    };

    var hadToken = false;
    foreach (var (token, value) in replacements)
    {
      if (md.Contains(token, StringComparison.Ordinal))
      {
        hadToken = true;
        md = md.Replace(token, value, StringComparison.Ordinal);
      }
    }

    if (!hadToken)
    {
      md += "\n\n---\n" +
        $"{userName} efetuou a publicação da especificação com {spec.Certainty}% de entendimento da IA.\n" +
        $"{pendingCount} pendência(s) em aberto\n\n---\n" +
        $"v{version} da especificação.";
    }

    return md;
  }

  /// <summary>
  /// Counts open pending items: "[PENDENTE" markers plus non-empty bullets of
  /// the "Pendências em Aberto" section.
  /// </summary>
  internal static int CountPending(string artifact)
  {
    var count = Regex.Matches(artifact, @"\[PENDENTE", RegexOptions.IgnoreCase).Count;

    var section = Regex.Match(artifact,
      @"Pend[êe]ncias em Aberto\s*\n(.*?)(\n#|\n<!--|\n---|$)",
      RegexOptions.Singleline | RegexOptions.IgnoreCase);
    if (section.Success)
    {
      count += section.Groups[1].Value
        .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Count(l => (l.StartsWith('-') || l.StartsWith('*') || char.IsDigit(l.FirstOrDefault()))
                    && !l.Contains("[PENDENTE", StringComparison.OrdinalIgnoreCase)
                    && !l.Contains("(nenhuma", StringComparison.OrdinalIgnoreCase)
                    && !l.Contains("vazia", StringComparison.OrdinalIgnoreCase));
    }
    return count;
  }

  /// <summary>Lower-case hex SHA-256 of the text, used to detect external description edits.</summary>
  private static string Sha256(string text)
    => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();
}
