using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Foldy.Core.Compress;

/// <param name="Big">큰 파일 하나를 재는 중인가 (아니면 작은 파일 여러 개).</param>
/// <param name="Speed">1초에 처리한 바이트.</param>
public readonly record struct TuningStep(bool Big, int Threads, double Speed);

/// <summary>
/// 이 컴퓨터에서 한꺼번에 몇 개씩 압축해야 가장 빠른지 (사용자 2026-12-25: 처음 한 번 재서 보관해 두고 쓴다).
/// 논리 코어 수를 바탕으로 몇 가지를, 작은 파일이 많을 때와 큰 파일 하나일 때로 나눠 실제로 저장하며 잰다.
/// </summary>
public sealed record CompressTuning(int Cores, int SmallThreads, int BigThreads, double SmallGain, double BigGain)
{
    private const int SmallFiles = 1200;
    private const int SmallSize = 24 * 1024;
    private const int BigSize = 64 << 20;

    /// <summary>시험에 쓰는 임시 공간 (시험 파일과 압축 결과).</summary>
    public const long TempSpace = 256L << 20;

    public int ThreadsFor(CompressSelection s)
    {
        ArgumentNullException.ThrowIfNull(s);
        return s.MostlyBig ? BigThreads : SmallThreads;
    }

    /// <summary>재지 못했을 때: 논리 코어의 절반쯤.</summary>
    public static CompressTuning Default(int cores) => new(cores, Math.Max(1, cores / 2), Math.Max(1, cores / 2), 1, 1);

    /// <summary>재 볼 개수: 하나씩, 논리 코어의 절반, 3/4, 전부.</summary>
    internal static IReadOnlyList<int> Candidates(int cores) => [.. new[] { 1, cores / 2, cores * 3 / 4, cores }.Select(n => Math.Max(1, n)).Distinct()];

    /// <summary>가장 빠른 것과 5% 안쪽이면 더 적은 쪽을 고른다 (다른 프로그램도 쓸 수 있게).</summary>
    internal static TuningStep Best(IReadOnlyList<TuningStep> steps)
    {
        var top = steps.Max(s => s.Speed);
        return steps.OrderBy(s => s.Threads).First(s => s.Speed >= top * 0.95);
    }

    /// <summary>저장해 둔 값. 없거나, 깨졌거나, 다른 컴퓨터(논리 코어 수가 다름)의 것이면 null.</summary>
    public static CompressTuning? Load(string file, int cores)
    {
        try
        {
            return JsonSerializer.Deserialize<CompressTuning>(File.ReadAllBytes(file)) is { } t && t.Cores == cores && t.SmallThreads >= 1 && t.SmallThreads <= cores && t.BigThreads >= 1 && t.BigThreads <= cores ? t : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    public void Save(string file)
    {
        ArgumentException.ThrowIfNullOrEmpty(file);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllBytes(file, JsonSerializer.SerializeToUtf8Bytes(this));
    }

    /// <summary>"다음에 할게요"라고 한 뒤 다시 묻기까지. 그동안은 압축할 때마다 묻지 않는다.</summary>
    internal static readonly TimeSpan PostponeFor = TimeSpan.FromDays(7);

    /// <summary>나중으로 미룬다. 적어 두지 못하면 다음에 한 번 더 물을 뿐이다.</summary>
    public static void Postpone(string file, DateTime utcNow)
    {
        ArgumentException.ThrowIfNullOrEmpty(file);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file + ".later", utcNow.ToString("O", CultureInfo.InvariantCulture));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // 묻는 것보다 압축이 먼저다
        }
    }

    public static bool IsPostponed(string file, DateTime utcNow)
    {
        try
        {
            return DateTime.TryParse(File.ReadAllText(file + ".later"), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var at)
                && utcNow >= at && utcNow - at < PostponeFor;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>재 본다. 시험용 파일은 <paramref name="tempRoot"/> 아래 새 폴더에 만들고 끝나면 지운다.</summary>
    public static CompressTuning Measure(string tempRoot, int cores, Action<TuningStep>? step, CancellationToken ct)
    {
        var dir = Directory.CreateDirectory(Path.Combine(tempRoot, $"foldy-tune-{Guid.NewGuid():N}")).FullName;
        try
        {
            var (small, big) = MakeSamples(dir, ct);
            // 백신이 새 파일을 처음 열 때 검사하는 시간이 첫 번째 재기에만 들어가지 않게 한 번 미리 돌린다
            _ = Time(dir, small, cores, ct);
            var smallSteps = Run(small, false);
            var bigSteps = Run(big, true);
            var (s, b) = (Best(smallSteps), Best(bigSteps));
            return new CompressTuning(cores, s.Threads, b.Threads, s.Speed / smallSteps[0].Speed, b.Speed / bigSteps[0].Speed);
        }
        finally
        {
            try
            {
                Directory.Delete(dir, recursive: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // 임시 폴더라 Windows 저장 공간 정리가 나중에 지운다
            }
        }

        List<TuningStep> Run(CompressSelection s, bool isBig)
        {
            var steps = new List<TuningStep>();
            foreach (var n in Candidates(cores))
            {
                steps.Add(new TuningStep(isBig, n, s.Bytes / Time(dir, s, n, ct)));
                step?.Invoke(steps[^1]);
            }

            return steps;
        }
    }

    private static double Time(string dir, CompressSelection s, int threads, CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        var r = Compressor.Run(s, Path.Combine(dir, "result.zip"), null, 0, threads, null, ct);
        ct.ThrowIfCancellationRequested();
        return r.End == CompressEnd.Done ? sw.Elapsed.TotalSeconds : throw new IOException(r.Error);
    }

    /// <summary>문서처럼 보통으로 줄어드는 내용 (난수로 고른 낱말).</summary>
    private static (CompressSelection Small, CompressSelection Big) MakeSamples(string dir, CancellationToken ct)
    {
#pragma warning disable CA5394 // 시험 내용이라 암호용 난수가 필요 없다
        var random = new Random(1);
        var words = Enumerable.Range(0, 4000).Select(_ => new string([.. Enumerable.Range(0, random.Next(2, 10)).Select(_ => (char)random.Next('a', 'z' + 1))])).ToArray();
        var text = new StringBuilder(BigSize / 16);
        while (text.Length < BigSize / 16)
        {
            text.Append(words[random.Next(words.Length)]).Append(random.Next(8) == 0 ? '\n' : ' ');
        }

        var sample = Encoding.ASCII.GetBytes(text.ToString(0, BigSize / 16));
        var many = Path.Combine(dir, "many");
        Directory.CreateDirectory(many);
        for (var i = 0; i < SmallFiles; i++)
        {
            ct.ThrowIfCancellationRequested();
            using var f = File.Create(Path.Combine(many, $"{i}.txt"));
            f.Write(sample, random.Next(sample.Length - SmallSize), SmallSize);
        }
#pragma warning restore CA5394

        var one = Path.Combine(dir, "big.dat");
        using (var f = File.Create(one))
        {
            for (var i = 0; i < 16; i++)
            {
                ct.ThrowIfCancellationRequested();
                f.Write(sample);
            }
        }

        return (CompressScan.Scan([many], ct)!, CompressScan.Scan([one], ct)!);
    }
}
