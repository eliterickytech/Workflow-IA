using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.Bootstrap;

namespace PeopleBudget.Orchestrator.Infrastructure.Bootstrap;

/// <summary>
/// Re-renderiza o <c>AGENTS.md</c> de todo projeto ativo quando a API sobe.
///
/// <para>O texto renderizado por projeto e um cache do modelo compartilhado mais o catalogo. Os
/// handlers de workflow, agente e servidor MCP avisam o servico quando mudam, mas uma migration
/// que troca o modelo escreve direto no banco e ninguem avisa: ate o proximo login de alguem do
/// projeto, a Sincronizacao do Ambiente exportaria a versao antiga. O refresh e idempotente (so
/// grava e incrementa a versao quando o nucleo renderizado muda), entao rodar no boot custa uma
/// renderizacao por projeto e garante que o que o banco entrega e o que o modelo diz.</para>
///
/// <para>Nao bloqueia o boot nem derruba a API: roda em background e qualquer falha e logada.
/// Nao toca o disco de ninguem: isso continua sendo decisao da pessoa, na Sincronizacao do
/// Ambiente.</para>
/// </summary>
public sealed class BootstrapRefreshHostedService : IHostedService
{
  private readonly IServiceScopeFactory _scopes;
  private readonly ILogger<BootstrapRefreshHostedService> _logger;

  public BootstrapRefreshHostedService(IServiceScopeFactory scopes, ILogger<BootstrapRefreshHostedService> logger)
  {
    _scopes = scopes;
    _logger = logger;
  }

  public Task StartAsync(CancellationToken cancellationToken)
  {
    _ = Task.Run(RefreshAsync, CancellationToken.None);
    return Task.CompletedTask;
  }

  private async Task RefreshAsync()
  {
    try
    {
      using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(2));
      using var scope = _scopes.CreateScope();
      var bootstrap = scope.ServiceProvider.GetRequiredService<IBootstrapDocumentService>();
      await bootstrap.RefreshAffectedAsync(projectId: null, actor: Guid.Empty, cts.Token);
      _logger.LogInformation("Bootstrap: AGENTS.md dos projetos ativos conferido contra o modelo no boot.");
    }
    catch (Exception ex)
    {
      _logger.LogWarning(ex, "Bootstrap: refresh do AGENTS.md no boot falhou; o proximo login ou sincronizacao refaz.");
    }
  }

  public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
