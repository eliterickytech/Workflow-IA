using System.Reflection;
using System.Text.Json.Nodes;
using PeopleBudget.Orchestrator.Hooks.Application;
using PeopleBudget.Orchestrator.Hooks.Domain;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests;

/// <summary>
/// Cruza os hooks IMPLEMENTADOS com os REGISTRADOS no harness.
///
/// <para>Motivo (RIC-257 / F6): hook novo exige duas coisas — a classe e a entrada no
/// <c>HookEventPlan</c> (era o <c>.claude/settings.json</c> ate a RIC-261). Errar a segunda
/// nao produz erro nenhum: o hook simplesmente nunca roda, e a ausencia so aparece quando
/// alguem repara que a regra nao esta sendo aplicada. Aqui a divergencia quebra o build.</para>
///
/// <para>Ha uma excecao legitima: o <c>tool_approval_gate</c> NAO entra no plano de eventos.
/// Ele e injetado por execucao pelo <c>CliApprovalLaunch</c> nos
/// settings da CLI que o orquestrador lanca (opt-in <c>Approval:InjectToolGate</c>) —
/// aprovacao de tool vale para agente autonomo, nao para a sessao interativa de quem
/// desenvolve. Wirar no repo o faria interceptar o proprio operador.</para>
/// </summary>
public class HookRegistrationCoverageTests
{
  /// <summary>Hooks que existem em codigo e, por desenho, NAO entram no settings do repo.
  /// Toda entrada aqui precisa de justificativa — a lista e a documentacao da excecao.</summary>
  private static readonly Dictionary<string, string> RuntimeInjectedHooks = new(StringComparer.Ordinal)
  {
    ["tool_approval_gate"] =
      "Injetado por execucao pelo CliApprovalLaunch nos settings da CLI lancada "
      + "(opt-in Approval:InjectToolGate). Vale para agente autonomo, nao para a sessao do operador.",
  };

  private static string RepositoryRoot()
  {
    var dir = new DirectoryInfo(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)!);
    while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "PeopleBudget.Orchestrator.sln")))
      dir = dir.Parent;

    Assert.NotNull(dir);
    return dir!.FullName;
  }

  private static IReadOnlyCollection<string> ImplementedHookNames()
  {
    var hookType = typeof(IHook);
    return [.. hookType.Assembly
      .GetTypes()
      .Where(t => hookType.IsAssignableFrom(t) && t is { IsAbstract: false, IsInterface: false })
      .Select(NameOf)
      .Where(n => n is not null)
      .Select(n => n!)];
  }

  /// <summary>O <c>Name</c> e de instancia e os hooks tem dependencias no construtor.
  /// Em vez de montar cada grafo, deriva o nome do tipo pela mesma convencao usada no
  /// composition root: <c>AsciiMarkdownGuardHook</c> -&gt; <c>ascii_markdown_guard</c>.</summary>
  private static string? NameOf(Type hookType)
  {
    var name = hookType.Name;
    if (name.EndsWith("Hook", StringComparison.Ordinal))
      name = name[..^"Hook".Length];

    if (name.Length == 0) return null;

    var snake = string.Concat(
      name.Select((c, i) => char.IsUpper(c) && i > 0 ? "_" + char.ToLowerInvariant(c) : char.ToLowerInvariant(c).ToString()));
    return snake;
  }

  /// <summary>
  /// Hooks com caminho de acionamento. Ate a RIC-261 isso era lido do
  /// <c>.claude/settings.json</c>, onde cada guard tinha a propria entrada de comando; agora
  /// os arquivos de harness citam EVENTOS, e quem sabe a lista de guards por evento e o
  /// <c>HookEventPlan</c>.
  ///
  /// <para>O teste nao perdeu forca com a troca — ganhou. A pergunta continua a mesma ("este
  /// hook chega a rodar?"), mas a resposta passa a valer para os QUATRO harnesses de uma vez,
  /// em vez de so para o Claude. Era exatamente ai que morava o desvio encontrado ao
  /// consolidar: o Gemini nao acionava o <c>file_scope_guard</c> em shell, e nenhum teste
  /// reparava porque so o settings do Claude era lido.</para>
  /// </summary>
  private static IReadOnlyCollection<string> RegisteredHookNames()
    => HookEventPlan.AllPlannedHooks();

  [Fact]
  public void Todo_hook_implementado_esta_registrado_ou_documentado_como_injetado_em_runtime()
  {
    var implemented = ImplementedHookNames();
    var registered = RegisteredHookNames();

    var missing = implemented
      .Where(h => !registered.Contains(h) && !RuntimeInjectedHooks.ContainsKey(h))
      .OrderBy(h => h, StringComparer.Ordinal)
      .ToArray();

    Assert.True(
      missing.Length == 0,
      "Hook implementado e nunca acionado: " + string.Join(", ", missing)
      + ". Coloque num evento do HookEventPlan ou, se for injetado em runtime, "
      + "documente em RuntimeInjectedHooks com a justificativa.");
  }

  [Fact]
  public void Todo_hook_registrado_tem_classe_correspondente()
  {
    var implemented = ImplementedHookNames().ToHashSet(StringComparer.Ordinal);
    var registered = RegisteredHookNames();

    var orphans = registered
      .Where(h => !implemented.Contains(h))
      .OrderBy(h => h, StringComparer.Ordinal)
      .ToArray();

    Assert.True(
      orphans.Length == 0,
      "HookEventPlan aciona subcomando sem classe: " + string.Join(", ", orphans)
      + ". O harness chamaria um hook inexistente.");
  }

  [Fact]
  public void Excecoes_de_injecao_em_runtime_existem_de_fato()
  {
    var implemented = ImplementedHookNames().ToHashSet(StringComparer.Ordinal);

    foreach (var (hook, justification) in RuntimeInjectedHooks)
    {
      Assert.True(
        implemented.Contains(hook),
        $"'{hook}' esta na lista de excecoes mas nao existe mais como classe. Remova a entrada.");
      Assert.False(
        string.IsNullOrWhiteSpace(justification),
        $"'{hook}' precisa de justificativa escrita.");
    }
  }
}
