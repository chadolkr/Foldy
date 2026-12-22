using Foldy.Analysis;
using Foldy.Presentation.Analysis;

namespace Foldy.Presentation.Tests;

/// <summary>폴더 분석은 Oracle 백업(.dmp)이나 데이터베이스가 든 임시 폴더를 지우자고 하지 않는다 (사용자 2026-12-22).</summary>
public class SafeSuggestionTests
{
    [Fact]
    public void Only_real_crash_dumps_and_plain_temp_folders_are_suggested()
    {
        var dir = Directory.CreateTempSubdirectory("foldy-sug-").FullName;
        try
        {
            string Make(string rel, string text)
            {
                var p = Path.Combine([dir, .. rel.Split('/')]);
                Directory.CreateDirectory(Path.GetDirectoryName(p)!);
                File.WriteAllText(p, text);
                return p;
            }

            bool Safe(string kind, string rule, string path) => AnalysisTabViewModel.IsSafeToSuggest(new CandidateRow(1, kind, 1, null, 1, rule, "", path, null));
            Safe("file", "crash-dumps", Make("a/app.dmp", "MDMP1234")).Should().BeTrue();
            Safe("file", "crash-dumps", Make("a/expdat.dmp", "\u0003\u0001EXPORT:V19")).Should().BeFalse();
            Make("t1/temp/a.txt", "a");
            Make("t2/temp/deep/undotbs01.dbf", "x");
            Safe("dir", "temp-named", Path.Combine(dir, "t1", "temp")).Should().BeTrue();
            Safe("dir", "temp-named", Path.Combine(dir, "t2", "temp")).Should().BeFalse();
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }
}
