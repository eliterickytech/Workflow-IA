namespace PeopleBudget.Orchestrator.Hooks.Domain.Coverage;

/// <summary>Camada de quem implementa o repositorio.</summary>
public enum EDeliveryRole
{
  /// <summary>Backend, agente ExpertDeveloper.</summary>
  Backend = 0,
  /// <summary>Frontend, agente FrontendSpecialist.</summary>
  Frontend = 1,
}

/// <summary>
/// Papel que implementa um repositorio. O hook nao chama a API para decidir se bloqueia, entao
/// o cadastro do subprojeto (stackKey) nao e consultado: a inferencia e local e documentada.
///
/// <list type="number">
/// <item>Nome do repositorio com segmento <c>ui</c>, <c>front</c>, <c>frontend</c>, <c>web</c>
/// ou <c>portal</c> (ex.: <c>hr-peoplebudget-ui</c>, <c>hr-peoplebudget-ui-test</c>): Frontend.</item>
/// <item>Raiz com <c>angular.json</c>, ou com <c>package.json</c> e sem <c>.sln</c>: Frontend.</item>
/// <item>Qualquer outro (servico .NET, worker, migrations, library): Backend.</item>
/// </list>
/// </summary>
public static class DeliveryRoleRule
{
  private static readonly string[] FrontendSegments = ["ui", "front", "frontend", "web", "portal"];

  /// <summary>Papel do repositorio.</summary>
  /// <param name="repo">Nome do repositorio.</param>
  /// <param name="hasAngularJson">Raiz tem angular.json.</param>
  /// <param name="hasPackageJson">Raiz tem package.json.</param>
  /// <param name="hasSolution">Raiz tem .sln.</param>
  public static EDeliveryRole Infer(string repo, bool hasAngularJson = false, bool hasPackageJson = false, bool hasSolution = false)
  {
    var segments = repo.ToLowerInvariant().Split(['-', '_', '.'], StringSplitOptions.RemoveEmptyEntries);
    if (segments.Any(s => FrontendSegments.Contains(s))) return EDeliveryRole.Frontend;
    if (hasAngularJson || (hasPackageJson && !hasSolution)) return EDeliveryRole.Frontend;
    return EDeliveryRole.Backend;
  }

  /// <summary>Agente do catalogo que implementa a camada.</summary>
  /// <param name="role">Camada.</param>
  public static string AgentOf(EDeliveryRole role)
    => role == EDeliveryRole.Frontend ? "FrontendSpecialist" : "ExpertDeveloper";

  /// <summary>Nome do agente em kebab-case, como nos arquivos de agente das CLIs.</summary>
  /// <param name="agent">Nome PascalCase do agente.</param>
  public static string Kebab(string agent)
    => string.Concat(agent.Select((c, i) => i > 0 && char.IsUpper(c) ? "-" + char.ToLowerInvariant(c) : char.ToLowerInvariant(c).ToString()));
}

/// <summary>O que o diff mostra de um repositorio.</summary>
/// <param name="Located">O repositorio existe nesta maquina.</param>
/// <param name="ChangedFiles">Arquivos alterados contra a base, relativos ao repo.</param>
public sealed record RepoChanges(bool Located, IReadOnlyList<string> ChangedFiles);

/// <summary>Motivo de uma pendencia de cobertura.</summary>
public enum ECoveragePendingKind
{
  /// <summary>O repositorio citado nao tem nenhuma alteracao.</summary>
  RepoWithoutChanges = 0,
  /// <summary>O repositorio tem alteracoes, mas nenhum arquivo citado pela tarefa foi tocado.</summary>
  TaskFilesUntouched = 1,
  /// <summary>O repositorio citado nao foi localizado nesta maquina.</summary>
  RepoNotLocated = 2,
}

/// <summary>Pendencia de cobertura: uma tarefa (ou o repositorio inteiro, quando ele nao tem
/// tarefa) sem implementacao no diff.</summary>
/// <param name="TaskId">Tarefa; null para pendencia do repositorio sem tarefa ligada.</param>
/// <param name="Repo">Repositorio.</param>
/// <param name="Files">Arquivos citados (nome curto) que nao aparecem no diff.</param>
/// <param name="Kind">Motivo.</param>
public sealed record CoveragePending(string? TaskId, string Repo, IReadOnlyList<string> Files, ECoveragePendingKind Kind)
{
  /// <summary>Chave estavel para o hash anti-loop.</summary>
  public string Key => $"{TaskId ?? "-"}|{Repo}|{Kind}|{string.Join(",", Files)}";
}

