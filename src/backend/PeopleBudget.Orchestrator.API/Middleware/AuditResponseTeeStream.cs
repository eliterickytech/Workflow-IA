using System.Text;

namespace PeopleBudget.Orchestrator.API.Middleware;

/// <summary>
/// Corpo de resposta que escreve DIRETO no stream original e guarda uma copia limitada para a
/// auditoria. Substitui o buffer inteiro em <see cref="MemoryStream"/> que segurava a resposta
/// ate o fim do pipeline: com ele, SSE e download chegavam ao cliente so no final e todo byte da
/// resposta ficava em memoria. Aqui cada escrita e cada flush seguem na hora; a copia so acontece
/// quando <c>shouldCapture</c> diz que vale (JSON, sem anexo), decidido na primeira escrita,
/// quando status e cabecalhos ja estao definidos, e para em <c>limit</c> bytes.
/// </summary>
internal sealed class AuditResponseTeeStream : Stream
{
  private readonly Stream _inner;
  private readonly Func<bool> _shouldCapture;
  private readonly int _limit;
  private MemoryStream? _copy;
  private bool? _capturing;
  private long _total;

  public AuditResponseTeeStream(Stream inner, Func<bool> shouldCapture, int limit)
  {
    _inner = inner;
    _shouldCapture = shouldCapture;
    _limit = limit;
  }

  /// <summary>A resposta passou do limite e a copia ficou cortada.</summary>
  public bool Truncated => _copy is not null && _total > _copy.Length;

  /// <summary>Texto copiado (UTF-8), ou null quando nada foi capturado.</summary>
  public string? CapturedText()
  {
    if (_copy is null || _copy.Length == 0) return null;
    return Encoding.UTF8.GetString(_copy.GetBuffer(), 0, (int)_copy.Length);
  }

  public override bool CanRead => false;
  public override bool CanSeek => false;
  public override bool CanWrite => _inner.CanWrite;
  public override long Length => throw new NotSupportedException();

  public override long Position
  {
    get => throw new NotSupportedException();
    set => throw new NotSupportedException();
  }

  public override void Flush() => _inner.Flush();

  public override Task FlushAsync(CancellationToken cancellationToken) => _inner.FlushAsync(cancellationToken);

  public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

  public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

  public override void SetLength(long value) => throw new NotSupportedException();

  public override void Write(byte[] buffer, int offset, int count)
  {
    _inner.Write(buffer, offset, count);
    Copy(buffer.AsSpan(offset, count));
  }

  public override void Write(ReadOnlySpan<byte> buffer)
  {
    _inner.Write(buffer);
    Copy(buffer);
  }

  public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
    => WriteAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

  public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
  {
    await _inner.WriteAsync(buffer, cancellationToken);
    Copy(buffer.Span);
  }

  private void Copy(ReadOnlySpan<byte> data)
  {
    if (data.IsEmpty) return;
    _capturing ??= _shouldCapture();
    if (_capturing != true) return;

    _total += data.Length;
    _copy ??= new MemoryStream();
    var room = _limit - (int)_copy.Length;
    if (room <= 0) return;
    _copy.Write(data[..Math.Min(room, data.Length)]);
  }

  /// <summary>Libera so a copia: o stream original pertence ao servidor.</summary>
  protected override void Dispose(bool disposing)
  {
    if (disposing) _copy?.Dispose();
    base.Dispose(disposing);
  }
}
