using System.Security.AccessControl;
using System.Security.Principal;
using AwesomeAssertions;
using Foldy.Platform.Shell;

namespace Foldy.Platform.Tests;

/// <summary>
/// 시작 전에 관리자 권한이 필요한지 보기 (사용자 제보 2026-12-08). 파일을 바꾸지 않고 그 권한으로 열 수 있는지만 본다.
/// 시험은 지우기·넣기를 막는 거부 항목을 붙여 "액세스가 거부됨"을 만든다 (관리자 러너에서도 거부 항목은 막는다).
/// </summary>
public sealed class AdminNeedTests
{
    private static readonly SecurityIdentifier Me = WindowsIdentity.GetCurrent().User!;

    [Fact]
    public void Plain_files_in_temp_need_nothing_and_missing_files_are_not_a_permission_problem()
    {
        var dir = Path.Combine(Path.GetTempPath(), "foldy-admin-" + Guid.NewGuid().ToString("N"));
        var dest = Path.Combine(dir, "dest");
        Directory.CreateDirectory(dest);
        var file = Path.Combine(dir, "보고서.txt");
        File.WriteAllText(file, "x");
        try
        {
            AdminNeed.Check(FileOpKind.Recycle, [file]).Should().BeFalse();
            AdminNeed.Check(FileOpKind.Delete, [dest]).Should().BeFalse();
            AdminNeed.Check(FileOpKind.Move, [file], dest).Should().BeFalse();
            AdminNeed.Check(FileOpKind.Copy, [file, dest], dir).Should().BeFalse();
            AdminNeed.Check(FileOpKind.Recycle, [Path.Combine(dir, "없는 파일.txt")]).Should().BeFalse();
            AdminNeed.Check(FileOpKind.Rename, [file]).Should().BeFalse("이름 바꾸기는 Windows가 직접 묻는다");
            AdminNeed.Check(FileOpKind.Recycle, [@"\\server\share\a.txt"]).Should().BeFalse("네트워크는 관리자 권한으로 풀리지 않는다");
            File.Exists(file).Should().BeTrue("보기만 하고 바꾸지 않는다");
            Directory.GetFileSystemEntries(dest).Should().BeEmpty();
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void A_file_that_cannot_be_deleted_needs_admin_for_delete_and_move_but_not_copy()
    {
        var dir = new DirectoryInfo(Path.Combine(Path.GetTempPath(), "foldy-admin-" + Guid.NewGuid().ToString("N")));
        dir.Create();
        var file = new FileInfo(Path.Combine(dir.FullName, "잠긴.dll"));
        File.WriteAllText(file.FullName, "x");
        var dest = Directory.CreateDirectory(Path.Combine(dir.FullName, "dest")).FullName;
        var fileDeny = new FileSystemAccessRule(Me, FileSystemRights.Delete, AccessControlType.Deny);
        var dirDeny = new FileSystemAccessRule(Me, FileSystemRights.DeleteSubdirectoriesAndFiles, AccessControlType.Deny);
        Change(file, fileDeny, add: true);
        Change(dir, dirDeny, add: true);
        try
        {
            AdminNeed.Check(FileOpKind.Recycle, [file.FullName]).Should().BeTrue();
            AdminNeed.Check(FileOpKind.Delete, [file.FullName]).Should().BeTrue();
            AdminNeed.Check(FileOpKind.Move, [file.FullName], dest).Should().BeTrue();
            AdminNeed.Check(FileOpKind.Copy, [file.FullName], dest).Should().BeFalse("복사는 원본을 지우지 않는다");
        }
        finally
        {
            Change(dir, dirDeny, add: false);
            Change(file, fileDeny, add: false);
            dir.Delete(true);
        }
    }

    [Fact]
    public void A_folder_that_takes_no_new_files_needs_admin_for_copy_and_move_into_it()
    {
        var dir = Path.Combine(Path.GetTempPath(), "foldy-admin-" + Guid.NewGuid().ToString("N"));
        var dest = new DirectoryInfo(Path.Combine(dir, "Program Files 흉내"));
        dest.Create();
        var file = Path.Combine(dir, "a.txt");
        File.WriteAllText(file, "x");
        var deny = new FileSystemAccessRule(Me, FileSystemRights.CreateFiles | FileSystemRights.CreateDirectories, AccessControlType.Deny);
        Change(dest, deny, add: true);
        try
        {
            AdminNeed.Check(FileOpKind.Copy, [file], dest.FullName).Should().BeTrue();
            AdminNeed.Check(FileOpKind.Move, [file], dest.FullName).Should().BeTrue();
            AdminNeed.Check(FileOpKind.Recycle, [file]).Should().BeFalse();
        }
        finally
        {
            Change(dest, deny, add: false);
            Directory.Delete(dir, true);
        }
    }

    private static void Change(FileSystemInfo item, FileSystemAccessRule rule, bool add)
    {
        if (item is FileInfo f)
        {
            var acl = f.GetAccessControl();
            if (add)
            {
                acl.AddAccessRule(rule);
            }
            else
            {
                acl.RemoveAccessRule(rule);
            }

            f.SetAccessControl(acl);
        }
        else if (item is DirectoryInfo d)
        {
            var acl = d.GetAccessControl();
            if (add)
            {
                acl.AddAccessRule(rule);
            }
            else
            {
                acl.RemoveAccessRule(rule);
            }

            d.SetAccessControl(acl);
        }
    }
}
