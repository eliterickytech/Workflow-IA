using MediatR;

namespace PeopleBudget.Orchestrator.Application.Commands.Rag;

/// <summary>
/// Indexa um CAMINHO — arquivo ou pasta — em nome de um projeto.
///
/// <para>Substitui o contrato anterior, em que quem chamava tinha de ler o arquivo e enviar o
/// conteudo no corpo. Isso empurrava para fora do RAG decisoes que sao dele: quais extensoes
/// valem, se desce em subpastas, como fatiar, o que virar metadado. O resultado eram
/// chamadores reimplementando leitura de disco cada um a seu modo.</para>
///
/// <para>Agora o RAG recebe o endereco e o dono, e resolve sozinho. E o que permite trocar o
/// motor por tras — Mongo, pgvector, indice local — sem que nada disso vaze para quem indexa.</para>
/// </summary>
/// <param name="Path">Arquivo ou pasta. Relativo a raiz do repositorio ou absoluto.</param>
/// <param name="ProjectId">Projeto dono do conteudo; isola a busca (RIC-95).</param>
/// <param name="Category">Categoria do acervo; usada nos boosts de ranking.</param>
/// <param name="Recursive">Descer em subpastas quando o caminho for pasta.</param>
/// <param name="Extensions">Extensoes aceitas; vazio usa o padrao de documentacao.</param>
public record IndexPathCommand(
  string Path,
  Guid ProjectId,
  string Category = "general_docs",
  bool Recursive = true,
  IReadOnlyCollection<string>? Extensions = null)
  : IRequest<IndexPathResult>;

/// <summary>O que foi indexado, para o chamador saber se o caminho rendeu algo.</summary>
/// <param name="FilesIndexed">Arquivos efetivamente lidos e indexados.</param>
/// <param name="FilesSkipped">Arquivos ignorados por extensao ou leitura falha.</param>
/// <param name="DocumentIds">Ids gerados, na ordem de indexacao.</param>
public record IndexPathResult(
  int FilesIndexed,
  int FilesSkipped,
  IReadOnlyList<string> DocumentIds);
