using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Domain.Exceptions;

namespace PeopleBudget.Orchestrator.Application.Services;

/// <summary>
/// Politica de escrita dos blocos de agente no modelo overlay (RIC-97).
/// Blocos com ProjectId == null pertencem ao template COMPARTILHADO e sao
/// read-only para todos exceto o Administrador Global; blocos com ProjectId
/// pertencem ao overlay daquele projeto e so o admin do projeto (ou o
/// Administrador Global) os altera. Gate aplicado no handler porque a decisao
/// depende do ProjectId do bloco alvo, disponivel apenas apos carregar o
/// aggregate.
/// </summary>
public static class AgentBlockPolicy
{
  /// <summary>Resolve o ProjectId a carimbar num bloco NOVO. Administrador
  /// Global escolhe (null = bloco do template compartilhado); admin de projeto
  /// tem o pedido ignorado e recebe sempre o projeto ativo da sessao.</summary>
  public static Guid? ResolveTargetProjectId(ICurrentUserService user, Guid? requestedProjectId)
  {
    if (user.IsGlobalAdmin)
      return requestedProjectId;

    if (!user.IsProjectAdmin)
      throw new SharedCatalogForbiddenException(
        "Apenas administradores podem alterar a composicao de agentes.");

    return user.ActiveProjectId
      ?? throw new SharedCatalogForbiddenException(
        "Sessao sem projeto ativo: selecione um projeto (ou refaca o login) para adicionar blocos ao agente.");
  }

  /// <summary>Autoriza remocao/edicao de um bloco EXISTENTE conforme o dono.</summary>
  public static void EnsureCanMutate(ICurrentUserService user, Guid? blockProjectId)
  {
    if (user.IsGlobalAdmin)
      return;

    if (blockProjectId is null)
      throw new SharedCatalogForbiddenException(
        "Bloco do template compartilhado e read-only: apenas o Administrador Global pode altera-lo.");

    if (!user.IsProjectAdmin || user.ActiveProjectId != blockProjectId)
      throw new SharedCatalogForbiddenException(
        "Bloco pertence a outro projeto: apenas o admin daquele projeto (ou o Administrador Global) pode altera-lo.");
  }

  /// <summary>Gate para mutacoes agent-level (Update/Deactivate/Outputs/
  /// KnowledgeScopes): num agente COMPARTILHADO (ProjectId == null) esses campos
  /// nao tem overlay — alterar muda o template para todos os projetos, entao
  /// exige Administrador Global. Agente exclusivo de projeto segue a regra de
  /// bloco.</summary>
  public static void EnsureCanMutateAgent(ICurrentUserService user, Guid? agentProjectId)
    => EnsureCanMutate(user, agentProjectId);
}
