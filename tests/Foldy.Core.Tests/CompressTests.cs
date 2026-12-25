using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using Foldy.Core.Compress;

namespace Foldy.Core.Tests;

/// <summary>압축하기 (1.32.0): 만든 파일을 .NET과 7-Zip으로 다시 풀어 원래와 같은지 본다.</summary>
public sealed class CompressTests : IDisposable
{
    private const string Hash7za = "35d4d69d7cd6cb44558f208c3b1334268013f9daf82d2dda848893a1c30c59c2";

    private readonly string _root = Path.Combine(Path.GetTempPath(), "foldy-zip-" + Guid.NewGuid().ToString("N"));

    public CompressTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    private static string RepoFile(string relative)
    {
        var d = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(d, "Foldy.slnx")))
        {
            d = Path.GetDirectoryName(d)!;
        }

        return Path.Combine(d, relative);
    }

    private static string SevenZa => Environment.GetEnvironmentVariable("FOLDY_TEST_7ZA") ?? RepoFile(Path.Combine("assets", "tools", "7zip", "7za.exe"));

    private static byte[] Noise(int n)
    {
        var b = new byte[n];
        new Random(n).NextBytes(b);
        return b;
    }

    private static byte[] Text(int n) => Encoding.UTF8.GetBytes(string.Concat(Enumerable.Range(0, (n / 8) + 1).Select(i => $"{i * 7919 % 100003:D7} "))).AsSpan(0, n).ToArray();

    /// <summary>작은 것, 빈 것, 조각 경계, 여러 조각, 줄지 않는 것, 한글·빈칸·[ ] 이름, 빈 폴더.</summary>
    private Dictionary<string, byte[]> MakeFiles()
    {
        const int b = ParallelZip.BlockSize;
        var files = new Dictionary<string, byte[]>
        {
            ["자료/빈 파일.txt"] = [],
            ["자료/한글 이름 [1].txt"] = Text(5000),
            ["자료/noise.bin"] = Noise(3000),
            ["자료/딱 한 조각.txt"] = Text(b),
            ["자료/한 조각 더하기 1.txt"] = Text(b + 1),
            ["자료/안쪽/큰 글.txt"] = Text((3 * b) + 12345),
            ["자료/안쪽/큰 영상.mp4"] = Noise((5 * b) + 777),
            ["-dash @file.txt"] = Text(100),
        };
        for (var i = 0; i < 300; i++)
        {
            files[$"자료/많이/{i}.txt"] = Text(i * 13);
        }

        foreach (var (name, data) in files)
        {
            var p = Path.Combine(_root, "src", name);
            Directory.CreateDirectory(Path.GetDirectoryName(p)!);
            File.WriteAllBytes(p, data);
        }

        Directory.CreateDirectory(Path.Combine(_root, "src", "자료", "빈 폴더"));
        return files;
    }

    private CompressSelection Selection() => CompressScan.Scan([Path.Combine(_root, "src", "자료"), Path.Combine(_root, "src", "-dash @file.txt")])!;

    private string Out(string name)
    {
        Directory.CreateDirectory(Path.Combine(_root, "out"));
        return Path.Combine(_root, "out", name);
    }

    private static void ShouldHold(string zip, Dictionary<string, byte[]> files)
    {
        using var z = ZipFile.OpenRead(zip);
        z.Entries.Where(e => !e.FullName.EndsWith('/')).Select(e => e.FullName).Should().BeEquivalentTo(files.Keys);
        foreach (var e in z.Entries.Where(e => !e.FullName.EndsWith('/')))
        {
            using var s = e.Open();
            using var ms = new MemoryStream();
            s.CopyTo(ms); // .NET은 다 읽으면서 CRC도 맞춰 본다
            ms.ToArray().AsSpan().SequenceEqual(files[e.FullName]).Should().BeTrue(e.FullName);
        }
    }

    private static (int Code, string Out) SevenZip(params string[] args) => SevenZipTyping(null, args);

    /// <param name="typed">사람이 치듯 표준 입력으로 건넬 암호 (Windows의 7-Zip은 명령줄 암호 속 큰따옴표를 읽지 못한다).</param>
    private static (int Code, string Out) SevenZipTyping(string? typed, params string[] args)
    {
        var psi = new ProcessStartInfo(SevenZa) { RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = true, StandardInputEncoding = new UTF8Encoding(false), StandardOutputEncoding = Encoding.UTF8 };
        psi.ArgumentList.Add("-sccUTF-8");
        foreach (var a in args)
        {
            psi.ArgumentList.Add(a);
        }

        using var p = Process.Start(psi)!;
        if (typed is not null)
        {
            p.StandardInput.Write(typed + "\n");
        }

        p.StandardInput.Close();
        var err = p.StandardError.ReadToEndAsync();
        var text = p.StandardOutput.ReadToEnd() + err.Result;
        p.WaitForExit();
        return (p.ExitCode, text);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(16)]
    public void Zip_opens_anywhere_with_the_same_content(int threads)
    {
        var files = MakeFiles();
        var last = default(CompressProgress);
        var r = Compressor.Run(Selection(), Out("a.zip"), null, 0, threads, p => last = p, CancellationToken.None);

        r.End.Should().Be(CompressEnd.Done, r.Error);
        r.Skipped.Should().BeEmpty();
        r.Files.Should().Equal(Out("a.zip"));
        r.Packed.Should().Be(new FileInfo(Out("a.zip")).Length);
        last.Files.Should().Be(files.Count);
        last.Bytes.Should().Be(files.Values.Sum(v => (long)v.Length));
        ShouldHold(Out("a.zip"), files);
        using (var z = ZipFile.OpenRead(Out("a.zip")))
        {
            z.GetEntry("자료/빈 폴더/").Should().NotBeNull();
        }

        var (code, text) = SevenZip("t", Out("a.zip"));
        code.Should().Be(0, text);
        Directory.GetFiles(Path.Combine(_root, "out")).Should().ContainSingle("임시 파일을 남기지 않는다");
    }

    [Fact]
    public void Split_zip_joins_back_and_opens_in_7zip()
    {
        var files = MakeFiles();
        const int part = 700_001;
        var r = Compressor.Run(Selection(), Out("b.zip"), null, part, 4, null, CancellationToken.None);

        r.End.Should().Be(CompressEnd.Done, r.Error);
        r.Files.Count.Should().BeGreaterThan(5);
        r.Files[0].Should().EndWith("b.zip.001");
        r.Files.SkipLast(1).Should().OnlyContain(f => new FileInfo(f).Length == part);
        using (var all = File.Create(Out("joined.zip")))
        {
            foreach (var f in r.Files)
            {
                all.Write(File.ReadAllBytes(f));
            }
        }

        ShouldHold(Out("joined.zip"), files);
        var (code, text) = SevenZip("t", r.Files[0]);
        code.Should().Be(0, text);

        // 또 만들면 앞의 조각과 섞이지 않는다
        Compressor.Run(Selection(), Out("b.zip"), null, part, 4, null, CancellationToken.None).Files[0].Should().EndWith("b (2).zip.001");
    }

    [Fact]
    public void One_part_is_just_a_zip()
    {
        MakeFiles();
        Compressor.Run(Selection(), Out("c.zip"), null, 1L << 30, 2, null, CancellationToken.None).Files.Should().Equal(Out("c.zip"));
        Compressor.Run(Selection(), Out("c.7z"), "long password", 1L << 30, 2, null, CancellationToken.None, SevenZa).Files.Should().Equal(Out("c.7z"));
    }

    [Theory]
    [InlineData("plain-Password 1!\"%&^")]
    [InlineData("한글암호 여덟자 é漢字")]
    public void Password_makes_7z_that_hides_names_and_opens_only_with_that_password(string password)
    {
        var files = MakeFiles();
        var percent = 0;
        var r = Compressor.Run(Selection(), Out("d.7z"), password, 0, 2, p => percent = p.Files, CancellationToken.None, SevenZa);

        r.End.Should().Be(CompressEnd.Done, r.Error);
        r.Skipped.Should().BeEmpty();
        var bytes = File.ReadAllBytes(Out("d.7z"));
        bytes.AsSpan().IndexOf(Encoding.Unicode.GetBytes("dash")).Should().Be(-1, "이름이 보이지 않는다");
        SevenZip("l", "-pwrong password", Out("d.7z")).Code.Should().NotBe(0);

        var to = Path.Combine(_root, "back");
        var (code, text) = SevenZipTyping(password, "x", "-o" + to, Out("d.7z"));
        code.Should().Be(0, text);
        foreach (var (name, data) in files)
        {
            File.ReadAllBytes(Path.Combine(to, name)).AsSpan().SequenceEqual(data).Should().BeTrue(name);
        }

        Directory.Exists(Path.Combine(to, "자료", "빈 폴더")).Should().BeTrue();
    }

    [Fact]
    public void Password_and_split_together()
    {
        MakeFiles();
        var r = Compressor.Run(Selection(), Out("e.7z"), "password-1", 1_000_000, 2, null, CancellationToken.None, SevenZa);
        r.End.Should().Be(CompressEnd.Done, r.Error);
        r.Files.Count.Should().BeGreaterThan(3);
        var (code, text) = SevenZip("t", "-ppassword-1", r.Files[0]);
        code.Should().Be(0, text);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("password-1")]
    public void Stopping_leaves_nothing_behind(string? password)
    {
        MakeFiles();
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        Compressor.Run(Selection(), Out("f.zip"), password, 0, 4, null, cts.Token, SevenZa).End.Should().Be(CompressEnd.Stopped);

        using var mid = new CancellationTokenSource();
        Compressor.Run(Selection(), Out("f.zip"), null, 100_000, 4, p =>
        {
            if (p.Bytes > 2_000_000)
            {
                mid.Cancel();
            }
        }, mid.Token).End.Should().Be(CompressEnd.Stopped);
        Directory.GetFiles(Path.Combine(_root, "out")).Should().BeEmpty();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(300_000)]
    public void Files_that_cannot_be_read_are_left_out_and_reported(long part)
    {
        var files = MakeFiles();
        var s = Selection();
        // 살펴본 뒤에 없어진 작은 파일과 큰 파일
        string[] gone = ["자료/한글 이름 [1].txt", "자료/안쪽/큰 영상.mp4"];
        foreach (var g in gone)
        {
            File.Delete(Path.Combine(_root, "src", g));
            files.Remove(g);
        }

        var r = Compressor.Run(s, Out("g.zip"), null, part, 3, null, CancellationToken.None);
        r.End.Should().Be(CompressEnd.Done, r.Error);
        r.Skipped.Select(Path.GetFileName).Should().BeEquivalentTo(gone.Select(Path.GetFileName));
        var (code, text) = SevenZip("t", r.Files[0]);
        code.Should().Be(0, text);
        if (part == 0)
        {
            ShouldHold(Out("g.zip"), files);
        }
    }

    [Fact]
    public void Seven_zip_reports_files_it_could_not_read()
    {
        MakeFiles();
        var s = Selection();
        File.Delete(Path.Combine(_root, "src", "자료", "noise.bin"));
        var r = Compressor.Run(s, Out("h.7z"), "password-1", 0, 2, null, CancellationToken.None, SevenZa);
        r.End.Should().Be(CompressEnd.Done, r.Error);
        r.Skipped.Select(Path.GetFileName).Should().Equal("noise.bin");
    }

    [Fact]
    public void Big_file_that_fails_halfway_is_removed_cleanly()
    {
        MakeFiles();
        var s = Selection();
        var bad = Path.Combine(_root, "src", "자료", "안쪽", "큰 영상.mp4");
        // 첫 조각을 쓸 때 파일이 짧아진다
        var cut = false;
        var r = Compressor.Run(s, Out("i.zip"), null, 0, 1, p =>
        {
            if (!cut && p.Current.EndsWith("mp4", StringComparison.Ordinal))
            {
                cut = true;
                using var f = new FileStream(bad, FileMode.Open, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
                f.SetLength(ParallelZip.BlockSize + 10);
            }
        }, CancellationToken.None);
        r.End.Should().Be(CompressEnd.Done, r.Error);
        var (code, text) = SevenZip("t", Out("i.zip"));
        code.Should().Be(0, text);
    }

    [Fact]
    public void Combined_crc_matches_whole_crc()
    {
        var data = Noise(100_000);
        foreach (var cut in (int[])[1, 255, 4096, 65_536, 99_999])
        {
            ParallelZip.CombineCrc(Crc(data.AsSpan(0, cut)), Crc(data.AsSpan(cut)), data.Length - cut).Should().Be(Crc(data));
        }

        static uint Crc(ReadOnlySpan<byte> b)
        {
            var c = new ICSharpCode.SharpZipLib.Checksum.Crc32();
            c.Update(b.ToArray());
            return (uint)c.Value;
        }
    }

    [Fact]
    public void Scan_counts_runnable_files_and_does_not_add_twice()
    {
        MakeFiles();
        var dir = Path.Combine(_root, "src", "자료");
        File.WriteAllText(Path.Combine(dir, "설치.EXE"), "x");
        var s = CompressScan.Scan([dir, Path.Combine(dir, "noise.bin")])!;
        s.Runnable.Should().Equal("설치.EXE");
        s.Entries.Count(e => e.Name == "자료/noise.bin").Should().Be(1);
        s.MostlyBig.Should().BeTrue();
        CompressScan.Scan([Path.Combine(dir, "많이")])!.MostlyBig.Should().BeFalse();
        CompressScan.Scan([Path.Combine(dir, "안쪽", "큰 글.txt"), Path.Combine(dir, "noise.bin")])!.Entries.Select(e => e.Name).Should().Equal("안쪽/큰 글.txt", "noise.bin");
    }

    [Fact]
    public void Free_name_avoids_split_parts_too()
    {
        File.WriteAllText(Out("x.zip"), "");
        File.WriteAllText(Out("x (2).zip.001"), "");
        Compressor.FreeName(Path.Combine(_root, "out"), "x", ".zip").Should().Be(Out("x (3).zip"));
    }

    [Fact]
    public void Tuning_is_measured_once_and_kept_for_this_computer_only()
    {
        var steps = new List<TuningStep>();
        var t = CompressTuning.Measure(_root, 4, steps.Add, CancellationToken.None);
        steps.Select(s => (s.Big, s.Threads)).Should().Equal((false, 1), (false, 2), (false, 3), (false, 4), (true, 1), (true, 2), (true, 3), (true, 4));
        steps.Should().OnlyContain(s => s.Speed > 0);
        Directory.GetDirectories(_root).Should().BeEmpty("시험 파일을 지운다");

        var file = Path.Combine(_root, "tune.json");
        CompressTuning.Load(file, 4).Should().BeNull();
        t.Save(file);
        CompressTuning.Load(file, 4).Should().Be(t);
        CompressTuning.Load(file, 8).Should().BeNull("다른 컴퓨터");
        File.WriteAllText(file, "{");
        CompressTuning.Load(file, 4).Should().BeNull();
    }

    /// <summary>바쁠 때 미루면 한동안 다시 묻지 않는다 (사용자 2026-12-25).</summary>
    [Fact]
    public void Tuning_can_be_put_off_for_a_week()
    {
        var file = Path.Combine(_root, "new folder", "tune.json");
        var now = new DateTime(2026, 12, 25, 6, 0, 0, DateTimeKind.Utc);
        CompressTuning.IsPostponed(file, now).Should().BeFalse("아직 묻지 않았다");
        CompressTuning.Postpone(file, now);
        CompressTuning.IsPostponed(file, now).Should().BeTrue();
        CompressTuning.IsPostponed(file, now.AddDays(6)).Should().BeTrue();
        CompressTuning.IsPostponed(file, now.AddDays(7)).Should().BeFalse("다시 묻는다");
        CompressTuning.IsPostponed(file, now.AddDays(-1)).Should().BeFalse("PC 시계가 바뀌었다");
        CompressTuning.Load(file, 4).Should().BeNull("미뤄도 잰 것은 아니다");
    }

    [Fact]
    public void Tuning_prefers_fewer_when_almost_as_fast()
    {
        CompressTuning.Candidates(16).Should().Equal(1, 8, 12, 16);
        CompressTuning.Candidates(1).Should().Equal(1);
        CompressTuning.Best([new(false, 1, 100), new(false, 8, 480), new(false, 12, 500), new(false, 16, 490)]).Threads.Should().Be(8);
    }

    /// <summary>함께 넣은 7-Zip이 공식 배포본 그대로인지 (assets/tools/7zip/README.md).</summary>
    [Fact]
    public void Bundled_7zip_is_the_official_file()
    {
        var file = RepoFile(Path.Combine("assets", "tools", "7zip", "7za.exe"));
        Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(file))).Should().Be(Hash7za);
        File.ReadAllText(RepoFile(Path.Combine("assets", "tools", "7zip", "README.md"))).Should().Contain(Hash7za);
    }
}
