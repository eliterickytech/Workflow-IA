using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PeopleBudget.Orchestrator.AgentFramework.Approval;
using PeopleBudget.Orchestrator.AgentFramework.Configuration;
using PeopleBudget.Orchestrator.Application.Interfaces.Approval;
using PeopleBudget.Orchestrator.Application.Models.Approval;
using PeopleBudget.Orchestrator.AgentFramework.Providers.OpenAI;
using PeopleBudget.Orchestrator.AgentFramework.Providers.OpenAI.Contracts;
using PeopleBudget.Orchestrator.AgentFramework.Providers.OpenAI.Services;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Contracts;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Factories;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Policies;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Routing;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Contracts;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Executors;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Maf;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Services;
using PeopleBudget.Orchestrator.AgentFramework.Tooling.Native.Database;
using PeopleBudget.Orchestrator.AgentFramework.Tooling.Native.Workflow;
using PeopleBudget.Orchestrator.Domain.Interfaces.Services;
using PeopleBudget.Orchestrator.AgentFramework.Configuration;

namespace PeopleBudget.Orchestrator.AgentFramework;

public static class DependencyInjection
{
  public static IServiceCollection AddAgentFramework(
    this IServiceCollection services,
    IConfiguration configuration)
  {
    services.Configure<AgentFrameworkOptions>(configuration.GetSection(AgentFrameworkOptions.SectionName));
    services.Configure<ApprovalOptions>(configuration.GetSection(ApprovalOptions.SectionName));
    services.Configure<Configuration.MafConcurrencyOptions>(
      configuration.GetSection(Configuration.MafConcurrencyOptions.SectionName));
    services.AddSingleton<Runtime.Workflow.Maf.ICliConcurrencyLimiter, Runtime.Workflow.Maf.CliConcurrencyLimiter>();
    services.AddSingleton<IApprovalWaiterRegistry, ApprovalWaiterRegistry>();
    services.AddSingleton<IApprovalPolicy, DefaultApprovalPolicy>();
    services.AddScoped<IApprovalService, ApprovalService>();
    services.AddScoped<IAgentConnectionInfoResolver, AgentConnectionInfoResolver>();
    services.AddScoped<IOpenAIChatClientFactory, OpenAIChatClientFactory>();
    services.AddScoped<IAgentExecutionBackendNameResolver, AgentExecutionBackendNameResolver>();
    services.AddScoped<IChatClientRouter, ChatClientRouter>();
    services.AddScoped<PeopleBudget.Orchestrator.Application.Interfaces.Cli.ICliToolResolver,
      PeopleBudget.Orchestrator.AgentFramework.Providers.Cli.CliToolResolver>();
    services.AddScoped<IAgentExecutionTimeoutFactory, AgentExecutionTimeoutFactory>();
    services.AddScoped<IAgentExecutionRunOptionsFactory, AgentExecutionRunOptionsFactory>();
    services.AddScoped<IAgentExecutionResultFactory, AgentExecutionResultFactory>();
    services.AddScoped<IAgentMcpToolCatalog, AgentMcpToolCatalog>();
    services.AddScoped<IAgentToolProvider, HybridAgentToolProvider>();
    services.AddScoped<WorkspaceAgentTools>();
    services.AddScoped<ISubAgentInvoker, SubAgentInvoker>();
    services.AddScoped<Application.Interfaces.MongoReview.IMongoSpecialistRunner, MongoSpecialistRunner>();
    services.AddHostedService<MongoSpecialistHostedService>();
    services.AddScoped<IWorkflowTrackingNativeToolFactory, WorkflowTrackingNativeToolFactory>();
    services.AddScoped<IOrchestratorDatabaseReadNativeToolFactory, OrchestratorDatabaseReadNativeToolFactory>();
    services.AddScoped<IWorkflowExecutionLifecycleService, WorkflowExecutionLifecycleService>();
    services.AddScoped<IWorkflowStepRuntimeService, WorkflowStepRuntimeService>();
    services.AddScoped<Runtime.Composition.IMafAgentComposer, Runtime.Composition.MafAgentComposer>();
    services.AddScoped<MicrosoftAgentFrameworkExecutionBackend>();
    services.AddScoped<IAgentExecutionBackend>(sp => sp.GetRequiredService<MicrosoftAgentFrameworkExecutionBackend>());
    services.AddScoped<IAgentExecutionBackendResolver, AgentExecutionBackendResolver>();
    services.AddScoped<IGroupChatStepExecutor, GroupChatStepExecutor>();
    services.AddScoped<IWorkflowExecutor, MafWorkflowExecutor>();

    return services;
  }
}
