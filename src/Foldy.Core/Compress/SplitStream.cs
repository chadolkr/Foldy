namespace Foldy.Core.Compress;

/// <summary>
/// 정한 크기마다 새 파일(<c>이름.001</c>, <c>이름.002</c> …)로 넘어가는 쓰기 스트림. 7-Zip·반디집이 읽는 나눈 압축과 같다
/// (이어 붙이면 원래 파일). 머리글을 나중에 고쳐 쓰려고 앞으로 돌아갈 수 있다. 파일은 한 번에 하나만 연다.
/// </summary>
internal sealed class SplitStream(string path, long partSize) : Stream
{
    private readonly long _part = partSize > 0 ? partSize : throw new ArgumentOutOfRangeException(nameof(partSize));
    private FileStream? _open;
    private int _index = -1;
    private int _count;
    private long _position;
    private long _length;

    public static string PartName(string path, int index) => $"{path}.{index + 1:D3}";

    public IReadOnlyList<string> Parts => [.. Enumerable.Range(0, _count).Select(i => PartName(path, i))];

    public override bool CanRead => false;
    public override bool CanSeek => true;
    public override bool CanWrite => true;
    public override long Length => _length;

    public override long Position
    {
        get => _position;
        set => _position = value;
    }

    public override void Write(byte[] buffer, int offset, int count) => Write(buffer.AsSpan(offset, count));

    public override void Write(ReadOnlySpan<byte> buffer)
    {
        while (buffer.Length > 0)
        {
            var at = _position % _part;
            var n = (int)Math.Min(buffer.Length, _part - at);
            var f = Open((int)(_position / _part));
            f.Position = at;
            f.Write(buffer[..n]);
            buffer = buffer[n..];
            _position += n;
            _length = Math.Max(_length, _position);
        }
    }

    private FileStream Open(int index)
    {
        if (_open is null || _index != index)
        {
            _open?.Dispose();
            _open = null;
            _open = new FileStream(PartName(path, index), index < _count ? FileMode.Open : FileMode.CreateNew, FileAccess.Write, FileShare.None, 1 << 16);
            _index = index;
            _count = Math.Max(_count, index + 1);
        }

        return _open;
    }

    /// <summary>뒤를 잘라 낸다 (읽다 실패한 큰 파일을 뺀 경우 남는 꼬리).</summary>
    public override void SetLength(long value)
    {
        _open?.Dispose();
        _open = null;
        var keep = (int)((value + _part - 1) / _part);
        for (var i = keep; i < _count; i++)
        {
            File.Delete(PartName(path, i));
        }

        if (keep > 0 && keep <= _count)
        {
            using var last = new FileStream(PartName(path, keep - 1), FileMode.Open, FileAccess.Write, FileShare.None);
            last.SetLength(value - ((keep - 1) * _part));
        }

        _count = Math.Min(_count, keep);
        _length = value;
        _position = Math.Min(_position, value);
    }

    public override void Flush() => _open?.Flush();
    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    public override long Seek(long offset, SeekOrigin origin) => _position = origin switch
    {
        SeekOrigin.Begin => offset,
        SeekOrigin.Current => _position + offset,
        _ => _length + offset,
    };

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _open?.Dispose();
            _open = null;
        }

        base.Dispose(disposing);
    }
}
