using PeopleBudget.Orchestrator.Shared.Auth;
using PeopleBudget.Orchestrator.Hooks.Application.Tools.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Domain.Tools;

namespace PeopleBudget.Orchestrator.Hooks.Application.Tools;

/// <summary>
/// Diagnostico da sessao do usuario (RIC-136). Substitui o antigo <c>auth_login</c>, que
/// autenticava com usuario e senha de variavel de ambiente e caia num admin padrao.
///
/// Hoje quem autentica e o Portal; esta tool so RESPONDE "quem sou eu, de onde veio essa
/// resposta e ate quando vale" — as tres perguntas que se faz quando o tracking falha.
/// O nome <c>auth_login</c> continua registrado como alias porque skills e guias antigos
/// o invocam; a saida explica que o login mudou de lugar.
///
/// Exit: 0 ha sessao valida, 1 nao ha.
/// </summary>
public sealed class AuthStatusTool(TrackingConfig config, IUserSessionReader sessions) : ITool
{
  public string Name => "auth_status";

  public int Run(IReadOnlyList<string> argv)
  {
    var bar = new string('=', 70);
    Console.WriteLine(bar);
    Console.WriteLine($"  Sessao do usuario - environment={config.Environment}");
    Console.WriteLine($"  Base URL:   {config.BaseUrl}");
    Console.WriteLine($"  Sessoes em: {UserSessionFile.SessionsDirectory(UserSessionFile.DefaultHome())}");
    Console.WriteLine(bar);
    Console.WriteLine();

    var resolution = sessions.Resolve();
    if (resolution.Session is not { } session)
    {
      Console.WriteLine($"  [SEM SESSAO] {resolution.Diagnostic}");
      Console.WriteLine();
      Console.WriteLine("  O login deixou de acontecer aqui: quem autentica e o Portal, que grava");
      Console.WriteLine("  a sessao em disco. Worker e hooks apenas leem a sessao do usuario logado.");
      return ToolExit.Fail;
    }

    Console.WriteLine($"  [OK] {resolution.Diagnostic}");
    Console.WriteLine($"       usuario: {session.Email ?? "?"} ({session.UserId})");
    Console.WriteLine($"       validade: {session.ExpiresAt:o}");
    Console.WriteLine($"       arquivo: {session.Path}");
    return ToolExit.Ok;
  }
}
