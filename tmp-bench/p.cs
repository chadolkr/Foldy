using System.Diagnostics; using System.IO.Compression; using System.Security.Cryptography; using System.Text; using Foldy.Core.Compress;
Console.OutputEncoding = Encoding.UTF8;
var root = Path.GetFullPath(args[0]); var sz = args[1]; var src = Path.Combine(root, "자료 1만 개"); var N = 10000;
Directory.CreateDirectory(src);
var rnd = new Random(7);
var words = Enumerable.Range(0, 4000).Select(_ => new string(Enumerable.Range(0, rnd.Next(2, 10)).Select(_ => (char)rnd.Next('a', 'z' + 1)).ToArray())).ToArray();
var sb = new StringBuilder(); while (sb.Length < 8 << 20) sb.Append(words[rnd.Next(4000)]).Append(' ');
var text = Encoding.ASCII.GetBytes(sb.ToString()); var noise = new byte[8 << 20]; rnd.NextBytes(noise);
var want = new Dictionary<string, string>(); long total = 0;
for (var i = 0; i < N; i++) {
    var len = (int)Math.Min(6 << 20, 18000 * Math.Exp(1.5 * Math.Sqrt(-2 * Math.Log(1 - rnd.NextDouble())) * Math.Cos(2 * Math.PI * rnd.NextDouble())));
    var photo = i % 5 < 2; var from = photo ? noise : text; var at = rnd.Next(from.Length - len);
    var rel = $"폴더 {i % 200:D3}/{(photo ? "사진" : "보고서")} {i}.{(photo ? "jpg" : "txt")}"; var p = Path.Combine(src, rel);
    Directory.CreateDirectory(Path.GetDirectoryName(p)); using (var f = File.Create(p)) f.Write(from, at, len);
    want[rel] = Convert.ToHexString(SHA256.HashData(from.AsSpan(at, len))); total += len;
}
Console.WriteLine($"@@ files={N} total={total / 1048576.0:F0}MB cores={Environment.ProcessorCount} {Environment.OSVersion}");
var sw = Stopwatch.StartNew(); var s = CompressScan.Scan([src]); Console.WriteLine($"@@ scan {sw.Elapsed.TotalSeconds:F2}s files={s.Files} unreadable={s.Unreadable.Count}");
_ = Compressor.Run(s, Path.Combine(root, "warm.zip"), null, 0, 4, null, default);
sw.Restart(); var t = CompressTuning.Measure(Path.GetTempPath(), Environment.ProcessorCount, x => Console.WriteLine($"@@  tune {(x.Big ? "big" : "small")} {x.Threads}: {x.Speed / 1e6:F0}MB/s"), default); Console.WriteLine($"@@ tuning {sw.Elapsed.TotalSeconds:F1}s {t}");
for (var round = 1; round <= 2; round++) {
    foreach (var n in new[] { 1, 2, 3, 4 }) Go($"zip x{n}", Path.Combine(root, "a.zip"), null, n);
    Go("7z+password x" + t.ThreadsFor(s), Path.Combine(root, "b.7z"), "시험 암호 1234", t.ThreadsFor(s));
    var o = Path.Combine(root, "net.zip"); File.Delete(o); sw.Restart(); ZipFile.CreateFromDirectory(src, o, CompressionLevel.Optimal, true, Encoding.UTF8); Console.WriteLine($"@@ r{round} one-core .NET zip {sw.Elapsed.TotalSeconds:F2}s {new FileInfo(o).Length / 1048576.0:F0}MB");
}
sw.Restart(); var bad = 0; var count = 0; using (var z = ZipFile.OpenRead(Path.Combine(root, "a.zip"))) foreach (var e in z.Entries) { using var st = e.Open(); count++; if (want[e.FullName[(e.FullName.IndexOf('/') + 1)..]] != Convert.ToHexString(SHA256.HashData(st))) bad++; }
Console.WriteLine($"@@ verify zip: {count} files, different {bad}, {sw.Elapsed.TotalSeconds:F1}s");
var outDir = Path.Combine(root, "out"); var psi = new ProcessStartInfo(sz) { RedirectStandardInput = true, RedirectStandardOutput = true, StandardInputEncoding = new UTF8Encoding(false) }; foreach (var a in new[] { "x", "-y", "-bso0", "-bsp0", "-sccUTF-8", "-o" + outDir, Path.Combine(root, "b.7z") }) psi.ArgumentList.Add(a);
using (var p = Process.Start(psi)) { p.StandardInput.Write("시험 암호 1234\n"); p.StandardInput.Close(); p.StandardOutput.ReadToEnd(); p.WaitForExit(); Console.WriteLine($"@@ 7z extract code={p.ExitCode}"); }
bad = want.Count(w => { var p = Path.Combine(outDir, "자료 1만 개", w.Key); return !File.Exists(p) || Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(p))) != w.Value; });
Console.WriteLine($"@@ verify 7z: {want.Count} files, different {bad}");
void Go(string name, string o, string pw, int n) { sw.Restart(); var r = Compressor.Run(s, o, pw, 0, n, null, default, sz); Console.WriteLine($"@@ {name} {r.End} {sw.Elapsed.TotalSeconds:F2}s {r.Packed / 1048576.0:F0}MB skipped={r.Skipped.Count} {r.Error}"); }
