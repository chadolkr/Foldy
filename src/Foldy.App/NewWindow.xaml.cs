using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using Foldy.Core.Localization;
using Serilog;

namespace Foldy.App;

/// <summary>창을 닫은 뒤 할 일.</summary>
internal enum NewChoice
{
    None,
    Try,
    All,
}

/// <summary>
/// 왼쪽 메뉴 맨 위 [New] (1.35.0, 사용자: "메뉴 첫번째에 노출시키고 … 클릭하면 사용법 활용법을 보여주면").
/// 새 기능 하나의 쓰는 법과 쓸 데를 보여 주고, 지금 연 폴더에서 바로 해 보게 한다.
/// </summary>
internal sealed partial class NewWindow : Window
{
    /// <summary>이 창이 소개하는 기능. 바꾸면 [New]가 다시 눈에 띄게 보인다.</summary>
    public const string Feature = "folder-outline-1.36";

    private const string PictureName = "folder-outline.png";

    public NewWindow(bool canTry)
    {
        InitializeComponent();
        MaxHeight = Math.Max(MinHeight, SystemParameters.WorkArea.Height - 40);
        TryButton.IsEnabled = canTry;
        ShowPicture();
        Loaded += (_, _) => TryButton.Focus();
    }

    public NewChoice Choice { get; private set; }

    private void ShowPicture()
    {
        var dir = Path.Combine(AppContext.BaseDirectory, "help", "images");
        var path = Path.Combine(dir, Loc.Current, PictureName);
        if (!File.Exists(path))
        {
            path = Path.Combine(dir, PictureName);
        }

        if (!File.Exists(path))
        {
            return;
        }

        try
        {
            var b = new BitmapImage();
            b.BeginInit();
            b.CacheOption = BitmapCacheOption.OnLoad;
            b.UriSource = new Uri(path);
            b.EndInit();
            b.Freeze();
            Picture.Source = b;
            PictureFrame.Visibility = Visibility.Visible;
        }
        catch (Exception ex) when (ex is IOException or NotSupportedException or UnauthorizedAccessException or FileFormatException)
        {
            Log.Warning(ex, "Could not show the picture in the New window"); // 그림이 없어도 글로 알 수 있다
        }
    }

    private void OnTry(object sender, RoutedEventArgs e) => Finish(NewChoice.Try);

    private void OnAll(object sender, RoutedEventArgs e) => Finish(NewChoice.All);

    private void Finish(NewChoice choice)
    {
        Choice = choice;
        Close();
    }
}
