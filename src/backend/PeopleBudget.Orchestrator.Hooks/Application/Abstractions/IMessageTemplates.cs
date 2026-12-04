namespace PeopleBudget.Orchestrator.Hooks.Application.Abstractions;

/// <summary>
/// Porta dos templates de mensagem dos hooks. Fonte UNICA =
/// <c>.ai/_shared/templates/hooks/{hook}/{key}.md</c>, editavel sem republicar o exe.
///
/// <para>Nao ha fallback embutido de proposito. Texto duplicado entre o .md e uma constante
/// no C# diverge — foi o que aconteceu: os templates ja apontavam para <c>ma-hooks</c> enquanto
/// as constantes ainda mandavam executar um script Python de <c>.ai/_shared/tools/</c>, apagado
/// na RIC-76. Duas fontes para a mesma frase e uma delas mentindo.</para>
///
/// <para>Template ausente devolve um aviso curto que aponta o arquivo faltando: o guardrail
/// nunca fica mudo, mas tambem nao inventa instrucao. O teste
/// <c>MessageTemplateInventoryTests</c> garante que todo <c>Load</c> tem .md correspondente,
/// entao a ausencia quebra o build antes de chegar na tela.</para>
/// </summary>
public interface IMessageTemplates
{
  /// <summary>Texto do template, sem os comentarios HTML de cabecalho.</summary>
  /// <param name="hook">Nome do hook (diretorio do template).</param>
  /// <param name="key">Chave da mensagem (arquivo .md, sem extensao).</param>
  string Load(string hook, string key);
}
