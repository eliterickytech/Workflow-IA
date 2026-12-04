using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging;
using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Application.Interfaces.Data;
using PeopleBudget.Orchestrator.Application.Interfaces.Security;
using PeopleBudget.Orchestrator.Application.Models.Data;
using PeopleBudget.Orchestrator.Domain.Aggregates.Configuration;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Infrastructure.Tools;

/// <summary>
/// Clientes Mongo dos bancos do produto, um por connection string, e o mapeamento de tenants de
/// cada um. Singleton: o <see cref="MongoClient"/> mantem o pool de conexoes e deve viver o tempo
/// do processo. A chave do cache e o hash da connection string, nunca o texto dela.
/// </summary>
public sealed class ProductMongoClients
{
  /// <summary>Validade do mapeamento de tenants em memoria.</summary>
  internal static readonly TimeSpan TenantCacheDuration = TimeSpan.FromMinutes(10);

  private readonly ConcurrentDictionary<string, IMongoClient> _clients = new(StringComparer.Ordinal);
  private readonly ConcurrentDictionary<string, (DateTime LoadedAt, IReadOnlyList<ProductDatabaseTenant> Tenants)> _tenants =
    new(StringComparer.Ordinal);

  public IMongoClient ClientFor(string connectionString)
    => _clients.GetOrAdd(KeyOf(connectionString), _ => Create(connectionString));

  public bool TryGetTenants(string cacheKey, out IReadOnlyList<ProductDatabaseTenant> tenants)
  {
    if (_tenants.TryGetValue(cacheKey, out var entry) && DateTime.UtcNow - entry.LoadedAt < TenantCacheDuration)
    {
      tenants = entry.Tenants;
      return true;
    }

    tenants = Array.Empty<ProductDatabaseTenant>();
    return false;
  }

  public void StoreTenants(string cacheKey, IReadOnlyList<ProductDatabaseTenant> tenants)
    => _tenants[cacheKey] = (DateTime.UtcNow, tenants);

  internal static string KeyOf(string value)
    => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

  /// <summary>Leitura em secundario quando houver, para a consulta nao disputar o primario do
  /// produto; timeouts curtos para um cluster fora do ar nao prender a chamada do agente.</summary>
  private static MongoClient Create(string connectionString)
  {
    var settings = MongoClientSettings.FromConnectionString(connectionString);
    settings.ReadPreference = ReadPreference.SecondaryPreferred;
    settings.ServerSelectionTimeout = TimeSpan.FromSeconds(15);
    settings.ConnectTimeout = TimeSpan.FromSeconds(15);
    settings.ApplicationName = "peoplebudget-orchestrator-mcp";
    return new MongoClient(settings);
  }
}

/// <summary>
/// Banco do produto de um ambiente do projeto, com a credencial que o admin cadastrou. A
/// connection string e decifrada aqui, no ponto de uso, e nao sai deste objeto: nem em log, nem
/// em mensagem de erro, nem na resposta da tool.
/// </summary>
public sealed class ProductDatabaseEnvironments : IProductDatabaseEnvironments
{
  private const string TenantCollection = "TenantInformation";

  private readonly IProjectSettingsRepository _settings;
  private readonly ISecretProtector _secrets;
  private readonly ProductMongoClients _clients;
  private readonly ILogger<ProductDatabaseEnvironments> _logger;

  public ProductDatabaseEnvironments(
    IProjectSettingsRepository settings,
    ISecretProtector secrets,
    ProductMongoClients clients,
    ILogger<ProductDatabaseEnvironments> logger)
  {
    _settings = settings;
    _secrets = secrets;
    _clients = clients;
    _logger = logger;
  }

  public async Task<ProductDatabaseSession> OpenAsync(Guid projectId, string environment, CancellationToken ct = default)
  {
    var (settings, client) = await ConnectAsync(projectId, environment, ct);
    var tenants = await LoadTenantsAsync(projectId, settings, client, refresh: false, ct);
    var allowed = tenants.Select(t => t.Database).Append(settings.ControlDatabase)
      .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    var reader = new ProductDatabaseReadService(client, allowed, defaultDatabase: null);
    return new ProductDatabaseSession(settings.Environment, reader, tenants, settings.ControlDatabase);
  }

  /// <summary>
  /// Database do tenant, para os scripts de banco (extracao e escrita). Fica fora da interface da
  /// Application de proposito: entrega o driver cru, e so o executor de scripts, que aplica as
  /// proprias travas (allowlist de estagios, filtro obrigatorio, dry-run antes de gravar), usa.
  /// </summary>
  public async Task<(IMongoDatabase Database, ProductDatabaseTenant Tenant)> OpenTenantDatabaseAsync(
    Guid projectId, string environment, string tenant, CancellationToken ct = default)
  {
    var (settings, client) = await ConnectAsync(projectId, environment, ct);
    var tenants = await LoadTenantsAsync(projectId, settings, client, refresh: false, ct);
    var reader = new ProductDatabaseReadService(client, tenants.Select(t => t.Database).ToList(), defaultDatabase: null);
    var resolved = new ProductDatabaseSession(settings.Environment, reader, tenants).ResolveTenant(tenant);
    return (client.GetDatabase(resolved.Database), resolved);
  }

  public async Task<IReadOnlyList<ProductDatabaseTenant>> ListTenantsAsync(
    Guid projectId, string environment, bool refresh = false, CancellationToken ct = default)
  {
    var (settings, client) = await ConnectAsync(projectId, environment, ct);
    return await LoadTenantsAsync(projectId, settings, client, refresh, ct);
  }

