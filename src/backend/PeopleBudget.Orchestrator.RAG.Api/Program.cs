using System.Text;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using PeopleBudget.Orchestrator.Application;
using PeopleBudget.Orchestrator.Web.Configuration;
using PeopleBudget.Orchestrator.AgentFramework;
using PeopleBudget.Orchestrator.Infrastructure;
using Serilog;
using PeopleBudget.Orchestrator.Web.Configuration;
using PeopleBudget.Orchestrator.Web.Authorization;

var builder = WebApplication.CreateBuilder(args);
PeopleBudget.Orchestrator.RAG.Api.SharedDevelopmentSettings.Apply(builder);

builder.Host.UseSerilog((context, logConfig) =>
  logConfig.ReadFrom.Configuration(context.Configuration));

var jwtSettings = builder.Configuration.GetSection(JwtSettings.SectionName).Get<JwtSettings>()
  ?? new JwtSettings();

var devAuthSection = builder.Configuration.GetSection(DevAuthOptions.SectionName);
builder.Services.Configure<DevAuthOptions>(devAuthSection);
var devAuth = devAuthSection.Get<DevAuthOptions>() ?? new DevAuthOptions();

if (devAuth.Enabled && !builder.Environment.IsDevelopment())
{
  throw new InvalidOperationException(
    "DevAuth:Enabled=true fora de Development no host de RAG. O bypass serve para trabalhar "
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
  });

builder.Services.AddAuthorization();

var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
  ?? ["http://localhost:5173"];

const string frontendCorsPolicy = "frontend";
builder.Services.AddCors(options =>
  options.AddPolicy(frontendCorsPolicy, policy => policy
    .WithOrigins(allowedOrigins)
    .AllowAnyHeader()
    .AllowAnyMethod()
    .AllowCredentials()));

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<
  PeopleBudget.Orchestrator.Application.Interfaces.ICurrentUserService,
  PeopleBudget.Orchestrator.Web.Services.CurrentUserService>();

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

var dataProtectionKeysPath = builder.Configuration["DataProtection:KeysPath"]
  ?? Path.Combine(
       Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
       "PeopleBudget", "Orchestrator", "dataprotection-keys");
Directory.CreateDirectory(dataProtectionKeysPath);
builder.Services.AddDataProtection()
  .SetApplicationName("PeopleBudget.Orchestrator")
  .PersistKeysToFileSystem(new DirectoryInfo(dataProtectionKeysPath));

builder.Services.AddAgentFramework(builder.Configuration);
builder.Services.AddDistributedMemoryCache();
builder.Services.AddMemoryCache();
builder.Services.AddOptions();

builder.Services.AddScoped<
  PeopleBudget.Orchestrator.Application.Interfaces.Realtime.IGateNotifier,
  PeopleBudget.Orchestrator.RAG.Api.Services.InertGateNotifier>();
builder.Services.AddScoped<
  PeopleBudget.Orchestrator.Application.Interfaces.Auth.IJwtTokenService,
  PeopleBudget.Orchestrator.RAG.Api.Services.InertJwtTokenService>();

var app = builder.Build();

if (devAuth.Enabled)
{
  app.Logger.LogWarning(
    "AUTENTICACAO DESLIGADA no host de RAG (DevAuth, RIC-266). Toda requisicao entra como "
    + "{Email}, sem token, assinatura ou expiracao. Provisorio, enquanto o fluxo de Bearer "
    + "e retrabalhado.",
    devAuth.Email);
}

if (app.Environment.IsDevelopment())
{
  app.UseSwagger();
  app.UseSwaggerUI();
}

app.UseSerilogRequestLogging();
app.UseCors(frontendCorsPolicy);
app.UseAuthentication();
app.UseAuthorization();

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

app.MapControllers();

app.MapGet("/health", () => Results.Ok(new { status = "ok", service = "rag" }))
  .AllowAnonymous();

app.Run();
