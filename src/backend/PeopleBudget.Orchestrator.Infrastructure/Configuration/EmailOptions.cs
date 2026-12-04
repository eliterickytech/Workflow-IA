using PeopleBudget.Orchestrator.Infrastructure.Email;
namespace PeopleBudget.Orchestrator.Infrastructure.Configuration;

/// <summary>Config da secao "Email". O transporte e selecionado por <see cref="Provider"/>
/// (ver <see cref="EmailProviders"/>). Segredos (SmtpUser/SmtpPassword) ficam em
/// user-secrets, nunca no appsettings versionado. Compativel com qualquer relay SMTP
/// (Brevo, Gmail, TOTVS): trocar de provedor e so mudar host/credenciais. O envio e
/// assincrono (fila em memoria + dispatcher em background).</summary>
public class EmailOptions
{
  public const string SectionName = "Email";

  /// <summary>Chave do provedor de envio (ver <see cref="EmailProviders"/>). Hoje "smtp".
  /// Vazio => "smtp". Um provedor com API HTTP propria ganha sua chave + adapter, sem
  /// que os consumidores da porta <c>IEmailSender</c> precisem saber qual e.</summary>
  public string Provider { get; set; } = string.Empty;

  public string SmtpHost { get; set; } = string.Empty;
  public int SmtpPort { get; set; } = 587;
  public string SmtpUser { get; set; } = string.Empty;
  public string SmtpPassword { get; set; } = string.Empty;
  public bool UseStartTls { get; set; } = true;

  public string FromAddress { get; set; } = string.Empty;
  public string FromName { get; set; } = "Multi Agentes Orchestrator";

  /// <summary>Base URL do frontend para montar links (ex.: http://localhost:5173).</summary>
  public string PublicBaseUrl { get; set; } = string.Empty;

  /// <summary>Habilitado quando ha host SMTP configurado; caso contrario o envio
  /// e um no-op logado (dev sem SMTP nao quebra o fluxo de ativacao).</summary>
  public bool Enabled => !string.IsNullOrWhiteSpace(SmtpHost);


  /// <summary>Capacidade maxima da fila em memoria. Ao encher, o produtor aguarda
  /// (nao descarta). Dimensione conforme o pico esperado de e-mails simultaneos.</summary>
  public int QueueCapacity { get; set; } = 1000;

  /// <summary>Numero maximo de retentativas por mensagem apos a 1a falha (total de
  /// tentativas = 1 + MaxDeliveryRetries). Zero desliga o retry.</summary>
  public int MaxDeliveryRetries { get; set; } = 3;

  /// <summary>Atraso base (segundos) do backoff exponencial entre tentativas:
  /// delay = RetryBaseDelaySeconds * 2^tentativa.</summary>
  public int RetryBaseDelaySeconds { get; set; } = 2;

  /// <summary>Resolve a chave do provedor (keyed DI): <see cref="Provider"/> normalizado,
  /// ou "smtp" quando vazio.</summary>
  public string ResolveProviderKey() =>
    string.IsNullOrWhiteSpace(Provider) ? EmailProviders.Smtp : Provider.Trim().ToLowerInvariant();
}
