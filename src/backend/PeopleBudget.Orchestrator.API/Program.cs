using System.Text;
using AspNetCoreRateLimit;
using Microsoft.AspNetCore.Authentication;
using PeopleBudget.Orchestrator.Web.Authorization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using PeopleBudget.Orchestrator.AgentFramework;
using PeopleBudget.Orchestrator.API.Authentication;
using PeopleBudget.Orchestrator.Web.Authentication;
using PeopleBudget.Orchestrator.API.Controllers.Access;
using PeopleBudget.Orchestrator.API.McpGateway;
using PeopleBudget.Orchestrator.Web.Configuration;
using PeopleBudget.Orchestrator.API.Middleware;
using PeopleBudget.Orchestrator.API.Realtime;
using PeopleBudget.Orchestrator.Application;
using PeopleBudget.Orchestrator.Application.Interfaces.Auth;
using PeopleBudget.Orchestrator.Application.Models.Auth;
using PeopleBudget.Orchestrator.Application.Interfaces.Realtime;
using PeopleBudget.Orchestrator.Infrastructure;
using Serilog;
using PeopleBudget.Orchestrator.RAG.Embeddings;
using PeopleBudget.Orchestrator.Application.Configuration;
using PeopleBudget.Orchestrator.Web.Configuration;

Log.Logger = new LoggerConfiguration()
  .WriteTo.Console()
  .WriteTo.File("logs/startup-.log", rollingInterval: RollingInterval.Day, retainedFileCountLimit: 7, shared: true)
  .CreateBootstrapLogger();

