using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using PeopleBudget.Orchestrator.Hooks.Application;
using PeopleBudget.Orchestrator.Hooks.Domain;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests;

/// <summary>
/// Inventario dos hooks: cruza o que EXISTE em codigo com o que esta REGISTRADO, para que um
/// hook sem caminho de registro (ou um registro apontando para subcomando inexistente) quebre o
/// build em vez de ser descoberto por acaso semanas depois.
///
/// <para>O catalogo do perfil global registra os eventos. O <c>tool_approval_gate</c>
/// e registrado em runtime por <c>CliApprovalLaunch</c>.</para>
///
/// <para>RIC-272: ate aqui este teste dizia que Codex e Gemini "so tem gancho no nivel de tool" e
/// que cobrar deles SessionStart seria cobrar o impossivel. A documentacao das proprias CLIs diz
/// o contrario (Codex tem SessionStart, UserPromptSubmit, Stop e SessionEnd; Gemini tem
/// SessionStart, BeforeAgent, AfterAgent e SessionEnd; Copilot tem sessionStart,
/// userPromptSubmitted e agentStop). Agora os quatro harnesses sao cobrados pelo ciclo completo
/// — ver <see cref="TodoHarnessRegistraOCicloCompleto"/>.</para>
/// </summary>
public class HookInventoryTests
{
  /// <summary>Wirado em runtime pelo CliApprovalLaunch (--settings temporario no Claude,
  /// .gemini/settings.json no Gemini, .github/copilot/settings.json no Copilot), sob a flag
  /// <c>Approval:InjectToolGate</c>. Nao deve aparecer nos arquivos versionados.</summary>
  private static readonly string[] RuntimeWiredHooks = ["tool_approval_gate"];

  private const string ProfileSeed = "src/backend/PeopleBudget.Orchestrator.Migrations/Seed/HarnessProfile/default.json";
  private static readonly string[] HarnessProviders = ["claude", "codex", "gemini", "copilot"];

  /// <summary>
  /// Eventos que TODO harness precisa disparar (nome canonico): contexto de sessao, gate de
  /// workflow no prompt e antes da ferramenta, guards de conteudo, fechamento do turno e da
  /// sessao. Faltar qualquer um significa guardrail que existe no Claude e some nos outros.
  /// </summary>
  private static readonly string[] LifecycleEvents =
    ["SessionStart", "UserPromptSubmit", "PreToolUse", "PostToolUse", "Stop", "SessionEnd"];

  /// <summary>
  /// RIC-272: "os hooks devem funcionar para todas as LLMs". Ate aqui Codex e Gemini disparavam
  /// 2 eventos de 6, e o Copilot 3 — num formato de arquivo que ele nem le.
  /// </summary>
  [Theory]
  [InlineData("claude")]
  [InlineData("codex")]
  [InlineData("gemini")]
  [InlineData("copilot")]
  public void TodoHarnessRegistraOCicloCompleto(string provider)
  {
    var registered = EventsRegisteredIn(provider)
      .Select(HookEventPlan.Canonical)
      .ToHashSet(StringComparer.OrdinalIgnoreCase);

    var missing = LifecycleEvents.Where(e => !registered.Contains(e)).ToList();

    Assert.True(
      missing.Count == 0,
      $"{provider} nao dispara: {string.Join(", ", missing)}");
  }

  /// <summary>
  /// O Copilot le <c>"hooks": { "evento": [ ... ] }</c>. O formato antigo deste repo
  /// (<c>"hooks": [ { "event": ..., "command": { ... } } ]</c>) nao existe na documentacao dele:
  /// os tres arquivos eram ignorados e nenhum guard rodava no Copilot.
  /// </summary>
  [Fact]
  public void HooksDoCopilot_UsamOFormatoQueEleLe()
  {
    using var catalog = ReadProfileSeed();
    var hooks = catalog.RootElement.GetProperty("providers").GetProperty("copilot").GetProperty("hooks");
    Assert.Equal(JsonValueKind.Object, hooks.ValueKind);
  }

  [Fact]
  public void TodoHookImplementadoTemEntradaNoDespachoDoPrograma()
  {
    var implementados = HookTypeNames();
    var despachados = DispatchedHookNames();

    var semDespacho = implementados.Except(despachados, StringComparer.Ordinal).ToList();

    Assert.True(
      semDespacho.Count == 0,
      $"Hook implementado mas ausente do dicionario do Program.cs (inalcancavel por linha de "
      + $"comando): {string.Join(", ", semDespacho)}");
  }

  [Fact]
  public void TodoSubcomandoDespachadoExisteComoImplementacao()
  {
    var implementados = HookTypeNames();
    var despachados = DispatchedHookNames();

    var semClasse = despachados.Except(implementados, StringComparer.Ordinal).ToList();

    Assert.True(
      semClasse.Count == 0,
      $"Despacho aponta para hook que nao existe: {string.Join(", ", semClasse)}");
  }

  [Fact]
  public void TodoHookTemAlgumCaminhoDeRegistro()
  {
    var despachados = DispatchedHookNames();
    var planejados = HookEventPlan.AllPlannedHooks();

    var semRegistro = despachados
      .Except(planejados, StringComparer.Ordinal)
      .Except(RuntimeWiredHooks, StringComparer.Ordinal)
      .ToList();

    Assert.True(
      semRegistro.Count == 0,
      $"Hook sem caminho de registro — nem no HookEventPlan, nem wirado em runtime. "
      + $"Ou coloque num evento, ou remova, ou declare em RuntimeWiredHooks com a justificativa: "
      + $"{string.Join(", ", semRegistro)}");
  }

