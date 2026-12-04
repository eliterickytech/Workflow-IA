using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using PeopleBudget.Orchestrator.AgentFramework;
using PeopleBudget.Orchestrator.Application;
using PeopleBudget.Orchestrator.Application.Configuration;
using PeopleBudget.Orchestrator.Infrastructure;
using PeopleBudget.Orchestrator.Worker;
using Serilog;
using PeopleBudget.Orchestrator.Worker.Configuration;

var builder = Host.CreateApplicationBuilder(args);

builder.Configuration
  .AddJsonFile("appsettings.json", optional: true, reloadOnChange: true)
  .AddJsonFile($"appsettings.{builder.Environment.EnvironmentName}.json", optional: true, reloadOnChange: true)
  .AddUserSecrets<ExecutionWorker>(optional: true)
  .AddEnvironmentVariables();

builder.Services.AddSerilog((_, config) => config.ReadFrom.Configuration(builder.Configuration));

builder.Services.AddDistributedMemoryCache();

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddAgentFramework(builder.Configuration);

var dataProtectionKeysPath = builder.Configuration["DataProtection:KeysPath"]
  ?? Path.Combine(
       Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
       "PeopleBudget", "Orchestrator", "dataprotection-keys");
Directory.CreateDirectory(dataProtectionKeysPath);
builder.Services.AddDataProtection()
  .SetApplicationName("PeopleBudget.Orchestrator")
  .PersistKeysToFileSystem(new DirectoryInfo(dataProtectionKeysPath));

builder.Services.AddScoped<PeopleBudget.Orchestrator.Application.Interfaces.ICurrentUserService, SystemCurrentUserService>();
builder.Services.AddScoped<PeopleBudget.Orchestrator.Application.Interfaces.Realtime.IGateNotifier, LoggingGateNotifier>();
builder.Services.Configure<PeopleBudget.Orchestrator.Web.Configuration.JwtSettings>(
  builder.Configuration.GetSection(PeopleBudget.Orchestrator.Web.Configuration.JwtSettings.SectionName));
builder.Services.AddScoped<PeopleBudget.Orchestrator.Application.Interfaces.Auth.IJwtTokenService,
  PeopleBudget.Orchestrator.Web.Authentication.JwtTokenService>();

builder.Services.Configure<CliLauncherOptions>(
  builder.Configuration.GetSection(CliLauncherOptions.SectionName));
builder.Services.Configure<CliSessionLogOptions>(
  builder.Configuration.GetSection(CliSessionLogOptions.SectionName));
builder.Services.Configure<RoiOptions>(
  builder.Configuration.GetSection(RoiOptions.SectionName));

builder.Services.Configure<ExecutionWorkerOptions>(
  builder.Configuration.GetSection(ExecutionWorkerOptions.SectionName));

builder.Services.AddHostedService<PeopleBudget.Orchestrator.Infrastructure.Cli.CliSessionLogRecorder>();

builder.Services.AddHostedService<ExecutionWorker>();

var host = builder.Build();
var probeIndex = Array.IndexOf(args, "--probe-product-dev");
if (probeIndex >= 0)
{
  if (probeIndex + 1 >= args.Length) throw new ArgumentException("Informe o slug do projeto apos --probe-product-dev.");
  using var probeScope = host.Services.CreateScope();
  using var probeTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(45));
  var projects = probeScope.ServiceProvider.GetRequiredService<PeopleBudget.Orchestrator.Domain.Interfaces.Repositories.IProjectRepository>();
  var project = await projects.GetBySlugAsync(args[probeIndex + 1], probeTimeout.Token)
    ?? throw new InvalidOperationException("Projeto nao encontrado.");
  var databases = probeScope.ServiceProvider.GetRequiredService<PeopleBudget.Orchestrator.Application.Interfaces.Data.IProductDatabaseEnvironments>();
  var result = await databases.TestAsync(project.Id.Value, "dev", probeTimeout.Token);
  if (!result.Ok)
  {
    Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(new { environment = "dev", result.Ok, result.Message }));
    Environment.ExitCode = 1;
  }
  else
  {
    var session = await databases.OpenAsync(project.Id.Value, "dev", probeTimeout.Token);
    var collections = await session.Reader.ListCollectionsAsync(session.ControlDatabase, probeTimeout.Token);
    var settings = await probeScope.ServiceProvider.GetRequiredService<PeopleBudget.Orchestrator.Domain.Interfaces.Repositories.IProjectSettingsRepository>()
      .GetByProjectAsync(project.Id.Value, probeTimeout.Token);
    var reviewTenant = settings?.ProductDatabases.FirstOrDefault(e => e.Environment == "dev")?.ReviewTenant;
    string? reviewDatabase = null;
    int? reviewCollectionCount = null;
    if (!string.IsNullOrWhiteSpace(reviewTenant))
    {
      reviewDatabase = session.IsControlDatabase(reviewTenant) ? session.ControlDatabase : session.ResolveTenant(reviewTenant).Database;
      reviewCollectionCount = (await session.Reader.ListCollectionsAsync(reviewDatabase, probeTimeout.Token)).Collections.Count;
    }
    Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(new { environment = "dev", database = session.ControlDatabase,
      result.Ok, result.TenantCount, collectionCount = collections.Collections.Count, operation = "read-only-probe",
      reviewTenant, reviewDatabase, reviewCollectionCount }));
  }
  host.Dispose();
  return;
}
var planIndex = Array.IndexOf(args, "--sync-checklist-plan");
if (planIndex >= 0)
{
  if (planIndex + 1 >= args.Length || !Guid.TryParse(args[planIndex + 1], out var executionId))
    throw new ArgumentException("Informe o ExecutionId apos --sync-checklist-plan.");
  using var scope = host.Services.CreateScope();
  using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(45));
  var execution = await scope.ServiceProvider.GetRequiredService<PeopleBudget.Orchestrator.Domain.Interfaces.Repositories.IWorkflowExecutionRepository>()
    .GetByIdAsync(executionId, timeout.Token) ?? throw new InvalidOperationException("Execucao nao encontrada.");
  var identity = $"{Environment.UserDomainName}\\{Environment.UserName}";
  if (!string.IsNullOrWhiteSpace(execution.TargetMachineName) && !execution.TargetMachineName.Equals(Environment.MachineName, StringComparison.OrdinalIgnoreCase)
    || !string.IsNullOrWhiteSpace(execution.TargetProcessUser) && !execution.TargetProcessUser.Equals(identity, StringComparison.OrdinalIgnoreCase))
    throw new InvalidOperationException("A sincronizacao do plano deve ocorrer no host e conta locais da execucao.");
  var directory = execution.Workspace?.DeliverablesPath;
  if (string.IsNullOrWhiteSpace(directory)) throw new InvalidOperationException("Execucao sem diretorio de entregas configurado.");
  var planPath = Path.Combine(directory, "plan.md");
  var existed = File.Exists(planPath);
  await scope.ServiceProvider.GetRequiredService<PeopleBudget.Orchestrator.Application.Interfaces.Execution.IExecutionChecklistService>()
    .SynchronizePlanAsync(executionId, timeout.Token);
  Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(new { executionId, status = execution.Status.ToString(),
    planPath, existed, exists = File.Exists(planPath), operation = "sync-checklist-plan-without-agents" }));
  host.Dispose();
  return;
}
await host.RunAsync();
