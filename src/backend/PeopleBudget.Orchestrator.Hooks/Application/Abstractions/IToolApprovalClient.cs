namespace PeopleBudget.Orchestrator.Hooks.Application.Abstractions;

/// <summary>Consulta normalizada ao gate de approval (a partir do payload PreToolUse da CLI).</summary>
public sealed record ToolApprovalQuery(
  string? ToolName,
  string? ToolInputJson,
  string? SessionId,
  string? Cwd);

/// <summary>Veredito do gate. FAIL-CLOSED: na duvida, <see cref="Allowed"/> = false.</summary>
public sealed record ToolApprovalOutcome(bool Allowed, string? Reason);

/// <summary>
/// Ponte sincrona do hook da CLI para o servico de approval do orquestrador
/// (POST /internal/approvals/tool). Bloqueia ate a decisao humana/policy ou o deadline.
/// Contrato: NUNCA lanca; qualquer erro/timeout/rede vira Deny (fail-closed universal).
/// </summary>
public interface IToolApprovalClient
{
  ToolApprovalOutcome Decide(ToolApprovalQuery query);
}
