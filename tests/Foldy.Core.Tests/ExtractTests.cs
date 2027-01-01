using System.Diagnostics;
using System.Formats.Tar;
using System.IO.Compression;
using System.Text;
using AwesomeAssertions;
using Foldy.Core.Compress;
using Xunit;

namespace Foldy.Core.Tests;

/// <summary>압축 풀기 (1.33.0): 우리가 만든 것과 남이 만든 것을 풀어 원래와 같은지, 나쁜 파일이 폴더 밖에 쓰지 못하는지.</summary>
public sealed class ExtractTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("foldy-extract-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private static string SevenZa => Environment.GetEnvironmentVariable("FOLDY_TEST_7ZA") ?? RepoFile(Path.Combine("assets", "tools", "7zip", "7za.exe"));

    private static string RepoFile(string relative)
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            if (File.Exists(Path.Combine(d.FullName, relative)))
            {
                return Path.Combine(d.FullName, relative);
            }
        }

        throw new FileNotFoundException(relative);
    }

    private string At(params string[] parts)
    {
        var p = Path.Combine([_root, .. parts]);
        Directory.CreateDirectory(Path.GetDirectoryName(p)!);
        return p;
    }

    private Dictionary<string, byte[]> MakeFiles(int many = 200)
    {
        var files = new Dictionary<string, byte[]>
        {
            ["자료/한글 이름 [1].txt"] = Encoding.UTF8.GetBytes("안녕하세요"),
            ["자료/빈 파일.txt"] = [],
            ["자료/안쪽/큰 것.bin"] = Noise((3 << 20) + 77),
            ["자료/setup.exe"] = Noise(500),
        };
        for (var i = 0; i < many; i++)
        {
            files[$"자료/많이/{i}.txt"] = Encoding.UTF8.GetBytes(string.Concat(Enumerable.Repeat($"{i} ", i)));
        }

        foreach (var (name, data) in files)
        {
            var p = At("src", name.Replace('/', Path.DirectorySeparatorChar));
            File.WriteAllBytes(p, data);
            File.SetLastWriteTimeUtc(p, new DateTime(2020, 2, 3, 4, 5, 6, DateTimeKind.Utc));
        }

        Directory.CreateDirectory(Path.Combine(_root, "src", "자료", "빈 폴더"));
        return files;
    }

    private static byte[] Noise(int n)
    {
        var b = new byte[n];
        new Random(n).NextBytes(b);
        return b;
    }

    private string Pack(string name, string? password = null, long part = 0) =>
        Compressor.Run(CompressScan.Scan([Path.Combine(_root, "src", "자료")])!, At("in", name), password, part, 2, null, CancellationToken.None, SevenZa).Files[0];

    private ExtractResult Extract(string archive, string? password = null, int threads = 3)
    {
        var (info, problem) = Extractor.Look(archive, password, CancellationToken.None, SevenZa);
        return info is null ? problem! : Extractor.Run(info, At("out", "x")[..^2], password, threads, null, CancellationToken.None, SevenZa);
    }

    private void ShouldBe(string folder, Dictionary<string, byte[]> files)
    {
        foreach (var (name, data) in files)
        {
            var p = Path.Combine(folder, name["자료/".Length..]);
            File.ReadAllBytes(p).AsSpan().SequenceEqual(data).Should().BeTrue(name);
        }

        Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Should().HaveCount(files.Count);
        NothingLeft();
    }

    private void NothingLeft() => Directory.GetFileSystemEntries(Path.Combine(_root, "out"), "~foldy*").Should().BeEmpty("임시 폴더가 남지 않는다");

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public void Zip_comes_back_the_same(int threads)
    {
        var files = MakeFiles();
        var zip = Pack("보낼 것.zip");
        var (info, _) = Extractor.Look(zip, null, CancellationToken.None, SevenZa);
        info!.Encrypted.Should().BeFalse();
        info.Files.Should().Be(files.Count);
        info.Bytes.Should().Be(files.Values.Sum(d => (long)d.Length));
        info.Runnable.Should().Equal("setup.exe");

        var r = Extract(zip, threads: threads);

        r.End.Should().Be(ExtractEnd.Done, r.Error);
        r.Output.Should().Be(Path.Combine(_root, "out", "자료"), "안에 폴더가 하나뿐이면 한 겹 더 만들지 않는다");
        ShouldBe(r.Output!, files);
        Directory.Exists(Path.Combine(r.Output!, "빈 폴더")).Should().BeTrue();
        File.GetLastWriteTimeUtc(Path.Combine(r.Output!, "setup.exe")).Year.Should().Be(2020);

        Extract(zip).Output.Should().Be(Path.Combine(_root, "out", "자료 (2)"), "있던 것을 덮어쓰지 않는다");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1_000_000)]
    public void Password_archive_opens_only_with_the_password(long part)
    {
        var files = MakeFiles();
        const string password = "한글 암호 \"1%";
        var archive = Pack("잠근 것.7z", password, part);

        var (info, _) = Extractor.Look(archive, null, CancellationToken.None, SevenZa);
        info!.Encrypted.Should().BeTrue();
        info.Files.Should().Be(0, "이름도 가렸다");
        Extract(archive, "틀린 암호").End.Should().Be(ExtractEnd.Password);

        var (seen, _) = Extractor.Look(archive, password, CancellationToken.None, SevenZa);
        seen!.Files.Should().Be(files.Count);
        var r = Extract(archive, password);
        r.End.Should().Be(ExtractEnd.Done, r.Error);
        ShouldBe(r.Output!, files);
    }

    [Fact]
    public void Password_zip_made_elsewhere_opens()
    {
        var files = MakeFiles(5);
        SevenZip(Path.Combine(_root, "src"), "a", "-ppassword", "-mem=AES256", At("in", "z.zip"), "자료").Should().Be(0);
        Extractor.Look(At("in", "z.zip"), null, CancellationToken.None, SevenZa).Info!.Encrypted.Should().BeTrue();
        Extract(At("in", "z.zip"), "wrong").End.Should().Be(ExtractEnd.Password);
        NothingLeft();
        ShouldBe(Extract(At("in", "z.zip"), "password").Output!, files);
    }

    [Fact]
    public void Split_zip_opens_from_the_first_part()
    {
        var files = MakeFiles();
        var first = Pack("나눈 것.zip", null, 1_000_000);
        first.Should().EndWith(".zip.001");
        var third = first[..^1] + "3";
        Extractor.IsLaterPart(third).Should().BeTrue();
        Extractor.FirstPart(third).Should().Be(first);
        ShouldBe(Extract(first).Output!, files);

        File.Delete(first[..^1] + "2");
        Extract(first).End.Should().Be(ExtractEnd.Broken, "조각이 빠졌다");
        NothingLeft();
    }

    [Fact]
    public void Several_items_go_into_one_new_folder()
    {
        var zip = At("in", "여러 개.zip");
        using (var z = ZipFile.Open(zip, ZipArchiveMode.Create))
        {
            Add(z, "a.txt", "1");
            Add(z, "b/c.txt", "2");
        }

        var r = Extract(zip);
        r.Output.Should().Be(Path.Combine(_root, "out", "여러 개"));
        File.ReadAllText(Path.Combine(r.Output!, "b", "c.txt")).Should().Be("2");
    }

    [Fact]
    public void One_file_goes_right_here_without_a_folder()
    {
        var zip = At("in", "하나.zip");
        using (var z = ZipFile.Open(zip, ZipArchiveMode.Create))
        {
            Add(z, "보고서.hwp", "1");
            Add(z, "__MACOSX/._보고서.hwp", "mac");
        }

        Extract(zip).Output.Should().Be(Path.Combine(_root, "out", "보고서.hwp"));
        Extract(zip).Output.Should().Be(Path.Combine(_root, "out", "보고서 (2).hwp"));
    }

    /// <summary>"zip slip": 이름에 ..이나 드라이브를 넣어 다른 폴더에 쓰려는 파일.</summary>
    [Fact]
    public void Nothing_is_written_outside_the_folder()
    {
        var zip = At("in", "나쁜 것.zip");
        using (var z = ZipFile.Open(zip, ZipArchiveMode.Create))
        {
            Add(z, "../../evil1.txt", "x");
            Add(z, @"..\..\evil2.txt", "x");
            Add(z, "/abs/evil3.txt", "x");
            Add(z, "C:/evil4.txt", "x");
            Add(z, "ok/con.txt", "x");
            Add(z, "ok/A.txt", "1");
            Add(z, "ok/a.txt", "2");
        }

        var r = Extract(zip);
        r.End.Should().Be(ExtractEnd.Done, r.Error);
        var made = Directory.GetFiles(r.Output!, "*", SearchOption.AllDirectories).Select(p => Path.GetRelativePath(r.Output!, p).Replace('\\', '/'));
        made.Should().BeEquivalentTo("abs/evil3.txt", "C_/evil4.txt", "ok/_con.txt", "ok/A.txt", "ok/a (2).txt");
        Directory.GetFiles(_root, "evil?.txt", SearchOption.AllDirectories).Should().HaveCount(2, "폴더 안의 두 개뿐이다");
    }

    [Theory]
    [InlineData("a/b.txt", "a|b.txt")]
    [InlineData("../a", null)]
    [InlineData("a/../../b", null)]
    [InlineData("./a. ", "a")]
    [InlineData("//server/share/x", "server|share|x")]
    [InlineData("a:b?.txt", "a_b_.txt")]
    [InlineData("LPT1.log", "_LPT1.log")]
    [InlineData("/", null)]
    public void Names_are_made_safe(string name, string? safe) => Extractor.SafePath(name).Should().Be(safe?.Replace('|', Path.DirectorySeparatorChar));

    [Fact]
    public void Broken_files_are_reported_and_leave_nothing()
    {
        MakeFiles();
        var bytes = File.ReadAllBytes(Pack("a.zip"));
        File.WriteAllBytes(At("in", "덜 받음.zip"), bytes[..(bytes.Length / 2)]);
        File.WriteAllText(At("in", "아님.zip"), "그냥 글");
        bytes[2_000_000] ^= 0xFF; // 큰 파일 한가운데
        File.WriteAllBytes(At("in", "깨짐.zip"), bytes);
        foreach (var n in (string[])["덜 받음.zip", "아님.zip", "깨짐.zip"])
        {
            Extract(At("in", n)).End.Should().Be(ExtractEnd.Broken, n);
        }

        Directory.GetFileSystemEntries(At("out", "x")[..^2]).Should().BeEmpty();
    }

    /// <summary>예전 알집·Windows가 만든 ZIP은 한글 이름을 CP949로 적고 표시를 남기지 않는다.</summary>
    /// <summary>적힌 크기를 더하면 넘치는 ZIP: 처리하지 못한 오류가 아니라 "망가진 파일"로 알린다 (2027-01-01 정기 점검).</summary>
    [Fact]
    public void Impossible_sizes_are_reported_as_broken()
    {
        var archive = At("in", "크기.zip");
        using (var w = new BinaryWriter(File.Create(archive)))
        {
            for (var i = 0; i < 2; i++)
            {
                w.Write(0x02014b50u); // 가운데 목록: 크기는 ZIP64 칸에 long 최댓값
                w.Write([45, 0, 45, 0, 0, 0, 8, 0, 0, 0, 0x21, 0, 0, 0, 0, 0]);
                w.Write(0u);
                w.Write(uint.MaxValue);
                w.Write((ushort)1);
                w.Write((ushort)12);
                w.Write(new byte[14]);
                w.Write((byte)('a' + i));
                w.Write((ushort)1);
                w.Write((ushort)8);
                w.Write(long.MaxValue);
            }

            var size = (uint)w.BaseStream.Position;
            w.Write(0x06054b50u);
            w.Write(0u);
            w.Write((ushort)2);
            w.Write((ushort)2);
            w.Write(size);
            w.Write(0u);
            w.Write((ushort)0);
        }

        var (info, problem) = Extractor.Look(archive, null, CancellationToken.None, SevenZa);
        info.Should().BeNull();
        problem!.End.Should().Be(ExtractEnd.Broken);
    }

    [Fact]
    public void Old_korean_names_are_read()
    {
        var names = new ParallelUnzip.NameEncoding(949);
        names.GetString(Encoding.UTF8.GetBytes("보고서.txt")).Should().Be("보고서.txt");
        names.GetString(Encoding.GetEncoding(949).GetBytes("보고서 최종.txt")).Should().Be("보고서 최종.txt");
    }

    [Fact]
    public void Tarball_opens_and_links_are_left_out()
    {
        var path = At("in", "source.tar.gz");
        using (var gz = new GZipStream(File.Create(path), CompressionLevel.Fastest))
        using (var tar = new TarWriter(gz))
        {
            tar.WriteEntry(new PaxTarEntry(TarEntryType.RegularFile, "src/한글.txt") { DataStream = new MemoryStream("hi"u8.ToArray()) });
            tar.WriteEntry(new PaxTarEntry(TarEntryType.SymbolicLink, "src/link") { LinkName = "/etc" });
            tar.WriteEntry(new PaxTarEntry(TarEntryType.RegularFile, "src/link/passwd") { DataStream = new MemoryStream("hi"u8.ToArray()) });
            tar.WriteEntry(new PaxTarEntry(TarEntryType.RegularFile, "../out.txt") { DataStream = new MemoryStream("hi"u8.ToArray()) });
        }

        var r = Extract(path);
        r.End.Should().Be(ExtractEnd.Done, r.Error);
        r.Output.Should().Be(Path.Combine(_root, "out", "src"));
        Directory.GetFiles(r.Output!, "*", SearchOption.AllDirectories).Should().HaveCount(2);
        NothingLeft();
    }

    [Fact]
    public void Stopping_removes_what_was_extracted()
    {
        MakeFiles();
        var zip = Pack("a.zip");
        using var cts = new CancellationTokenSource();
        var info = Extractor.Look(zip, null, CancellationToken.None, SevenZa).Info!;
        var r = Extractor.Run(info, At("out", "x")[..^2], null, 2, p =>
        {
            if (p.Files > 20)
            {
                cts.Cancel();
            }
        }, cts.Token, SevenZa);
        r.End.Should().Be(ExtractEnd.Stopped);
        Directory.GetFileSystemEntries(Path.Combine(_root, "out")).Should().BeEmpty();
        File.Exists(zip).Should().BeTrue();
    }

    [Theory]
    [InlineData("a.zip", true, "a")]
    [InlineData("a.b.ZIP", true, "a.b")]
    [InlineData("a.7z.001", true, "a")]
    [InlineData("a.7z.012", true, "a")]
    [InlineData("소스.tar.gz", true, "소스")]
    [InlineData("a.tgz", true, "a")]
    [InlineData("a.rar", true, "a")]
    [InlineData("a.part2.rar", true, "a")]
    [InlineData("a.r00", true, "a")]
    [InlineData("a.ALZ", true, "a")]
    [InlineData("a.a01", true, "a")]
    [InlineData("a.vol3.egg", true, "a")]
    [InlineData(".part1.rar", false, null)]
    [InlineData("a.001", false, null)]
    [InlineData("a.docx", false, null)]
    [InlineData(".zip", false, null)]
    public void Archives_are_known_by_name(string name, bool known, string? folder)
    {
        Extractor.IsArchive(name).Should().Be(known);
        if (known)
        {
            Extractor.NameOf(name).Should().Be(folder);
        }
    }

    [Theory]
    [InlineData("a.part2.rar", "a.part1.rar")]
    [InlineData("a.part012.rar", "a.part001.rar")]
    [InlineData("a.r05", "a.rar")]
    [InlineData("a.a00", "a.alz")]
    [InlineData("a.vol2.egg", "a.vol1.egg")]
    public void Later_parts_lead_to_the_first(string later, string first)
    {
        Extractor.IsLaterPart(later).Should().BeTrue();
        Extractor.FirstPart(later).Should().Be(first);
        Extractor.IsLaterPart(first).Should().BeFalse();
        Extractor.FirstPart(first).Should().Be(first);
    }

    /// <summary>rar, alz, egg (사용자 2026-12-25 "Rar alz egg 압축 세개 파일 압축 풀게 해줄 수 없어?"). 도우미 자체의 시험은 engine/foldy-unpack/tests.</summary>
    [Theory]
    [InlineData("rar4.rar", null)]
    [InlineData("rar5.rar", null)]
    [InlineData("rar5-password.rar", "암호 1234")]
    [InlineData("rar5-solid-names.rar", "암호 1234")]
    [InlineData("plain.alz", null)]
    [InlineData("password.alz", "암호 1234")]
    [InlineData("deflate.egg", null)]
    [InlineData("aes.egg", "암호 1234")]
    public void Rar_alz_and_egg_open(string name, string? password)
    {
        Directory.CreateDirectory(Path.Combine(_root, "out"));
        var archive = Sample(name);
        if (password is not null)
        {
            LookWithHelper(archive, null).Info!.Encrypted.Should().BeTrue();
            (LookWithHelper(archive, "틀린 암호") is var (seen, problem) && seen is null ? problem! : UnpackWithHelper(seen!, "틀린 암호")).End.Should().Be(ExtractEnd.Password);
            NothingLeft();
        }

        var info = LookWithHelper(archive, password).Info!;
        info.Files.Should().Be(4);
        info.Runnable.Should().Equal("실행.exe");
        var r = UnpackWithHelper(info, password);
        r.End.Should().Be(ExtractEnd.Done, r.Error);
        r.Output.Should().Be(Path.Combine(_root, "out", "자료"));
        File.ReadAllText(Path.Combine(r.Output!, "보고서.txt")).Should().Be("내용입니다");
        new FileInfo(Path.Combine(r.Output!, "큰 글.txt")).Length.Should().Be(139_890);
        Directory.GetFiles(r.Output!, "*", SearchOption.AllDirectories).Should().HaveCount(4);
        NothingLeft();
    }

    [Fact]
    public void Broken_rar_leaves_nothing()
    {
        var cut = At("in", "덜 받은 것.rar");
        var whole = File.ReadAllBytes(Sample("rar5.rar"));
        File.WriteAllBytes(cut, whole[..(whole.Length / 2)]);
        var (info, problem) = LookWithHelper(cut, null);
        (info is null ? problem! : UnpackWithHelper(info, null)).End.Should().Be(ExtractEnd.Broken);
        Directory.CreateDirectory(Path.Combine(_root, "out"));
        Directory.GetFileSystemEntries(Path.Combine(_root, "out")).Should().BeEmpty();
    }

    private static string Helper => Environment.GetEnvironmentVariable("FOLDY_TEST_UNPACK") ?? RepoFile(Path.Combine("engine", "target", "release", "foldy-unpack.exe"));

    private static string Sample(string name) => RepoFile(Path.Combine("engine", "foldy-unpack", "tests", "samples", name));

    private static (ArchiveInfo? Info, ExtractResult? Problem) LookWithHelper(string archive, string? password) =>
        Extractor.Look(archive, password, CancellationToken.None, SevenZa, Helper);

    private ExtractResult UnpackWithHelper(ArchiveInfo info, string? password) =>
        Extractor.Run(info, At("out", "x")[..^2], password, 2, null, CancellationToken.None, SevenZa, Helper);

    /// <summary>인터넷에서 받은 표시가 푼 파일에도 남아야 Windows가 실행 전에 경고한다.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("password")]
    public void Download_mark_is_kept(string? password)
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        MakeFiles(3);
        var archive = Pack(password is null ? "a.zip" : "a.7z", password);
        File.WriteAllText(archive + ":Zone.Identifier", "[ZoneTransfer]\r\nZoneId=3\r\n");
        var r = Extract(archive, password);
        r.End.Should().Be(ExtractEnd.Done, r.Error);
        File.ReadAllText(Path.Combine(r.Output!, "setup.exe:Zone.Identifier")).Should().Contain("ZoneId=3");
        File.GetLastWriteTimeUtc(Path.Combine(r.Output!, "setup.exe")).Year.Should().Be(2020);
    }

    /// <summary>읽기 전용 파일에도 받은 표시가 남아야 한다: 7-Zip은 읽기 전용까지 되살려서 표시를 적지 못할 수 있다 (1.33.1).</summary>
    [Fact]
    public void Download_mark_is_kept_on_read_only_files()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        MakeFiles(3);
        var exe = Path.Combine(_root, "src", "자료", "setup.exe");
        File.SetAttributes(exe, FileAttributes.ReadOnly);
        var archive = At("in", "읽기전용.7z");
        using (var p = Process.Start(new ProcessStartInfo(SevenZa, ["a", "-t7z", archive, Path.Combine(_root, "src", "자료")]) { CreateNoWindow = true, RedirectStandardOutput = true })!)
        {
            p.StandardOutput.ReadToEnd();
            p.WaitForExit();
            p.ExitCode.Should().Be(0);
        }

        File.SetAttributes(exe, FileAttributes.Normal);
        File.WriteAllText(archive + ":Zone.Identifier", "[ZoneTransfer]\r\nZoneId=3\r\n");
        var r = Extract(archive);
        r.End.Should().Be(ExtractEnd.Done, r.Error);
        var made = Path.Combine(r.Output!, "setup.exe");
        var attributes = File.GetAttributes(made);
        var marked = File.Exists(made + ":Zone.Identifier");
        var year = File.GetLastWriteTimeUtc(made).Year;
        File.SetAttributes(made, FileAttributes.Normal); // 시험 폴더를 지울 수 있게
        attributes.Should().HaveFlag(FileAttributes.ReadOnly, "풀어도 읽기 전용은 그대로여야 한다");
        marked.Should().BeTrue();
        year.Should().Be(2020);
    }

    /// <summary>받은 주소가 아주 길어 표시가 커도 "인터넷에서 받음"은 남는다.</summary>
    [Fact]
    public void Oversized_download_mark_still_marks_the_files()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        MakeFiles(3);
        var archive = Pack("긴 주소.zip");
        File.WriteAllText(archive + ":Zone.Identifier", "[ZoneTransfer]\r\nZoneId=3\r\nHostUrl=https://example.com/" + new string('a', 5000) + "\r\n");
        var r = Extract(archive);
        r.End.Should().Be(ExtractEnd.Done, r.Error);
        File.ReadAllText(Path.Combine(r.Output!, "setup.exe:Zone.Identifier")).Should().Contain("ZoneId=3");
    }

    private static void Add(ZipArchive z, string name, string text)
    {
        using var s = z.CreateEntry(name).Open();
        s.Write(Encoding.UTF8.GetBytes(text));
    }

    private static int SevenZip(string folder, params string[] args)
    {
        var psi = new ProcessStartInfo(SevenZa) { WorkingDirectory = folder, RedirectStandardOutput = true };
        foreach (var a in args)
        {
            psi.ArgumentList.Add(a);
        }

        using var p = Process.Start(psi)!;
        p.StandardOutput.ReadToEnd();
        p.WaitForExit();
        return p.ExitCode;
    }
}
