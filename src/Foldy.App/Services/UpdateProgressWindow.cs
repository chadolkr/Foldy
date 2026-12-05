using System.Diagnostics;
using System.IO;
using System.Text;

namespace Foldy.App.Services;

/// <summary>
/// [재시작하고 업데이트]를 누른 뒤 Foldy가 닫혀 있는 동안 보이는 작은 진행 창 (사용자 발견 2026-11-20:
/// "눌렀는데 아무것도 안 보여 언제 업데이트되는지 모르겠다"). 설치는 SYSTEM 서비스가 하므로 서비스는 화면을 띄울 수 없고,
/// Foldy 실행 파일은 설치 중에 바뀌므로 Foldy 자신도 떠 있을 수 없다. 그래서 Windows에 들어 있는 PowerShell로
/// 임시 폴더에서 작은 창을 띄워, 서비스의 업데이트 기록(updater.log)을 읽어 같은 자리에 단계를 보여 준다.
/// 새 Foldy가 뜨면 저절로 닫힌다. 실패하거나 다른 Foldy 창 때문에 기다리면 쉬운 말로 알린다.
/// </summary>
internal static class UpdateProgressWindow
{
    public static string LogPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Foldy", "Updates", "updater.log");

    private static readonly object FramesGate = new();
    private static string? _framesKey;
    private static string? _framesReady;

    /// <summary>
    /// 연주·우진 농구 그림을 미리 그려 두기 시작한다 (새 버전이 준비됐을 때 부른다, UI 스레드).
    /// 예전에는 [업데이트]를 누른 순간 UI 스레드에서 400장 가까이 그려 Foldy가 몇 초 멈춘 뒤에야 닫혔다
    /// (사용자 2026-12-05 "업데이트가 너무 오래 걸린다"). 이제 낮은 우선순위 STA 스레드에서 미리 그리고, 누를 때는 기다리지 않는다.
    /// 같은 테마·언어·버전이면 한 번만 그린다. 실패해도 업데이트에는 영향이 없다 (글자만 보인다).
    /// </summary>
    public static void PrepareFrames()
    {
        try
        {
            var palette = Foldy.UI.Mascot.MascotPalette.Resolve(System.Windows.Application.Current?.MainWindow, retro: false);
            var key = FramesKey(palette);
            var layup = Foldy.UI.Mascot.MascotView.SceneCatalog.Get(Foldy.Presentation.Mascot.MascotScene.Layup).LoopSeconds; // 장면 목록은 UI 스레드에서 읽어 넘긴다
            lock (FramesGate)
            {
                if (_framesKey == key)
                {
                    return;
                }

                _framesKey = key;
                _framesReady = null;
            }

            var root = Path.Combine(Path.GetTempPath(), "Foldy");
            var dir = Path.Combine(root, "update-anim-" + key);
            if (File.Exists(Path.Combine(dir, ReadyMark)))
            {
                MarkReady(key, dir);
                return;
            }

            var thread = new Thread(() =>
            {
                try
                {
                    var sw = Stopwatch.StartNew();
                    RenderInto(dir, palette, layup);
                    foreach (var old in Directory.EnumerateDirectories(root, "update-anim*"))
                    {
                        if (!string.Equals(old, dir, StringComparison.OrdinalIgnoreCase))
                        {
                            TryDeleteDir(old);
                        }
                    }

                    MarkReady(key, dir);
                    Serilog.Log.Information("업데이트 진행 창 그림을 미리 그림: {Ms} ms", sw.ElapsedMilliseconds);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
                {
                    Serilog.Log.Warning(ex, "업데이트 진행 창 그림을 만들지 못함 (글자만 보임)");
                }
                finally
                {
                    System.Windows.Threading.Dispatcher.CurrentDispatcher.InvokeShutdown();
                }
            })
            {
                IsBackground = true,
                Priority = ThreadPriority.BelowNormal,
                Name = "Foldy update frames",
            };
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException or OutOfMemoryException)
        {
            Serilog.Log.Warning(ex, "업데이트 진행 창 그림 준비를 시작하지 못함");
        }
    }

    /// <summary>미리 그려 둔 그림 폴더. 아직 그리는 중이거나 없으면 null (기다리지 않는다: 진행 창은 글자만).</summary>
    public static string? PreparedFrames()
    {
        PrepareFrames(); // 테마를 바꿨으면 새로 그리기 시작 (이번에는 글자만)
        lock (FramesGate)
        {
            return _framesReady;
        }
    }

    /// <summary>다 그릴 때까지 기다린다 (화면 점검용).</summary>
    public static string? WaitForFrames(TimeSpan timeout)
    {
        var until = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < until)
        {
            if (PreparedFrames() is { } dir)
            {
                return dir;
            }

            Thread.Sleep(100);
        }

        return null;
    }

