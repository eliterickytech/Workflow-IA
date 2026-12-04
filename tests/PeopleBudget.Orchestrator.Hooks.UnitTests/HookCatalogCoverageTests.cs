using System.Text.RegularExpressions;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests;

/// <summary>
/// A tela de efetividade dos hooks explica cada hook pelo catalogo do Portal
/// (<c>src/frontend/src/pages/Settings/hookCatalog.ts</c>): o que faz, quando roda e um exemplo.
/// Hook novo no despacho sem entrada ali aparece na tela so com o nome, que nao diz nada a quem
/// le; hook removido do despacho precisa ficar marcado como removido, porque segue no historico.
/// </summary>
public class HookCatalogCoverageTests
{
  [Fact]
  public void TodoHookDoDespachoTemDescricaoNoCatalogoDoPortal()
  {
    var catalog = CatalogEntries();

    var semDescricao = DispatchedHookNames().Where(hook => !catalog.ContainsKey(hook)).ToList();

    Assert.True(semDescricao.Count == 0,
      $"Hook despachado sem descricao em hookCatalog.ts: {string.Join(", ", semDescricao)}");
  }

  [Fact]
  public void HookDoCatalogoForaDoDespachoEstaMarcadoComoRemovido()
  {
    var despachados = DispatchedHookNames();

    var fantasmas = CatalogEntries()
      .Where(entry => !despachados.Contains(entry.Key) && !entry.Value)
      .Select(entry => entry.Key)
      .ToList();

    Assert.True(fantasmas.Count == 0,
      $"hookCatalog.ts descreve hook que o ma-hooks nao despacha e nao o marca como removido: {string.Join(", ", fantasmas)}");
  }

  /// <summary>Entradas do catalogo: nome do hook e se esta marcado como removido.</summary>
  private static Dictionary<string, bool> CatalogEntries()
  {
    var path = Path.Combine(RepositoryMessageTemplates.RepositoryRoot(),
      "src", "frontend", "src", "pages", "Settings", "hookCatalog.ts");
    var text = File.ReadAllText(path);

    var starts = Regex.Matches(text, @"^  (?<name>[a-z0-9_]+): \{", RegexOptions.Multiline).ToList();
    var entries = new Dictionary<string, bool>(StringComparer.Ordinal);
    for (var i = 0; i < starts.Count; i++)
    {
      var end = i + 1 < starts.Count ? starts[i + 1].Index : text.Length;
      var body = text[starts[i].Index..end];
      entries[starts[i].Groups["name"].Value] = body.Contains("removed:", StringComparison.Ordinal);
    }

    Assert.NotEmpty(entries);
    return entries;
  }

  private static HashSet<string> DispatchedHookNames()
  {
    var program = Path.Combine(RepositoryMessageTemplates.RepositoryRoot(),
      "src", "backend", "PeopleBudget.Orchestrator.Hooks", "Program.cs");

    return Regex.Matches(File.ReadAllText(program), @"\[""(?<name>[a-z0-9_]+)""\]\s*=\s*\(\)\s*=>\s*new\s+\w*Hook")
      .Select(match => match.Groups["name"].Value)
      .ToHashSet(StringComparer.Ordinal);
  }
}
