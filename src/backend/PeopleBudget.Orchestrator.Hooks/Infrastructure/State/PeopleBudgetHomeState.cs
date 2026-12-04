using System.Globalization;
using System.Text.Json.Nodes;
using PeopleBudget.Orchestrator.Shared.Auth;
using PeopleBudget.Orchestrator.Shared.Hooks;
using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Application.Tools.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Infrastructure.Tools;

namespace PeopleBudget.Orchestrator.Hooks.Infrastructure.State;

/// <summary>
/// Adaptador do estado local em ~/.peoplebudget: active-execution.json (escrito pelo
/// track_activity, com leitura + merge de flags de dedupe) e o Bearer da sessao do
/// usuario logado. Toda leitura e tolerante a falha (retorna null) — hook nunca quebra.
/// </summary>
/// <param name="sessions">Leitor da sessao gravada pelo Portal; o padrao le o disco.</param>
/// <param name="homeDirectory">
/// Raiz do <c>.peoplebudget</c>. Existe para teste: <c>GetFolderPath(UserProfile)</c> ignora a
/// variavel <c>USERPROFILE</c> no Windows, entao um teste que tentasse redirecionar o perfil
/// por ambiente escreveria — e APAGARIA — o estado real do desenvolvedor que o executasse.
/// </param>
public sealed class PeopleBudgetHomeState(
  IUserSessionReader? sessions = null,
  string? homeDirectory = null,
  Func<string, string?>? environment = null)
  : IExecutionState, IActiveExecutionWriter, IActiveProjectStore
{
  private string ActiveProjectPath => StatePath("active-project.json");

  /// <inheritdoc />
  public string? CurrentSlug
  {
    get
    {
      var data = ReadJsonFile(ActiveProjectPath);
      var slug = Str(data?["slug"]);
      return string.IsNullOrWhiteSpace(slug) ? null : slug.Trim().ToLowerInvariant();
    }
  }

  /// <inheritdoc />
  public void Save(string slug, string? projectId)
  {
    if (string.IsNullOrWhiteSpace(slug)) return;

    try
    {
      Directory.CreateDirectory(Path.GetDirectoryName(ActiveProjectPath)!);
      File.WriteAllText(ActiveProjectPath, new JsonObject
      {
        ["slug"] = slug.Trim().ToLowerInvariant(),
        ["projectId"] = projectId,
        ["updatedAt"] = DateTime.UtcNow.ToString("o"),
      }.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
    }
    catch (Exception) { }
  }

  private readonly IUserSessionReader _sessions = sessions ?? new EnvironmentUserSessionReader();

  private readonly string _home = homeDirectory
    ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".peoplebudget");

  private string Home => _home;

  private string ActiveExecutionPath => StatePath("active-execution.json");

  /// <summary>
  /// Caminho do estado, SEGREGADO POR USUARIO quando ha sessao resolvida.
  ///
  /// <para>Uma maquina atende varias contas — no caso que originou isto, quatro do mesmo
  /// operador (uma por projeto: peoplebudget, workflow, taf, mais a de administrador) e ainda
  /// a de outra pessoa. As sessoes ja eram por usuario desde a RIC-136
  /// (<c>sessions/{{userId}}.env</c>); o projeto ativo e a execucao ativa continuaram GLOBAIS, e
  /// por isso vazavam de uma conta para a outra.</para>
  ///
  /// <para>O estrago nao aparece como erro. Em 07/09/2026 o <c>active-project.json</c> gravado
  /// tres dias antes pela conta de peoplebudget seguia valendo depois do login com a conta de
  /// workflow: os guardrails passaram a decidir com o projeto errado, o gate de atividade
  /// bloqueou trabalho legitimo e o lembrete de memoria apontou a pasta de outro produto.
  /// Nenhuma dessas telas mentia — todas liam o mesmo arquivo, que pertencia a outra conta.</para>
  ///
  /// <para>Sem sessao (antes do primeiro login, ou com token vencido) o caminho degrada para a
  /// raiz, que e onde o estado sempre esteve. Isso mantem funcionando quem ainda nao logou e
  /// preserva o estado ja gravado ate a migracao acontecer.</para>
  /// </summary>
  /// <param name="fileName">Nome do arquivo de estado.</param>
  /// <returns>Caminho por usuario, ou o caminho global quando nao ha usuario resolvido.</returns>
  private string StatePath(string fileName)
  {
    var userId = CurrentUserId();
    if (userId is null) return Path.Combine(Home, fileName);

    var porUsuario = Path.Combine(Home, "users", userId.Value.ToString("D"), fileName);
    if (MigratableFiles.Contains(fileName, StringComparer.OrdinalIgnoreCase))
      MigrateGlobalStateOnce(fileName, porUsuario);

    return porUsuario;
  }

  /// <summary>Usuario da sessao corrente, ou null quando nao ha sessao legivel.</summary>
  /// <returns>Id do usuario logado.</returns>
  private Guid? CurrentUserId()
  {
    try { return _sessions.Resolve().Session?.UserId; }
    catch (Exception) { return null; }
  }

  /// <summary>
  /// Arquivos cujo estado global vale a pena adotar na primeira leitura.
  ///
  /// <para>So a execucao ativa entra. O <c>active-project.json</c> fica de fora de proposito:
  /// ele e reescrito pelo <c>session_context</c> a cada sessao a partir do projeto do token,
  /// entao nao ha o que preservar — e adota-lo levaria o projeto de OUTRA conta para a atual,
  /// que e exatamente o vazamento que esta segregacao existe para fechar. Na maquina onde isto
  /// foi escrito, o arquivo global era da conta de peoplebudget e a sessao corrente era a de
  /// workflow.</para>
  /// </summary>
  private static readonly string[] MigratableFiles = ["active-execution.json"];

  /// <summary>
  /// Adota o estado global pre-existente para o usuario corrente, uma unica vez.
  ///
  /// <para>Sem isso, a segregacao apagaria da vista a execucao em andamento de quem estivesse
  /// no meio de uma atividade quando a versao nova subisse — os guardrails passariam a ver
  /// "sem execucao" e bloqueariam o trabalho. O arquivo global e MOVIDO, nao copiado: deixar
  /// os dois recriaria a ambiguidade que esta mudanca remove.</para>
  ///
  /// <para>Adotar pelo usuario corrente e uma aposta consciente: o estado global era de quem
  /// logou por ultimo, que quase sempre e quem esta chegando agora. Se errar, o custo e uma
  /// atividade reaberta — contra o custo certo de perder a execucao em andamento.</para>
  /// </summary>
  /// <param name="fileName">Nome do arquivo de estado.</param>
  /// <param name="destino">Caminho ja resolvido por usuario.</param>
  private void MigrateGlobalStateOnce(string fileName, string destino)
  {
    try
    {
      if (File.Exists(destino)) return;

      var global = Path.Combine(Home, fileName);
      if (!File.Exists(global)) return;

      Directory.CreateDirectory(Path.GetDirectoryName(destino)!);
      File.Move(global, destino);
    }
    catch (Exception)
    {
    }
  }

  private JsonObject? _activeExecutionCache;
  private bool _activeExecutionRead;

  private JsonObject? ActiveExecution
  {
    get
    {
      if (_activeExecutionRead) return _activeExecutionCache;
      _activeExecutionCache = ReadJsonFile(ActiveExecutionPath);
      _activeExecutionRead = true;
      return _activeExecutionCache;
    }
  }

  public bool HasActiveExecution => EnvironmentExecutionId is not null || ActiveExecution is not null;

  private string? EnvironmentExecutionId
    => Guid.TryParse(Env(CliExecutionRole.ExecutionEnvVar), out var executionId) && executionId != Guid.Empty
      ? executionId.ToString() : null;

  /// <summary>
  /// ISSUE ativa. A variavel de ambiente vem PRIMEIRO porque e da sessao em curso, enquanto o
  /// <c>active-execution.json</c> e unico por usuario: com duas execucoes simultaneas, o
  /// arquivo aponta para a ultima que escreveu e o guard julgaria pela atividade errada
  /// (RIC-227, Frente 13).
  /// </summary>
  public string? ActiveIssue
    => Env(CliExecutionRole.IssueEnvVar)
    ?? Str(ActiveExecution?["issue"])
    ?? Str(ActiveExecution?["activityCode"]);

  /// <inheritdoc />
  public string? ActiveAgent
    => Env(CliExecutionRole.AgentEnvVar)
    ?? Str(ActiveExecution?["agentName"])
    ?? Str(ActiveExecution?["agent"]);

  private string? Env(string name)
  {
    var value = (environment ?? Environment.GetEnvironmentVariable)(name);
    return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
  }

  public string? ExecutionId => EnvironmentExecutionId ?? Str(ActiveExecution?["executionId"]);

  public DateTimeOffset? StartedAt
    => DateTimeOffset.TryParse(Str(ActiveExecution?["startedAt"]), System.Globalization.CultureInfo.InvariantCulture,
      System.Globalization.DateTimeStyles.AssumeUniversal, out var at) ? at : null;

  public string? SessionId
    => Environment.GetEnvironmentVariable("CLAUDE_SESSION_ID")
    ?? Str(ActiveExecution?["sessionId"]);

  public string? CurrentStepOrder => AsInvariantString(ActiveExecution?["currentStepOrder"]);

  public bool CurrentStepOpen
    => ActiveExecution?["currentStepOpen"] is JsonValue v
      && v.TryGetValue<bool>(out var b) && b;

  public bool ReadyToClose
    => ActiveExecution?["readyToClose"] is JsonValue v
      && v.TryGetValue<bool>(out var b) && b;

  public double? FileAgeHours
  {
    get
    {
      try
      {
        if (!File.Exists(ActiveExecutionPath)) return null;
        return (DateTime.UtcNow - File.GetLastWriteTimeUtc(ActiveExecutionPath)).TotalHours;
      }
      catch (Exception) { return null; }
    }
  }

  public string? GetFlag(string key) => AsInvariantString(ActiveExecution?[key]);

  public bool SetFlag(string key, string? value)
  {
    try
    {
      var data = ReadJsonFile(ActiveExecutionPath);
      if (data is null) return false;
      data[key] = value;
      Persist(data);
      return true;
    }
    catch (Exception)
    {
      return false;
    }
  }

  /// <inheritdoc />
  public void Write(ActiveExecutionSnapshot snapshot)
  {
    try
    {
      Directory.CreateDirectory(Path.GetDirectoryName(ActiveExecutionPath)!);
      Persist(new JsonObject
      {
        ["issue"] = snapshot.Issue,
        ["activityCode"] = snapshot.Issue,
        ["activityId"] = snapshot.ActivityId,
        ["executionId"] = snapshot.ExecutionId,
        ["startedAt"] = snapshot.StartedAt,
        ["currentStepOrder"] = null,
        ["currentStepOpen"] = false,
        ["readyToClose"] = false,
      });
    }
    catch (Exception) { }
  }

  /// <inheritdoc />
  public void Patch(string key, JsonNode? value)
  {
    try
    {
      var data = ReadJsonFile(ActiveExecutionPath);
      if (data is null) return;
      data[key] = value;
      Persist(data);
    }
    catch (Exception) { }
  }

  /// <inheritdoc />
  public void Clear()
  {
    try
    {
      if (File.Exists(ActiveExecutionPath)) File.Delete(ActiveExecutionPath);
      _activeExecutionRead = false;
    }
    catch (Exception) { }
  }

  /// <summary>Grava o documento e invalida o cache de leitura: dentro do mesmo processo, quem
  /// ler depois de escrever precisa enxergar o que foi escrito.</summary>
  /// <param name="data">Documento completo do estado.</param>
  private void Persist(JsonObject data)
  {
    File.WriteAllText(ActiveExecutionPath, data.ToJsonString(
      new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
    _activeExecutionRead = false;
  }

  /// <summary>
  /// Bearer do usuario corrente. A SESSAO do Portal vem primeiro
  /// (<c>~/.peoplebudget/sessions/{userId}.env</c>, RIC-136): desde que o login saiu dos
  /// hooks e passou para o Portal, ninguem mais escreve o cache antigo por ambiente, entao
  /// quem lesse so ele ficava preso no ultimo token gravado — o de 31/07/2026, vencido, o
  /// que fazia TODA chamada a API a partir dos hooks (inclusive o sync-workspace) desistir
  /// em silencio com um usuario logado e a API no ar.
  ///
  /// O cache por ambiente (`token-{env}.json`, convencao RIC-63; env = PEOPLEBUDGET_ENV,
  /// default local, com fallback para `token-local.json`) fica como retaguarda para
  /// maquina que ainda nao regravou a sessao. Null se ausente OU VENCIDO — token vencido e
  /// tratado como "sem token" para nao gerar spam de 401 no log da API a cada hook.
  /// </summary>
  /// <summary>
  /// Resolve o Bearer da sessao corrente. **Somente do ambiente** — o token nunca toca o
  /// disco (RIC-260).
  ///
  /// <para>Quem dispara a CLI injeta <c>PEOPLEBUDGET_TOKEN</c> em
  /// <c>ProcessStartInfo.Environment</c>; o <c>ma-hooks</c>, processo neto, herda. E o mesmo
  /// mecanismo usado para os PATs de Jira e Azure DevOps: o segredo nao toca o disco em
  /// nenhum momento. O token da propria aplicacao era a excecao que faltava.</para>
  ///
  /// <para>Antes vinha de <c>sessions/{userId}.env</c> ou <c>token-local.json</c>. A premissa
  /// da RIC-136 que sustentava isso — "a aplicacao roda na maquina do proprio usuario, a
  /// protecao e a permissao do arquivo" — vale no desktop de uma pessoa e e falsa em VPS
  /// multiusuario. Nao ha leitura de arquivo aqui, nem como fallback: fallback silencioso
  /// para credencial em disco reintroduziria exatamente o que esta correcao remove.</para>
  ///
  /// <para>Custo aceito: terminal aberto a mao, sem passar pelo Portal, nao autentica mais
  /// sozinho — a sessao precisa ser disparada por quem sabe injetar o ambiente.</para>
  /// </summary>
  /// <summary>
  /// Bearer da sessao: ambiente do processo primeiro, leitor de sessao depois (RIC-267).
  ///
  /// <para>O ambiente e preenchido pelo Portal ao disparar a CLI, e resolve o caso normal. Num
  /// terminal aberto a mao ele nao existe, e ate aqui o hook simplesmente ficava sem
  /// autenticacao. O leitor encadeado cobre esse caso lendo a credencial CIFRADA da secao
  /// armazenamento protegido no perfil local.</para>
  /// </summary>
  public string? LoadBearer()
  {
    var token = Environment.GetEnvironmentVariable(UserSessionFile.TokenKey);
    if (string.IsNullOrWhiteSpace(token))
    {
      try { return _sessions.Resolve().Session is { IsValid: true } s ? s.Token : null; }
      catch (Exception) { return null; }
    }

    var expiresAt = Environment.GetEnvironmentVariable(UserSessionFile.ExpiresAtKey);
    if (!string.IsNullOrWhiteSpace(expiresAt)
        && DateTimeOffset.TryParse(expiresAt, out var exp)
        && DateTimeOffset.UtcNow >= exp)
      return null;

    return token.Trim();
  }

  private static JsonObject? ReadJsonFile(string path)
  {
    try
    {
      if (!File.Exists(path)) return null;
      return JsonNode.Parse(File.ReadAllText(path)) as JsonObject;
    }
    catch (Exception)
    {
      return null;
    }
  }

  private static string? Str(JsonNode? node)
    => node is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;

  /// <summary>Normaliza qualquer escalar JSON (string, int, decimal 1.11, bool)
  /// para string invariante — currentStepOrder pode vir em qualquer um deles.</summary>
  private static string? AsInvariantString(JsonNode? node)
  {
    if (node is not JsonValue v) return null;
    if (v.TryGetValue<string>(out var s)) return s;
    if (v.TryGetValue<double>(out var d))
      return d == Math.Floor(d) && !double.IsInfinity(d)
        ? ((long)d).ToString(CultureInfo.InvariantCulture)
        : d.ToString(CultureInfo.InvariantCulture);
    if (v.TryGetValue<bool>(out var b)) return b ? "true" : "false";
    return v.ToJsonString().Trim('"');
  }
}
