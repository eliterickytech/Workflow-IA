namespace PeopleBudget.Orchestrator.Hooks.Application.Abstractions;

/// <summary>
/// Projeto ativo da sessao, gravado no estado local para que TODO o resto do sistema
/// resolva os caminhos por slug.
///
/// <para>Existe porque a informacao ja era descoberta e jogada fora: o
/// <c>session_context</c> pergunta ao banco qual e o projeto ativo a cada SessionStart,
/// injeta no contexto e esquece. Quem precisa do slug depois — <c>data/{slug}/out</c>,
/// <c>data/{slug}/memory</c>, <c>.ai/{slug}</c> — caia num default COMPILADO
/// (<c>hr-peoplebudget</c>), e por isso trabalho do orquestrador nascia nas pastas do
/// produto mesmo com a sessao logada no projeto certo.</para>
///
/// <para>Gravar e barato e resolve o circulo: a sessao vive num caminho fixo e conhecido,
/// o projeto e descoberto a partir dela, e o slug fica disponivel para quem vier depois
/// sem precisar de nova chamada de API nem de variavel de ambiente definida a mao.</para>
/// </summary>
public interface IActiveProjectStore
{
  /// <summary>Grava o projeto ativo. Falha de IO e engolida: o contexto da sessao ja foi
  /// injetado, e nao gravar o ponteiro nao pode derrubar o inicio da sessao.</summary>
  /// <param name="slug">Slug do projeto ativo.</param>
  /// <param name="projectId">Id do projeto ativo.</param>
  void Save(string slug, string? projectId);

  /// <summary>Slug gravado, ou null quando nunca houve sessao com projeto resolvido.</summary>
  string? CurrentSlug { get; }
}
