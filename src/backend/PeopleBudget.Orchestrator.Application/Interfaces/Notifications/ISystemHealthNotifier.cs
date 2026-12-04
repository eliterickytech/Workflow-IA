namespace PeopleBudget.Orchestrator.Application.Interfaces.Notifications;

/// <summary>
/// Concilia notificacoes de SAUDE DO SISTEMA no sino: recomputa sinais globais
/// (drift de catalogo, saude do indice/RAG) e mantem, para cada usuario ativo, no
/// maximo UMA notificacao ativa por origem — cria quando surge o problema, atualiza
/// a contagem enquanto persiste e desativa quando e resolvido. Centraliza no sino
/// avisos que antes viviam em banners soltos.
/// </summary>
public interface ISystemHealthNotifier
{
  Task RefreshAsync(CancellationToken ct = default);
}
