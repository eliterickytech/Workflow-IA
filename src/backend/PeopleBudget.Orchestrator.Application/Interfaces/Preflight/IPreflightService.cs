using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Models.Preflight;

namespace PeopleBudget.Orchestrator.Application.Interfaces.Preflight;

/// <summary>
/// Preflight do desktop em duas fases: Fase 0 (base runtime, agnostica de usuario)
/// e Fase 1 (por-usuario, apos login). Data-driven pelo catalogo `prerequisites`.
/// </summary>
public interface IPreflightService
{
  /// <summary>Fase 0: estado da base runtime (.NET SDK, Node, WebView2).</summary>
  Task<BasePreflightDto> GetBaseStatusAsync(CancellationToken ct = default);

  /// <summary>Fase 1: prontidao dos providers do usuario logado (default +
  /// cadastrados), com veredito FUNCIONAL por status ou smoke test.</summary>
  Task<UserPreflightDto> GetUserReadinessAsync(Guid? projectId, CancellationToken ct = default);

  /// <summary>Gate consolidado de configuracao pos-login (RIC-157): se falta descoberta de
  /// caminhos (Gate 1) e se o usuario deve ser travado por nao ter LLM funcional (Gate 2,
  /// isento para admin/global-admin).</summary>
  Task<PreflightGateDto> GetGateAsync(Guid? projectId, CancellationToken ct = default);
}
