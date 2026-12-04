namespace PeopleBudget.Orchestrator.Application.DTOs;

/// <summary>Config leve do app para o cabecalho (RIC-93): ambiente atual do backend
/// (ASPNETCORE_ENVIRONMENT / qual appsettings) + nome do projeto ativo do usuario.</summary>
public record AppConfigDto(string Environment, string? ProjectName);