  public async Task<ProductDatabaseConnectionTest> TestAsync(Guid projectId, string environment, CancellationToken ct = default)
  {
    try
    {
      var (settings, client) = await ConnectAsync(projectId, environment, ct);
      await client.GetDatabase(settings.ControlDatabase)
        .RunCommandAsync<BsonDocument>(new BsonDocument("ping", 1), cancellationToken: ct);
      var tenants = await LoadTenantsAsync(projectId, settings, client, refresh: true, ct);
      return new ProductDatabaseConnectionTest(
        true, $"Conexao ok: {tenants.Count} tenant(s) em {settings.ControlDatabase}.{TenantCollection}.", tenants.Count);
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
      _logger.LogWarning("Teste de conexao do banco do produto ({Environment}) falhou: {Error}", environment, ex.GetType().Name);
      return new ProductDatabaseConnectionTest(false, SafeMessage(ex), 0);
    }
  }

  private async Task<(ProductDatabaseEnvironment Settings, IMongoClient Client)> ConnectAsync(
    Guid projectId, string environment, CancellationToken ct)
  {
    var key = ProductDatabaseEnvironment.NormalizeKey(environment);
    var settings = (await _settings.GetByProjectAsync(projectId, ct))?.ProductDatabases?
      .FirstOrDefault(e => e.Environment == key)
      ?? throw new DomainException($"Ambiente '{key}' do banco do produto nao esta cadastrado neste projeto.");

    if (!settings.IsActive)
      throw new DomainException($"Ambiente '{key}' do banco do produto esta desativado.");
    if (string.IsNullOrEmpty(settings.ConnectionStringEncrypted))
      throw new DomainException($"Ambiente '{key}' do banco do produto esta sem credencial cadastrada.");

    string connection;
    try
    {
      connection = _secrets.Unprotect(settings.ConnectionStringEncrypted);
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
      _logger.LogWarning("Credencial do ambiente {Environment} nao pode ser decifrada: {Error}", key, ex.GetType().Name);
      throw new DomainException(
        $"A credencial do ambiente '{key}' nao pode ser lida nesta maquina. Cadastre de novo em Configuracoes > Bancos do produto.");
    }

    return (settings, _clients.ClientFor(connection));
  }

  private async Task<IReadOnlyList<ProductDatabaseTenant>> LoadTenantsAsync(
    Guid projectId, ProductDatabaseEnvironment settings, IMongoClient client, bool refresh, CancellationToken ct)
  {
    var cacheKey = $"{projectId:N}|{settings.Environment}|{settings.ControlDatabase}|{ProductMongoClients.KeyOf(settings.ConnectionStringEncrypted ?? string.Empty)}";
    if (!refresh && _clients.TryGetTenants(cacheKey, out var cached))
      return cached;

    var documents = await client.GetDatabase(settings.ControlDatabase)
      .GetCollection<BsonDocument>(TenantCollection)
      .Find(new BsonDocument("DataBaseName", new BsonDocument("$exists", true)))
      .Project(new BsonDocument
      {
        { "DataBaseName", 1 }, { "IsActive", 1 },
        { "RACAuthInformation.Name", 1 }, { "RACAuthInformation.SmallName", 1 }
      })
      .ToListAsync(ct);

    var tenants = documents
      .Select(ToTenant)
      .Where(t => t is not null)
      .Select(t => t!)
      .OrderBy(t => t.ClientName, StringComparer.OrdinalIgnoreCase)
      .ToList();

    _clients.StoreTenants(cacheKey, tenants);
    return tenants;
  }

  internal static ProductDatabaseTenant? ToTenant(BsonDocument document)
  {
    var database = document.GetValue("DataBaseName", BsonNull.Value);
    if (!database.IsString || string.IsNullOrWhiteSpace(database.AsString))
      return null;

    var auth = document.GetValue("RACAuthInformation", BsonNull.Value) as BsonDocument;
    var name = auth?.GetValue("Name", BsonNull.Value) is { IsString: true } n && !string.IsNullOrWhiteSpace(n.AsString)
      ? n.AsString.Trim()
      : database.AsString;
    var smallName = auth?.GetValue("SmallName", BsonNull.Value) is { IsString: true } s && !string.IsNullOrWhiteSpace(s.AsString)
      ? s.AsString.Trim()
      : null;
    var active = document.GetValue("IsActive", BsonBoolean.True) is { IsBoolean: true } a ? a.AsBoolean : true;

    return new ProductDatabaseTenant(name, smallName, database.AsString, active);
  }

  /// <summary>Mensagem de erro sem a connection string: o driver pode repetir a URL inteira (com
  /// usuario e senha) no texto da excecao.</summary>
  private static string SafeMessage(Exception ex) => ex switch
  {
    DomainException domain => domain.Message,
    TimeoutException => "O cluster nao respondeu a tempo. Confira o endereco e se o IP desta maquina esta liberado no Atlas.",
    MongoAuthenticationException => "Usuario ou senha recusados pelo banco.",
    MongoConfigurationException => "A connection string nao e valida.",
    MongoCommandException command when command.Code == 13 =>
      "A credencial nao tem permissao de leitura no banco de controle (TenantInformation).",
    _ => $"Falha ao conectar ({ex.GetType().Name})."
  };
}
