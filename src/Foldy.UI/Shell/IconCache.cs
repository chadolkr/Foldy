using System.Collections.Concurrent;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Foldy.Core.FileSystem;
using Foldy.Platform.Shell;
using Foldy.Platform.SystemInfo;
using Foldy.Presentation.Files;

namespace Foldy.UI.Shell;

/// <summary>
/// 목록 아이콘 캐시 (설계서 5.4 IconService).
/// <list type="bullet">
/// <item>확장자별 아이콘은 SHGFI_USEFILEATTRIBUTES로 디스크 접근 없이 즉시 (UI 스레드에서 처음 한 번만).</item>
/// <item>exe·lnk·ico처럼 파일마다 다른 아이콘은 로컬 고정 드라이브에서만, 보이는 행만 백그라운드 STA에서 만든 뒤 다시 그린다.</item>
/// <item>결과는 Freeze한 BitmapSource.</item>
/// </list>
/// </summary>
public sealed class IconCache
{
    private readonly Dictionary<string, ImageSource?> _byExt = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, ImageSource?> _byFile = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, byte> _pending = new(StringComparer.OrdinalIgnoreCase);
    private readonly BlockingQueue _queue;
    private readonly Dictionary<ImageSource, ImageSource> _cloud = [];
    private ImageSource? _folder;
    private ImageSource? _managed;
    private ImageSource? _lock;
    private ImageSource? _vault;

    public IconCache()
    {
        _queue = new BlockingQueue(this);
    }

    /// <summary>파일별 아이콘이 도착했을 때 (UI 스레드에서 발생).</summary>
    public event Action? IconsUpdated;

    public ImageSource? Get(object o)
    {
        if (o is not FileItem item)
        {
            return null;
        }

        return item.IsOnlineOnly || (item.IsFolder && OneDriveFolders.IsRoot(item.FullPath)) ? WithCloud(Plain(item)) : Plain(item);
    }

    /// <summary>왼쪽 아래에 작은 구름을 붙인 아이콘: 온라인에만 있는 파일, OneDrive 폴더. 같은 아이콘은 한 번만 만든다.</summary>
    private ImageSource? WithCloud(ImageSource? icon)
    {
        if (icon is null)
        {
            return null;
        }

        if (!_cloud.TryGetValue(icon, out var img))
        {
            _cloud[icon] = img = DrawCloud(icon);
        }

        return img;
    }

    private ImageSource? Plain(FileItem item)
    {

        if (item.IsFolder)
        {
            _folder ??= Load(ShellInfo.GenericIcon("", isFolder: true));
            // 관리 방식을 정한 폴더(.foldy.md가 있는 맨 위 폴더)만 작은 표시를 붙인다. 하위 폴더는 그대로.
            return Foldy.Core.Managed.ManagedFolders.IsRoot(item.FullPath) ? _managed ??= Mark(_folder) : _folder;
        }

        var ext = item.Extension;
        if (ext.Equals(".foldylock", StringComparison.OrdinalIgnoreCase) || ext.Equals(".foldyvault", StringComparison.OrdinalIgnoreCase))
        {
            // 잠긴 파일·금고: 자물쇠 / 금고 표시 (탐색기 연결이 없어도 Foldy에서는 늘 보이게)
            var vault = ext.Equals(".foldyvault", StringComparison.OrdinalIgnoreCase);
            return vault ? _vault ??= Glyph('') : _lock ??= Glyph('');
        }

        if (ShellInfo.PerFileIconExtensions.Contains(ext) && IsLocalFixed(item.FullPath))
        {
            if (_byFile.TryGetValue(item.FullPath, out var img))
            {
                return img ?? Generic(ext);
            }

            if (_pending.TryAdd(item.FullPath, 0))
            {
                _queue.Add(item.FullPath);
            }
        }

        return Generic(ext);
    }

    private ImageSource? Generic(string ext)
    {
        if (!_byExt.TryGetValue(ext, out var img))
        {
            img = Load(ShellInfo.GenericIcon(ext, isFolder: false));
            _byExt[ext] = img;
        }

        return img;
    }

    private static bool IsLocalFixed(string path) =>
        path.Length > 2 && path[1] == ':' && Drives.TypeOf(path[..3]) == NativeDriveType.Fixed && !CloudVolumes.IsCloudPath(path) && !Foldy.Presentation.Services.DriveSpeedTracker.Shared.IsSlow(path);

