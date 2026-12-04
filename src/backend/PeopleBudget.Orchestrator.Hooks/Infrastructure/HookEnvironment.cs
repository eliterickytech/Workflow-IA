using PeopleBudget.Orchestrator.Hooks.Infrastructure.State;
using PeopleBudget.Orchestrator.Hooks.Infrastructure.Tools;
using PeopleBudget.Orchestrator.Hooks.Domain.Guards;
using PeopleBudget.Orchestrator.Hooks.Infrastructure.Harness;

namespace PeopleBudget.Orchestrator.Hooks.Infrastructure;

/// <summary>
/// Resolucao de ambiente: raiz do repo (variavel do harness, marcador .ai/ ou o
/// workspace materializado da RIC-219) e
/// base URL da API. A base URL vem do <see cref="ConfigLoader"/> (env vars
/// PEOPLEBUDGET_ENV / PEOPLEBUDGET_BASE_URL, convencao RIC-63) — a mesma fonte das
/// tools.
/// </summary>
public static class HookEnvironment
{
  public static string ProjectRoot()
    => InstalledHarnessInvocation.Current?.Profile.Repository ?? Resolve(
      Environment.GetEnvironmentVariable("CLAUDE_PROJECT_DIR"),
      AppContext.BaseDirectory,
      WorkspaceFile.ResolveRepoRoot,
      Environment.CurrentDirectory);

  /// <summary>
  /// Cadeia de resolucao da raiz do repositorio, em ordem de confianca (RIC-220).
  /// Funcao PURA quanto ao ambiente (recebe tudo por parametro) para ser testavel.
  ///
  /// 1. Variavel do harness, se apontar para um repo de verdade (com <c>.ai/</c>).
  /// 2. Subida na arvore a partir de onde o executavel esta.
  /// 3. <c>~/.peoplebudget/workspace.json</c> (RIC-219) — o unico passo que sobrevive
  ///    a rodar de fora do repo, e o motivo de a cadeia existir.
  /// 4. Variavel do harness que existe mas nao tem <c>.ai/</c>: piso historico,
  ///    mantido para nao regredir quem ja dependia dele.
  /// 5. Diretorio corrente.
  ///
  /// Um candidato COM <c>.ai/</c> sempre vence um que so existe: apontar para uma pasta
  /// sem catalogo faz o hook decidir com config inexistente, em silencio.
  /// </summary>
  public static string Resolve(
    string? harnessDirectory,
    string executableDirectory,
    Func<string?> workspaceRoot,
    string currentDirectory)
  {
    if (HasAiFolder(harnessDirectory)) return harnessDirectory!;

    var fromExecutable = WalkUpForAiFolder(executableDirectory);
    if (fromExecutable is not null) return fromExecutable;

    var fromWorkspaceFile = SafeInvoke(workspaceRoot);
    if (HasAiFolder(fromWorkspaceFile)) return fromWorkspaceFile!;

    if (!string.IsNullOrWhiteSpace(harnessDirectory) && Directory.Exists(harnessDirectory))
      return harnessDirectory;

    return currentDirectory;
  }

  private static string? WalkUpForAiFolder(string? start)
  {
    if (string.IsNullOrWhiteSpace(start)) return null;
    try
    {
      var dir = new DirectoryInfo(start);
      while (dir is not null)
      {
        if (Directory.Exists(Path.Combine(dir.FullName, ".ai"))) return dir.FullName;
        dir = dir.Parent;
      }
    }
    catch (Exception) { }
    return null;
  }

  private static bool HasAiFolder(string? path)
  {
    if (string.IsNullOrWhiteSpace(path)) return false;
    try
    {
      return Directory.Exists(path) && Directory.Exists(Path.Combine(path, ".ai"));
    }
    catch (Exception)
    {
      return false;
    }
  }

  private static string? SafeInvoke(Func<string?> source)
  {
    try { return source(); }
    catch (Exception) { return null; }
  }

