using System.Text.RegularExpressions;
using PeopleBudget.Orchestrator.Hooks.Domain;
using PeopleBudget.Orchestrator.Hooks.Domain.Harness;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.Harness;

/// <summary>
/// Quais hooks rodam em cada modo. Ligado roda tudo; "Nao" e sem resposta rodam so o contexto da
/// sessao, sem API: "Nao" quer dizer usar o modelo para outra coisa, sem nada do harness. Um hook
/// novo sem lado decidido quebra o build aqui.
/// </summary>
public class HarnessHookPolicyTests
{
  [Fact]
  public void TodoHookDoDespachoEstaEmExatamenteUmaLista()
  {
    var semLado = new List<string>();
    var emMaisDeUma = new List<string>();

    foreach (var hook in DispatchedHookNames())
    {
      var listas = new[]
      {
        HarnessHookPolicy.ModeAwareHooks,
        HarnessHookPolicy.OrchestrationHooks,
        HarnessHookPolicy.ProtectionHooks,
      }.Count(list => list.Contains(hook));

      if (listas == 0) semLado.Add(hook);
      if (listas > 1) emMaisDeUma.Add(hook);
    }

    Assert.True(semLado.Count == 0,
      $"Hook sem lado no HarnessHookPolicy (modo, orquestracao ou protecao): {string.Join(", ", semLado)}");
    Assert.True(emMaisDeUma.Count == 0,
      $"Hook em mais de uma lista do HarnessHookPolicy: {string.Join(", ", emMaisDeUma)}");
  }

  [Fact]
  public void ListasNaoCitamHookInexistente()
  {
    var despachados = DispatchedHookNames();

    var fantasmas = HarnessHookPolicy.ModeAwareHooks
      .Concat(HarnessHookPolicy.OrchestrationHooks)
      .Concat(HarnessHookPolicy.ProtectionHooks)
      .Where(hook => !despachados.Contains(hook))
      .ToList();

    Assert.True(fantasmas.Count == 0,
      $"HarnessHookPolicy cita hook que o despacho nao conhece: {string.Join(", ", fantasmas)}");
  }

  [Theory]
  [InlineData(EHarnessMode.Off)]
  [InlineData(EHarnessMode.Undecided)]
  public void DesligadoOuSemResposta_NaoRodaNenhumHookDeFerramenta(EHarnessMode mode)
  {
    var planned = HookEventPlan.HooksFor("PreToolUse", "Bash");

    Assert.Empty(HarnessHookPolicy.Filter(planned, mode));
    Assert.Empty(HarnessHookPolicy.Filter(HookEventPlan.HooksFor("PostToolUse", "Write"), mode));
    Assert.Empty(HarnessHookPolicy.Filter(HookEventPlan.HooksFor("UserPromptSubmit", null), mode));
  }

  [Fact]
  public void Ligado_RodaOPlanoInteiro()
  {
    var planned = HookEventPlan.HooksFor("PreToolUse", "Bash");

    Assert.Equal(planned, HarnessHookPolicy.Filter(planned, EHarnessMode.On));
  }

  /// <summary>So o contexto da sessao fica, e e ele quem avisa que o harness esta desligado.</summary>
  [Fact]
  public void Desligado_SessionStartSoRodaOContextoDaSessao()
  {
    var filtered = HarnessHookPolicy.Filter(HookEventPlan.HooksFor("SessionStart", null), EHarnessMode.Off);

    Assert.Equal(["session_context"], filtered);
  }

  [Fact]
  public void SemResposta_SessionStartSoRodaOContextoDaSessao()
    => Assert.Equal(["session_context"], HarnessHookPolicy.Filter(HookEventPlan.HooksFor("SessionStart", null), EHarnessMode.Undecided));

  [Theory]
  [InlineData(EHarnessMode.On, true)]
  [InlineData(EHarnessMode.Undecided, false)]
  [InlineData(EHarnessMode.Off, false)]
  public void TelemetriaSoComHarness(EHarnessMode mode, bool expected)
  {
    Assert.Equal(expected, HarnessHookPolicy.SendsTelemetry(mode));
  }

  [Theory]
  [InlineData("5ca2ba4e-5b7c-4612-b885-cc5ed0a316c4", "5ca2ba4e-5b7c-4612-b885-cc5ed0a316c4")]
  [InlineData("  sessao_1  ", "sessao_1")]
  [InlineData("../../etc/passwd", "etcpasswd")]
  [InlineData("a b:c\\d", "abcd")]
  [InlineData(null, "default")]
  [InlineData("", "default")]
  [InlineData("../", "default")]
  public void ChaveDaSessao_SoCaracteresSegurosParaNomeDeArquivo(string? sessionId, string expected)
  {
    Assert.Equal(expected, HarnessSessionKey.Of(sessionId));
  }

  [Fact]
  public void ChaveDaSessao_LimitadaA100Caracteres()
  {
    Assert.Equal(100, HarnessSessionKey.Of(new string('a', 300)).Length);
  }

  /// <summary>Chaves do dicionario de despacho do Program.cs, pela mesma leitura do
  /// <see cref="HookInventoryTests"/>.</summary>
  private static HashSet<string> DispatchedHookNames()
  {
    var program = Path.Combine(
      RepositoryMessageTemplates.RepositoryRoot(), "src", "backend", "PeopleBudget.Orchestrator.Hooks", "Program.cs");

    var names = new HashSet<string>(StringComparer.Ordinal);
    foreach (Match match in Regex.Matches(
      File.ReadAllText(program), @"\[""(?<name>[a-z0-9_]+)""\]\s*=\s*\(\)\s*=>\s*new\s+\w*Hook"))
    {
      names.Add(match.Groups["name"].Value);
    }

    Assert.NotEmpty(names);
    return names;
  }
}
