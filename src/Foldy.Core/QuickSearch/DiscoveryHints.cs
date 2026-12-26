using Foldy.Core.Descriptions;
using Foldy.Core.Managed;
using Foldy.Core.Organize;
using Foldy.Core.Safety;

namespace Foldy.Core.QuickSearch;

/// <summary>처음 쓰는 사람에게 알맞은 순간에 한 번만 알려 줄 숨은 기능.</summary>
public enum DiscoveryRule
{
    None,

    /// <summary>두 창에 이름이 같은 폴더 → 두 창 비교·맞추기.</summary>
    Compare,

    /// <summary>node_modules·bin/obj 같은 다시 만들 수 있는 폴더 → 지워도 되는 폴더 찾기.</summary>
    Rebuildable,

    /// <summary>사진이 대부분인 폴더 → 이미지만 보기.</summary>
    Images,

    /// <summary>여러 종류의 파일이 한곳에 쌓인 폴더 → 폴더 정리 (사용자 2026-12-23).</summary>
    Tidy,

    /// <summary>"최종", "v2"처럼 고쳐 가며 저장한 파일이 여럿인 폴더 → 어느 것이 최종인지 폴더 설명에 적기 (사용자 2026-12-27).</summary>
    Describe,
}

/// <summary>
/// 기능 찾기 한 줄 제안 (사용자 2026-11-22 "좋은 기능이 있어도 처음 사용하는 사람은 기능이 어디 있는지 모른다").
/// 지금 보는 폴더(이미 불러온 목록)만 보고 고른다. 디스크를 더 읽지 않는다. 같은 제안은 평생 한 번만 띄운다(호출하는 쪽이 기억).
/// </summary>
public static partial class DiscoveryHints
{
    /// <summary>"이미지만 보기"를 권하는 사진 수.</summary>
    public const int MinImages = 30;

    /// <summary>사진이 파일 중 이 비율 이상일 때만.</summary>
    public const double ImageShare = 0.7;

    /// <summary>"폴더 정리"를 권하는 파일 수와 종류 수.</summary>
    public const int MinLoose = 40;
    public const int MinKinds = 3;

    /// <summary>"폴더 설명 적기"를 권하는, 이름에 "최종"·"v2"가 든 파일 수.</summary>
    public const int MinVersions = 3;

    /// <summary>
    /// 지금 폴더에 맞는 제안 하나 (없으면 None). 순서: 두 창 비교 → 지워도 되는 폴더 → 이미지만 보기 → 폴더 설명 → 폴더 정리.
    /// <paramref name="count"/>는 이미지 수(Images) 또는 파일 수(Tidy, Describe).
    /// </summary>
    public static DiscoveryRule Pick(string folder, IReadOnlyCollection<(string Name, bool IsFolder)> items, string? otherFolder,
        bool imagesOn, Func<string, bool> isImage, out int count)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(isImage);
        count = 0;
        if (!IsLocal(folder))
        {
            return DiscoveryRule.None;
        }

        if (otherFolder is not null && IsLocal(otherFolder) && SameName(folder, otherFolder))
        {
            return DiscoveryRule.Compare;
        }

        var folders = new HashSet<string>(items.Where(i => i.IsFolder).Select(i => i.Name), StringComparer.OrdinalIgnoreCase);
        if (folders.Contains("node_modules") || folders.Contains("__history") || (folders.Contains("bin") && folders.Contains("obj")))
        {
            return DiscoveryRule.Rebuildable;
        }

        if (!imagesOn)
        {
            var files = 0;
            var images = 0;
            foreach (var i in items)
            {
                if (i.IsFolder)
                {
                    continue;
                }

                files++;
                if (isImage(i.Name))
                {
                    images++;
                }
            }

            if (images >= MinImages && images >= ImageShare * files)
            {
                count = images;
                return DiscoveryRule.Images;
            }
        }

        if (VersionedFiles(items) is var versions and > 0)
        {
            count = versions;
            return DiscoveryRule.Describe;
        }

        if (MessyFiles(folder, items) is var loose and > 0)
        {
            count = loose;
            return DiscoveryRule.Tidy;
        }

        return DiscoveryRule.None;
    }

    /// <summary>"보고서_최종.docx", "logo_v2.ai"처럼 고쳐 가며 저장한 파일 수. 프로젝트 폴더이거나 적으면 0.</summary>
    private static int VersionedFiles(IReadOnlyCollection<(string Name, bool IsFolder)> items)
    {
        var n = items.Count(i => !i.IsFolder && VersionName().IsMatch(Path.GetFileNameWithoutExtension(i.Name))
            && FileTypeGroups.GroupOf(i.Name) is not (FileTypeGroups.Code or FileTypeGroups.Installers));
        return n >= MinVersions && !OrganizeScanner.HasProjectMarker(items.Select(i => i.Name)) ? n : 0;
    }

    [System.Text.RegularExpressions.GeneratedRegex(@"최종|수정본|최신본|(?<![a-z])final(?![a-z])|最終|最终|(?<![a-z0-9])v\d{1,2}(?![a-z0-9.])", System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant)]
    private static partial System.Text.RegularExpressions.Regex VersionName();

    /// <summary>
    /// 정리를 권할 만큼 쌓인 파일 수, 아니면 0. 프로젝트·데이터베이스·Windows 폴더처럼 정리하지 않는 곳, 이미 관리 방식을 정한 폴더, 드라이브 맨 위는 뺀다.
    /// 프로그램 폴더를 권하지 않게 코드·설치파일·모르는 종류는 세지 않는다.
    /// </summary>
    private static int MessyFiles(string folder, IReadOnlyCollection<(string Name, bool IsFolder)> items)
    {
        if (folder.TrimEnd('\\').Length <= 2 || items.Count < MinLoose)
        {
            return 0;
        }

        var groups = items.Where(i => !i.IsFolder).Select(i => FileTypeGroups.GroupOf(i.Name))
            .Where(g => g is not (FileTypeGroups.Other or FileTypeGroups.Code or FileTypeGroups.Installers)).ToList();
        return groups.Count >= MinLoose && groups.Distinct().Count() >= MinKinds
            && !items.Any(i => i.Name.Equals(ManagedFolders.FileName, StringComparison.OrdinalIgnoreCase))
            && !OrganizeScanner.HasProjectMarker(items.Select(i => i.Name))
            && !DataFileGuard.InDatabaseFolder(folder) && !items.Any(i => DataFileGuard.IsDatabaseFileName(i.Name))
            && !FolderDescriptionService.IsSystemFolder(folder)
            ? groups.Count
            : 0;
    }

    private static bool IsLocal(string p) => p.Length >= 3 && p[1] == ':' && char.IsAsciiLetter(p[0]);

    /// <summary>다른 곳에 있는 이름이 같은 폴더 (예: D:\사진 과 E:\백업\사진). 드라이브 맨 위는 빼고.</summary>
    private static bool SameName(string a, string b)
    {
        var x = a.TrimEnd('\\');
        var y = b.TrimEnd('\\');
        if (x.Length <= 2 || y.Length <= 2 || string.Equals(x, y, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return string.Equals(Path.GetFileName(x), Path.GetFileName(y), StringComparison.OrdinalIgnoreCase);
    }
}
