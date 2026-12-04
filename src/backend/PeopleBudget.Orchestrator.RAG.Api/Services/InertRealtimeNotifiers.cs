using PeopleBudget.Orchestrator.Application.Interfaces.Realtime;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.RAG.Api.Services;

/// <summary>
/// Notificadores inertes para os handlers que este host carrega mas nao serve.
///
/// <para>A Application registra handlers por varredura de assembly, entao a API do RAG herda
/// os de workflow e gate — que pedem notificacao em tempo real. Quem tem os hubs SignalR e a
/// API do orquestrador; esta so expoe conhecimento, e as rotas de gate nem estao mapeadas
/// aqui.</para>
///
/// <para>Inerte e nao "lanca excecao" de proposito: a validacao do container acontece na
/// subida e reprovaria uma porta ausente, derrubando o host inteiro por causa de um handler
/// que ninguem chama. Se algum dia uma rota de gate for exposta aqui, o silencio vira defeito
/// — e por isso a substituicao deve vir junto com a rota, nao depois.</para>
/// </summary>
public sealed class InertGateNotifier : IGateNotifier
{
  public Task GatePendingAsync(ExecutionGateDto gate, CancellationToken ct = default)
    => Task.CompletedTask;

  public Task GateDecidedAsync(ExecutionGateDto gate, CancellationToken ct = default)
    => Task.CompletedTask;
}

/// <summary>
/// Emissor de token inerte: esta API VALIDA o token do Portal, nunca emite.
///
/// <para>Existe porque os handlers de login vem junto na varredura de assembly da Application.
/// Lanca em vez de devolver string vazia — um token falso circulando seria pior que a falha,
/// e nenhuma rota daqui deveria chegar neste caminho.</para>
/// </summary>
public sealed class InertJwtTokenService : PeopleBudget.Orchestrator.Application.Interfaces.Auth.IJwtTokenService
{
  public string GenerateToken(
    string userId,
    string email,
    string displayName,
    string role,
    string? projectId = null,
    bool isGlobalAdmin = false,
    string? profile = null,
    bool neverExpires = false)
    => throw new NotSupportedException(
      "A API do RAG valida token do Portal, nao emite. Autenticacao e responsabilidade da API do orquestrador.");

  public int ExpiresInSeconds => 0;
}