    private const string ReadyMark = "ready";

    private static void MarkReady(string key, string dir)
    {
        lock (FramesGate)
        {
            if (_framesKey == key)
            {
                _framesReady = dir;
            }
        }
    }

    private static string FramesKey(Foldy.UI.Mascot.MascotPalette p)
    {
        var app = typeof(UpdateProgressWindow).Assembly.GetName().Version?.ToString() ?? "0";
        var text = string.Join('|', app, Foldy.Core.Localization.Loc.Current, p.Body, p.Accent, p.Text, p.TextSecondary, p.Surface, p.Border, p.Metal, p.MetalDark, p.Error, p.Done);
        return Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..12];
    }

    private static void TryDeleteDir(string dir)
    {
        try
        {
            Directory.Delete(dir, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // 진행 창이 아직 읽고 있을 수 있다: 다음에 지운다
        }
    }

    /// <summary>
    /// 그림 파일로 그린다 (STA 스레드에서). 설치하는 동안: 코트에서 드리블 기술과 패스(반복).
    /// 끝날 때: 연주의 패스를 받은 우진이 레이업 2점슛 → 하이파이브(한 번). 다 그린 뒤에 표시 파일을 둔다.
    /// </summary>
    private static void RenderInto(string dir, Foldy.UI.Mascot.MascotPalette palette, double layupSeconds)
    {
        if (Directory.Exists(dir))
        {
            Directory.Delete(dir, recursive: true);
        }

        Directory.CreateDirectory(dir);
        var painter = new Foldy.UI.Mascot.MascotPainter(palette);
        const double width = 300, scale = 1.5;
        void Render(string prefix, Foldy.Presentation.Mascot.MascotScene scene, Foldy.Presentation.Mascot.MascotFinish finish, int frames, double seconds, double progress = 1)
        {
            var frame = new Foldy.Presentation.Mascot.MascotFrame(scene, 1, Foldy.Presentation.Mascot.MascotBubble.None, Foldy.Presentation.Mascot.TossOutcome.None, progress, Foldy.Presentation.Mascot.MascotPhase.None, false, 4, finish);
            for (var i = 0; i < frames; i++)
            {
                var t = seconds * i / frames;
                var bmp = Foldy.UI.Mascot.MascotBitmap.RenderVector(painter, width, frame, Math.Clamp(t / seconds, 0, 1), t, scale);
                var enc = new System.Windows.Media.Imaging.PngBitmapEncoder();
                enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));
                using var fs = File.Create(Path.Combine(dir, $"{prefix}_{i:000}.png"));
                enc.Save(fs);
            }
        }

        // 설치하는 동안: 드리블 기술 15가지(크로스오버·유로 스텝·스텝백·노룩 패스…)를 한 바퀴 다 (같은 동작이 거의 다시 나오지 않게, 0.1초마다 한 장).
        // 한 바퀴 시간에 딱 맞춰 그려서 다시 처음으로 이어져도 끊기지 않는다 (사용자: "같은 동작이 반복돼서 지루하다")
        var loop = Foldy.Presentation.Mascot.PlayPlan.Create(4, Foldy.Presentation.Mascot.PlaySet.All).TotalDuration;
        Render("work", Foldy.Presentation.Mascot.MascotScene.Dribble, Foldy.Presentation.Mascot.MascotFinish.Dunk, (int)Math.Round(loop * 10), loop, progress: -1);
        // 끝: 연주의 패스를 받은 우진이 레이업 2점슛 → 하이파이브 (사용자 요청)
        Render("done", Foldy.Presentation.Mascot.MascotScene.Layup, Foldy.Presentation.Mascot.MascotFinish.Dunk, 40, Math.Max(1.5, layupSeconds));
        File.WriteAllText(Path.Combine(dir, ReadyMark), "");
    }

    /// <summary>진행 창을 띄운다. 실패해도 업데이트에는 영향이 없다 (창만 안 보인다).</summary>
    /// <param name="direct">
    /// 서비스 없이 관리자 확인으로 설치할 때(회사망처럼 Foldy가 직접 받은 업데이트): 읽을 서비스 기록이 없으므로
    /// Foldy가 꺼지면 "설치하고 있어요"로 바꾸고, 새로 뜬 Foldy의 버전을 보고 됐는지 안 됐는지 알린다 (사용자 2026-11-25 "농구하는 화면이 안나온다").
    /// </param>
    /// <param name="installer">
    /// 설치 스크립트의 프로세스 ID (직접 설치일 때, 없으면 0). 이것이 끝났는데 새 Foldy가 안 뜨면 진행 창이 Foldy를 직접 열고,
    /// Foldy.exe가 아예 없으면 다시 설치하는 길을 알린다 (2026-11-30 제보: "Foldy.exe를 찾을 수 없다" 뒤 연주·우진만 계속 뛰던 일).
    /// </param>
    public static void Show(string version, string? animDir = null, bool direct = false, int installer = 0)
    {
        // Foldy 테마 색 그대로 (밝게·어둡게·레트로, 강조색). 사용자: "확인 창·진행 창 디자인이 본 프로그램과 다르다"
        string Hex(string key, string fallback) =>
            System.Windows.Application.Current?.TryFindResource(key) is System.Windows.Media.SolidColorBrush b
                ? $"#{b.Color.R:X2}{b.Color.G:X2}{b.Color.B:X2}" : fallback;
        var bg = Hex("Brush.Window", "#FFFFFF");
        var colors = new[]
        {
            "-Bg", bg, "-Surface", Hex("Brush.Surface", "#F7F7F8"), "-Fg", Hex("Brush.Text", "#1C1C1F"), "-Fg2", Hex("Brush.TextSecondary", "#6B6B73"),
            "-Accent", Hex("Brush.Accent", "#F28C1B"), "-AccentText", Hex("Brush.AccentText", "#FFFFFF"), "-Border", Hex("Brush.Border", "#CFCFD4"),
            "-Dark", IsDark(bg) ? "1" : "0",
        };
        try
        {
            var dir = Path.Combine(Path.GetTempPath(), "Foldy");
            Directory.CreateDirectory(dir);
            var script = Path.Combine(dir, "update-progress.ps1");
            // Windows PowerShell 5.1은 BOM이 없으면 한글을 ANSI로 읽는다
            File.WriteAllText(script, LocalizedScript(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
            var since = DateTimeOffset.UtcNow.ToUnixTimeSeconds() - 5;
            var psi = new ProcessStartInfo("powershell.exe")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            foreach (var a in (string[])["-NoProfile", "-ExecutionPolicy", "Bypass", "-WindowStyle", "Hidden", "-File", script, "-Direct", direct ? "1" : "0", "-Installer", installer.ToString(System.Globalization.CultureInfo.InvariantCulture), "-Version", version, "-Log", LogPath, "-Since", since.ToString(System.Globalization.CultureInfo.InvariantCulture), "-OldPid", Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture), "-Exe", Environment.ProcessPath ?? "", "-Anim", animDir ?? "", .. colors])
            {
                psi.ArgumentList.Add(a);
            }

            Process.Start(psi)?.Dispose();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            Serilog.Log.Warning(ex, "업데이트 진행 창을 띄우지 못함");
        }
    }

    private static bool IsDark(string hex)
    {
        var c = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(hex);
        return (0.299 * c.R) + (0.587 * c.G) + (0.114 * c.B) < 128;
    }

    /// <summary>업데이트 기록 한 줄을 화면 문구로 (테스트용으로 C#에도 같은 규칙을 둔다). null이면 바꾸지 않음.</summary>
    public static (string Text, bool Done, bool Failed)? Describe(string line)
    {
        if (line.Contains("설치 실패", StringComparison.Ordinal) || line.Contains("검증 실패", StringComparison.Ordinal) || line.Contains("설치 후에도 버전이", StringComparison.Ordinal)) // i18n:skip (서비스 기록의 표시 말)
        {
            return (Foldy.Core.Localization.Loc.T("up.failed"), true, true);
        }

        if (line.Contains("끝나지 않아 설치를 미룸", StringComparison.Ordinal)) // i18n:skip (서비스 기록의 표시 말)
        {
            return (Foldy.Core.Localization.Loc.T("up.waitOther"), false, false);
        }

        if (line.Contains("설치 시작", StringComparison.Ordinal)) // i18n:skip (서비스 기록의 표시 말)
        {
            return (Foldy.Core.Localization.Loc.T("up.installing"), false, false);
        }

        if (line.Contains("설치 완료", StringComparison.Ordinal)) // i18n:skip (서비스 기록의 표시 말)
        {
            return (Foldy.Core.Localization.Loc.T("up.installed"), false, false);
        }

        if (line.Contains("다시 띄움", StringComparison.Ordinal) || line.Contains("정상 시작", StringComparison.Ordinal)) // i18n:skip (서비스 기록의 표시 말)
        {
            return (Foldy.Core.Localization.Loc.T("up.done"), true, false);
        }

        return null;
    }

    /// <summary>
    /// 진행 창 스크립트를 앱 언어로: 화면 문구만 바꾸고, 서비스 기록(updater.log)에서 찾는 한국어 표시 말은 그대로 둔다.
    /// 바꾼 글은 PowerShell 작은따옴표 문자열로 넣는다 ($·`를 그대로 두기 위해, '는 ''로).
    /// </summary>
    internal static string LocalizedScript()
    {
        var s = Script;
        foreach (var (ko, key) in ScriptTexts)
        {
            s = s.Replace("\"" + ko + "\"", "'" + Foldy.Core.Localization.Loc.T(key).Replace("'", "''", StringComparison.Ordinal) + "'", StringComparison.Ordinal);
        }

        return s.Replace("\"Foldy를 $Version 버전으로 업데이트하고 있어요\"", "('" + Foldy.Core.Localization.Loc.T("up.heading").Replace("'", "''", StringComparison.Ordinal) + "' -f $Version)", StringComparison.Ordinal); // i18n:skip
    }

    private static readonly (string Ko, string Key)[] ScriptTexts =
    [
        ("Foldy 업데이트", "sw.upd.title"), // i18n:skip
        ("Foldy가 닫히기를 기다리는 중이에요… 끝나면 Foldy가 저절로 다시 열려요.", "up.waitClose"), // i18n:skip
        ("닫기", "cf.close"), // i18n:skip
        ("업데이트를 설치하지 못했어요. 지금 쓰던 버전은 그대로예요. Foldy를 다시 열고 [업데이트]를 한 번 더 눌러 주세요.", "up.failed"), // i18n:skip
        ("열려 있는 다른 Foldy 창이 닫히기를 기다리고 있어요. 다른 Foldy 창을 모두 닫아 주세요.", "up.waitOther"), // i18n:skip
        ("설치하고 있어요… 보통 1분 안에 끝나요.", "up.installing"), // i18n:skip
        ("설치가 끝났어요. Foldy를 다시 여는 중이에요…", "up.installed"), // i18n:skip
        ("다 됐어요! 새 Foldy가 열려요.", "up.doneOpen"), // i18n:skip
        ("생각보다 오래 걸리고 있어요. 다른 Foldy 창이 열려 있으면 닫아 주세요. 끝나면 Foldy를 열어 드릴게요.", "up.slow"), // i18n:skip
        ("업데이트를 마치지 못했어요. Foldy 프로그램 파일이 보이지 않아요. 보안 프로그램이 막았을 수 있어요. [설치 파일 받기]를 눌러 다시 설치해 주세요.", "up.missing"), // i18n:skip
        ("설치 파일 받기", "up.getInstaller"), // i18n:skip
    ];

    private const string Script = """
        param([string]$Version, [string]$Log, [long]$Since, [int]$OldPid, [string]$Exe = "", [string]$Anim = "",
              [string]$Bg = "#FFFFFF", [string]$Surface = "#F7F7F8", [string]$Fg = "#1C1C1F", [string]$Fg2 = "#6B6B73",
              [string]$Accent = "#F28C1B", [string]$AccentText = "#FFFFFF", [string]$Border = "#CFCFD4", [string]$Dark = "0", [string]$Direct = "0", [int]$Installer = 0)
        Add-Type -AssemblyName System.Windows.Forms
        Add-Type -AssemblyName System.Drawing
        Add-Type -Namespace FoldyUp -Name Dwm -MemberDefinition '[DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int s);'
        [System.Windows.Forms.Application]::EnableVisualStyles()
        function C([string]$h) { [System.Drawing.ColorTranslator]::FromHtml($h) }
        $f = New-Object System.Windows.Forms.Form
        $f.Text = "Foldy 업데이트"
        $f.BackColor = C $Bg; $f.ForeColor = C $Fg
        # 연주·우진 농구 그림 (Foldy가 닫히기 전에 그려 둔 것): 설치 중엔 드리블·패스, 끝나면 레이업 → 하이파이브
        $work = @(); $donePics = @()
        if ($Anim -and (Test-Path $Anim)) {
            # 그림은 경로만 모아 두고 보여 줄 때 한 장씩 읽는다 (수백 장이라 메모리를 아낀다)
            $work = @(Get-ChildItem -Path $Anim -Filter "work_*.png" | Sort-Object Name | ForEach-Object { $_.FullName })
            $donePics = @(Get-ChildItem -Path $Anim -Filter "done_*.png" | Sort-Object Name | ForEach-Object { $_.FullName })
        }
        $picH = 0
        function Show-Frame([string]$path) { $img = [System.Drawing.Image]::FromFile($path); $old = $pic.Image; $pic.Image = $img; if ($old) { $old.Dispose() } }
        if ($work.Count -gt 0) { $first = [System.Drawing.Image]::FromFile($work[0]); $picH = $first.Height + 8 }
        $f.ClientSize = New-Object System.Drawing.Size(520, (176 + $picH))
        $f.StartPosition = "CenterScreen"; $f.TopMost = $true
        $f.FormBorderStyle = "FixedDialog"; $f.MaximizeBox = $false; $f.MinimizeBox = $false
        $f.Font = New-Object System.Drawing.Font("Malgun Gothic", 12)
        # 어두운 테마면 제목줄도 어둡게 (Foldy 창과 같게)
        $f.Add_HandleCreated({ if ($Dark -eq "1") { $v = 1; [void][FoldyUp.Dwm]::DwmSetWindowAttribute($f.Handle, 20, [ref]$v, 4) } })
        $title = New-Object System.Windows.Forms.Label
        $title.Text = "Foldy를 $Version 버전으로 업데이트하고 있어요"
        $title.Font = New-Object System.Drawing.Font("Malgun Gothic", 14, [System.Drawing.FontStyle]::Bold)
        $title.ForeColor = C $Fg
        $title.SetBounds(24, 18, 472, 32)
        $msg = New-Object System.Windows.Forms.Label
        $msg.Text = "Foldy가 닫히기를 기다리는 중이에요… 끝나면 Foldy가 저절로 다시 열려요."
        $msg.ForeColor = C $Fg2
        $msg.SetBounds(24, 58 + $picH, 472, 52)
        # 진행 막대: Foldy 강조색으로 왔다 갔다 (Windows 기본 초록 막대 대신)
        $track = New-Object System.Windows.Forms.Panel
        $track.BackColor = C $Border; $track.SetBounds(24, 118 + $picH, 472, 6)
        $runner = New-Object System.Windows.Forms.Panel
        $runner.BackColor = C $Accent; $runner.SetBounds(0, 0, 120, 6)
        $track.Controls.Add($runner)
        $script:rx = 0; $script:rdir = 1
        $barTimer = New-Object System.Windows.Forms.Timer
        $barTimer.Interval = 30
        $barTimer.Add_Tick({
            $script:rx += 8 * $script:rdir
            if ($script:rx -gt (472 - 120)) { $script:rdir = -1 } elseif ($script:rx -lt 0) { $script:rdir = 1 }
            $runner.Left = $script:rx
        })
        $barTimer.Start()
        $close = New-Object System.Windows.Forms.Button
        $close.Text = "닫기"; $close.SetBounds(392, 132 + $picH, 104, 36); $close.Visible = $false
        $close.FlatStyle = "Flat"; $close.BackColor = C $Accent; $close.ForeColor = C $AccentText; $close.FlatAppearance.BorderSize = 0
        $close.Add_Click({ $f.Close() })
        # Foldy 파일이 없을 때: 소개 페이지의 설치 칸을 연다 (거기서 설치 파일을 받아 두 번 클릭)
        $getIt = New-Object System.Windows.Forms.Button
        $getIt.Text = "설치 파일 받기"; $getIt.SetBounds(200, 132 + $picH, 184, 36); $getIt.Visible = $false
        $getIt.FlatStyle = "Flat"; $getIt.BackColor = C $Surface; $getIt.ForeColor = C $Fg; $getIt.FlatAppearance.BorderColor = C $Border
        $getIt.Add_Click({ Start-Process "https://chadolkr.github.io/Foldy/#install" })
        $f.Controls.AddRange(@($title, $msg, $track, $close, $getIt))
        $pic = $null
        if ($work.Count -gt 0) {
            $pic = New-Object System.Windows.Forms.PictureBox
            $pic.SizeMode = "CenterImage"; $pic.SetBounds(24, 54, 472, $picH - 4); $pic.Image = $first; $pic.BackColor = C $Bg
            $f.Controls.Add($pic)
            $script:k = 0; $script:finishing = $false; $script:d = 0
            $animTimer = New-Object System.Windows.Forms.Timer  # $Anim(매개변수)와 이름이 겹치면 문자열이 된다
            $animTimer.Interval = 100
            $animTimer.Add_Tick({
                if ($script:finishing) {
                    if ($script:d -lt $donePics.Count) { Show-Frame $donePics[$script:d]; $script:d++ }
                    else { $animTimer.Stop(); $f.Close() }
                } else {
                    $script:k = ($script:k + 1) % $work.Count; Show-Frame $work[$script:k]
                }
            })
            $animTimer.Start()
        }
        $start = Get-Date
        $script:installedAt = $null; $script:slow = $false
        # 한 번 본 기록 줄은 다시 보지 않는다: 매초 같은 줄로 글을 되돌리면 "오래 걸려요" 안내가 바로 지워졌다 (2026-11-30)
        $script:seen = New-Object 'System.Collections.Generic.HashSet[string]'
        $script:closed = $false; $script:installerEnded = $null; $script:relaunched = $null
        $timer = New-Object System.Windows.Forms.Timer
        $timer.Interval = 1000
        $timer.Add_Tick({
            $done = $false; $failed = $false
            if ($Direct -eq "1") {
                # 관리자 확인으로 설치: Foldy가 꺼졌으면 설치하는 중
                if (-not $script:closed -and -not (Get-Process -Id $OldPid -ErrorAction SilentlyContinue)) { $script:closed = $true; $msg.Text = "설치하고 있어요… 보통 1분 안에 끝나요." }
                # 설치 스크립트가 끝났나 (ID를 모르면 3분 뒤 끝난 것으로 본다)
                if ($script:closed -and -not $script:installerEnded) {
                    if (($Installer -gt 0 -and -not (Get-Process -Id $Installer -ErrorAction SilentlyContinue)) -or ($Installer -le 0 -and ((Get-Date) - $start).TotalMinutes -gt 3)) { $script:installerEnded = Get-Date }
                }
            }
            elseif (Test-Path $Log) {
                $lines = Get-Content -Path $Log -Encoding UTF8 -Tail 40 -ErrorAction SilentlyContinue
                foreach ($l in $lines) {
                    $ts = 0L
                    $parts = $l.Split(' ', 2)
                    if ($parts.Count -lt 2 -or -not [long]::TryParse($parts[0], [ref]$ts) -or $ts -lt $Since) { continue }
                    if (-not $script:seen.Add($l)) { continue }
                    $t = $parts[1]
                    if ($t -match '설치 실패|검증 실패|설치 후에도 버전이') { $msg.Text = "업데이트를 설치하지 못했어요. 지금 쓰던 버전은 그대로예요. Foldy를 다시 열고 [업데이트]를 한 번 더 눌러 주세요."; $failed = $true }
                    elseif ($t -match '끝나지 않아 설치를 미룸') { $msg.Text = "열려 있는 다른 Foldy 창이 닫히기를 기다리고 있어요. 다른 Foldy 창을 모두 닫아 주세요." }
                    elseif ($t -match '설치 시작') { $msg.Text = "설치하고 있어요… 보통 1분 안에 끝나요." }
                    elseif ($t -match '설치 완료') { $msg.Text = "설치가 끝났어요. Foldy를 다시 여는 중이에요…"; if (-not $script:installedAt) { $script:installedAt = Get-Date } }
                    elseif ($t -match '다시 띄움|정상 시작') { $done = $true }
                }
            }
            # 새 Foldy가 떠 있으면 끝
            $new = Get-Process -Name Foldy -ErrorAction SilentlyContinue | Where-Object { $_.Id -ne $OldPid -and $_.StartTime -gt $start }
            # AI 앱이 띄운 창 없는 Foldy(--mcp)는 세지 않는다 (예전 버전이 잠깐 떠도 실패로 보지 않게)
            if ($Direct -eq "1") { $new = $new | Where-Object { $_.MainWindowHandle -ne 0 } }
            if ($new) {
                $done = $true
                if ($Direct -eq "1") {
                    # 설치가 안 되면 예전 Foldy가 다시 뜬다: 버전을 보고 알린다
                    $np = @($new)[0].Path
                    if ($np -and ((Get-Item -LiteralPath $np).VersionInfo.FileVersion -notlike "$Version*")) {
                        $done = $false; $failed = $true
                        $msg.Text = "업데이트를 설치하지 못했어요. 지금 쓰던 버전은 그대로예요. Foldy를 다시 열고 [업데이트]를 한 번 더 눌러 주세요."
                    }
                }
            }
            # 직접 설치가 끝났는데 새 Foldy가 안 뜬다: 15초 뒤 이 창이 직접 열고, Foldy.exe가 없으면 기다리지 않고 다시 설치하는 길을 알린다.
            # (2026-11-30 제보: 설치 뒤 Foldy.exe가 없어 "찾을 수 없습니다" 창이 뜨고, 이 창은 계속 "설치하고 있어요"였다)
            if (-not $done -and -not $failed -and $script:installerEnded) {
                $waited = ((Get-Date) - $script:installerEnded).TotalSeconds
                $cands = @(@($Exe, (Join-Path $env:ProgramFiles 'Foldy\Foldy.exe'), (Join-Path $env:LOCALAPPDATA 'Programs\Foldy\Foldy.exe')) | Where-Object { $_ -and (Test-Path -LiteralPath $_) })
                if ($cands.Count -eq 0 -and $waited -gt 5) {
                    $failed = $true; $getIt.Visible = $true
                    $msg.Text = "업데이트를 마치지 못했어요. Foldy 프로그램 파일이 보이지 않아요. 보안 프로그램이 막았을 수 있어요. [설치 파일 받기]를 눌러 다시 설치해 주세요."
                }
                elseif ($cands.Count -gt 0 -and $waited -gt 15 -and -not $script:relaunched) { Start-Process -FilePath $cands[0]; $script:relaunched = Get-Date }
                elseif ($script:relaunched -and ((Get-Date) - $script:relaunched).TotalSeconds -gt 60) {
                    $failed = $true
                    $msg.Text = "업데이트를 설치하지 못했어요. 지금 쓰던 버전은 그대로예요. Foldy를 다시 열고 [업데이트]를 한 번 더 눌러 주세요."
                }
            }
            # 설치는 끝났는데 15초가 지나도 Foldy가 안 뜨면 이 창이 직접 연다 (2026-11-21: 서비스가 다시 띄우지 않아 창이 계속 기다린 일)
            if (-not $done -and $script:installedAt -and ((Get-Date) - $script:installedAt).TotalSeconds -gt 15 -and $Exe -and (Test-Path $Exe)) {
                Start-Process -FilePath $Exe; $done = $true
            }
            if ($done) {
                $timer.Stop(); $msg.Text = "다 됐어요! 새 Foldy가 열려요."; $track.Visible = $false; $barTimer.Stop()
                if ($pic -and $donePics.Count -gt 0) { $script:finishing = $true } else { $f.Close() }  # 3점슛 → 하이파이브 뒤에 닫힘
                return
            }
            if ($failed) { $timer.Stop(); $track.Visible = $false; $barTimer.Stop(); $msg.Height = 72; $close.Visible = $true; if ($animTimer) { $animTimer.Stop() }; return }
            if (-not $script:slow -and ((Get-Date) - $start).TotalMinutes -gt 5) {
                # 계속 지켜본다: 설치가 끝나면 그래도 Foldy를 연다
                $script:slow = $true
                $msg.Text = "생각보다 오래 걸리고 있어요. 다른 Foldy 창이 열려 있으면 닫아 주세요. 끝나면 Foldy를 열어 드릴게요."
                $close.Visible = $true
            }
        })
        $timer.Start()
        [void]$f.ShowDialog()
        """;
}
