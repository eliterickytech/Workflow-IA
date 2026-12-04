using FluentValidation;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using PeopleBudget.Orchestrator.Application.Behaviors;
using PeopleBudget.Orchestrator.Application.Services;

namespace PeopleBudget.Orchestrator.Application;

public static class DependencyInjection
{
  public static IServiceCollection AddApplication(this IServiceCollection services)
  {
    var assembly = typeof(DependencyInjection).Assembly;

    services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(assembly));
    services.AddValidatorsFromAssembly(assembly);
    services.AddTransient(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));
    services.AddScoped<Commands.Auth.HarnessTokenIssuer>();
    services.AddScoped<Commands.Auth.HarnessTokenValidation>();
    services.AddScoped<Interfaces.Mcp.IMcpContextCollector, Services.Mcp.McpContextCollector>();
    services.AddScoped<Interfaces.Cli.ILlmProviderReadinessService,
      Services.LlmProviderReadinessService>();
    services.AddScoped<Interfaces.Cli.ILlmProviderCliStatusService,
      Services.LlmProviderCliStatusService>();
    services.AddSingleton<Interfaces.Cli.ICliModelValidationCache,
      Services.CliModelValidationCache>();
    services.AddScoped<Interfaces.Cli.ICliModelCatalogWarmUp,
      Services.CliModelCatalogWarmUp>();
    services.AddScoped<Interfaces.Activities.IActivityExecutionSync,
      Services.ActivityExecutionSync>();
    services.AddScoped<Interfaces.Integrations.IDeliveryTrackerPublisher,
      Services.DeliveryTrackerPublisher>();
    services.AddScoped<Interfaces.Execution.IExecutionChecklistService,
      Services.ExecutionChecklistService>();
    services.AddScoped<Interfaces.Activities.IActivityImpactSync,
      Services.ActivityImpactSync>();
    services.AddScoped<Interfaces.Preflight.IPreflightService,
      Services.PreflightService>();

    return services;
  }
}
