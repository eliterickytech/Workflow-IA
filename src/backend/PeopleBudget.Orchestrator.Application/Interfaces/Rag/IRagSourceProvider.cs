using PeopleBudget.Orchestrator.Application.Models.Rag;
namespace PeopleBudget.Orchestrator.Application.Interfaces.Rag;

/// <summary>
/// Fornece as PASTAS DE CONHECIMENTO (relativas a raiz do repo) que o modo agentico do
/// "Pergunte para a IA" deve ler no disco quando o contexto recuperado nao basta. A lista
/// vem da registry unica (<c>rag_folder_sources</c> no Mongo), filtrada pelo slug do projeto
/// ATIVO do usuario — assim incluir/excluir pasta continua sendo feito em um so lugar (o banco).
/// </summary>
public interface IRagSourceProvider
{
  /// <summary>Pastas de conhecimento registradas para o projeto ativo, ou vazio quando nao
  /// ha projeto ativo/slug resolvivel.</summary>
  Task<IReadOnlyList<string>> GetActiveProjectFoldersAsync(CancellationToken ct = default);
}
