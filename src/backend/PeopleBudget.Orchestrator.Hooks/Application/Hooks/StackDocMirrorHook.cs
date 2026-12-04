using System.Text.RegularExpressions;
using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Domain;

namespace PeopleBudget.Orchestrator.Hooks.Application.Hooks;

/// <summary>
/// SessionStart — acusa documento de stack que ESPELHA a estrutura do codigo (RIC-235).
///
/// <para>Documentacao que copia a arvore de assemblies apodrece sozinha, e sem aviso. O
/// subprojeto Library tinha 16 arquivos batizados com o nome de cada projeto
/// (<c>HR.PeopleBudget.Library.Domain.md</c> e afins). Quando conferimos, a solucao ja tinha 17
/// projetos e um deles nunca fora documentado; outro trazia o nome errado no plural. Nao houve
/// desleixo — e o destino de todo documento que duplica o que o compilador ja sabe.</para>
///
/// <para>O custo nao e so o desvio. Aqueles 16 arquivos somavam 51 KB com SETE linhas de conteudo
/// proprio cada; o resto era preenchimento de template. Eles disputavam com as regras de negocio
/// as poucas vagas que a busca de conhecimento injeta por prompt — ruido empurrando sinal para
/// fora.</para>
///
/// <para>O hook nao le o repositorio de destino: basta o NOME. Documento cujo titulo tem forma de
/// assembly (<c>Algo.Outra.Coisa</c>, segmentos em PascalCase) esta descrevendo estrutura, e
/// estrutura o agente le no codigo — sempre atualizada, nunca defasada.</para>
/// </summary>
public sealed partial class StackDocMirrorHook(IWorkspace workspace, IMessageTemplates templates) : IHook
{
  /// <summary>Nome de assembly: dois ou mais segmentos PascalCase separados por ponto
  /// (<c>HR.PeopleBudget.Library.Domain</c>). Exige o segundo segmento para nao acusar documento
  /// legitimo com ponto no nome (<c>worker.instructions</c> comeca minusculo e nao casa).</summary>
  [GeneratedRegex(@"^[A-Z][A-Za-z0-9]*(\.[A-Z][A-Za-z0-9]*)+$")]
  private static partial Regex AssemblyShapedName();

  /// <summary>Quantos nomes citar antes de resumir — a mensagem serve para agir, nao para
  /// despejar uma lista de trinta.</summary>
  private const int MaxListed = 6;

  public string Name => "stack_doc_mirror";

  public HookDecision Execute(HookPayload payload)
  {
    var stackRoot = Path.Combine(workspace.ProjectRoot, ".ai", workspace.Slug, "stack");

    var offenders = workspace.ListFiles(stackRoot, "*.md")
      .Select(Path.GetFileNameWithoutExtension)
      .Where(name => !string.IsNullOrEmpty(name) && AssemblyShapedName().IsMatch(name!))
      .Distinct(StringComparer.OrdinalIgnoreCase)
      .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
      .ToList();

    if (offenders.Count == 0)
      return HookDecision.Allow();

    var listed = offenders.Take(MaxListed).Select(name => $"  - {name}.md");
    var rest = offenders.Count > MaxListed
      ? $"\n  ... e mais {offenders.Count - MaxListed}."
      : string.Empty;

    return HookDecision.Context(TemplateText.Substitute(
      templates.Load(Name, "context-mirror-docs"),
      ("COUNT", offenders.Count.ToString()),
      ("FILES", string.Join("\n", listed) + rest)),
      eventName: "SessionStart");
  }
}
