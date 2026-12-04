using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Models.DbScripts;
using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.Application.Authorization;

/// <summary>
/// Quem lista, edita e executa scripts de banco: Desenvolvedor, Administrador e Administrador
/// Global. QA, Product Owner e Gestor ficam de fora.
///
/// <para>A regra e cobrada no servico, e nao so pelo menu: o gate por area da API esta desligado
/// (<c>Rbac:EnforceAreaAuthorization</c>) e a tool tambem chega pelo gateway MCP, onde nao ha
/// menu. Script que apaga dado em producao nao pode depender de tela escondida.</para>
/// </summary>
public static class DbScriptAccessPolicy
{
  public static bool Allows(ERbacProfile? profile, bool isAdmin, bool isGlobalAdmin)
    => isAdmin || isGlobalAdmin || profile is ERbacProfile.Developer or ERbacProfile.Administrator or ERbacProfile.GlobalAdministrator;

  public static DbScriptActor ActorOf(ICurrentUserService user)
    => new(user.UserId ?? Guid.Empty,
      user.IsAuthenticated && Allows(user.Profile, user.IsProjectAdmin, user.IsGlobalAdmin));
}