    /// <summary>Segoe Fluent Icons 글리프 하나를 강조색 16px 아이콘으로.</summary>
    private static RenderTargetBitmap Glyph(char glyph)
    {
        const int size = 16;
        var accent = Application.Current?.TryFindResource("Brush.Accent") as Brush ?? Brushes.DarkOrange;
        var font = new Typeface(new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
        var text = new FormattedText(glyph.ToString(), System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, font, 14, accent, 1.0);
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            dc.DrawText(text, new Point((size - text.Width) / 2, (size - text.Height) / 2));
        }

        var bmp = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(dv);
        bmp.Freeze();
        return bmp;
    }

    /// <summary>파란 구름에 흰 테두리: 밝은 화면·어두운 화면 어디서나 보이게. 화면 배율이 커도 또렷하게 크게 그려 둔다.</summary>
    internal static BitmapSource DrawCloud(ImageSource icon)
    {
        const double size = 16;
        const int scale = 3;
        var cloud = Geometry.Parse("M2.6,15 A2.3,2.3 0 0 1 2.5,10.4 A3,3 0 0 1 8.1,9.6 A2.7,2.7 0 0 1 8.6,15 Z");
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            dc.DrawImage(icon, new Rect(0, 0, size, size));
            var edge = new Pen(Brushes.White, 1.6) { LineJoin = PenLineJoin.Round };
            dc.DrawGeometry(null, edge, cloud);
            dc.DrawGeometry(new SolidColorBrush(Color.FromRgb(0x0F, 0x6C, 0xBD)), null, cloud);
        }

        var bmp = new RenderTargetBitmap((int)size * scale, (int)size * scale, 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        bmp.Render(dv);
        bmp.Freeze();
        return bmp;
    }

    /// <summary>폴더 아이콘 오른쪽 아래에 강조색 점(관리 폴더 표시).</summary>
    private static RenderTargetBitmap? Mark(ImageSource? folder)
    {
        if (folder is null)
        {
            return null;
        }

        var w = folder.Width;
        var h = folder.Height;
        var dv = new System.Windows.Media.DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            dc.DrawImage(folder, new Rect(0, 0, w, h));
            var r = Math.Max(3, w * 0.22);
            var accent = Application.Current?.TryFindResource("Brush.Accent") as Brush ?? Brushes.DarkOrange;
            dc.DrawEllipse(accent, new Pen(Brushes.White, Math.Max(1, w / 16)), new Point(w - r, h - r), r, r);
        }

        var bmp = new RenderTargetBitmap((int)Math.Ceiling(w), (int)Math.Ceiling(h), 96, 96, PixelFormats.Pbgra32);
        bmp.Render(dv);
        bmp.Freeze();
        return bmp;
    }

    private static BitmapSource? Load(IntPtr hIcon)
    {
        if (hIcon == IntPtr.Zero)
        {
            return null;
        }

        try
        {
            var bmp = System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(hIcon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            bmp.Freeze();
            return bmp;
        }
        catch (Exception ex) when (ex is ArgumentException or System.Runtime.InteropServices.COMException)
        {
            return null;
        }
        finally
        {
            ShellInfo.DestroyIcon(hIcon);
        }
    }

    /// <summary>파일별 아이콘 전용 STA 스레드 하나 (셸 COM 객체는 만든 스레드 밖으로 내보내지 않는다).</summary>
    private sealed class BlockingQueue
    {
        private readonly System.Collections.Concurrent.BlockingCollection<string> _items = new(new ConcurrentStack<string>());
        private readonly IconCache _owner;
        private readonly Dispatcher _ui = Application.Current?.Dispatcher ?? Dispatcher.CurrentDispatcher;
        private int _scheduled;

        public BlockingQueue(IconCache owner)
        {
            _owner = owner;
            var t = new Thread(Loop) { IsBackground = true, Name = "ShellSta Icons", Priority = ThreadPriority.BelowNormal };
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
        }

        public void Add(string path) => _items.Add(path);

        private void Loop()
        {
            foreach (var path in _items.GetConsumingEnumerable())
            {
                // 온라인에만 있는 파일은 아이콘을 꺼내려면 내려받아야 하므로 종류 아이콘을 쓴다
                var img = Foldy.Platform.Imaging.CloudFileGuard.MustNotReadContent(path) ? null : Load(ShellInfo.FileIcon(path));
                _owner._byFile[path] = img;
                _owner._pending.TryRemove(path, out _);
                if (Interlocked.Exchange(ref _scheduled, 1) == 0)
                {
                    // 여러 아이콘을 한 번에 다시 그린다 (최대 초당 10회)
                    _ui.BeginInvoke(async () =>
                    {
                        await Task.Delay(100);
                        Interlocked.Exchange(ref _scheduled, 0);
                        _owner.IconsUpdated?.Invoke();
                    });
                }
            }
        }
    }
}