  /// <summary>
  /// Slug do projeto ATIVO da sessao (RIC-95): prefixa os artefatos em
  /// <c>data/{slug}/**</c>. Vem da env <c>PEOPLEBUDGET_PROJECT_SLUG</c> (mesma
  /// convencao das demais configs de hook, RIC-63). Sem fonte nenhuma, nao ha default fixo:
  /// ver <see cref="ProjectSlug"/>.
  /// </summary>
  /// <summary>
  /// Slug do projeto ativo, que resolve <c>data/{slug}/out</c>, <c>data/{slug}/memory</c>,
  /// <c>data/{slug}/in</c> e <c>.ai/{slug}</c>.
  ///
  /// <para>Ordem: variavel de ambiente (injetada no spawn de uma execucao, vence porque e
  /// da execucao em curso) -> projeto ativo gravado pelo <c>session_context</c> ->
  /// ultimo recurso.</para>
  ///
  /// <para>Sem nenhuma dessas fontes, vale o fato do disco: se <c>.ai/</c> tem a pasta de UM
  /// projeto so, e ele. Com varias, ou nenhuma, devolve vazio e quem chama trata como projeto
  /// indefinido. Ate a RIC-277 o ultimo recurso era <c>hr-peoplebudget</c> fixo: quem trabalhava
  /// so no TAF ou na Folha tinha a sessao apontada para o produto de outra pessoa, lendo o token
  /// e gravando artefato no projeto errado - o mesmo defeito que ja tinha feito oito atividades
  /// RIC nascerem no projeto errado (RIC-245).</para>
  /// </summary>
  public static string ProjectSlug()
  {
    var fromEnv = Environment.GetEnvironmentVariable("PEOPLEBUDGET_PROJECT_SLUG");
    if (!string.IsNullOrWhiteSpace(fromEnv)) return fromEnv.Trim().ToLowerInvariant();

    if (InstalledHarnessInvocation.Current is { } installed) return installed.Profile.ProjectSlug;

    if (IsOrchestratorRepository(ProjectRoot())) return ActivityRegistrationRule.OrchestratorSlug;

    var fromSession = ActiveProjectSlug();
    if (!string.IsNullOrWhiteSpace(fromSession)) return fromSession;

    return SingleProjectOnDisk(ProjectRoot()) ?? string.Empty;
  }

  /// <summary>
  /// O repositorio aberto e o proprio orquestrador?
  ///
  /// <para>Entra na cadeia ANTES do <c>active-project.json</c> porque e a unica etapa que
  /// verifica um FATO em vez de uma preferencia. O arquivo guarda a ultima escolha do usuario
  /// no Portal e envelhece sozinho: em 07/09/2026 ele apontava <c>hr-peoplebudget</c> havia
  /// tres dias enquanto a sessao inteira mexia no orquestrador. As consequencias nao pareciam
  /// ter relacao entre si — o gate de atividade recusou a excecao de manutencao (RIC-254) e
  /// bloqueou a sessao, e o lembrete de memoria mandou gravar licao de uma ISSUE do WorkflowAI
  /// em <c>data/hr-peoplebudget/out/</c>. Mesma raiz: quem decide o projeto era a preferencia,
  /// nao o repositorio em que os arquivos estao.</para>
  ///
  /// <para>O marcador e o PROJECT.md do proprio slug (<c>.ai/workflowai/PROJECT.md</c>), que so
  /// existe neste repo. Nao se usa o nome da pasta: clone com outro nome continua sendo o
  /// orquestrador.</para>
  /// </summary>
  /// <param name="root">Raiz resolvida do repositorio.</param>
  /// <returns>True quando a raiz e o repositorio do orquestrador.</returns>
  public static bool IsOrchestratorRepository(string? root)
  {
    if (string.IsNullOrWhiteSpace(root)) return false;

    try
    {
      return HasProjectMarker(Path.Combine(root, ".ai", ActivityRegistrationRule.OrchestratorSlug));
    }
    catch (Exception)
    {
      return false;
    }
  }

  /// <summary>
  /// Slug do unico projeto com documento em <c>.ai/</c>, ou null quando
  /// ha zero ou varios. Publico para teste.
  /// </summary>
  /// <param name="projectRoot">Raiz do repositorio.</param>
  public static string? SingleProjectOnDisk(string projectRoot)
  {
    try
    {
      var aiRoot = Path.Combine(projectRoot, ".ai");
      if (!Directory.Exists(aiRoot)) return null;

      var projects = Directory.GetDirectories(aiRoot)
        .Select(Path.GetFileName)
        .Where(name => name is not null && name != "_shared" && name != "hooks"
          && HasProjectMarker(Path.Combine(aiRoot, name)))
        .ToList();

      return projects.Count == 1 ? projects[0]!.ToLowerInvariant() : null;
    }
    catch (Exception)
    {
      return null;
    }
  }

  private static bool HasProjectMarker(string directory)
    => File.Exists(Path.Combine(directory, "PROJECT.md"));

  /// <summary>Slug gravado pelo <c>session_context</c> em <c>~/.peoplebudget/active-project.json</c>.
  /// Leitura direta e tolerante: este metodo e estatico e usado por adaptadores que nao
  /// recebem porta por construtor.</summary>
  private static string? ActiveProjectSlug()
  {
    try
    {
      var path = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        ".peoplebudget", "active-project.json");

      if (!File.Exists(path)) return null;

      var slug = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(path))?["slug"]?.GetValue<string>();
      return string.IsNullOrWhiteSpace(slug) ? null : slug.Trim().ToLowerInvariant();
    }
    catch (Exception)
    {
      return null;
    }
  }

  public static string ApiBaseUrl()
  {
    if (InstalledHarnessInvocation.Current is { } installed)
      return installed.Profile.GatewayUrl.TrimEnd('/')[..^4];

    try
    {
      return ConfigLoader.Load().BaseUrl;
    }
    catch (Exception)
    {
      return "http://localhost:6678";
    }
  }
}