try
{
  var builder = WebApplication.CreateBuilder(args);

  const string frontendCorsPolicy = "Frontend";

  builder.Host.UseSerilog((context, logConfig) =>
    logConfig.ReadFrom.Configuration(context.Configuration));

  var jwtSection = builder.Configuration.GetSection(JwtSettings.SectionName);
  builder.Services.Configure<JwtSettings>(jwtSection);
  var jwtSettings = jwtSection.Get<JwtSettings>() ?? new JwtSettings();

  var devAuthSection = builder.Configuration.GetSection(
    DevAuthOptions.SectionName);
  builder.Services.Configure<DevAuthOptions>(devAuthSection);
  var devAuth = devAuthSection.Get<DevAuthOptions>()
    ?? new DevAuthOptions();

  if (devAuth.Enabled && !builder.Environment.IsDevelopment())
  {
    throw new InvalidOperationException(
      "DevAuth:Enabled=true fora de Development. O bypass de autenticacao serve para trabalhar "
      + "localmente enquanto o fluxo de Bearer e retrabalhado; publicado, deixaria a API aberta. "
      + "Desligue a chave ou rode com ASPNETCORE_ENVIRONMENT=Development.");
  }

  var authScheme = devAuth.Enabled
    ? DevAuthSchemeSelector.SchemeName
    : JwtBearerDefaults.AuthenticationScheme;

  builder.Services.AddAuthentication(options =>
    {
      options.DefaultAuthenticateScheme = authScheme;
      options.DefaultChallengeScheme = authScheme;
    })
    .AddScheme<AuthenticationSchemeOptions, DevBypassAuthenticationHandler>(
      DevBypassAuthenticationHandler.SchemeName, _ => { })
    .AddPolicyScheme(DevAuthSchemeSelector.SchemeName, "Bypass de desenvolvimento ou Bearer", options =>
      options.ForwardDefaultSelector = context =>
        DevAuthSchemeSelector.Select(context, JwtBearerDefaults.AuthenticationScheme))
    .AddJwtBearer(options =>
    {
      options.TokenValidationParameters = new TokenValidationParameters
      {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        RequireExpirationTime = false,
        ValidateIssuerSigningKey = !string.IsNullOrWhiteSpace(jwtSettings.Secret),
        ValidIssuer = jwtSettings.Issuer,
        ValidAudience = jwtSettings.Audience,
        IssuerSigningKey = string.IsNullOrWhiteSpace(jwtSettings.Secret)
          ? null
          : new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings.Secret))
      };

      options.Events = new JwtBearerEvents
      {
        OnMessageReceived = context =>
        {
          var accessToken = context.Request.Query["access_token"];
          var path = context.HttpContext.Request.Path;
          if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments("/hubs"))
            context.Token = accessToken;
          return Task.CompletedTask;
        },
        OnTokenValidated = HarnessTokenRevocation.CheckAsync
      };
    });

  builder.Services.AddAuthorization(McpGatewayAuthorization.AddPolicy);

  var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
    ?? ["http://localhost:5173"];

  builder.Services.AddCors(options =>
  {
    options.AddPolicy(frontendCorsPolicy, policy =>
    {
      policy
        .WithOrigins(allowedOrigins)
        .AllowAnyHeader()
        .AllowAnyMethod()
        .AllowCredentials();
    });
  });

  builder.Services.AddControllers(options =>
      options.Filters.Add<PeopleBudget.Orchestrator.Web.Authorization.RbacAreaAuthorizationFilter>())
    .AddApplicationPart(typeof(AuthController).Assembly);
  builder.Services.AddSignalR();
  builder.Services.AddSingleton<PeopleBudget.Orchestrator.API.Realtime.CliLoginAuthMonitor>();
  builder.Services.AddHostedService(provider =>
    provider.GetRequiredService<PeopleBudget.Orchestrator.API.Realtime.CliLoginAuthMonitor>());
  builder.Services.AddHostedService<PeopleBudget.Orchestrator.API.Realtime.CliHubBridge>();
  builder.Services.AddHostedService<PeopleBudget.Orchestrator.API.Realtime.ExecutionChangeStreamNotifier>();
  builder.Services.AddHostedService<PeopleBudget.Orchestrator.Infrastructure.Cli.CliSessionLogRecorder>();
  builder.Services.AddHostedService<PeopleBudget.Orchestrator.Infrastructure.Bootstrap.BootstrapRefreshHostedService>();
  builder.Services.AddHostedService<PeopleBudget.Orchestrator.Infrastructure.Mcp.McpTokenExpiryNotifierHostedService>();
  builder.Services.AddScoped<
    PeopleBudget.Orchestrator.Application.Interfaces.Realtime.IGateNotifier,
    PeopleBudget.Orchestrator.API.Realtime.SignalRGateNotifier>();
  builder.Services.AddEndpointsApiExplorer();
  builder.Services.AddSwaggerGen(options =>
  {
    options.SwaggerDoc("v1", new OpenApiInfo
    {
      Title = "PeopleBudget Orchestrator API",
      Version = "v1",
      Description =
        "API do orquestrador multiagentes do PeopleBudget: atividades, agentes, " +
        "conhecimento (RAG), refinamento de ISSUEs (Spec Assistant) e administracao. " +
        "Autenticacao via Bearer JWT (POST /api/auth/login). " +
        "Documentacao navegavel tambem em /docs (ReDoc).",
    });

    var xmlFile = $"{System.Reflection.Assembly.GetExecutingAssembly().GetName().Name}.xml";
    var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFile);
    if (File.Exists(xmlPath))
      options.IncludeXmlComments(xmlPath, includeControllerXmlComments: true);

    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
      Name = "Authorization",
      Type = SecuritySchemeType.Http,
      Scheme = "bearer",
      BearerFormat = "JWT",
      In = ParameterLocation.Header
    });

    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
      {
        new OpenApiSecurityScheme
        {
          Reference = new OpenApiReference
          {
            Type = ReferenceType.SecurityScheme,
            Id = "Bearer"
          }
        },
        Array.Empty<string>()
      }
    });
  });

  builder.Services.AddHealthChecks()
    .AddCheck<PeopleBudget.Orchestrator.API.Health.CatalogSyncHealthCheck>("catalog-sync");
  builder.Services.AddHttpContextAccessor();

  builder.Services.AddMcpGateway();

  builder.Services.AddOptions();
  builder.Services.AddMemoryCache();
  builder.Services.Configure<PeopleBudget.Orchestrator.Application.Configuration.RoiOptions>(
    builder.Configuration.GetSection(PeopleBudget.Orchestrator.Application.Configuration.RoiOptions.SectionName));
  builder.Services.Configure<PeopleBudget.Orchestrator.Application.Configuration.CliLauncherOptions>(
    builder.Configuration.GetSection(PeopleBudget.Orchestrator.Application.Configuration.CliLauncherOptions.SectionName));

  builder.Services.AddHttpClient(
    PeopleBudget.Orchestrator.API.Middleware.RagForwardingMiddleware.HttpClientName,
    client =>
    {
      var baseUrl = builder.Configuration["Rag:BaseUrl"];
      client.BaseAddress = new Uri(
        string.IsNullOrWhiteSpace(baseUrl) ? "http://localhost:6679" : baseUrl);
      client.Timeout = TimeSpan.FromMinutes(5);
    });
  builder.Services.Configure<PeopleBudget.Orchestrator.Application.Configuration.CliSessionLogOptions>(
    builder.Configuration.GetSection(PeopleBudget.Orchestrator.Application.Configuration.CliSessionLogOptions.SectionName));
  builder.Services.Configure<IpRateLimitOptions>(builder.Configuration.GetSection("IpRateLimiting"));
  builder.Services.Configure<IpRateLimitPolicies>(builder.Configuration.GetSection("IpRateLimitPolicies"));
  builder.Services.AddInMemoryRateLimiting();
  builder.Services.AddSingleton<IRateLimitConfiguration, RateLimitConfiguration>();

  builder.Services.AddApplication();
  builder.Services.AddDistributedMemoryCache();
  builder.Services.AddInfrastructure(builder.Configuration);
  builder.Services.AddScoped<IRealtimeNotifier, SignalRRealtimeNotifier>();
  builder.Services.AddScoped<
    PeopleBudget.Orchestrator.Application.Interfaces.DbScripts.IDbScriptRunNotifier,
    PeopleBudget.Orchestrator.API.Realtime.SignalRDbScriptRunNotifier>();
  builder.Services.AddScoped<
    PeopleBudget.Orchestrator.Application.Interfaces.Realtime.INotificationNotifier,
    PeopleBudget.Orchestrator.API.Realtime.SignalRNotificationNotifier>();
  builder.Services.AddScoped<IJwtTokenService, JwtTokenService>();
  builder.Services.AddScoped<PeopleBudget.Orchestrator.Application.Interfaces.ICurrentUserService, PeopleBudget.Orchestrator.Web.Services.CurrentUserService>();

  var dataProtectionKeysPath = builder.Configuration["DataProtection:KeysPath"]
    ?? Path.Combine(
         Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
         "PeopleBudget", "Orchestrator", "dataprotection-keys");
  Directory.CreateDirectory(dataProtectionKeysPath);
  builder.Services.AddDataProtection()
    .SetApplicationName("PeopleBudget.Orchestrator")
    .PersistKeysToFileSystem(new DirectoryInfo(dataProtectionKeysPath));

  builder.Services.AddAgentFramework(builder.Configuration);
  var app = builder.Build();

  if (devAuth.Enabled)
  {
    app.Logger.LogWarning(
      "AUTENTICACAO DESLIGADA (DevAuth, RIC-266). Toda requisicao entra como {Email} "
      + "(userId={UserId}, projeto={ProjectId}, administrador global={GlobalAdmin}). "
      + "Nao ha token, assinatura nem expiracao: qualquer um que alcance a porta desta API "
      + "tem esse acesso. Provisorio, enquanto o fluxo de Bearer e retrabalhado.",
      devAuth.Email,
      string.IsNullOrWhiteSpace(devAuth.UserId) ? "(vazio)" : devAuth.UserId,
      string.IsNullOrWhiteSpace(devAuth.ProjectId) ? "(nenhum)" : devAuth.ProjectId,
      devAuth.GlobalAdmin);
  }

  app.UseSerilogRequestLogging();
  app.UseMiddleware<GlobalExceptionHandler>();
  app.UseIpRateLimiting();

  if (app.Environment.IsDevelopment())
  {
    app.UseSwagger();
    app.UseSwaggerUI();
    app.UseReDoc(options =>
    {
      options.RoutePrefix = "docs";
      options.DocumentTitle = "PeopleBudget Orchestrator API — Documentacao";
      options.SpecUrl = "/swagger/v1/swagger.json";
    });
  }

  if (!app.Environment.IsDevelopment())
    app.UseHttpsRedirection();
  app.UseCors(frontendCorsPolicy);
  app.UseAuthentication();
  app.UseAuthorization();

  app.UseMiddleware<PeopleBudget.Orchestrator.API.Middleware.AuditCaptureMiddleware>();

  app.Use(async (context, next) =>
  {
    if (context.User?.Identity?.IsAuthenticated == true)
    {
      var accessor = context.RequestServices
        .GetService<PeopleBudget.Orchestrator.RAG.Embeddings.IOpenAIConnectionContextAccessor>();
      if (accessor is not null)
        accessor.UserIdOrEmail =
          context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
          ?? context.User.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value
          ?? context.User.FindFirst("nameid")?.Value
          ?? context.User.FindFirst("email")?.Value;
    }

    await next();
  });

  app.UseMiddleware<PeopleBudget.Orchestrator.API.Middleware.RagForwardingMiddleware>();

  app.MapControllers();
  app.MapMcpGateway();
  app.MapHub<OrchestratorHub>("/hubs/orchestrator");
  app.MapHub<CliHub>("/hubs/cli");
  app.MapHub<PreflightHub>("/hubs/preflight");
  app.MapHub<EnvironmentSyncHub>("/hubs/environment-sync");
  app.MapHealthChecks("/health");

  if (Environment.GetEnvironmentVariable("PEOPLEBUDGET_BUNDLED") == "true")
  {
    var wwwroot = Environment.GetEnvironmentVariable("PEOPLEBUDGET_WWWROOT")
                  ?? Path.Combine(AppContext.BaseDirectory, "wwwroot");
    if (Directory.Exists(wwwroot))
    {
      var fileProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(wwwroot);
      app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = fileProvider });
      app.UseStaticFiles(new StaticFileOptions { FileProvider = fileProvider });
      app.MapFallbackToFile("index.html", new StaticFileOptions { FileProvider = fileProvider });
    }
  }

  app.Run();
  return 0;
}
catch (Exception ex)
{
  Log.Fatal(ex, "PeopleBudget Orchestrator API terminated unexpectedly.");
  return 1;
}
finally
{
  Log.CloseAndFlush();
}

public partial class Program;
