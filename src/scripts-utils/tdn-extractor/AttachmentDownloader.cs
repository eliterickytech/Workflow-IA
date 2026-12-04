namespace PeopleBudget.ScriptsUtils.TdnExtractor;

/// <summary>Resultado do download de anexos.</summary>
/// <param name="Downloaded">Arquivos baixados nesta execucao.</param>
/// <param name="Skipped">Anexos pulados: nao sao imagem ou ja estavam no disco com o tamanho certo.</param>
/// <param name="Failures">Anexos que falharam, com o motivo.</param>
internal sealed record DownloadSummary(int Downloaded, int Skipped, IReadOnlyList<string> Failures);

/// <summary>
/// Etapa 2: baixa os anexos para <c>assets/images/&lt;slug-da-pagina&gt;/&lt;nome-seguro&gt;</c>,
/// o mesmo caminho que a conversao escreve nos links de imagem.
/// </summary>
internal sealed class AttachmentDownloader
{
    private readonly TdnClient _client;
    private readonly TextWriter _output;
    private readonly TextWriter _errors;

    public AttachmentDownloader(TdnClient client, TextWriter? output = null, TextWriter? errors = null)
    {
        _client = client;
        _output = output ?? Console.Out;
        _errors = errors ?? Console.Error;
    }

    /// <summary>
    /// Pasta e nome de arquivo de um anexo, relativos a pasta de imagens. Fonte unica usada
    /// aqui e na conversao, para que o link gerado aponte para o arquivo baixado.
    /// </summary>
    /// <param name="pageTitle">Titulo da pagina dona do anexo.</param>
    /// <param name="attachmentTitle">Nome do anexo.</param>
    /// <param name="attachmentId">Id do anexo, usado quando nao ha nome.</param>
    public static string RelativeTarget(string pageTitle, string? attachmentTitle, string? attachmentId)
        => $"{Slug.From(pageTitle)}/{Slug.FileName(attachmentTitle, attachmentId ?? "x")}";

    /// <summary>Baixa os anexos do dump.</summary>
    /// <param name="dump">Dump da extracao.</param>
    /// <param name="imagesRoot">Pasta raiz das imagens.</param>
    /// <param name="onlyImages">Verdadeiro baixa so anexos com media type image/*.</param>
    /// <param name="cancellationToken">Cancelamento.</param>
    public async Task<DownloadSummary> DownloadAsync(
        TdnDump dump,
        string imagesRoot,
        bool onlyImages,
        CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(imagesRoot);
        _output.WriteLine($"==> {dump.Attachments.Count} anexo(s) a processar");

        int downloaded = 0;
        int skipped = 0;
        List<string> failures = [];

        foreach (TdnAttachment attachment in dump.Attachments)
        {
            string pageId = attachment.PageId ?? string.Empty;
            string pageTitle = dump.Pages.TryGetValue(pageId, out TdnPage? page) && !string.IsNullOrEmpty(page.Title)
                ? page.Title
                : $"page-{pageId}";
            string title = attachment.Title ?? $"att-{attachment.Id}";

            if (onlyImages && !(attachment.MediaType ?? string.Empty).StartsWith("image/", StringComparison.OrdinalIgnoreCase))
            {
                skipped++;
                continue;
            }

            if (string.IsNullOrEmpty(attachment.DownloadPath))
            {
                failures.Add($"{title}: sem download_path");
                continue;
            }

            string relative = RelativeTarget(pageTitle, title, attachment.Id);
            string target = Path.Combine(imagesRoot, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);

            if (File.Exists(target) && attachment.FileSize is > 0 && new FileInfo(target).Length == attachment.FileSize)
            {
                skipped++;
                _output.WriteLine($"[skip] {relative}");
                continue;
            }

            try
            {
                byte[] data = await _client.GetBytesAsync(attachment.DownloadPath, cancellationToken);
                await File.WriteAllBytesAsync(target, data, cancellationToken);
                downloaded++;
                _output.WriteLine($"[ok] {relative} ({data.Length} bytes)");
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                failures.Add($"{relative}: {exception.Message}");
                _errors.WriteLine($"[erro] {title}: {exception.Message}");
            }
        }

        _output.WriteLine($"\n==> baixados: {downloaded}, pulados: {skipped}, falhas: {failures.Count}");
        foreach (string failure in failures)
        {
            _output.WriteLine($"  - {failure}");
        }

        return new DownloadSummary(downloaded, skipped, failures);
    }
}