  /// <summary>
  /// O plano nao pode citar hook que o despacho nao conhece: o <c>HooksFor</c> devolveria um
  /// nome que ninguem cria, e o guard sumiria do evento sem erro nenhum.
  /// </summary>
  [Fact]
  public void PlanoDeEventoNaoCitaHookInexistente()
  {
    var despachados = DispatchedHookNames();

    var fantasmas = HookEventPlan.AllPlannedHooks()
      .Except(despachados, StringComparer.Ordinal)
      .ToList();

    Assert.True(
      fantasmas.Count == 0,
      $"HookEventPlan cita hook que o ma-hooks nao conhece — ele nunca roda e a falha e "
      + $"silenciosa: {string.Join(", ", fantasmas)}");
  }

  /// <summary>
  /// Depois da RIC-261 os arquivos de harness citam EVENTOS, nao hooks. Um evento que o
  /// <c>HookEventPlan</c> nao conheca faz o disparo inteiro virar no-op — e o sintoma e a
  /// ausencia de mensagem, nao um erro.
  /// </summary>
  [Fact]
  public void ArquivoDeHarnessSoRegistraEventoConhecido()
  {
    var desconhecidos = RegisteredEvents()
      .Where(e => !HookEventPlan.IsEvent(e))
      .ToList();

    Assert.True(
      desconhecidos.Count == 0,
      $"Arquivo de harness dispara evento que o HookEventPlan nao conhece — nenhum guard roda "
      + $"naquele disparo: {string.Join(", ", desconhecidos)}");
  }

  [Fact]
  public void HookWiradoEmRuntimeNaoApareceNoPlanoDeEventos()
  {
    var duplicados = RuntimeWiredHooks
      .Where(hook => HookEventPlan.AllPlannedHooks().Contains(hook, StringComparer.Ordinal))
      .ToList();

    Assert.True(
      duplicados.Count == 0,
      $"Hook wirado em runtime pelo CliApprovalLaunch tambem esta no HookEventPlan — "
      + $"rodaria duas vezes por tool call: {string.Join(", ", duplicados)}");
  }

  /// <summary>Nomes dos hooks a partir das CLASSES que implementam IHook. O nome vive na
  /// propriedade Name, entao a leitura e do fonte da classe — instanciar exigiria montar as
  /// dependencias de cada hook, que e justamente o que o Program.cs faz.</summary>
  private static SortedSet<string> HookTypeNames()
  {
    var names = new SortedSet<string>(StringComparer.Ordinal);

    var hookTypes = typeof(IHook).Assembly
      .GetTypes()
      .Where(type => type is { IsClass: true, IsAbstract: false } && typeof(IHook).IsAssignableFrom(type));

    foreach (var type in hookTypes)
    {
      var source = FindSourceFor(type);
      if (source is null) continue;

      var match = Regex.Match(
        File.ReadAllText(source),
        @"public\s+string\s+Name\s*=>\s*""(?<name>[a-z0-9_]+)""");

      if (match.Success) names.Add(match.Groups["name"].Value);
    }

    return names;
  }

  /// <summary>Chaves do dicionario de despacho do Program.cs — a lista do que o exe aceita
  /// como subcomando.</summary>
  private static SortedSet<string> DispatchedHookNames()
  {
    var program = Path.Combine(
      RepositoryRoot(), "src", "backend", "PeopleBudget.Orchestrator.Hooks", "Program.cs");

    var names = new SortedSet<string>(StringComparer.Ordinal);
    foreach (Match match in Regex.Matches(
      File.ReadAllText(program), @"\[""(?<name>[a-z0-9_]+)""\]\s*=\s*\(\)\s*=>\s*new\s+\w*Hook"))
    {
      names.Add(match.Groups["name"].Value);
    }

    return names;
  }

  private static IEnumerable<string> RegisteredEvents() => HarnessProviders.SelectMany(EventsRegisteredIn);

  private static string[] EventsRegisteredIn(string provider)
  {
    using var catalog = ReadProfileSeed();
    return catalog.RootElement.GetProperty("providers").GetProperty(provider).GetProperty("hooks")
      .EnumerateObject().Select(entry => entry.Name).ToArray();
  }

  private static JsonDocument ReadProfileSeed()
    => JsonDocument.Parse(File.ReadAllText(Path.Combine(RepositoryRoot(), ProfileSeed)));

  private static string? FindSourceFor(Type type)
  {
    var hooksProject = Path.Combine(
      RepositoryRoot(), "src", "backend", "PeopleBudget.Orchestrator.Hooks");

    return Directory
      .EnumerateFiles(hooksProject, $"{type.Name}.cs", SearchOption.AllDirectories)
      .FirstOrDefault();
  }

  /// <summary>Sobe a arvore ate os marcadores da raiz do hub (CLAUDE.md + .ai/).</summary>
  private static string RepositoryRoot()
  {
    var directory = new DirectoryInfo(
      Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)!);

    while (directory is not null)
    {
      if (File.Exists(Path.Combine(directory.FullName, "CLAUDE.md"))
        && Directory.Exists(Path.Combine(directory.FullName, ".ai")))
      {
        return directory.FullName;
      }
      directory = directory.Parent;
    }

    throw new InvalidOperationException("Raiz do repositorio nao encontrada (CLAUDE.md + .ai/).");
  }
}