/// <summary>
/// Cruza o tecnico.md com o diff real. PURO.
///
/// <para>Pendencia e (1) repositorio citado sem nenhuma alteracao: cada tarefa dele fica
/// pendente; (2) tarefa cujos arquivos citados nao aparecem no diff do repositorio dela: NENHUM
/// deles foi tocado (basta um tocado para a tarefa contar como iniciada, porque tarefa costuma
/// citar tambem o arquivo de apoio que so e lido); (3) repositorio citado e nao localizado.
/// Tarefa ou repositorio no <see cref="NotApplicableRegistry"/> nao gera pendencia. Tarefa sem
/// arquivo e sem repositorio (validacao manual) nao entra.</para>
/// </summary>
public static class CoverageRule
{
  /// <summary>Pendencias na ordem do documento.</summary>
  /// <param name="plan">Plano lido do tecnico.md.</param>
  /// <param name="changes">Alteracoes por repositorio (nome sem diferenca de caixa).</param>
  /// <param name="notApplicable">Itens declarados nao aplicaveis.</param>
  public static IReadOnlyList<CoveragePending> Evaluate(
    TechnicalPlan plan, IReadOnlyDictionary<string, RepoChanges> changes, NotApplicableRegistry notApplicable)
  {
    var pending = new List<CoveragePending>();
    var reported = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    foreach (var repo in plan.Repos)
    {
      if (notApplicable.Covers(repo)) continue;
      var state = Lookup(changes, repo);
      if (state.Located && state.ChangedFiles.Count > 0) continue;

      var kind = state.Located ? ECoveragePendingKind.RepoWithoutChanges : ECoveragePendingKind.RepoNotLocated;
      var tasks = plan.TasksOf(repo).Where(t => !notApplicable.Covers(t.Id)).ToList();
      if (plan.TasksOf(repo).Count == 0)
      {
        var files = plan.Locations.Where(l => Same(l.Repo, repo) && l.Path.Length > 0).Select(l => l.DisplayName).Distinct().ToList();
        pending.Add(new CoveragePending(null, repo, files, kind));
        continue;
      }
      foreach (var task in tasks)
      {
        if (!reported.Add(task.Id)) continue;
        var files = task.Files.Where(f => f.Repo is null || Same(f.Repo, repo)).Select(f => f.DisplayName).Distinct().ToList();
        pending.Add(new CoveragePending(task.Id, repo, files, kind));
      }
    }

    foreach (var task in plan.Tasks)
    {
      if (reported.Contains(task.Id) || notApplicable.Covers(task.Id) || task.Files.Count == 0) continue;
      if (task.Repos.Count > 0 && task.Repos.All(notApplicable.Covers)) continue;

      var touched = task.Files.Any(file => Touched(file, changes));
      if (touched) continue;

      var repo = task.Files.Select(f => f.Repo).OfType<string>().FirstOrDefault()
        ?? task.Repos.FirstOrDefault() ?? "?";
      reported.Add(task.Id);
      pending.Add(new CoveragePending(task.Id, repo, task.Files.Select(f => f.DisplayName).Distinct().ToList(),
        ECoveragePendingKind.TaskFilesUntouched));
    }

    return pending;
  }

  /// <summary>O arquivo citado aparece no diff: caminho igual, sufixo, pasta que contem o
  /// arquivo alterado, ou mesmo nome de arquivo quando a citacao e so o nome.</summary>
  /// <param name="cited">Citacao do documento.</param>
  /// <param name="changed">Caminho alterado, relativo ao repo.</param>
  public static bool Matches(string cited, string changed)
  {
    if (cited.Length == 0) return false;
    var c = cited.Trim('/');
    var f = changed.Replace('\\', '/').Trim('/');
    if (string.Equals(c, f, StringComparison.OrdinalIgnoreCase)) return true;
    if (f.EndsWith("/" + c, StringComparison.OrdinalIgnoreCase)) return true;
    if (f.StartsWith(c + "/", StringComparison.OrdinalIgnoreCase)) return true;
    if (f.Contains("/" + c + "/", StringComparison.OrdinalIgnoreCase)) return true;
    if (c.EndsWith("/" + f, StringComparison.OrdinalIgnoreCase)) return true;
    return !c.Contains('/')
      && string.Equals(f.Split('/')[^1], c, StringComparison.OrdinalIgnoreCase);
  }

  private static bool Touched(PlannedFile file, IReadOnlyDictionary<string, RepoChanges> changes)
  {
    if (file.Repo is not null)
      return Lookup(changes, file.Repo).ChangedFiles.Any(changed => Matches(file.Path, changed));
    return changes.Values.Any(state => state.ChangedFiles.Any(changed => Matches(file.Path, changed)));
  }

  private static RepoChanges Lookup(IReadOnlyDictionary<string, RepoChanges> changes, string repo)
  {
    foreach (var (name, state) in changes)
    {
      if (Same(name, repo)) return state;
    }
    return new RepoChanges(false, []);
  }

  private static bool Same(string? a, string? b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
}
