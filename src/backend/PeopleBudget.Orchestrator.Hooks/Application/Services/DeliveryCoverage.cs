using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Domain;
using PeopleBudget.Orchestrator.Hooks.Domain.Coverage;

namespace PeopleBudget.Orchestrator.Hooks.Application.Services;

/// <summary>
/// Gate de cobertura da entrega (servico unico do hook <c>delivery_coverage_gate</c> e do
/// <c>track_activity end-activity</c>).
///
/// <para>Nasceu da DRHOPERACAO-941: o tecnico.md tinha T01..T04 em hr-peoplebudget-ui e
/// hr-peoplebudget-management, o agente fez so o front, concluiu por conta propria que o backend
/// nao precisava e encerrou. Nenhum guard cruzava as tarefas com o diff.</para>
///
/// <list type="number">
/// <item>Le <c>data/{slug}/out/{ISSUE}/tecnico.md</c> (<see cref="TechnicalPlan"/>) e o
/// <c>nao-aplicavel.md</c> da mesma pasta (<see cref="NotApplicableRegistry"/>).</item>
/// <item>Localiza cada repositorio citado no Portal
/// e le o diff contra a base da branch, mais staged e untracked
/// (<see cref="IGitClient.ChangesAgainstBase"/>).</item>
/// <item>Pendencia de cobertura vira instrucao: quem implementa (papel inferido por
/// <see cref="DeliveryRoleRule"/>) e se delega a subagente da CLI ou implementa na propria sessao.</item>
/// <item>Quando o diff de um repositorio Backend altera acesso ao MongoDB (<see cref="MongoAccessRule"/>),
/// exige a revisao do MongoDbSpecialist e, para cada consulta alterada, capturas antes e depois
/// comparaveis, consultadas pela API (<see cref="IMongoBaselineGateway"/>). <c>no-impact</c> libera.</item>
/// <item>Cobertura completa exige o parecer do CodeReviewer em <c>code-review.md</c>, gravado
/// DEPOIS da ultima alteracao do diff (mtime).</item>
/// <item>Com codigo e parecer ok, cada repositorio alterado precisa estar commitado, com push e
/// com PR ativo ou concluido da branch da ISSUE para a MESMA base de onde ela saiu
/// (<see cref="DeliveryRule"/>). A base vem do <c>branch-base.md</c> da ISSUE
/// (<see cref="BranchBaseRegistry"/>), com fallback no merge-base mais proximo; o PR e consultado
/// pela API (<see cref="IPullRequestGateway"/>), nunca com PAT local.</item>
/// <item>Com os PRs verificados, a ISSUE precisa de um comentario no tracker, feito depois da
/// abertura do PR, que cite cada PR e traga um resumo minimo (<see cref="TrackerCommentRule"/>). O
/// tracker e lido pela API (<see cref="IJiraGateway"/>), com a credencial do usuario no banco.
/// Tudo cumprido vira <see cref="EDeliveryCoverageStatus.DeliveryComplete"/>: falta so concluir a
/// atividade no Portal.</item>
/// <item>Com a execucao informada, o checklist obrigatorio da execucao (<see cref="ChecklistRule"/>,
/// lido pela API em <see cref="IExecutionChecklistGateway"/>): os itens fixos que as etapas acima
/// verificaram (branch e base, PR, comentario na ISSUE) sao marcados pelo sistema, e item pendente
/// (criterio de aceite, passo do agente ou fixo sem evidencia) vira
/// <see cref="EDeliveryCoverageStatus.ChecklistPending"/>, depois das demais etapas.</item>
/// </list>
/// </summary>
public sealed class DeliveryCoverage(
  IWorkspace workspace, IGitClient git, IMessageTemplates templates, IPullRequestGateway pullRequests,
  IMongoBaselineGateway? mongoBaseline = null, IJiraGateway? tracker = null,
  IExecutionChecklistGateway? checklist = null) : IDeliveryCoverage
{
  /// <summary>Nome do hook e da pasta de templates.</summary>
  public const string HookName = "delivery_coverage_gate";

  /// <summary>Parecer do CodeReviewer (skill code-review-quality-gate).</summary>
  public const string ReviewFileName = "code-review.md";

  /// <summary>Onde cada CLI guarda subagente de projeto: Claude Code, GitHub Copilot, Gemini CLI e
  /// Codex CLI. {0} e o nome do agente em kebab-case.</summary>
  private static readonly string[] SubagentLocations =
  [
    ".claude/agents/{0}.md",
    ".github/agents/{0}.agent.md",
    ".github/agents/{0}.md",
    ".gemini/agents/{0}.md",
    ".codex/agents/{0}.toml",
    ".codex/agents/{0}.md",
  ];

  public DeliveryCoverageVerdict Evaluate(string issue, DateTimeOffset? executionStartedAt = null, string? executionId = null)
  {
    var evidence = new List<ChecklistEvidence>();
    var verdict = EvaluateCoverage(issue, executionStartedAt, evidence);
    return checklist is null || string.IsNullOrWhiteSpace(issue) || string.IsNullOrWhiteSpace(executionId)
      ? verdict
      : ApplyChecklist(issue, executionId, verdict, evidence);
  }

  /// <summary>
  /// Etapa do checklist obrigatorio: registra a evidencia dos itens fixos que o gate verificou e, sem
  /// pendencia anterior, recusa enquanto houver item do checklist sem marcar.
  /// </summary>
  private DeliveryCoverageVerdict ApplyChecklist(
    string issue, string executionId, DeliveryCoverageVerdict verdict, IReadOnlyList<ChecklistEvidence> evidence)
  {
    var query = checklist!.Get(executionId);
    if (!query.Verified)
    {
      if (verdict.Blocks) return verdict;
      return new DeliveryCoverageVerdict(EDeliveryCoverageStatus.ChecklistUnverifiable,
        TemplateText.Substitute(templates.Load(HookName, "checklist-unverifiable"),
          ("ISSUE", issue), ("EXECUTION", executionId), ("DETAIL", query.Problem ?? "sem resposta")),
        Hash("checklist-unverifiable"), verdict.WorkStarted, $"checklist nao verificado: {query.Problem}")
      {
        SoftOnTurnEnd = true,
        PullRequestUrls = verdict.PullRequestUrls,
        TrackerCommentId = verdict.TrackerCommentId,
      };
    }
    if (!query.Exists) return verdict;

    var grouped = evidence.GroupBy(e => e.Kind, StringComparer.Ordinal)
      .Select(g => new ChecklistEvidence(g.Key, string.Join("; ", g.Select(e => e.Text).Distinct(StringComparer.Ordinal))));
    var marked = ChecklistRule.ToMark(query.Items, grouped)
      .Where(e => checklist.MarkSystem(executionId, e.Kind, e.Text)).Select(e => e.Kind).ToList();
    if (verdict.Blocks) return verdict;

    var pending = ChecklistRule.Pending(query.Items, marked);
    if (pending.Count == 0) return verdict;

    return new DeliveryCoverageVerdict(EDeliveryCoverageStatus.ChecklistPending,
      TemplateText.Substitute(templates.Load(HookName, "checklist-pending"),
        ("ISSUE", issue), ("EXECUTION", executionId), ("COUNT", pending.Count.ToString(CultureInfo.InvariantCulture)),
        ("ITEMS", string.Join("\n", pending.Select(ChecklistRule.Line)))),
      Hash("checklist|" + string.Join(",", pending.Select(p => p.Id))),
      verdict.WorkStarted || query.Items.Any(i => i.Checked) || marked.Count > 0,
      "checklist pendente: " + string.Join(", ", pending.Select(p => p.Id)))
    {
      PullRequestUrls = verdict.PullRequestUrls,
      TrackerCommentId = verdict.TrackerCommentId,
    };
  }

  private DeliveryCoverageVerdict EvaluateCoverage(
    string issue, DateTimeOffset? executionStartedAt, List<ChecklistEvidence> evidence)
  {
    if (string.IsNullOrWhiteSpace(issue)) return DeliveryCoverageVerdict.Skip;

    var outDir = new ScopeDocs(workspace).OutDir(issue);
    if (outDir is null) return DeliveryCoverageVerdict.Skip;

    var text = workspace.ReadFile(Path.Combine(outDir, "tecnico.md"));
    if (string.IsNullOrWhiteSpace(text)) return DeliveryCoverageVerdict.Skip;

    var repositories = workspace.ProjectRepositories();
    if (repositories is null)
    {
      const string message = "Nao foi possivel conferir os caminhos do projeto no Portal. Verifique a API e a autenticacao do harness.";
      return new DeliveryCoverageVerdict(EDeliveryCoverageStatus.WorkspaceUnverifiable,
        message, Hash(message), false, message) { SoftOnTurnEnd = true };
    }

    var plan = TechnicalPlan.Parse(text, repositories.Keys);
    if (plan.Tasks.Count == 0 || plan.Repos.Count == 0) return DeliveryCoverageVerdict.Skip;

    var notApplicable = NotApplicableRegistry.Parse(workspace.ReadFile(Path.Combine(outDir, NotApplicableRegistry.FileName)));
    var changes = new Dictionary<string, RepoChanges>(StringComparer.OrdinalIgnoreCase);
    var gitState = new Dictionary<string, BranchChanges>(StringComparer.OrdinalIgnoreCase);
    var located = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    foreach (var repo in plan.Repos)
    {
      var path = Locate(repo, repositories);
      if (path is null)
      {
        changes[repo] = new RepoChanges(false, []);
        continue;
      }
      located[repo] = path;
      gitState[repo] = git.ChangesAgainstBase(path);
      changes[repo] = new RepoChanges(true, gitState[repo].Files);
      if (gitState[repo] is { CreatedFrom: { } from, Branch: { } branch }
          && branch.Contains(issue, StringComparison.OrdinalIgnoreCase))
        evidence.Add(new ChecklistEvidence(ChecklistRule.Branch, $"{repo}: branch {branch} criada de {from}"));
    }

    var workStarted = changes.Values.Any(c => c.ChangedFiles.Count > 0);
    var pending = CoverageRule.Evaluate(plan, changes, notApplicable);
    var relOut = Rel(outDir);

    if (pending.Count > 0)
    {
      var summary = string.Join("; ", pending.Select(p => $"{p.TaskId ?? "-"} {p.Repo} {p.Kind}"));
      return new DeliveryCoverageVerdict(EDeliveryCoverageStatus.Pending,
        RenderPending(issue, pending, located, relOut), Hash("pending|" + string.Join("\n", pending.Select(p => p.Key))),
        workStarted, summary);
    }

    var mongo = EvaluateMongo(issue, plan, notApplicable, changes, located, workStarted);
    if (mongo is not null) return mongo;

    var latest = LatestChange(changes, located);
    if (latest is null)
      return new DeliveryCoverageVerdict(EDeliveryCoverageStatus.Ok, string.Empty, string.Empty, workStarted, string.Empty);

    var reviewPath = Path.Combine(outDir, ReviewFileName);
    var reviewAt = workspace.LastWriteUtc(reviewPath);
    var reviewFile = $"{relOut}/{ReviewFileName}";
    if (reviewAt is null)
    {
      return new DeliveryCoverageVerdict(EDeliveryCoverageStatus.ReviewMissing,
        TemplateText.Substitute(templates.Load("delivery_coverage_gate", "review-missing"),
          ("ISSUE", issue), ("REVIEW_FILE", reviewFile), ("ACTION", ReviewAction(issue))),
        Hash("review-missing"), workStarted, "parecer do CodeReviewer ausente");
    }

    if (reviewAt.Value <= latest.Value.At)
    {
      return new DeliveryCoverageVerdict(EDeliveryCoverageStatus.ReviewStale,
        TemplateText.Substitute(templates.Load("delivery_coverage_gate", "review-stale"),
          ("ISSUE", issue), ("REVIEW_FILE", reviewFile), ("REVIEW_AT", Stamp(reviewAt.Value)),
          ("CHANGE_AT", Stamp(latest.Value.At)), ("CHANGED_FILE", latest.Value.File),
          ("ACTION", ReviewAction(issue))),
        Hash($"review-stale|{Stamp(reviewAt.Value)}"), workStarted, "parecer do CodeReviewer anterior ao ultimo diff");
    }

    return EvaluateDelivery(issue, outDir, relOut, plan, notApplicable, gitState, workStarted, executionStartedAt, evidence);
  }

  /// <summary>
  /// Etapa de entrega: base de origem, commit, push e PR de cada repositorio alterado.
  /// </summary>
  private DeliveryCoverageVerdict EvaluateDelivery(
    string issue, string outDir, string relOut, TechnicalPlan plan, NotApplicableRegistry notApplicable,
    IReadOnlyDictionary<string, BranchChanges> gitState, bool workStarted, DateTimeOffset? executionStartedAt,
    List<ChecklistEvidence> evidence)
  {
    var basePath = Path.Combine(outDir, BranchBaseRegistry.FileName);
    var registry = BranchBaseRegistry.Parse(workspace.ReadFile(basePath));
    var pending = new List<DeliveryPending>();
    var delivered = new List<DeliveredPullRequest>();

    foreach (var repo in plan.Repos)
    {
      if (notApplicable.Covers(repo) || !gitState.TryGetValue(repo, out var state) || state.Files.Count == 0) continue;
      var branch = state.Branch ?? issue;

      var recorded = registry.Find(repo);
      if (recorded is null && state.CreatedFrom is { } createdFrom)
      {
        recorded = new BranchBase(repo, BranchBaseRegistry.Short(createdFrom), null);
        workspace.WriteFile(basePath, BranchBaseRegistry.Append(workspace.ReadFile(basePath), issue, recorded));
        registry = BranchBaseRegistry.Parse(workspace.ReadFile(basePath));
      }

      var resolved = DeliveryRule.ResolveBase(repo, branch, recorded,
        state.Candidates.Select(c => (c.Ref, c.Ahead)).ToList());
      if (resolved.Pending is not null) pending.Add(resolved.Pending);
      if (resolved.Base is null) continue;
      if (resolved.Pending is null)
        evidence.Add(new ChecklistEvidence(ChecklistRule.Branch, $"{repo}: branch {branch} a partir de {resolved.Base}"));

      var delivery = new RepoDelivery(repo, branch, resolved.Base, state.HasUncommitted,
        state.RemoteBranchExists, state.AheadOfRemote);
      pending.AddRange(DeliveryRule.PushPendings(delivery));
      if (!state.RemoteBranchExists) continue;

      var query = pullRequests.Find(repo, branch);
      if (!query.Verified)
      {
        pending.Add(new DeliveryPending(repo, EDeliveryPendingKind.PullRequestUnverifiable, branch, resolved.Base,
          query.Problem ?? "sem resposta"));
        continue;
      }

      var views = query.PullRequests.Select(pr => new PullRequestView(pr.Id, pr.Status, pr.SourceBranch, pr.TargetBranch)).ToList();
      var prPending = DeliveryRule.PullRequestPending(delivery, views);
      if (prPending is not null)
      {
        pending.Add(prPending);
        continue;
      }
      if (DeliveryRule.MatchingPullRequest(delivery, views) is { } match
          && query.PullRequests.FirstOrDefault(pr => pr.Id == match.Id) is { } remote)
        delivered.Add(new DeliveredPullRequest(repo, remote.Id, remote.Url, remote.CreatedAt));
    }

    if (pending.Count == 0)
    {
      if (delivered.Count > 0)
        evidence.Add(new ChecklistEvidence(ChecklistRule.PullRequest,
          "PR(s) para a base de origem: " + string.Join(" ", delivered.Select(pr => pr.Label))));
      return tracker is null || delivered.Count == 0
        ? new DeliveryCoverageVerdict(EDeliveryCoverageStatus.Ok, string.Empty, string.Empty, workStarted, string.Empty)
        : EvaluateTracker(issue, delivered, executionStartedAt, workStarted, evidence);
    }

    var lines = new List<string>
    {
      TemplateText.Substitute(templates.Load("delivery_coverage_gate", "delivery-header"),
        ("ISSUE", issue), ("COUNT", pending.Count.ToString(CultureInfo.InvariantCulture))),
    };
    foreach (var item in pending)
      lines.Add(TemplateText.Substitute(templates.Load("delivery_coverage_gate", DeliveryTemplate(item.Kind)),
        ("REPO", item.Repo), ("BRANCH", item.Branch), ("BASE", item.Base ?? "?"),
        ("DETAIL", item.Detail ?? string.Empty), ("TARGET", item.Detail ?? "?"),
        ("PR", item.PullRequestId?.ToString(CultureInfo.InvariantCulture) ?? "?"),
        ("BASE_FILE", $"{relOut}/{BranchBaseRegistry.FileName}")));

    return new DeliveryCoverageVerdict(EDeliveryCoverageStatus.DeliveryPending, string.Join("\n", lines),
      Hash("delivery|" + string.Join("\n", pending.Select(p => p.Key))), workStarted,
      string.Join("; ", pending.Select(p => $"{p.Repo} {p.Kind}")))
    {
      SoftOnTurnEnd = pending.All(p => p.Kind == EDeliveryPendingKind.PullRequestUnverifiable),
    };
  }

  /// <summary>
  /// Etapa do tracker: comentario de entrega com o link de cada PR e resumo minimo, feito depois da
  /// abertura do PR. Tracker fora vira aviso no fim do turno e recusa no end-activity (override).
  /// </summary>
  private DeliveryCoverageVerdict EvaluateTracker(
    string issue, IReadOnlyList<DeliveredPullRequest> delivered, DateTimeOffset? executionStartedAt, bool workStarted,
    List<ChecklistEvidence> evidence)
  {
    var labels = delivered.Select(pr => pr.Label).ToList();
    var urls = string.Join(" ", labels);
    var query = tracker!.GetComments(issue);
    if (!query.Verified)
    {
      return new DeliveryCoverageVerdict(EDeliveryCoverageStatus.TrackerUnverifiable,
        TemplateText.Substitute(templates.Load(HookName, "tracker-unverifiable"),
          ("ISSUE", issue), ("DETAIL", query.Problem ?? "sem resposta"), ("URLS", urls)),
        Hash("tracker-unverifiable|" + urls), workStarted, $"tracker nao verificado: {query.Problem}")
      {
        SoftOnTurnEnd = true,
        PullRequestUrls = labels,
      };
    }

    var check = TrackerCommentRule.Evaluate(delivered,
      query.Comments.Select(c => new IssueComment(c.Id, c.UpdatedAt ?? c.CreatedAt, c.Body)).ToList(), executionStartedAt);
    if (check.Ok)
    {
      evidence.Add(new ChecklistEvidence(ChecklistRule.TrackerComment,
        $"Comentario {check.CommentId ?? "?"} na {issue} com o link de {urls}"));
      return new DeliveryCoverageVerdict(EDeliveryCoverageStatus.DeliveryComplete,
        TemplateText.Substitute(templates.Load(HookName, "close-activity"),
          ("ISSUE", issue), ("URLS", urls), ("COMMENT", check.CommentId ?? "?")),
        Hash("close|" + urls), workStarted, string.Empty)
      {
        PullRequestUrls = labels,
        TrackerCommentId = check.CommentId,
      };
    }

    var since = check.Since is { } at ? Stamp(at.UtcDateTime) : "a abertura do PR";
    var detail = check.CommentId is null
      ? TemplateText.Substitute(templates.Load(HookName, "tracker-detail-none"), ("SINCE", since))
      : TemplateText.Substitute(templates.Load(HookName, "tracker-detail-partial"),
          ("COMMENT", check.CommentId),
          ("MISSING", check.Missing.Count == 0 ? "nenhum" : string.Join(" ", check.Missing.Select(pr => pr.Label))),
          ("CHARS", check.SummaryChars.ToString(CultureInfo.InvariantCulture)),
          ("MIN_CHARS", TrackerCommentRule.MinSummaryChars.ToString(CultureInfo.InvariantCulture)));
    return new DeliveryCoverageVerdict(EDeliveryCoverageStatus.TrackerCommentPending,
      TemplateText.Substitute(templates.Load(HookName, "tracker-comment-pending"),
        ("ISSUE", issue), ("URLS", urls), ("DETAIL", detail), ("SINCE", since),
        ("MIN_CHARS", TrackerCommentRule.MinSummaryChars.ToString(CultureInfo.InvariantCulture))),
      Hash($"tracker|{urls}|{check.CommentId}|{string.Join(" ", check.Missing.Select(pr => pr.Id))}"), workStarted,
      check.CommentId is null
        ? "sem comentario de entrega no tracker"
        : $"comentario {check.CommentId} incompleto (faltam {check.Missing.Count} PR(s); resumo {check.SummaryChars}/{TrackerCommentRule.MinSummaryChars})")
    {
      PullRequestUrls = labels,
    };
  }

  /// <summary>
  /// Linha de base MongoDB: repositorios Backend do tecnico.md cujo diff altera acesso ao MongoDB
  /// precisam do parecer do especialista e das capturas antes/depois das consultas alteradas.
  /// Null quando nada se aplica ou tudo esta comprovado.
  /// </summary>
  private DeliveryCoverageVerdict? EvaluateMongo(string issue, TechnicalPlan plan, NotApplicableRegistry notApplicable,
    IReadOnlyDictionary<string, RepoChanges> changes, IReadOnlyDictionary<string, string> located, bool workStarted)
  {
    if (mongoBaseline is null) return null;
    var pending = new List<MongoBaselinePending>();
    foreach (var repo in plan.Repos)
    {
      if (notApplicable.Covers(repo) || !located.TryGetValue(repo, out var root)
        || !changes.TryGetValue(repo, out var repoChanges) || Role(repo, located) != EDeliveryRole.Backend) continue;
      var files = repoChanges.ChangedFiles
        .Where(file => MongoAccessRule.Touches(file, workspace.ReadFile(Path.Combine(root, file)))).ToList();
      if (files.Count == 0) continue;
      var check = mongoBaseline.Check(repo);
      pending.AddRange(MongoAccessRule.Pendings(repo, files, check.Verified ? check.State : null, check.Reason,
        check.Gaps.Select(g => (g.Name, g.Collection, g.Missing, g.Scenario, g.Reason)).ToList()));
    }
    if (pending.Count == 0) return null;

    var lines = new List<string>
    {
      TemplateText.Substitute(templates.Load(HookName, "mongo-header"),
        ("ISSUE", issue), ("COUNT", pending.Count.ToString(CultureInfo.InvariantCulture))),
    };
    foreach (var item in pending)
      lines.Add(TemplateText.Substitute(templates.Load(HookName, MongoTemplate(item.Kind)),
        ("REPO", item.Repo), ("FILES", string.Join(", ", item.Files.Take(5)) + (item.Files.Count > 5 ? ", ..." : string.Empty)),
        ("QUERY", item.Query ?? "?"), ("COLLECTION", item.Collection ?? "?"), ("SCENARIO", item.Scenario ?? "?"),
        ("DETAIL", item.Detail ?? string.Empty)));
    lines.Add(string.Empty);
    lines.Add(TemplateText.Substitute(templates.Load(HookName, "mongo-footer"), ("ISSUE", issue)));

    return new DeliveryCoverageVerdict(EDeliveryCoverageStatus.MongoBaselinePending, string.Join("\n", lines),
      Hash("mongo|" + string.Join("\n", pending.Select(p => p.Key))), workStarted,
      string.Join("; ", pending.Select(p => $"{p.Repo} mongo {p.Kind}{(p.Query is null ? string.Empty : " " + p.Query)}")))
    {
      SoftOnTurnEnd = pending.All(p => p.Kind == EMongoBaselinePendingKind.Unverifiable),
    };
  }

  /// <summary>Template de cada motivo de pendencia da linha de base MongoDB.</summary>
  private static string MongoTemplate(EMongoBaselinePendingKind kind) => kind switch
  {
    EMongoBaselinePendingKind.ReviewMissing => "mongo-line-review-missing",
    EMongoBaselinePendingKind.ReviewPending => "mongo-line-review-pending",
    EMongoBaselinePendingKind.BaselineMissing => "mongo-line-baseline-missing",
    EMongoBaselinePendingKind.AfterMissing => "mongo-line-after-missing",
    EMongoBaselinePendingKind.NotComparable => "mongo-line-not-comparable",
    _ => "mongo-line-unverifiable",
  };

  /// <summary>Template de cada motivo de pendencia de entrega.</summary>
  private static string DeliveryTemplate(EDeliveryPendingKind kind) => kind switch
  {
    EDeliveryPendingKind.BaseDivergent => "line-base-divergent",
    EDeliveryPendingKind.BaseUnknown => "line-base-unknown",
    EDeliveryPendingKind.Uncommitted => "line-uncommitted",
    EDeliveryPendingKind.NotPushed => "line-not-pushed",
    EDeliveryPendingKind.WrongTarget => "line-wrong-target",
    EDeliveryPendingKind.PullRequestUnverifiable => "line-pr-unverifiable",
    _ => "line-no-pr",
  };

  private string RenderPending(
    string issue, IReadOnlyList<CoveragePending> pending, IReadOnlyDictionary<string, string> located, string relOut)
  {
    var lines = new List<string>
    {
      TemplateText.Substitute(templates.Load("delivery_coverage_gate", "header"),
        ("ISSUE", issue), ("COUNT", pending.Count.ToString(CultureInfo.InvariantCulture))),
    };

    foreach (var item in pending)
    {
      var role = Role(item.Repo, located);
      var key = item.Kind == ECoveragePendingKind.RepoNotLocated ? "line-not-located" : "line-pending";
      lines.Add(TemplateText.Substitute(templates.Load("delivery_coverage_gate", key),
        ("TASK", item.TaskId ?? "Onde alterar"),
        ("REPO", item.Repo),
        ("FILES", item.Files.Count > 0 ? ", " + string.Join(", ", item.Files) : string.Empty),
        ("SLUG", workspace.Slug),
        ("ACTION", ImplementAction(role))));
    }

    lines.Add(string.Empty);
    lines.Add(TemplateText.Substitute(templates.Load("delivery_coverage_gate", "footer-not-applicable"),
      ("NA_FILE", $"{relOut}/{NotApplicableRegistry.FileName}"),
      ("MIN_CHARS", NotApplicableRegistry.MinJustificationChars.ToString(CultureInfo.InvariantCulture))));
    return string.Join("\n", lines);
  }

  private string ImplementAction(EDeliveryRole role)
  {
    var agent = DeliveryRoleRule.AgentOf(role);
    var roleLabel = role.ToString();
    var subagent = SubagentFile(agent);
    if (subagent is not null)
      return TemplateText.Substitute(templates.Load("delivery_coverage_gate", "action-delegate"),
        ("ROLE", roleLabel), ("AGENT", agent), ("SUBAGENT_FILE", subagent));

    return TemplateText.Substitute(templates.Load("delivery_coverage_gate", "action-self"),
      ("ROLE", roleLabel), ("AGENT", agent), ("GUIDE", AgentGuide(agent)));
  }

  private string ReviewAction(string issue)
  {
    const string agent = "CodeReviewer";
    var subagent = SubagentFile(agent);
    return subagent is not null
      ? TemplateText.Substitute(templates.Load("delivery_coverage_gate", "review-action-delegate"),
          ("AGENT", agent), ("SUBAGENT_FILE", subagent), ("ISSUE", issue))
      : TemplateText.Substitute(templates.Load("delivery_coverage_gate", "review-action-self"),
          ("AGENT", agent), ("GUIDE", AgentGuide(agent)), ("ISSUE", issue));
  }

  /// <summary>Arquivo de subagente da CLI para o agente, relativo a raiz; null se nenhuma CLI o
  /// tem como subagente neste repositorio.</summary>
  private string? SubagentFile(string agent)
  {
    var kebab = DeliveryRoleRule.Kebab(agent);
    foreach (var pattern in SubagentLocations)
    {
      var relative = string.Format(CultureInfo.InvariantCulture, pattern, kebab);
      if (workspace.FileExists(Path.Combine(workspace.ProjectRoot, relative))) return relative;
    }
    return null;
  }

  /// <summary>Instrucoes do agente projetadas do catalogo, quando existem, para a sessao
  /// assumir o papel sem subagente.</summary>
  private string AgentGuide(string agent)
  {
    var relative = $".ai/_shared/agents/{DeliveryRoleRule.Kebab(agent)}.agent.md";
    return workspace.FileExists(Path.Combine(workspace.ProjectRoot, relative))
      ? $"; instrucoes do papel em {relative}"
      : string.Empty;
  }

  private EDeliveryRole Role(string repo, IReadOnlyDictionary<string, string> located)
  {
    if (!located.TryGetValue(repo, out var path)) return DeliveryRoleRule.Infer(repo);
    var hasPackageJson = workspace.FileExists(Path.Combine(path, "package.json"));
    return DeliveryRoleRule.Infer(repo,
      hasAngularJson: workspace.FileExists(Path.Combine(path, "angular.json")),
      hasPackageJson: hasPackageJson,
      hasSolution: hasPackageJson && HasSolutionAtRoot(path));
  }

  /// <summary>.sln na raiz do repositorio (sem descer em node_modules).</summary>
  private static bool HasSolutionAtRoot(string path)
  {
    try { return Directory.EnumerateFiles(path, "*.sln", SearchOption.TopDirectoryOnly).Any(); }
    catch (Exception) { return false; }
  }

  /// <summary>Caminho cadastrado no Portal, quando existe nesta maquina.</summary>
  private string? Locate(string repo, IReadOnlyDictionary<string, string> repositories)
  {
    return repositories.TryGetValue(repo, out var configured)
      && !string.IsNullOrWhiteSpace(configured) && workspace.DirectoryExists(configured)
      ? configured : null;
  }

  private (DateTime At, string File)? LatestChange(
    IReadOnlyDictionary<string, RepoChanges> changes, IReadOnlyDictionary<string, string> located)
  {
    (DateTime At, string File)? latest = null;
    foreach (var (repo, state) in changes)
    {
      if (!located.TryGetValue(repo, out var root)) continue;
      foreach (var file in state.ChangedFiles)
      {
        var at = workspace.LastWriteUtc(Path.Combine(root, file));
        if (at is null) continue;
        if (latest is null || at.Value > latest.Value.At) latest = (at.Value, $"{repo}/{file}");
      }
    }
    return latest;
  }

  private string Rel(string absolute)
    => Path.GetRelativePath(workspace.ProjectRoot, absolute).Replace('\\', '/');

  private static string Stamp(DateTime utc)
    => utc.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " UTC";

  private static string Hash(string text)
    => Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(text)))[..12].ToLowerInvariant();
}
